using System;
using System.Collections.Generic;
using System.Text;
using static PulseArena.LanProtocol;

namespace PulseArena
{
    // Single-threaded authority. Call Poll with the local monotonic clock, never a peer's clock.
    public sealed class LanRoom : IDisposable
    {
        public const int Duration = 60000, Grace = 15000, Silence = 4000;
        sealed class Seat
        {
            public int State, Score, Link;
            public string Ticket;
            public long Expires, NextShot;
        }

        sealed class Link
        {
            public int Seat, Sequence, Requests;
            public string Challenge;
            public long Seen, Window;
        }

        readonly Seat[] seats = { null, new Seat(), new Seat(), new Seat(), new Seat() };
        readonly Dictionary<int,Link> links = new Dictionary<int,Link>();
        readonly List<int> dead = new List<int>();
        readonly int[] decoded = new int[13];
        ILanTransport wire;
        string code, session, nonce, ticket;
        long now = -1, deadline, lastSent, lastSeen, retryUntil, throttleUntil;
        int sequence, revision, failures;
        bool dirty, pending, welcomed;
        public bool IsHost { get; }
        public bool Connected { get; private set; }
        public bool CanReconnect => !IsHost && !Connected && !pending && Phase != LanPhase.Closed &&
            ticket != null && now < retryUntil;
        public bool Connecting => pending;
        public int Self { get; private set; }
        public int Round { get; private set; } = 1;
        public int Objective { get; private set; } = 1;
        public int RemainingMs { get; private set; } = Duration;
        public int RetrySeconds => (int)Math.Max(0,(retryUntil-now+999)/1000);
        public LanPhase Phase { get; private set; }
        public string Status { get; private set; }
        public string RoomCode => IsHost ? code : null;
        public int Count => CountAtLeast(1);
        public bool CanStart => IsHost && Connected && Phase == LanPhase.Lobby &&
            Count >= 2 && CountAtLeast(4) == Count;
        public bool CanPlay => Connected && Phase == LanPhase.Playing && Ready(Self) && CountAtLeast(4) >= 2;
        public bool Occupied(int id) => id >= 1 && id <= 4 && seats[id].State != 0;
        public bool Online(int id) => Occupied(id) && seats[id].State >= 2;
        public bool Placed(int id) => Occupied(id) && seats[id].State >= 3;
        public bool Ready(int id) => Occupied(id) && seats[id].State == 4;
        public int Score(int id) => Occupied(id) ? seats[id].Score : 0;
        public long UpdateAgeMs => Math.Max(0,now-lastSeen);
        public long PeerAgeMs(int id) => IsHost && id > 1 && Online(id) &&
            links.TryGetValue(seats[id].Link,out var link) ? now-link.Seen : 0;

        int CountAtLeast(int state)
        {
            int n = 0;
            for (int i=1;i<=4;i++) if (seats[i].State >= state) n++;
            return n;
        }

        LanRoom(ILanTransport transport, string roomCode, bool host)
        {
            if (!LanDiscovery.ValidCode(roomCode)) throw new ArgumentException("Use six digits.");
            wire = transport ?? throw new ArgumentNullException(nameof(transport));
            IsHost = host;
            code = roomCode;
            if (host)
            {
                Self = 1;
                session = Secret();
                seats[1].State = 2;
                Connected = true;
                Status = "Room open";
            }
            else BeginConnect();
        }

        public static LanRoom Host(ILanTransport wire, string code) => new LanRoom(wire,code,true);
        public static LanRoom Join(ILanTransport wire, string code) => new LanRoom(wire,code,false);

        void BeginConnect()
        {
            pending = true;
            welcomed = false;
            sequence = 0;
            nonce = null;
            lastSeen = now;
            Status = "Connecting";
        }

        // Ownership transfers only on success. A retry never silently joins a new session.
        public bool Reconnect(ILanTransport newWire)
        {
            if (!CanReconnect || newWire == null) return false;
            wire = newWire;
            BeginConnect();
            return true;
        }

