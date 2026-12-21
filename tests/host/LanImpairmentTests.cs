using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace PulseArena.Tests
{
    // No sockets or wall-clock sleeps. Emulate a lossy link underneath reliable TCP.
    // Separately inject application replays, which TCP itself would not deliver.
    public sealed class LanImpairmentTests
    {
        sealed class Clock
        {
            public long Now;
            public int Sent, Retries;
            public bool Retry = true;

            public long Arrival(long tail)
            {
                int n = ++Sent;
                int delay = 20 + (n * 3 % 4) * 20;
                if (Retry && n % 5 == 0)
                {
                    // Lose the first transmission. Subsequent bytes queue behind its retry.
                    Retries++;
                    delay += 120;
                }
                return Math.Max(tail, Now + delay);
            }
        }

        sealed class Endpoint : ILanTransport
        {
            sealed class Route
            {
                public Endpoint Other;
                public int RemoteId;
                public long Tail;
            }

            readonly Clock clock;
            readonly Dictionary<int,Route> routes = new Dictionary<int,Route>();
            readonly List<(long Due, LanEvent Item)> incoming = new List<(long, LanEvent)>();
            readonly Queue<LanEvent> events = new Queue<LanEvent>();
            int nextConnection;
            public string LastCommand, LastSnapshot;
            public Endpoint Sibling;
            long hitDue, echoDue;
            public long EchoSent;
            public long HitDue => Math.Min(hitDue,Sibling?.hitDue ?? long.MaxValue);
            public long EchoDue => Math.Min(echoDue,Sibling?.echoDue ?? long.MaxValue);
            bool awaitingEcho;
            public int ServerId { get; private set; }

            public Endpoint(Clock clock) { this.clock = clock; }

            public Endpoint Dial()
            {
                int id = ++nextConnection;
                var peer = new Endpoint(clock) { ServerId = id };
                routes[id] = new Route { Other = peer, RemoteId = 1 };
                peer.routes[1] = new Route { Other = this, RemoteId = id };
                events.Enqueue(new LanEvent(LanEventKind.Connected,id));
                peer.events.Enqueue(new LanEvent(LanEventKind.Connected,1));
                return peer;
            }

            public void Poll()
            {
                // Queue insertion order preserves the ordering of equal arrival times.
                for (int i = 0; i < incoming.Count;)
                {
                    if (incoming[i].Due > clock.Now) { i++; continue; }
                    events.Enqueue(incoming[i].Item);
                    incoming.RemoveAt(i);
                }
            }

            public bool TryRead(out LanEvent item)
            {
                if (events.Count != 0) { item = events.Dequeue(); return true; }
                item = default;
                return false;
            }

            public bool Send(int connection, string payload)
            {
                if (!routes.TryGetValue(connection,out var route)) return false;
                route.Tail = clock.Arrival(route.Tail);
                if (payload.StartsWith("PA3 C ",StringComparison.Ordinal) && payload.Contains(" T "))
                {
                    LastCommand = payload;
                    hitDue = route.Tail;
                    awaitingEcho = true;
                }
                if (payload.StartsWith("PA3 S ",StringComparison.Ordinal))
                {
                    var receiver = route.Other;
                    receiver.LastSnapshot = payload;
                    // First outgoing snapshot once the hit reaches the host.
                    // The timed test also checks its actual arrival against validated score.
                    if (receiver.awaitingEcho && clock.Now >= receiver.HitDue)
                    {
                        receiver.awaitingEcho = false;
                        receiver.EchoSent = clock.Now;
                        receiver.echoDue = route.Tail;
                    }
                }
                route.Other.incoming.Add((route.Tail,new LanEvent(LanEventKind.Message,route.RemoteId,payload)));
                return true;
            }

            public void Inject(int id, string payload)
            {
                Assert.IsNotEmpty(payload, "Test requires a captured protocol message.");
                events.Enqueue(new LanEvent(LanEventKind.Message,id,payload));
            }

            public void Disconnect(int connection)
            {
                if (!routes.TryGetValue(connection,out var route)) return;
                routes.Remove(connection);
                route.Other.routes.Remove(route.RemoteId);
                incoming.RemoveAll(x => x.Item.Connection == connection);
                events.Enqueue(new LanEvent(LanEventKind.Disconnected,connection));
                // Deliver a graceful close after the last reliable frame, including PA3 X.
                route.Other.incoming.Add((route.Tail,new LanEvent(LanEventKind.Disconnected,route.RemoteId)));
            }

            public void Dispose()
            {
                foreach (int connection in routes.Keys.ToArray()) Disconnect(connection);
            }
        }

        sealed class Match : IDisposable
        {
            const string Code = "062305";
            readonly Clock clock = new Clock();
            public readonly Endpoint Server;
            public readonly Endpoint[] Wires;
            public readonly LanRoom[] Rooms;
            public long Now => clock.Now;
            public LanRoom Host => Rooms[0];
            public LanRoom Peer => Rooms[1];

            public Match(int size,LanMode mode = LanMode.Sprint,bool retry = true,int limit = 0,int name = 0,
                bool mirrored = false,int offset = 0)
            {
                clock.Retry = retry;
                clock.Sent = offset;
                Rooms = new LanRoom[size];
                Wires = new Endpoint[size];
                Server = Wires[0] = new Endpoint(clock);
                Rooms[0] = LanRoom.Host(mirrored ? RedundantLanTransport.Host(Server) : Server,Code,mode,limit,name);
                for (int i = 1; i < size; i++)
                {
                    var wire = Wires[i] = Server.Dial();
                    if (mirrored)
                    {
                        var second = wire.Sibling = Server.Dial();
                        second.Sibling = wire;
                        Rooms[i] = LanRoom.Join(RedundantLanTransport.Join(wire,second),Code);
                    }
                    else Rooms[i] = LanRoom.Join(wire,Code);
                }
            }

            public void Advance(int duration, bool pollHost = true)
            {
                for (int ms = 0; ms < duration; ms += 20)
                {
                    clock.Now += 20;
                    for (int i = pollHost ? 0 : 1; i < Rooms.Length; i++) Rooms[i].Poll(clock.Now);
                }
            }

            public void Start()
            {
                Advance(2000);
                Assert.AreEqual(Rooms.Length,Rooms.Select(r => r.Self).Distinct().Count());
                foreach (var room in Rooms)
                {
                    Assert.IsTrue(room.Connected);
                    Assert.AreEqual(Rooms.Length,room.Count);
                    Assert.AreEqual(LanPhase.Lobby,room.Phase);
                    Assert.IsTrue(room.Shared ? room.Align(1,85) : room.SetPlaced(true));
                }
                Advance(1000);
                foreach (var room in Rooms) Assert.IsTrue(room.SetReady(true));
                Advance(1000);
                Assert.IsTrue(Host.Start());
                Advance(1000);
                Converged(LanPhase.Playing,0);
            }

            public void ObserveFirstHit(int member)
            {
                int latency = 0;
                while (latency < 1000 && Rooms.Any(r => r.Score(member) != 100))
                {
                    Advance(20);
                    latency += 20;
                }
                Assert.IsTrue(Rooms.All(r => r.Score(member) == 100));
                TestContext.Progress.WriteLine($"Simulated {Rooms.Length} seats: first hit reached every peer in {latency} ms, " +
                    $"{clock.Retries} retries in {clock.Sent} frames since joining.");
                Advance(1000 - latency);
            }

            public void Converged(LanPhase expected, int total)
            {
                foreach (var r in Rooms)
                {
                    Assert.AreEqual(expected,r.Phase);
                    Assert.AreEqual(Host.Objective,r.Objective);
                    Assert.AreEqual(Rooms.Length,r.Count);
                    Assert.AreEqual(total,Rooms.Sum(m => r.Score(m.Self)));
                    foreach (var m in Rooms)
                    {
                        Assert.AreEqual(Host.Score(m.Self),r.Score(m.Self));
                        Assert.AreEqual(Host.Ready(m.Self),r.Ready(m.Self));
                    }
                }
                if (clock.Retry) Assert.Greater(clock.Retries,0);
                else Assert.Zero(clock.Retries);
            }

            public void Dispose()
            {
                foreach (var room in Rooms) room.Dispose();
            }
        }

        [Test]
        public void NamedRoomLimitAndSquadSwapsReachEveryAdmittedPlayer()
        {
            using var m = new Match(4,LanMode.Reactor,limit:3,name:2);
            m.Advance(2000);
            var admitted = m.Rooms.Where(r => r.Connected).ToArray();
            Assert.AreEqual(3,admitted.Length);
            Assert.IsTrue(admitted.All(r => r.Limit==3 && r.Name=="Helix" && r.Count==3));
            var peer = admitted.Single(r => r.Self==2);
            Assert.AreEqual(Squad.Tide,peer.Team(2));
            Assert.IsTrue(peer.Choose(Squad.Sun));
            m.Advance(1000);
            Assert.IsTrue(admitted.All(r => r.Team(2)==Squad.Sun && r.Team(3)==Squad.Tide));
            Assert.IsFalse(peer.AutoBalance());
            Assert.IsTrue(m.Host.AutoBalance());
            m.Advance(1000);
            Assert.IsTrue(admitted.All(r => r.Team(2)==Squad.Tide && r.Team(3)==Squad.Sun));
            Assert.IsTrue(m.Host.Align(1,90));
            Assert.IsTrue(m.Host.SetReady(true));
            Assert.IsFalse(m.Host.AutoBalance());
            Assert.IsFalse(m.Host.Choose(Squad.Tide));
        }

        [Test]
        public void ConcurrentGuardsBlockOnceAndResetOnWaveAndRematch()
        {
            using var m = new Match(4,LanMode.Reactor);
            m.Start();
            foreach (var r in m.Rooms) Assert.IsTrue(r.Guard());
            m.Advance(2400);
            Assert.IsTrue(m.Rooms.All(r => r.Blocks==1 && r.Integrity==100 && !r.Guard()));
            m.Advance(3000);
            Assert.IsTrue(m.Rooms.All(r => r.Blocks==1 && r.Integrity==90));
            for (int i=0;i<4;i++)
            {
                Assert.IsTrue(m.Host.Hit(m.Host.Objective));
                m.Advance(500);
            }
            Assert.IsTrue(m.Rooms.All(r => r.Stage==2 && r.CanGuard));
            Assert.IsTrue(m.Peer.Guard());
            m.Advance(3000);
            Assert.IsTrue(m.Rooms.All(r => r.Blocks==2 && r.Integrity==90));
            m.Advance(30000);
            m.Converged(LanPhase.Finished,400);
            Assert.IsTrue(m.Host.Rematch());
            m.Advance(1000);
            m.Converged(LanPhase.Lobby,0);
            Assert.IsTrue(m.Rooms.All(r => r.Blocks==0 && !r.GuardArmed && r.Integrity==100));
        }

        [TestCase(2,LanMode.Duel)]
        [TestCase(3,LanMode.Circuit)]
        [TestCase(4,LanMode.Reactor)]
        public void SharedRecoveryWithDelayRetriesAndStaleUpdates(int size,LanMode mode)
        {
            using var match = new Match(size,mode);
            match.Start();
            var wire = match.Wires[1];
            var peer = match.Peer;
            var original = wire.LastSnapshot;
            Assert.IsTrue(peer.Hit(1));
            match.Advance(600);
            match.Converged(LanPhase.Playing,100);
            Assert.IsTrue(peer.SetPlaced(false));
            Assert.IsFalse(peer.Hit(2));
            Assert.IsFalse(peer.SetReady(true));
            match.Advance(600);
            Assert.IsFalse(match.Host.Placed(peer.Self));
            Assert.IsTrue(match.Host.ResetAlignment());
            match.Advance(600);
            int time = match.Host.RemainingMs;
            wire.Inject(1,original);
            match.Server.Inject(wire.ServerId,wire.LastCommand);
            match.Advance(800);
            match.Converged(LanPhase.Playing,100);
            foreach (var r in match.Rooms)
            {
                Assert.IsTrue(r.Frozen);
                Assert.AreEqual(2,r.AlignmentRevision);
                Assert.AreEqual(time,r.RemainingMs);
                Assert.IsTrue(r.Align(2,97));
            }
            match.Advance(600);
            foreach (var r in match.Rooms) Assert.IsTrue(r.SetReady(true));
            match.Advance(600);
            Assert.IsTrue(match.Rooms.All(r => r.CanPlay && r.Quality(peer.Self) == 97));
            Assert.IsTrue(peer.Hit(peer.Objective));
            match.Advance(600);
            match.Converged(LanPhase.Playing,200);
        }

        [TestCase(LanMode.Sprint)]
        [TestCase(LanMode.Duel)]
        [TestCase(LanMode.Circuit)]
        [TestCase(LanMode.Reactor)]
        public void RapidReplacementCannotReuseOldReadySnapshot(LanMode mode)
        {
            using var match = new Match(2,mode);
            match.Start();
            var peer = match.Peer;
            Assert.True(peer.SetPlaced(false));
            // Before the host has even seen the loss, the user replaces the board.
            Assert.True(peer.Shared ? peer.Align(1,90) : peer.SetPlaced(true));
            Assert.False(peer.CanPlay);
            Assert.False(peer.SetReady(true));
            Assert.False(peer.Hit(peer.Objective));
            Assert.False(peer.Guard());
            match.Advance(600);
            Assert.False(peer.CanPlay);
            Assert.True(peer.SetReady(true));
            match.Advance(600);
            Assert.True(peer.CanPlay);
            Assert.True(peer.SetReady(false));
            Assert.False(peer.CanPlay);
            Assert.False(peer.Hit(peer.Objective));
            match.Advance(600);
            Assert.False(match.Host.Ready(peer.Self));
            Assert.Zero(match.Host.TotalHits);
        }

        [TestCase("version")]
        [TestCase("truncated")]
        [TestCase("oversized")]
        [TestCase("phase")]
        [TestCase("clock")]
        [TestCase("score")]
        [TestCase("roster")]
        public void PeerRejectsMalformedOrRegressiveSnapshotWithoutApplyingIt(string fault)
        {
            using var match = new Match(3,LanMode.Circuit);
            match.Start();
            var peer = match.Peer;
            var wire = match.Wires[1];
            string[] f = wire.LastSnapshot.Split(' ');
            Assert.True(peer.Hit(1));
            match.Advance(600);
            match.Converged(LanPhase.Playing,100);
            if (fault != "phase") f = wire.LastSnapshot.Split(' ');
            f[3] = "100000";
            switch (fault)
            {
                case "version": f[0] = "PA2"; break;
                case "truncated": Array.Resize(ref f,f.Length-1); break;
                case "oversized": f[5] = new string('0',1025); break;
                case "phase": f[5] = "0"; f[6] = "90000"; break;
                case "clock": f[6] = "90000"; break;
                case "score":
                    // Maintain a consistent total, objective and clock while reassigning points.
                    f[9] = "100";
                    f[9+2*(peer.Self-1)] = "0";
                    break;
                case "roster":
                    int other = peer.Self == 2 ? 3 : 2;
                    f[8+2*(other-1)] = "0";
                    f[20+other-1] = "0";
                    break;
            }
            wire.Inject(1,string.Join(" ",f));
            match.Advance(20);
            Assert.AreEqual(LanPhase.Closed,peer.Phase);
            Assert.AreEqual(100,peer.Score(peer.Self));
            Assert.False(peer.CanReconnect);
            Assert.False(peer.Hit(peer.Objective));
            Assert.True(match.Host.Connected);
        }

        // Validation echo on the originating peer's simulated monotonic clock.
        // This stresses delivery and correctness. Hardware latency is a separate gate.
        [TestCase(2,LanMode.Duel)]
        [TestCase(2,LanMode.Circuit)]
        [TestCase(3,LanMode.Circuit)]
        [TestCase(4,LanMode.Circuit)]
        [TestCase(2,LanMode.Reactor)]
        [TestCase(3,LanMode.Reactor)]
        [TestCase(4,LanMode.Reactor)]
        public void OriginatingPeerReceivesOneHundredValidatedEchoes(int size,LanMode mode)
        {
            foreach (bool retry in new[] { false, true }) Measure(size,mode,retry);
        }

        [TestCase(2,LanMode.Duel)]
        [TestCase(2,LanMode.Circuit)]
        [TestCase(3,LanMode.Circuit)]
        [TestCase(4,LanMode.Circuit)]
        [TestCase(2,LanMode.Reactor)]
        [TestCase(3,LanMode.Reactor)]
        [TestCase(4,LanMode.Reactor)]
        public void MirroredValidatedEchoesStayBelowTarget(int size,LanMode mode)
        {
            foreach (bool retry in new[] { false, true }) Measure(size,mode,retry,true);
        }

        // The combined delay and retry schedule repeats every 20 sends. Sweep every
        // phase in the two affected scenarios, including handshakes and heartbeats.
        [TestCase(LanMode.Circuit)]
        [TestCase(LanMode.Reactor)]
        public void MirroredThreeSeatRetriesAcrossAllInitialSendOffsets(LanMode mode)
        {
            int worst = 0;
            for (int offset=0; offset<20; offset++)
                worst = Math.Max(worst,Measure(3,mode,true,true,offset));
            TestContext.Progress.WriteLine($"Retry phase sweep {mode} 3 seats, 20 x 100 echoes, worst p95={worst} ms");
        }

        static int Measure(int size,LanMode mode,bool retry,bool mirrored = false,int? offset = null)
        {
            var delays = new List<int>();
            for (int run=0;run<5;run++)
            {
                using var match = new Match(size,mode,retry,mirrored:mirrored,offset:offset ?? 0);
                match.Start();
                var peer = match.Peer;
                for (int i=1;i<=20;i++)
                {
                    Assert.IsTrue(peer.Hit(peer.Objective));
                    int elapsed = 0;
                    while (elapsed<700 && peer.Score(peer.Self) < 100*i)
                    {
                        match.Advance(20);
                        elapsed += 20;
                    }
                    Assert.AreEqual(100*i,peer.Score(peer.Self));
                    var wire = match.Wires[1];
                    Assert.AreEqual(wire.HitDue,wire.EchoSent,"Authority held a validated input.");
                    Assert.AreEqual(wire.EchoDue,match.Now,"Validated score lagged delivery.");
                    if (mirrored)
                    {
                        Assert.AreEqual(wire.EchoSent,wire.Sibling.EchoSent);
                        Assert.AreEqual(wire.LastCommand,wire.Sibling.LastCommand);
                        Assert.AreEqual(wire.LastSnapshot,wire.Sibling.LastSnapshot);
                    }
                    delays.Add(elapsed);
                    match.Advance(700-elapsed);
                }
                match.Converged(mode==LanMode.Reactor ? LanPhase.Finished : LanPhase.Playing,2000);
            }
            delays.Sort();
            if (!offset.HasValue) TestContext.Progress.WriteLine($"Simulated echo retry={retry} {mode} {size} seats n={delays.Count} p95={delays[94]} ms max={delays[99]} ms mirrored={mirrored}");
            if (mirrored) Assert.Less(delays[94],200,$"Send offset {offset ?? 0}");
            return delays[94];
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void RetryJitterReplayRejoinAndFinish(int size)
        {
            using var match = new Match(size);
            match.Start();
            var host = match.Host;
            var peer = match.Peer;
            int member = peer.Self;
            var original = match.Wires[1];
            var staleSnapshot = original.LastSnapshot;
            int target = host.Objective;
            Assert.IsTrue(peer.Hit(target));
            match.ObserveFirstHit(member);
            int next = host.Objective;
            Assert.AreNotEqual(target,next);
            Assert.AreEqual(100,host.Score(member));
            match.Converged(LanPhase.Playing,100);

            // A duplicate accepted command cannot award twice. A stale snapshot must
            // not regress the client's objective even for one frame.
            match.Server.Inject(original.ServerId,original.LastCommand);
            original.Inject(1,staleSnapshot);
            match.Advance(20);
            Assert.AreEqual(next,peer.Objective);
            Assert.AreEqual(100,peer.Score(member));
            match.Advance(980);
            match.Converged(LanPhase.Playing,100);

            original.Disconnect(1);
            match.Advance(1000);
            Assert.IsFalse(peer.Connected);
            Assert.IsTrue(peer.CanReconnect);
            Assert.IsFalse(host.Ready(member));
            Assert.IsFalse(peer.Hit(next));
            if (size == 2) Assert.IsFalse(host.Hit(next));

            var replacement = match.Wires[1] = match.Server.Dial();
            Assert.IsTrue(peer.Reconnect(replacement));
            match.Advance(2000);
            Assert.AreEqual(member,peer.Self);
            Assert.IsTrue(peer.Connected);
            Assert.IsFalse(peer.Ready(member));
            Assert.IsFalse(peer.Hit(next));
            Assert.IsTrue(peer.SetPlaced(true));
            match.Advance(1000);
            Assert.IsTrue(peer.SetReady(true));
            match.Advance(1000);
            match.Converged(LanPhase.Playing,100);
            Assert.IsTrue(peer.Hit(next));
            match.Advance(1000);
            Assert.AreEqual(200,host.Score(member));
            match.Converged(LanPhase.Playing,200);

            // Two or more participants act on the same objective before updates arrive.
            int shared = host.Objective;
            foreach (var r in match.Rooms.Reverse()) Assert.IsTrue(r.Hit(shared));
            match.Advance(1000);
            match.Converged(LanPhase.Playing,300);
            match.Advance(60000);
            match.Converged(LanPhase.Finished,300);
            host.Leave();
            match.Advance(1000,false);
            foreach (var r in match.Rooms.Skip(1))
            {
                Assert.AreEqual(LanPhase.Closed,r.Phase);
                Assert.IsFalse(r.CanReconnect);
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void SilentHostLossFreezesPlayThenExpires(int size)
        {
            using var match = new Match(size);
            match.Start();
            // No disconnect event. Stop servicing the host while the wire stays open.
            match.Advance(5500,false);
            foreach (var peer in match.Rooms.Skip(1))
            {
                Assert.IsFalse(peer.Connected);
                Assert.IsTrue(peer.CanReconnect);
                Assert.IsFalse(peer.Hit(peer.Objective));
            }
            match.Advance(16000,false);
            foreach (var peer in match.Rooms.Skip(1))
            {
                Assert.IsFalse(peer.CanReconnect);
                Assert.AreEqual(LanPhase.Closed,peer.Phase);
            }
        }
    }
}
