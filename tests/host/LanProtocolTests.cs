using System.Collections.Generic;
using NUnit.Framework;

namespace PulseArena.Tests
{
    // Deliver explicit protocol events to the production authority with a controlled clock.
    public sealed class LanProtocolTests
    {
        sealed class Wire : ILanTransport
        {
            public readonly Queue<LanEvent> Incoming = new Queue<LanEvent>();
            public readonly List<string> Sent = new List<string>();
            public readonly HashSet<int> Dropped = new HashSet<int>();
            public void Poll() {}
            public bool TryRead(out LanEvent e) => Incoming.TryDequeue(out e);
            public bool Send(int id,string text) { Sent.Add(text); return true; }
            public void Disconnect(int id) => Dropped.Add(id);
            public void Dispose() {}
        }

        const string Code = "000012";
        Wire wire;
        LanRoom host;
        string session, challenge;

        [SetUp]
        public void Setup()
        {
            wire = new Wire();
            host = LanRoom.Host(wire,Code);
            Connect(1);
        }

        [TearDown]
        public void Cleanup() => host.Dispose();

        void Connect(int id,long ms=0)
        {
            int index = wire.Sent.Count;
            wire.Incoming.Enqueue(new LanEvent(LanEventKind.Connected,id));
            host.Poll(ms);
            if (wire.Dropped.Contains(id)) return;
            string[] hello = wire.Sent[index].Split(' ');
            Assert.AreEqual("PA3 H",hello[0]+" "+hello[1]);
            Assert.AreEqual(4,hello.Length);
            session = hello[2];
            challenge = hello[3];
        }

        string Join(string secret=Code,int seat=0) =>
            $"PA3 J {seat} {LanProtocol.Proof(secret,session,challenge,seat)}";

        void Receive(int id,string payload,long ms=0)
        {
            wire.Incoming.Enqueue(new LanEvent(LanEventKind.Message,id,payload));
            host.Poll(ms);
        }

        [TestCase("PA2 J 0 incompatible")]
        [TestCase("PA0 J 0 incompatible")]
        [TestCase("PA3 J 00 empty")]
        [TestCase("PA3  J 0 extra")]
        [TestCase("PA3 J 0 newline\n")]
        [TestCase("PA3 J 1 host")]
        [TestCase("PA3 C invalid 1 1 R 1 1")]
        public void InvalidHandshakeCannotCreateAMember(string message)
        {
            Receive(1,message);
            Assert.IsTrue(wire.Dropped.Contains(1));
            Assert.AreEqual(1,host.Count);
            Assert.AreEqual("PA3 E protocol",wire.Sent[wire.Sent.Count-1]);
        }

        [Test]
        public void FreshChallengeAndExclusiveSeatAreRequired()
        {
            string first = Join();
            Receive(1,first);
            string ticket = wire.Sent.Find(s => s.StartsWith("PA3 W 2 ")).Split(' ')[3];
            Assert.IsTrue(LanProtocol.Hex(ticket));
            string snapshot = wire.Sent.Find(s => s.StartsWith("PA3 S "));
            Assert.AreEqual(32,snapshot.Split(' ').Length);
            Assert.IsFalse(snapshot.Contains(ticket));
            Connect(2);
            Receive(2,first);
            Assert.IsTrue(wire.Dropped.Contains(2));
            Connect(3);
            Receive(3,Join(ticket,2));
            Assert.IsTrue(wire.Dropped.Contains(3));
            Assert.IsTrue(host.Online(2));
            Assert.AreEqual(2,host.Count);
        }

        [Test]
        public void DisconnectedSeatRequiresItsOwnTicketAndNewChallenge()
        {
            Receive(1,Join());
            string ticket = wire.Sent.Find(s => s.StartsWith("PA3 W 2 ")).Split(' ')[3];
            wire.Incoming.Enqueue(new LanEvent(LanEventKind.Disconnected,1));
            host.Poll(0);
            Connect(2);
            Receive(2,Join(Code,2));
            Assert.IsFalse(host.Online(2));
            Connect(3);
            Receive(3,Join(ticket,2));
            Assert.IsTrue(host.Online(2));
            Assert.IsFalse(host.Ready(2));
        }

        [Test]
        public void HostRejectsStartCommandsAndUnknownConnections()
        {
            Receive(1,Join());
            host.SetPlaced(true);
            host.SetReady(true);
            Receive(54,$"PA3 C {challenge} 1 1 R 1 1");
            Assert.IsFalse(host.CanStart);
            Receive(1,$"PA3 C {challenge} 1 1 R 1 1");
            Assert.IsFalse(host.Ready(2));
            Receive(1,$"PA3 C {challenge} 2 1 A 1 1");
            Assert.IsFalse(host.CanStart);
            Receive(1,$"PA3 C {challenge} 3 1 R 1 1");
            Assert.IsTrue(host.CanStart);
            Receive(1,$"PA3 C {challenge} 4 1 START 0 1");
            Assert.AreEqual(LanPhase.Lobby,host.Phase);
            Assert.IsFalse(host.Online(2));
        }

