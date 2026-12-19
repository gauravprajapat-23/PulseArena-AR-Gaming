using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using NUnit.Framework;

namespace PulseArena.Tests
{
    // Real TCP connections on one machine. Only the game clock is advanced manually.
    // No Wi-Fi, discovery broadcast, wall-clock RTT or physical device is implied.
    public sealed class LanRoomSocketTests
    {
        const string Local = "127.0.0.1";
        const string Code = "001234";

        sealed class Party : IDisposable
        {
            readonly TcpLanTransport listener = TcpLanTransport.Listen(Local, 0);
            public readonly List<LanRoom> Members = new List<LanRoom>();
            public readonly List<TcpLanTransport> Wires = new List<TcpLanTransport>();
            public LanRoom Host => Members[0];
            public long Now;

            public Party()
            {
                Members.Add(LanRoom.Host(listener,Code));
                Wires.Add(listener);
                Host.Poll(Now);
            }

            public TcpLanTransport Dial() => TcpLanTransport.Connect(Local,listener.Port);

            public LanRoom Join(string code = Code)
            {
                var link = Dial();
                var peer = LanRoom.Join(link,code);
                Wires.Add(link);
                Members.Add(peer);
                Until(() => peer.Connected || peer.Phase == LanPhase.Closed);
                return peer;
            }

            public void Until(Func<bool> done)
            {
                var timer = Stopwatch.StartNew();
                do
                {
                    foreach (var room in Members) room.Poll(Now);
                    if (done()) return;
                    Thread.Sleep(1);
                } while (timer.ElapsedMilliseconds < 3000);
                Assert.Fail("Loopback room stalled: " + string.Join(", ",
                    Members.Select(m => $"{m.Self} {m.Phase} {m.Status} objective {m.Objective}")));
            }

            public void AdvanceToFinish()
            {
                // Allow a snapshot and the return heartbeats to travel on real sockets
                // between game clock steps, well within the silence deadline.
                long limit = Now + Host.RemainingMs;
                while (Host.Phase == LanPhase.Playing)
                {
                    Assert.Less(Now,limit,"Host did not finish at the scheduled deadline.");
                    Now = Math.Min(limit,Now + 500);
                    Until(() => Members.All(m => m.Phase == Host.Phase && m.RemainingMs == Host.RemainingMs));
                }
            }