        public void Poll(long nowMs)
        {
            if (Phase == LanPhase.Closed) return;
            if (nowMs < 0 || nowMs < now || nowMs > long.MaxValue - 120000)
                throw new ArgumentOutOfRangeException(nameof(nowMs));
            if (now < 0) lastSeen = nowMs;
            now = nowMs;
            if (IsHost) Expire();
            else
            {
                if (!Connected && retryUntil != 0 && now >= retryUntil)
                { Close("Rejoin expired"); return; }
                if (wire == null) return;
                if (now-lastSeen >= Silence) { Lost("Host timed out"); return; }
            }

            wire.Poll();
            for (int work=0; work<128 && wire != null && wire.TryRead(out var e); work++)
            {
                if (IsHost) HostEvent(e);
                else PeerEvent(e);
            }
            if (wire == null) return;
            if (IsHost)
            {
                if (dirty || now-lastSent >= 200) Broadcast();
            }
            else if (Connected && now-lastSent >= 750) Command("P",0);
        }

        void Expire()
        {
            if (Phase == LanPhase.Playing)
            {
                RemainingMs = (int)Math.Max(0,deadline-now);
                if (RemainingMs == 0) Finish();
            }
            dead.Clear();
            foreach (var pair in links)
                if (now-pair.Value.Seen >= Silence) dead.Add(pair.Key);
            foreach (int id in dead) Drop(id);
            for (int i=2;i<=4;i++)
            {
                var s = seats[i];
                if (s.State != 1 || now < s.Expires) continue;
                s.Ticket = null;
                if (Phase == LanPhase.Lobby) { seats[i] = new Seat(); dirty = true; }
            }
        }

        void HostEvent(LanEvent ev)
        {
            int id = ev.Connection;
            if (ev.Kind == LanEventKind.Connected)
            {
                if (id <= 0 || links.ContainsKey(id) || links.Count >= 8 || now < throttleUntil)
                { wire.Disconnect(id); return; }
                var link = new Link { Seen = now, Window = now, Challenge = Secret() };
                links.Add(id,link);
                if (!wire.Send(id,$"{ProtocolVersion} H {session} {link.Challenge}")) Drop(id);
                return;
            }
            if (!links.TryGetValue(id,out var current)) return;
            if (ev.Kind == LanEventKind.Disconnected) { Drop(id); return; }
            if (now-current.Window >= 1000) { current.Requests = 0; current.Window = now; }
            var f = Fields(ev.Payload);
            if (++current.Requests > 24 || f == null) { Deny(id,"protocol"); return; }
            if (current.Seat == 0) { Admit(id,current,f); return; }
            if (f.Length != 7 || f[1] != "C" || f[2] != current.Challenge ||
                !Number(f[3],int.MaxValue,out int seq) || seq < 1 ||
                !Number(f[4],int.MaxValue,out int round) ||
                !Number(f[6],int.MaxValue,out int value))
            { Deny(id,"protocol"); return; }
            if (seq <= current.Sequence) return;
            current.Sequence = seq;
            current.Seen = now;
            if (f[5] == "L" && value == 0)
            {
                var s = seats[current.Seat];
                Drop(id);
                s.Expires = now;
                s.Ticket = null;
                return;
            }
            if (round != Round) return;
            if (f[5] == "P" && value == 0) return;
            if (f[5] == "A" && value <= 1) ApplyPlacement(current.Seat,value == 1);
            else if (f[5] == "R" && value <= 1) ApplyReady(current.Seat,value == 1);
            else if (f[5] == "T") ApplyHit(current.Seat,value);
            else Deny(id,"protocol");
        }

