using System;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Net.Sockets;
using System.Threading;
using NUnit.Framework;

namespace PulseArena.Tests
{
    [TestFixture]
    public sealed class LanTransportTests
    {
        const string Local = "127.0.0.1";

        static LanEvent Expect(TcpLanTransport channel, LanEventKind kind, TcpLanTransport other = null)
        {
            var deadline = Stopwatch.StartNew();
            while (deadline.ElapsedMilliseconds < 3000)
            {
                other?.Poll();
                channel.Poll();
                if (channel.TryRead(out var result))
                {
                    Assert.AreEqual(kind, result.Kind);
                    Assert.Greater(result.Connection, 0);
                    return result;
                }
                Thread.Sleep(1);
            }
            Assert.Fail("Timed out waiting for local event " + kind);
            return default;
        }

        [Test]
        public void AcceptsOnlyCanonicalLocalIPv4()
        {
            foreach (var address in new[] { Local, "10.0.0.1", "192.168.43.1", "172.16.1.1",
                "172.31.1.1", "169.254.5.11" })
                Assert.IsTrue(TcpLanTransport.IsLocalAddress(address), address);
            foreach (var address in new[] { null, "", " ", "0.0.0.0", "::1", "127.1", "127.0.0.1 ",
                "localhost", "127.0.0.1:99", "127.00.0.1", "0x7f000001", "2130706433", "8.8.8.8",
                "172.15.1.1", "172.32.1.1", "192.168.0.256", "255.255.255.255", "224.1.1.1" })
                Assert.IsFalse(TcpLanTransport.IsLocalAddress(address), address);
            Assert.Throws<ArgumentException>(() => TcpLanTransport.Listen("0.0.0.0"));
            Assert.Throws<ArgumentOutOfRangeException>(() => TcpLanTransport.Connect(Local, new string('0',32), 0));
        }

        [Test]
        public void LoopbackMaintainsOrderAndDoesNotReuseConnectionIds()
        {
            using var host = TcpLanTransport.Listen(Local, 0);
            int last = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                using var client = TcpLanTransport.Connect(Local, host.HostPin, host.Port);
                int id = Expect(host, LanEventKind.Connected, client).Connection;
                Assert.Greater(id, last);
                last = id;
                Assert.AreEqual(1, Expect(client, LanEventKind.Connected, host).Connection);
                foreach (var text in new[] { " ", "frame 2", new string('~',1024) })
                    Assert.IsTrue(client.Send(1, text));
                foreach (var text in new[] { " ", "frame 2", new string('~',1024) })
                {
                    var item = Expect(host, LanEventKind.Message, client);
                    Assert.AreEqual(id, item.Connection);
                    Assert.AreEqual(text, item.Payload);
                }
                Assert.IsTrue(host.Send(id, "bye"));
                host.Disconnect(id);
                Assert.IsFalse(host.Send(id, "after close"));
                Assert.AreEqual(id, Expect(host, LanEventKind.Disconnected).Connection);
                Assert.AreEqual("bye", Expect(client, LanEventKind.Message).Payload);
                Expect(client, LanEventKind.Disconnected);
                client.Poll();
                Assert.IsFalse(client.TryRead(out _));
            }
        }

        [Test]
        public void IdleLinksSendCommandsAndEchoesWithoutWaitingForAnotherSenderPoll()
        {
            using var host = TcpLanTransport.Listen(Local,0);
            using var client = TcpLanTransport.Connect(Local,host.HostPin,host.Port);
            int id = Expect(host,LanEventKind.Connected,client).Connection;
            Expect(client,LanEventKind.Connected,host);
            Assert.IsTrue(client.Send(1,"hit"));
            Assert.AreEqual("hit",Expect(host,LanEventKind.Message).Payload);
            Assert.IsTrue(host.Send(id,"score"));
            Assert.AreEqual("score",Expect(client,LanEventKind.Message).Payload);
        }

        [Test]
        public void RejectsInvalidOutputAndBoundsBacklog()
        {
            using var host = TcpLanTransport.Listen(Local, 0);
            using var client = TcpLanTransport.Connect(Local, host.HostPin, host.Port);
            int id = Expect(host, LanEventKind.Connected, client).Connection;
            Expect(client, LanEventKind.Connected, host);
            Assert.IsFalse(host.Send(id+1, "missing"));
            foreach (var bad in new[] { null, "", "a\nb", "\0", "\u007f", "é", new string('x',1025) })
                Assert.IsFalse(host.Send(id, bad));
            for (int i = 0; i < 32; i++) Assert.IsTrue(host.Send(id, i.ToString()));
            Assert.IsFalse(host.Send(id, "full"));
            for (int i = 0; i < 32; i++)
                Assert.AreEqual(i.ToString(), Expect(client, LanEventKind.Message, host).Payload);
            Assert.IsTrue(host.Send(id, "resumed"));
            Assert.AreEqual("resumed", Expect(client, LanEventKind.Message, host).Payload);
        }