            public void Dispose()
            {
                foreach (var room in Members) room.Dispose();
                foreach (var wire in Wires) wire.Dispose();
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void PrivateMatchConvergesThroughRejoinRematchAndHostExit(int size)
        {
            using var p = new Party();
            var host = p.Host;
            var members = p.Members;
            Assert.IsFalse(host.Start());
            for (int i=1; i<size; i++)
                Assert.IsTrue(p.Join().Connected);
            p.Until(() => members.All(m => m.Count == size));
            CollectionAssert.AreEquivalent(Enumerable.Range(1,size),members.Select(r => r.Self));

            var peer = members[1];
            int seat = peer.Self;
            Assert.IsNull(peer.RoomCode);
            Assert.IsFalse(peer.Hit(peer.Objective));
            foreach (var member in members)
            {
                Assert.IsFalse(member.SetReady(true));
                Assert.IsTrue(member.SetPlaced(true));
            }
            p.Until(() => members.All(m => m.Placed(m.Self)));
            Assert.IsFalse(host.CanStart);
            foreach (var member in members.Where(m => m != peer)) Assert.IsTrue(member.SetReady(true));
            p.Until(() => members.Where(m => m != peer).All(m => host.Ready(m.Self)));
            Assert.IsFalse(host.Start(), "All seats must be ready.");
            Assert.IsTrue(peer.SetReady(true));
            p.Until(() => host.CanStart);
            Assert.IsFalse(peer.Start(), "Only the host may start.");
            Assert.IsTrue(host.Start());
            p.Until(() => members.All(m => m.CanPlay));
            Assert.IsTrue(peer.Hit(1));
            p.Until(() => members.All(m => m.Score(seat) == 100 && m.Objective == 2));

            p.Wires[1].Disconnect(1);
            p.Until(() => peer.CanReconnect && !host.Online(seat));
            Assert.IsFalse(peer.Hit(2));
            Assert.IsFalse(host.Ready(seat));
            Assert.AreEqual(100,host.Score(seat));
            Assert.IsTrue(peer.Reconnect(p.Wires[1] = p.Dial()));
            p.Until(() => peer.Connected && host.Online(seat));
            Assert.AreEqual(seat,peer.Self);
            Assert.AreEqual(100,peer.Score(seat));
            Assert.IsFalse(peer.Ready(seat));
            Assert.IsFalse(peer.Hit(2), "A reconnect must requalify.");
            Assert.IsFalse(peer.Placed(seat));
            Assert.IsTrue(peer.SetPlaced(true));
            p.Until(() => peer.Placed(seat));
            Assert.IsTrue(peer.SetReady(true));
            p.Until(() => members.All(m => m.Ready(seat)));

            // Every station addresses the same target before any new snapshot arrives.
            p.Now += 500;
            p.Until(() => members.All(m => m.RemainingMs == LanRoom.Duration-500));
            foreach (var member in members.AsEnumerable().Reverse()) Assert.IsTrue(member.Hit(2));
            p.Until(() => members.All(m => m.Objective == 3 && m.Score(1) == 100));
            foreach (var room in members)
            {
                Assert.AreEqual(200,members.Sum(m => room.Score(m.Self)));
                Assert.IsFalse(room.Hit(2));
            }

            p.AdvanceToFinish();
            Assert.IsTrue(members.All(m => m.Phase == LanPhase.Finished && !m.CanPlay));
            Assert.IsFalse(peer.Rematch());
            Assert.IsTrue(host.Rematch());
            p.Until(() => members.All(m => m.Phase == LanPhase.Lobby && m.Round == 2));
            foreach (var room in members)
            {
                Assert.AreEqual(size,room.Count);
                Assert.AreEqual(1,room.Objective);
                Assert.AreEqual(LanRoom.Duration,room.RemainingMs);
                foreach (var member in members)
                {
                    Assert.IsFalse(room.Ready(member.Self));
                    Assert.AreEqual(0,room.Score(member.Self));
                }
            }
            Assert.IsFalse(host.Start());
            host.Leave();
            p.Until(() => members.All(m => m.Phase == LanPhase.Closed));
            foreach (var member in members.Skip(1))
            {
                Assert.IsFalse(member.CanReconnect);
                Assert.AreEqual("Host ended the room",member.Status);
            }
        }

        [Test]
        public void WrongCodeAndFifthPlayerDoNotOccupySeats()
        {
            using var p = new Party();
            var denied = p.Join("001235");
            Assert.AreEqual(LanPhase.Closed,denied.Phase);
            Assert.AreEqual(0,denied.Self);
            Assert.IsFalse(denied.CanReconnect);
            Assert.AreEqual(1,p.Host.Count);
            for (int i=0; i<3; i++) Assert.IsTrue(p.Join().Connected);
            var excess = p.Join();
            Assert.AreEqual(LanPhase.Closed,excess.Phase);
            Assert.AreEqual(0,excess.Self);
            Assert.AreEqual("Full or already playing",excess.Status);
            p.Until(() => p.Members.Count(m => m.Connected && m.Count == 4) == 4);
        }

        [Test]
        public void LobbyExpiryFreesSeatWithoutReusingOldTicket()
        {
            using var p = new Party();
            var peer = p.Join();
            int seat = peer.Self;
            p.Wires[1].Disconnect(1);
            p.Until(() => peer.CanReconnect && !p.Host.Online(seat));
            p.Now = LanRoom.Grace-1;
            p.Until(() => peer.CanReconnect && p.Host.Occupied(seat));
            p.Now++;
            p.Until(() => peer.Phase == LanPhase.Closed && !p.Host.Occupied(seat));
            Assert.IsFalse(peer.CanReconnect);
            using var replacement = p.Dial();
            Assert.IsFalse(peer.Reconnect(replacement));
            var next = p.Join();
            Assert.IsTrue(next.Connected);
            Assert.AreEqual(seat,next.Self);
            Assert.AreEqual(0,next.Score(seat));
            Assert.IsFalse(next.Ready(seat));
        }

        [Test]
        public void MatchingRoomCodeCannotResumeADifferentSession()
        {
            using var original = new Party();
            using var other = new Party();
            var peer = original.Join();
            original.Wires[1].Disconnect(1);
            original.Until(() => peer.CanReconnect);
            Assert.IsTrue(peer.Reconnect(original.Wires[1] = other.Dial()));
            original.Until(() =>
            {
                other.Host.Poll(other.Now);
                return peer.Phase == LanPhase.Closed;
            });
            Assert.AreEqual("Room has changed",peer.Status);
            Assert.AreEqual(1,other.Host.Count);
            Assert.IsFalse(peer.CanReconnect);
        }
    }
}