        void Admit(int id, Link link, string[] f)
        {
            if (f.Length != 4 || f[1] != "J" || !Number(f[2],4,out int requested) ||
                requested == 1 || !Hex(f[3],64))
            { Deny(id,"protocol"); return; }
            var seat = seats[requested];
            bool resume = requested != 0;
            if (resume && (seat.State != 1 || now >= seat.Expires || seat.Ticket == null))
            { Deny(id,"expired"); return; }
            if (now < throttleUntil || !Equal(Proof(resume ? seat.Ticket : code,session,link.Challenge,requested),f[3]))
            {
                if (++failures >= 8) { failures = 0; throttleUntil = now+15000; }
                Deny(id,"denied");
                return;
            }
            if (!resume)
            {
                if (Phase != LanPhase.Lobby || Count >= 4) { Deny(id,"full"); return; }
                requested = 2;
                while (Occupied(requested)) requested++;
                seat = seats[requested];
                seat.Ticket = Secret();
            }
            seat.State = 2;
            seat.Link = id;
            link.Seat = requested;
            link.Seen = now;
            dirty = true;
            if (!wire.Send(id,$"{ProtocolVersion} W {requested} {seat.Ticket}")) Drop(id);
        }

        void Deny(int id,string reason)
        {
            wire.Send(id,$"{ProtocolVersion} E {reason}");
            Drop(id);
        }

        void Drop(int id)
        {
            if (!links.TryGetValue(id,out var link)) return;
            links.Remove(id);
            if (link.Seat != 0)
            {
                var seat = seats[link.Seat];
                seat.State = 1;
                seat.Expires = now + Grace;
                seat.Link = 0;
                dirty = true;
            }
            wire.Disconnect(id);
        }

        void Broadcast()
        {
            dirty = false;
            lastSent = now;
            var b = new StringBuilder($"{ProtocolVersion} S {session} {++revision} {Round} {(int)Phase} {RemainingMs} {Objective}");
            for (int i=1;i<=4;i++) b.Append($" {seats[i].State} {seats[i].Score}");
            string snapshot = b.ToString();
            dead.Clear();
            foreach (var pair in links)
                if (pair.Value.Seat > 0 && !wire.Send(pair.Key,snapshot)) dead.Add(pair.Key);
            foreach (int id in dead) Drop(id);
        }

        void PeerEvent(LanEvent e)
        {
            if (e.Connection != 1 || e.Kind == LanEventKind.Connected) return;
            if (e.Kind == LanEventKind.Disconnected) { Lost("Connection lost"); return; }
            string[] f = Fields(e.Payload);
            if (f == null) { Close("Incompatible room version"); return; }
            if (f[1] == "X" && f.Length == 2) { Close("Host ended the room"); return; }
            if (f[1] == "E" && f.Length == 3)
            {
                Close(f[2] == "full" ? "Full or already playing" : f[2] == "expired" ?
                    "Rejoin unavailable" : "Access denied. Check code or version.");
                return;
            }
            if (pending && nonce == null && f[1] == "H" && f.Length == 4 && Hex(f[2]) && Hex(f[3]))
            {
                if (Self != 0 && session != f[2]) { Close("Room has changed"); return; }
                session = f[2];
                nonce = f[3];
                if (!wire.Send(1,$"{ProtocolVersion} J {Self} {Proof(ticket ?? code,session,nonce,Self)}"))
                    Lost("Could not join");
                return;
            }
            if (pending && nonce != null && !welcomed && f[1] == "W" && f.Length == 4 &&
                Number(f[2],4,out int id) && id >= 2 && Hex(f[3]) &&
                (Self == 0 || (id == Self && Equal(ticket,f[3]))))
            {
                Self = id;
                ticket = f[3];
                code = null;
                welcomed = true;
                return;
            }
            if (!welcomed || !Decode(f,decoded) || f[2] != session ||
                decoded[5+(Self-1)*2] < 2) { Close("Invalid room data"); return; }
            if (decoded[0] <= revision) return;
            revision = decoded[0];
            Round = decoded[1];
            Phase = (LanPhase)decoded[2];
            RemainingMs = decoded[3];
            Objective = decoded[4];
            for (int i=1;i<=4;i++)
            {
                seats[i].State = decoded[5+(i-1)*2];
                seats[i].Score = decoded[6+(i-1)*2];
            }
            pending = false;
            Connected = true;
            retryUntil = 0;
            lastSeen = now;
            Status = "Connected";
        }

