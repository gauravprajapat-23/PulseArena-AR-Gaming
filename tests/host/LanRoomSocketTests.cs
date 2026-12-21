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

        internal sealed class Party : IDisposable
        {
            readonly TcpLanTransport listener = TcpLanTransport.Listen(Local, 0);
            public readonly List<LanRoom> Members = new List<LanRoom>();
            public readonly List<ILanTransport> Wires = new List<ILanTransport>();
            public LanRoom Host => Members[0];
            public long Now;
            public string HostPin => listener.HostPin;
            public int Port => listener.Port;

            public Party(LanMode mode = LanMode.Sprint)
            {
                Wires.Add(RedundantLanTransport.Host(listener));
                Members.Add(LanRoom.Host(Wires[0],Code,mode));
                Host.Poll(Now);
            }

            public ILanTransport Dial() => RedundantLanTransport.Join(
                TcpLanTransport.Connect(Local,listener.HostPin,listener.Port),
                TcpLanTransport.Connect(Local,listener.HostPin,listener.Port));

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

            public void Advance(int milliseconds)
            {
                while (milliseconds > 0)
                {
                    int step = Math.Min(500,milliseconds);
                    milliseconds -= step;
                    Now += step;
                    Until(() => Members.All(m => m.Phase == Host.Phase && m.RemainingMs == Host.RemainingMs));
                }
            }

            public void SharedStart(int count)
            {
                while (Members.Count < count) Join();
                Until(() => Members.All(m => m.Count == count));
                foreach (var m in Members)
                {
                    Assert.AreEqual(Host.Mode,m.Mode);
                    Assert.IsFalse(m.SetPlaced(true));
                    Assert.IsFalse(m.Align(1,74));
                    Assert.IsFalse(m.Align(1,101));
                    Assert.IsFalse(m.Align(2,90));
                    Assert.IsFalse(m.SetReady(true));
                    Assert.IsTrue(m.Align(1,74+m.Self));
                }
                Until(() => Members.All(m => Members.All(seat => m.Quality(seat.Self) == 74+seat.Self)));
                Assert.IsFalse(Host.Start());
                foreach (var m in Members) Assert.IsTrue(m.SetReady(true));
                Until(() => Host.CanStart);
                Assert.IsTrue(Host.Start());
                Until(() => Members.All(m => m.CanPlay));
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

        [Test]
        public void DuelOnlyAdmitsTwoSeats()
        {
            using var p = new Party(LanMode.Duel);
            p.Join();
            Assert.AreEqual(LanPhase.Closed,p.Join().Phase);
            Assert.AreEqual(2,p.Host.Count);
        }

        [Test]
        public void DuelDrawAndRematchRequireFreshAlignment()
        {
            using var p = new Party(LanMode.Duel);
            p.SharedStart(2);
            Assert.AreEqual(90000,p.Host.RemainingMs);
            Assert.IsTrue(p.Host.Hit(1));
            p.Until(() => p.Members[1].Objective == 2);
            Assert.IsFalse(p.Host.Hit(2));
            Assert.IsTrue(p.Members[1].Hit(2));
            p.Until(() => p.Host.Score(2) == 100);
            p.AdvanceToFinish();
            Assert.IsTrue(p.Members.All(m => m.Score(1) == 100 && m.Score(2) == 100));
            Assert.IsTrue(p.Host.Rematch());
            p.Until(() => p.Members.All(m => m.Round == 2));
            Assert.IsTrue(p.Members.All(m => m.AlignmentRevision == 2 && m.TotalHits == 0 &&
                m.Quality(1) == 0 && m.Quality(2) == 0 && !m.CanStart && m.RemainingMs == 90000));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void CircuitChangesSequenceAtBothBoundaries(int count)
        {
            using var p = new Party(LanMode.Circuit);
            p.SharedStart(count);
            for (int stage=1;stage<=3;stage++)
            {
                Assert.IsTrue(p.Members.All(m => m.Stage == stage));
                int target = p.Host.Objective;
                Assert.IsTrue(p.Members[count-1].Hit(target));
                p.Until(() => p.Members.All(m => m.Score(count) == stage*100));
                p.Advance(30000);
                Assert.AreEqual(target + (stage == 3 ? 1 : 2),p.Host.Objective);
                Assert.IsFalse(p.Host.Hit(target+1));
            }
            Assert.IsTrue(p.Members.All(m => m.Phase == LanPhase.Finished && m.Score(count) == 300));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void ReactorSharesDamageWavesAndContributions(int count)
        {
            using var p = new Party(LanMode.Reactor);
            p.SharedStart(count);
            p.Advance(3000);
            Assert.IsTrue(p.Members.All(m => m.Integrity == 90 && m.Objective == 2 && m.TotalHits == 0));
            for (int i=0;i<20;i++)
            {
                var active = p.Members[i%count];
                Assert.AreEqual(1+i/4,active.Stage);
                Assert.IsTrue(active.Hit(2+i));
                p.Until(() => p.Members.All(m => m.TotalHits == i+1));
                if (i < 19) p.Advance(500);
            }
            foreach (var m in p.Members)
            {
                Assert.AreEqual(LanPhase.Finished,m.Phase);
                Assert.IsTrue(m.Won);
                Assert.AreEqual(90,m.Integrity);
                Assert.AreEqual(5,m.Stage);
                for (int i=1;i<=count;i++) Assert.AreEqual(((20+count-i)/count)*100,m.Score(i));
            }
        }

        [Test]
        public void ReactorFreezesDuringRejoinAndLosesOnTenthImpact()
        {
            using var p = new Party(LanMode.Reactor);
            p.SharedStart(2);
            var peer = p.Members[1];
            p.Advance(2500);
            p.Wires[1].Disconnect(1);
            p.Until(() => peer.CanReconnect && p.Host.Frozen);
            int time = p.Host.RemainingMs;
            p.Now += 3500;
            p.Host.Poll(p.Now);
            Assert.AreEqual(time,p.Host.RemainingMs);
            Assert.AreEqual(100,p.Host.Integrity);
            Assert.IsTrue(peer.Reconnect(p.Wires[1]=p.Dial()));
            p.Until(() => peer.Connected);
            Assert.IsFalse(peer.Hit(1));
            Assert.IsFalse(peer.SetReady(true));
            Assert.IsTrue(peer.Align(1,81));
            p.Until(() => peer.Placed(2));
            Assert.IsTrue(peer.SetReady(true));
            p.Until(() => peer.CanPlay);
            p.Advance(27500);
            Assert.IsTrue(p.Members.All(m => m.Integrity == 0 && !m.Won && m.Phase == LanPhase.Finished));
        }

        [Test]
        public void MarkerMovedFreezesAllUntilLastReady()
        {
            using var p = new Party(LanMode.Circuit);
            p.SharedStart(3);
            Assert.IsTrue(p.Members[1].ResetAlignment());
            p.Until(() => p.Members.All(m => m.Frozen && m.AlignmentRevision == 2));
            foreach (var m in p.Members)
            {
                Assert.IsFalse(m.Placed(m.Self));
                Assert.IsFalse(m.Align(1,99));
                Assert.IsTrue(m.Align(2,90));
            }
            p.Until(() => p.Members.All(m => m.Placed(m.Self)));
            Assert.IsTrue(p.Host.SetReady(true));
            Assert.IsTrue(p.Members[1].SetReady(true));
            p.Until(() => p.Host.Ready(2));
            Assert.IsFalse(p.Host.Hit(1));
            p.Advance(2500);
            Assert.AreEqual(90000,p.Host.RemainingMs);
            Assert.IsTrue(p.Members[2].SetReady(true));
            p.Until(() => p.Members.All(m => m.CanPlay));
            p.Advance(500);
            Assert.AreEqual(89500,p.Host.RemainingMs);
            Assert.IsTrue(p.Members[1].SetPlaced(false));
            p.Until(() => !p.Host.Placed(2));
            Assert.IsTrue(p.Host.Hit(1));
            p.Until(() => p.Members[1].Score(1) == 100);
            Assert.IsFalse(p.Members[1].Hit(2));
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
        public void RejoinRejectsReplacementCertificateAndPreservesOriginalReservation()
        {
            using var original = new Party();
            using var other = new Party();
            var peer = original.Join();
            int seat = peer.Self;
            original.Wires[1].Disconnect(1);
            original.Until(() => peer.CanReconnect && !original.Host.Online(seat));
            string pin = original.HostPin;
            using var wrongHost = RedundantLanTransport.Join(
                TcpLanTransport.Connect(Local,pin,other.Port),
                TcpLanTransport.Connect(Local,pin,other.Port));
            Assert.True(peer.Reconnect(wrongHost));
            original.Until(() => { other.Host.Poll(other.Now); return peer.CanReconnect; });
            Assert.AreEqual(1,other.Host.Count);
            Assert.False(original.Host.Online(seat));
            Assert.True(peer.Reconnect(original.Wires[1] = original.Dial()));
            original.Until(() => peer.Connected && original.Host.Online(seat));
            Assert.AreEqual(seat,peer.Self);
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
