using System.Collections.Generic;
using NUnit.Framework;

namespace PulseArena.Tests
{
    // Script events at the boundary just above authenticated TLS.
    public sealed class RedundantLanTransportTests
    {
        sealed class Wire : ILanTransport
        {
            readonly Queue<LanEvent> input = new Queue<LanEvent>();
            public readonly List<(int,string)> Sent = new List<(int,string)>();
            public readonly List<int> Closed = new List<int>();
            public int Fail;

            public void Open(int id,string header = null)
            {
                input.Enqueue(new LanEvent(LanEventKind.Connected,id));
                if (header != null) Deliver(id,header);
            }

            public void Deliver(int id,string payload) =>
                input.Enqueue(new LanEvent(LanEventKind.Message,id,payload));

            public bool TryRead(out LanEvent item)
            {
                if (input.Count > 0) { item = input.Dequeue(); return true; }
                item = default;
                return false;
            }

            public bool Send(int id,string payload)
            {
                if (Fail == id) return false;
                Sent.Add((id,payload));
                return true;
            }

            public void Disconnect(int id)
            {
                Closed.Add(id);
                input.Enqueue(new LanEvent(LanEventKind.Disconnected,id));
            }

            public void Dispose() { }
            public void Poll() { }
        }

        static void Expect(ILanTransport pair,LanEventKind kind,int id,string payload = null)
        {
            pair.Poll();
            Assert.True(pair.TryRead(out var item));
            Assert.AreEqual((kind,id,payload),(item.Kind,item.Connection,item.Payload));
        }

        [Test]
        public void RacingStreamsKeepApplicationOrderAcrossLeaderChanges()
        {
            var a = new Wire();
            var b = new Wire();
            using var pair = RedundantLanTransport.Join(a,b);
            b.Open(1);
            pair.Poll();
            Assert.False(pair.TryRead(out _));
            Assert.False(pair.Send(1,"early"));
            a.Open(1);
            Expect(pair,LanEventKind.Connected,1);
            string token = a.Sent[0].Item2.Substring(8);
            Assert.True(LanProtocol.Hex(token));
            Assert.AreEqual("PAIR1 B "+token,b.Sent[0].Item2);
            b.Deliver(1,"x");
            b.Deliver(1,"x");
            Expect(pair,LanEventKind.Message,1,"x");
            Expect(pair,LanEventKind.Message,1,"x");
            a.Deliver(1,"x");
            a.Deliver(1,"x");
            a.Deliver(1,"z");
            b.Deliver(1,"z");
            Expect(pair,LanEventKind.Message,1,"z");
            Assert.False(pair.TryRead(out _));
            b.Disconnect(1);
            Expect(pair,LanEventKind.Disconnected,1);
            Assert.Contains(1,a.Closed);
            Assert.False(pair.Send(1,"closed"));
            Assert.False(pair.TryRead(out _));
        }

        [Test]
        public void RejectsMalformedPrematureAndDuplicatePairingsWithoutReplacingActiveLanes()
        {
            var wire = new Wire();
            using var host = RedundantLanTransport.Host(wire);
            string nonce = LanProtocol.Secret();
            wire.Open(1,"PAIR1 B "+nonce);
            wire.Open(2,"PAIR1 B "+nonce);
            wire.Open(3,"PAIR1 A wrong");
            wire.Open(4,"PAIR1 A "+LanProtocol.Secret());
            wire.Deliver(4,"PA3 X");
            wire.Open(5,"PAIR1 A "+nonce);
            wire.Open(6,"PAIR1 A "+nonce);
            Expect(host,LanEventKind.Connected,5);
            Assert.False(host.TryRead(out _));
            CollectionAssert.AreEquivalent(new[]{2,3,4,6},wire.Closed);
            Assert.False(host.Send(1,"secondary"));
            string frame = new string('x',1024);
            Assert.True(host.Send(5,frame));
            CollectionAssert.AreEqual(new[]{(5,frame),(1,frame)},wire.Sent);
            wire.Fail = 1;
            Assert.False(host.Send(5,"write failure"));
            Expect(host,LanEventKind.Disconnected,5);
            Assert.Contains(1,wire.Closed);
            Assert.Contains(5,wire.Closed);
            Assert.False(host.TryRead(out _));
        }

        [Test]
        public void DivergenceAndExcessiveSkewCloseOnlyTheAffectedPair()
        {
            var wire = new Wire();
            using var host = RedundantLanTransport.Host(wire);
            for (int id=1;id<=5;id+=2)
            {
                string nonce = LanProtocol.Secret();
                wire.Open(id,"PAIR1 A "+nonce);
                wire.Open(id+1,"PAIR1 B "+nonce);
                Expect(host,LanEventKind.Connected,id);
            }
            wire.Deliver(2,"one");
            wire.Deliver(1,"different");
            Expect(host,LanEventKind.Message,1,"one");
            Expect(host,LanEventKind.Disconnected,1);
            for (int n=0;n<33;n++) wire.Deliver(3,"drift");
            for (int n=0;n<32;n++) Expect(host,LanEventKind.Message,3,"drift");
            Expect(host,LanEventKind.Disconnected,3);
            Assert.True(host.Send(5,"alive"));
            Assert.False(host.TryRead(out _));
            wire.Deliver(5,"PAIR1 A "+LanProtocol.Secret());
            Expect(host,LanEventKind.Disconnected,5);
            Assert.False(host.TryRead(out _));
        }
    }
}
