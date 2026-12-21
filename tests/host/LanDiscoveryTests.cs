using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using NUnit.Framework;

namespace PulseArena.Tests
{
    [NonParallelizable]
    public sealed class LanDiscoveryTests
    {
        const string Loop = "127.0.0.1";

        [Test]
        public void CodeMustBeSixAsciiDigitsAndAddressMustBeLocal()
        {
            Assert.IsTrue(LanDiscovery.ValidCode("001234"));
            Assert.IsTrue(LanDiscovery.ValidCode("987654"));
            foreach (var code in new[] { null, "", "12345", "1234567", "１２３４５６", "12345a", " 12345", "12345\n" })
                Assert.IsFalse(LanDiscovery.ValidCode(code));
            foreach (var ip in new[] { "host.local", "0.0.0.0", "198.51.100.1", "::1" })
                Assert.Throws<ArgumentException>(() => new LanDiscovery(ip,true,0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new LanDiscovery(Loop,true,0,0));
        }

        [Test]
        public void QueryReplyDeduplicatesRefreshesThenExpires()
        {
            using var host = new LanDiscovery(Loop,true,0);
            using var client = new LanDiscovery(Loop,false,host.DiscoveryPort);
            Assert.Greater(host.DiscoveryPort,0);
            Assert.Greater(client.DiscoveryPort,0);
            Assert.IsEmpty(client.Found);
            for (int second=0; second<=2; second++)
            {
                long t = second * 1000;
                client.Poll(t);
                for (int i=0; i<10; i++)
                {
                    host.Poll(t);
                    client.Poll(t);
                    Thread.Sleep(1);
                }
                CollectionAssert.AreEqual(new[] { Loop }, client.Found);
                Assert.IsEmpty(host.Found);
            }
            host.Dispose();
            client.Poll(5499);
            Assert.AreEqual(1,client.Found.Length);
            client.Poll(5500);
            Assert.IsEmpty(client.Found);
            client.Dispose();
            client.Poll(6000);
            Assert.IsEmpty(client.Found);
        }

        [Test]
        public void OnlyCurrentVersionGamePortAndChallengeAreAccepted()
        {
            using var peer = new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
            peer.Client.ReceiveTimeout = 1000;
            int port = ((IPEndPoint)peer.Client.LocalEndPoint).Port;
            using var client = new LanDiscovery(Loop,false,port,45678);
            client.Poll(0);
            IPEndPoint endpoint = null;
            string query = Encoding.ASCII.GetString(peer.Receive(ref endpoint));
            StringAssert.IsMatch(@"^PA4\?45678\|[0-9a-f]{32}$",query);
            string correct = query.Replace('?','!');

            void Send(string data)
            {
                byte[] packet = Encoding.ASCII.GetBytes(data);
                peer.Send(packet,packet.Length,endpoint);
            }

            Send(query);
            Send(correct.Replace("PA4","PA3"));
            Send(correct.Replace("45678","45679"));
            Send(correct + "|unexpected");
            Send(new string('x',4096));
            for (int i=0;i<10;i++) client.Poll(100);
            Assert.IsEmpty(client.Found);
            client.Poll(1000);
            string next = Encoding.ASCII.GetString(peer.Receive(ref endpoint));
            Assert.AreNotEqual(query,next);
            Send(correct);
            client.Poll(1001);
            Assert.IsEmpty(client.Found);
            Send(next.Replace('?','!'));
            for (int i=0;i<50 && client.Found.Length==0;i++)
            {
                client.Poll(1002);
                Thread.Sleep(1);
            }
            CollectionAssert.AreEqual(new[] { Loop }, client.Found);
        }

        [Test]
        public void HostSilentlyDropsInvalidQueriesAndLimitsReplyBurst()
        {
            using var host = new LanDiscovery(Loop,true,0);
            using var peer = new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
            peer.Client.ReceiveTimeout = 1000;
            var dst = new IPEndPoint(IPAddress.Loopback,host.DiscoveryPort);
            string valid = "PA4?42740|" + new string('a',32);
            void Send(string message)
            {
                byte[] packet = Encoding.ASCII.GetBytes(message);
                peer.Send(packet,packet.Length,dst);
            }

            Send(valid.Replace("PA4","PA3"));
            Send(valid.Replace("42740","42741"));
            Send(valid.Replace('a','z'));
            Send(valid + "|ignored");
            for (int i=0;i<18;i++) Send(valid);
            for (int i=0;i<10;i++) host.Poll(0);
            IPEndPoint endpoint = null;
            for (int i=0;i<16;i++)
                Assert.AreEqual(valid.Replace('?','!'),Encoding.ASCII.GetString(peer.Receive(ref endpoint)));
            Assert.IsFalse(peer.Client.Poll(10000,SelectMode.SelectRead));
            Send(valid);
            host.Poll(1000);
            Assert.AreEqual(valid.Replace('?','!'),Encoding.ASCII.GetString(peer.Receive(ref endpoint)));
        }
    }
}