        [Test]
        public void DuplicateSequenceOldRoundAndPrematureHitCannotScore()
        {
            Receive(1,Join());
            host.SetPlaced(true);
            host.SetReady(true);
            Receive(1,$"PA3 C {challenge} 1 1 A 1 1");
            Receive(1,$"PA3 C {challenge} 2 1 R 1 1");
            Assert.IsTrue(host.Start());
            Receive(1,$"PA3 C {challenge} 3 1 T 1 1");
            Receive(1,$"PA3 C {challenge} 4 1 T 2 1",399);
            Receive(1,$"PA3 C {challenge} 4 1 T 2 1",400);
            Receive(1,$"PA3 C {challenge} 5 0 T 2 1",401);
            Assert.AreEqual(100,host.Score(2));
            Receive(1,$"PA3 C {challenge} 6 1 T 2 1",402);
            Assert.AreEqual(200,host.Score(2));
        }

        [Test]
        public void StaleRevisionCannotPlaceReadyScoreOrInvalidateNewAlignment()
        {
            host.Dispose();
            wire = new Wire();
            host = LanRoom.Host(wire,Code,LanMode.Duel);
            Connect(1);
            Receive(1,Join());
            Assert.IsTrue(host.ResetAlignment());
            Receive(1,$"PA3 C {challenge} 1 1 Q 90 1");
            Assert.IsFalse(host.Placed(2));
            Receive(1,$"PA3 C {challenge} 2 1 Q 90 2");
            Receive(1,$"PA3 C {challenge} 3 1 R 1 1");
            Assert.IsFalse(host.Ready(2));
            Receive(1,$"PA3 C {challenge} 4 1 R 1 2");
            Assert.IsTrue(host.Align(2,75));
            Assert.IsTrue(host.SetReady(true));
            Assert.IsTrue(host.Start());
            Receive(1,$"PA3 C {challenge} 5 1 T 1 1");
            Receive(1,$"PA3 C {challenge} 6 1 M 0 1");
            Assert.AreEqual(0,host.TotalHits);
            Assert.AreEqual(2,host.AlignmentRevision);
            Receive(1,$"PA3 C {challenge} 7 1 T 1 2");
            Assert.AreEqual(1,host.TotalHits);
        }

        [Test]
        public void OversizedCommandBurstDisconnectsOnlyThatPeer()
        {
            Receive(1,Join());
            for (int i=1;i<=23;i++) Receive(1,$"PA3 C {challenge} {i} 1 P 0 1");
            Assert.IsTrue(host.Online(2));
            Receive(1,$"PA3 C {challenge} 24 1 P 0 1");
            Assert.IsFalse(host.Online(2));
            Assert.IsTrue(host.Connected);
        }

        [Test]
        public void AdmissionCooldownExpiresAndDoesNotCloseRoom()
        {
            for (int id=1;id<=8;id++)
            {
                if (id>1) Connect(id);
                Receive(id,Join("999999"));
            }
            Connect(9,14999);
            Assert.IsTrue(wire.Dropped.Contains(9));
            Connect(10,15000);
            Receive(10,Join(),15000);
            Assert.IsTrue(host.Online(2));
        }

        [Test]
        public void ReactorSnapshotRequiresBalancedSquadsAndConsistentGuard()
        {
            var fields = LanProtocol.Fields($"PA3 S {session} 1 1 1 85000 2 4 0 4 0 0 0 0 0 3 1 100 0 82 95 0 0 2 0 1 2 0 0 2 1");
            var values = new int[LanProtocol.SnapshotValues];
            Assert.IsTrue(LanProtocol.Decode(fields,values));
            foreach (var (index,bad) in new[] { (21,1),(21,5),(22,6),(23,2),(24,0),(25,1),(27,1),(28,0),(28,2) })
            {
                var changed = (string[])fields.Clone();
                changed[3+index] = bad.ToString();
                Assert.IsFalse(LanProtocol.Decode(changed,values));
            }
        }

        [TestCase("1 0 2 3 0 3 0 0 0 0 0")] // playing without time
        [TestCase("1 200 1 3 100 3 0 0 0 0 0")] // inconsistent objective
        [TestCase("1 200 2 3 0 3 0 0 100 0 0")] // scoring empty seat
        [TestCase("0 60000 1 3 0 5 0 0 0 0 0")] // unknown state
        [TestCase("1 200 1 3 0 3 0 0 0 0 0 extra")]
        public void InvalidSnapshotIsRejected(string body)
        {
            var fields = LanProtocol.Fields($"PA3 S {session} 1 1 {body} 0 1 100 0 0 0 0 0 4 0 0 0 0 0 0 0");
            Assert.IsFalse(LanProtocol.Decode(fields,new int[LanProtocol.SnapshotValues]));
        }
    }
}