        void Lost(string reason)
        {
            if (ticket == null) { Close(reason); return; }
            Connected = pending = false;
            seats[Self].State = 1;
            wire?.Dispose();
            wire = null;
            if (retryUntil == 0) retryUntil = now+Grace;
            Status = reason;
        }

        bool Command(string verb,int value)
        {
            if (!Connected) return false;
            if (!wire.Send(1,$"{ProtocolVersion} C {nonce} {++sequence} {Round} {verb} {value}"))
            { Lost("Connection lost"); return false; }
            lastSent = now;
            return true;
        }

        public bool SetPlaced(bool placed)
        {
            if (!Connected || Phase == LanPhase.Finished) return false;
            if (IsHost) ApplyPlacement(1,placed);
            else return Command("A",placed ? 1 : 0);
            return true;
        }

        void ApplyPlacement(int id,bool placed)
        {
            if (Phase == LanPhase.Finished) return;
            seats[id].State = placed ? 3 : 2;
            dirty = true;
        }

        public bool SetReady(bool ready)
        {
            if (!Connected || Phase == LanPhase.Finished || !Placed(Self)) return false;
            if (IsHost) ApplyReady(1,ready);
            else return Command("R",ready ? 1 : 0);
            return true;
        }

        void ApplyReady(int id,bool ready)
        {
            if (Phase == LanPhase.Finished || !Placed(id)) return;
            seats[id].State = ready ? 4 : 3;
            dirty = true;
        }

        public bool Start()
        {
            if (!CanStart || now < 0) return false;
            deadline = now + Duration;
            Phase = LanPhase.Playing;
            dirty = true;
            return true;
        }

        public bool Hit(int objective)
        {
            if (!CanPlay || objective != Objective) return false;
            return IsHost ? ApplyHit(1,objective) : Command("T",objective);
        }

        bool ApplyHit(int id,int objective)
        {
            var s = seats[id];
            if (Phase != LanPhase.Playing || CountAtLeast(4) < 2 || !Ready(id) ||
                now < s.NextShot || objective != Objective || now >= deadline) return false;
            s.Score += 100;
            s.NextShot = now + 400;
            Objective++;
            dirty = true;
            return true;
        }

        void Finish()
        {
            Phase = LanPhase.Finished;
            for (int i=1;i<=4;i++) if (Online(i)) seats[i].State = 2;
            dirty = true;
        }

        public bool Rematch()
        {
            if (!IsHost || Phase != LanPhase.Finished) return false;
            for (int i=1;i<=4;i++)
            {
                var s = seats[i];
                if (!Online(i)) seats[i] = new Seat();
                else { s.Score = 0; s.NextShot = 0; s.State = 2; }
            }
            RemainingMs = Duration;
            Objective = 1;
            Round++;
            Phase = LanPhase.Lobby;
            dirty = true;
            return true;
        }

        public void Leave() => Close("Left room",true);

        void Close(string reason,bool notify = false)
        {
            if (Phase == LanPhase.Closed) return;
            if (notify && wire != null)
            {
                if (IsHost)
                {
                    foreach (int id in links.Keys) wire.Send(id,ProtocolVersion+" X");
                }
                else if (Connected) Command("L",0);
            }
            wire?.Dispose();
            wire = null;
            links.Clear();
            foreach (var seat in seats) if (seat != null) seat.Ticket = null;
            nonce = session = code = ticket = null;
            Connected = pending = false;
            Status = reason;
            Phase = LanPhase.Closed;
        }

        public void Dispose() => Leave();
    }
}
