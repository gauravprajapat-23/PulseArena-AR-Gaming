using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace PulseArena
{
    // Each player uses two independently ordered TLS streams to the same pinned host.
    // The private pairing nonce is a routing detail. LanRoom still authenticates each
    // new logical connection and is the only authority that can validate a hit.
    public sealed class RedundantLanTransport : ILanTransport
    {
        const int MaxLanes = 16, MaxSkew = 32, MaxEvents = 256;
        const string BindFirst = "PAIR1 A ", BindSecond = "PAIR1 B ";
        sealed class Lane
        {
            public readonly long Started = Stopwatch.GetTimestamp();
            public readonly int Id;
            public string Nonce;
            public bool Secondary;
            public Pair Group;
            public Lane(int id) { Id = id; }
        }

        sealed class Pair
        {
            public readonly Lane First, Second;
            public readonly Queue<string> Ahead = new Queue<string>();
            public Lane Leader;

            public Pair(Lane a,Lane b)
            {
                First = a.Secondary ? b : a;
                Second = a.Secondary ? a : b;
                a.Group = b.Group = this;
            }
        }

        readonly ILanTransport primary, secondary;
        readonly Dictionary<int,Lane> lanes = new Dictionary<int,Lane>();
        readonly Queue<LanEvent> events = new Queue<LanEvent>();
        readonly List<Lane> expired = new List<Lane>();
        readonly string clientNonce;
        bool disposed, ended;

        RedundantLanTransport(ILanTransport first,ILanTransport second)
        {
            primary = first ?? throw new ArgumentNullException(nameof(first));
            secondary = second;
            if (second != null) clientNonce = LanProtocol.Secret();
        }

        public static RedundantLanTransport Host(ILanTransport listener) =>
            new RedundantLanTransport(listener,null);

        public static RedundantLanTransport Join(ILanTransport first,ILanTransport second)
        {
            if (second == null || first == second) throw new ArgumentException("Use two independent connections.");
            return new RedundantLanTransport(first,second);
        }

        public void Poll()
        {
            if (disposed || ended) return;
            long now = Stopwatch.GetTimestamp();
            expired.Clear();
            foreach (var lane in lanes.Values)
                if (lane.Group == null && now-lane.Started >= 4L*Stopwatch.Frequency) expired.Add(lane);
            foreach (var lane in expired) Drop(lane);
            Drain(primary);
            if (secondary != null && !ended) Drain(secondary);
        }

        void Drain(ILanTransport wire)
        {
            wire.Poll();
            // Reserve space for disconnects. Never starve the game loop on a flood.
            int budget = 128;
            while (!ended && events.Count < MaxEvents-MaxLanes && budget-- > 0 && wire.TryRead(out var e))
            {
                // Client sockets both use connection 1. Give the second a private local ID.
                int id = wire == secondary ? 2 : e.Connection;
                if (secondary != null && e.Connection != 1) { EndClient(); return; }
                if (e.Kind == LanEventKind.Connected)
                {
                    if (id <= 0 || lanes.Count >= MaxLanes || lanes.ContainsKey(id))
                    { wire.Disconnect(e.Connection); continue; }
                    var opened = new Lane(id);
                    lanes.Add(id,opened);
                    if (secondary == null) continue;
                    string header = (id == 1 ? BindFirst : BindSecond) + clientNonce;
                    if (!wire.Send(1,header)) { EndClient(); return; }
                    Bind(opened,header);
                }
                else if (!lanes.TryGetValue(id,out var lane))
                {
                    if (secondary != null) EndClient();
                }
                else if (e.Kind == LanEventKind.Disconnected) Drop(lane);
                else if (lane.Nonce == null) Bind(lane,e.Payload);
                else if (lane.Group == null || e.Payload == null ||
                    e.Payload.StartsWith("PAIR1 ",StringComparison.Ordinal)) Drop(lane);
                else Receive(lane,e.Payload);
            }
        }

        void Bind(Lane lane,string header)
        {
            if (header == null || header.Length != BindFirst.Length+32 ||
                (!header.StartsWith(BindFirst,StringComparison.Ordinal) &&
                 !header.StartsWith(BindSecond,StringComparison.Ordinal)))
            { Drop(lane); return; }
            lane.Nonce = header.Substring(BindFirst.Length);
            if (!LanProtocol.Hex(lane.Nonce)) { Drop(lane); return; }
            lane.Secondary = header.StartsWith(BindSecond,StringComparison.Ordinal);
            foreach (var other in lanes.Values)
            {
                if (lane == other || lane.Nonce != other.Nonce) continue;
                // Never splice a new stream into a live or partly failed connection.
                if (other.Group != null || other.Secondary == lane.Secondary) { Drop(lane); return; }
                var pair = new Pair(lane,other);
                events.Enqueue(new LanEvent(LanEventKind.Connected,pair.First.Id));
                return;
            }
        }

        void Receive(Lane lane,string payload)
        {
            // The Nth frame on each stream is the same logical message. FIFO allows
            // the leading stream to deliver immediately, even across a TCP retry.
            // Never deduplicate by value alone (two identical sends are legal).
            var pair = lane.Group;
            if (pair.Ahead.Count != 0 && pair.Leader != lane)
            {
                if (pair.Ahead.Dequeue() != payload) Drop(lane);
                return;
            }
            if (pair.Ahead.Count >= MaxSkew) { Drop(lane); return; }
            pair.Leader = lane;
            pair.Ahead.Enqueue(payload);
            events.Enqueue(new LanEvent(LanEventKind.Message,pair.First.Id,payload));
        }

        public bool TryRead(out LanEvent item)
        {
            if (events.Count != 0) { item = events.Dequeue(); return true; }
            item = default;
            return false;
        }

        bool Connected(int id,out Lane lane) =>
            lanes.TryGetValue(id,out lane) && lane.Group != null && lane.Group.First == lane;

        public bool Send(int connection,string payload)
        {
            if (!Connected(connection,out var lane)) return false;
            if (primary.Send(connection,payload) &&
                (secondary ?? primary).Send(secondary == null ? lane.Group.Second.Id : 1,payload)) return true;
            // One failed write invalidates the ordinal correspondence permanently.
            Drop(lane);
            return false;
        }

        public void Disconnect(int connection)
        {
            if (Connected(connection,out var lane)) Drop(lane);
        }

        void EndClient()
        {
            if (ended) return;
            ended = true;
            lanes.Clear();
            primary.Disconnect(1);
            secondary.Disconnect(1);
            events.Enqueue(new LanEvent(LanEventKind.Disconnected,1));
        }

        void Drop(Lane lane)
        {
            if (secondary != null) { EndClient(); return; }
            var pair = lane.Group;
            if (pair == null)
            {
                lanes.Remove(lane.Id);
                primary.Disconnect(lane.Id);
                return;
            }
            lanes.Remove(pair.First.Id);
            lanes.Remove(pair.Second.Id);
            primary.Disconnect(pair.First.Id);
            primary.Disconnect(pair.Second.Id);
            events.Enqueue(new LanEvent(LanEventKind.Disconnected,pair.First.Id));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            lanes.Clear();
            expired.Clear();
            events.Clear();
            primary.Dispose();
            secondary?.Dispose();
        }
    }
}