        static Socket OpenPeer(int port)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            socket.NoDelay = true;
            socket.Connect(IPAddress.Loopback, port);
            return socket;
        }

        [Test]
        public void PinsAreRequiredAndFreshAndCannotBeSubstituted()
        {
            using var host = TcpLanTransport.Listen(Local,0);
            using var other = TcpLanTransport.Listen(Local,0);
            Assert.True(TcpLanTransport.ValidPin(host.HostPin));
            Assert.AreNotEqual(host.HostPin, other.HostPin);
            foreach (string bad in new[] { null, "", "123456", new string('g',32), host.HostPin+"0" })
                Assert.Throws<ArgumentException>(() => TcpLanTransport.Connect(Local,bad,host.Port));
            using var client = TcpLanTransport.Connect(Local,other.HostPin,host.Port);
            Assert.False(client.Send(1,"no early join"));
            Expect(client,LanEventKind.Disconnected,host);
            Assert.False(client.Send(1,"no fallback"));
            Assert.False(client.TryRead(out _));
        }

        [Test]
        public void LegacyPlaintextNeverOpensARoomChannel()
        {
            using var host = TcpLanTransport.Listen(Local,0);
            using var raw = OpenPeer(host.Port);
            raw.Send(new byte[] { 0,5,80,65,51,32,88 });
            raw.Shutdown(SocketShutdown.Send);
            Expect(host,LanEventKind.Disconnected);
            Assert.False(host.TryRead(out _));
            using var client = TcpLanTransport.Connect(Local,host.HostPin.ToLowerInvariant(),host.Port);
            Expect(client,LanEventKind.Connected,host);
            Expect(host,LanEventKind.Connected,client);
        }

        static SslStream OpenTls(TcpLanTransport host, out int sender)
        {
            var stream = new SslStream(new NetworkStream(OpenPeer(host.Port),true),false,
                (_, cert, _, _) => cert != null && Convert.ToHexString(
                    SHA256.HashData(cert.GetRawCertData()),0,16) == host.HostPin);
            var handshake = stream.AuthenticateAsClientAsync("pulsearena.local");
            sender = Expect(host, LanEventKind.Connected).Connection;
            Assert.True(handshake.Wait(3000));
            Assert.True(stream.IsAuthenticated && stream.IsEncrypted && stream.IsSigned);
            return stream;
        }

        [Test]
        public void StreamReassemblesFragmentsAndCoalescedFramesBeforeEndOfFile()
        {
            using var host = TcpLanTransport.Listen(Local, 0);
            using var raw = OpenTls(host,out _);
            foreach (byte value in new byte[] { 0, 2, 65 })
            {
                raw.Write(new[] { value });
                host.Poll();
                Assert.IsFalse(host.TryRead(out _));
            }
            raw.Write(new byte[] { 66, 0, 1, 67, 0, 3, 68 });
            raw.Dispose();
            Assert.AreEqual("AB", Expect(host, LanEventKind.Message).Payload);
            Assert.AreEqual("C", Expect(host, LanEventKind.Message).Payload);
            Expect(host, LanEventKind.Disconnected);
        }

        [Test]
        public void InvalidFrameDisconnectsOnlyItsSender()
        {
            using var host = TcpLanTransport.Listen(Local, 0);
            using var client = TcpLanTransport.Connect(Local, host.HostPin, host.Port);
            int healthy = Expect(host, LanEventKind.Connected, client).Connection;
            Expect(client, LanEventKind.Connected, host);
            foreach (var bytes in new[] { new byte[] { 0,0 }, new byte[] { 4,1 }, new byte[] { 255,255 },
                new byte[] { 0,1,10 }, new byte[] { 0,2,65,127 }, new byte[] { 0,1,255 } })
            {
                using var raw = OpenTls(host,out int sender);
                raw.Write(bytes);
                Assert.AreEqual(sender, Expect(host, LanEventKind.Disconnected).Connection);
            }
            Assert.IsTrue(client.Send(1,"ok"));
            Assert.AreEqual(healthy, Expect(host, LanEventKind.Message, client).Connection);
        }

        [Test]
        public void ClosingHostReleasesListenerAndNotifiesClient()
        {
            using var host = TcpLanTransport.Listen(Local, 0);
            using var client = TcpLanTransport.Connect(Local, host.HostPin, host.Port);
            Expect(host, LanEventKind.Connected, client);
            Expect(client, LanEventKind.Connected, host);
            host.Dispose();
            host.Dispose();
            Expect(client, LanEventKind.Disconnected);
            Assert.IsFalse(client.Send(1,"after close"));
            host.Poll();
            Assert.IsFalse(host.TryRead(out _));
            using var next = TcpLanTransport.Listen(Local, host.Port);
            Assert.AreEqual(host.Port, next.Port);
        }
    }
}
