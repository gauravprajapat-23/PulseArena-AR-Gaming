using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using System.Net.Sockets;
using System.Text;

namespace PulseArena
{
    public enum LanEventKind { Connected, Message, Disconnected }

    public readonly struct LanEvent
    {
        public readonly LanEventKind Kind;
        public readonly int Connection;
        public readonly string Payload;

        public LanEvent(LanEventKind kind, int connection, string payload = null)
        {
            Kind = kind;
            Connection = connection;
            Payload = payload;
        }
    }

    // Single owner. Poll from the game loop and drain events in order. Connection
    // numbers identify a socket within this transport, never a player or credential.
    public interface ILanTransport : IDisposable
    {
        void Poll();
        bool TryRead(out LanEvent item);
        bool Send(int connection, string payload);
        void Disconnect(int connection);
    }

    /// <summary>Certificate-pinned TLS channel with a two-byte big-endian length before each ASCII frame.</summary>
    public sealed class TcpLanTransport : ILanTransport
    {
        const int MaxPayload = 1024;
        const int MaxLinks = 8; // Includes unadmitted connections during room handshakes.
        const int MaxEvents = 256;
        const int MaxPending = 32;
        const int FramesPerPoll = 8;

        sealed class Link
        {
            public readonly int Id;
            public readonly Socket Socket;
            public readonly byte[] Input = new byte[MaxPayload + 2];
            public readonly long Deadline = Stopwatch.GetTimestamp() + 5L * Stopwatch.Frequency;
            public Task<bool> Handshake;
            public SslStream Stream;
            public Task<int> Reading;
            public Task<bool> Writing = Task.FromResult(true);
            public int ReadCount, Queued;
            public bool Established;

            public Link(int id, Socket socket)
            {
                Id = id;
                Socket = socket;
                socket.NoDelay = true;
            }

            public async Task<bool> Authenticate(IPEndPoint remote, X509Certificate2 certificate, string expected)
            {
                try
                {
                    if (remote != null) await Socket.ConnectAsync(remote).ConfigureAwait(false);
                    var network = new NetworkStream(Socket, false);
                    // The host is identified by the in-person pin, never by DNS or a UDP response.
                    Stream = remote == null ? new SslStream(network, false) :
                        new SslStream(network, false, (sender, cert, chain, errors) =>
                            cert != null && LanProtocol.Equal(expected, Pin(cert)));
                    if (remote == null)
                        await Stream.AuthenticateAsServerAsync(certificate, false, SslProtocols.None, false).ConfigureAwait(false);
                    else
                        await Stream.AuthenticateAsClientAsync("pulsearena.local", null, SslProtocols.None, false).ConfigureAwait(false);
                    // Check the negotiated session too, including provider-managed resumption.
                    return Stream.IsAuthenticated && Stream.IsEncrypted && Stream.IsSigned &&
                        (int)Stream.SslProtocol >= (int)SslProtocols.Tls12 &&
                        (remote == null || (Stream.RemoteCertificate != null &&
                            LanProtocol.Equal(expected, Pin(Stream.RemoteCertificate))));
                }
                catch (Exception e) when (LinkFailure(e)) { return false; }
            }

            public async Task<int> Read(int amount)
            {
                try { return await Stream.ReadAsync(Input, ReadCount, amount).ConfigureAwait(false); }
                catch (Exception e) when (LinkFailure(e)) { return 0; }
            }

            // Exactly one outstanding TLS write. A later send cannot overtake a partial write.
            public async Task<bool> Write(Task<bool> previous, byte[] frame)
            {
                try
                {
                    if (!await previous.ConfigureAwait(false)) return false;
                    await Stream.WriteAsync(frame, 0, frame.Length).ConfigureAwait(false);
                    return true;
                }
                catch (Exception e) when (LinkFailure(e)) { return false; }
            }

            public async Task Stop(bool graceful)
            {
                try
                {
                    if (graceful && !Writing.IsCompleted)
                        await Task.WhenAny(Writing, Task.Delay(250)).ConfigureAwait(false);
                    Socket.Dispose();
                    await Handshake.ConfigureAwait(false);
                    Stream?.Dispose();
                }
                catch (Exception e) when (LinkFailure(e)) { }
            }
        }

        static bool LinkFailure(Exception e) => e is IOException || e is SocketException ||
            e is AuthenticationException || e is CryptographicException || e is InvalidOperationException ||
            e is NotSupportedException || e is NotImplementedException || e is ArgumentException ||
            e is System.Security.SecurityException || e is UnauthorizedAccessException;

        readonly List<Link> links = new List<Link>(MaxLinks);
        readonly Queue<LanEvent> events = new Queue<LanEvent>();
        readonly Socket listener;
        readonly X509Certificate2 identity;
        bool disposed;
        public string HostPin { get; }
        public static bool ValidPin(string value) => value != null && value.Length == 32 &&
            LanProtocol.Hex(value.ToUpperInvariant());

        // 128-bit pin of this room's fresh certificate. Never trust an in-band pin.
        static string Pin(X509Certificate certificate)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(certificate.GetRawCertData()), 0, 16).Replace("-", "");
        }

        internal static X509Certificate2 NewIdentity()
        {
#if UNITY_6000_0_OR_NEWER || PULSE_ARENA_MONO_IDENTITY
            // Unity's Mono profile exposes CertificateRequest but throws on use. Its
            // bundled Mono.Security provider is retained by link.xml. Avoid a project-
            // wide change to Unity's API profile to reference these nonstandard types.
            try { return UnityIdentity(); }
            catch (Exception e) when (!(e is OutOfMemoryException))
            { throw new CryptographicException("Secure room identity unavailable.", e); }
#else
            using var key = RSA.Create(2048);
            var request = new CertificateRequest("CN=pulsearena.local", key, HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1);
            var now = DateTimeOffset.UtcNow;
            return request.CreateSelfSigned(now.AddMinutes(-5), now.AddDays(1));
#endif
        }

#if UNITY_6000_0_OR_NEWER || PULSE_ARENA_MONO_IDENTITY
        static X509Certificate2 UnityIdentity()
        {
            Type Provider(string name) => Type.GetType("Mono.Security.X509." + name + ", Mono.Security", true);
            var builderType = Provider("X509CertificateBuilder");
            var builder = Activator.CreateInstance(builderType);
            void Set(string name, object value) => builderType.GetProperty(name).SetValue(builder, value);

            using var key = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false };
            var serial = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(serial);
            serial[0] = (byte)((serial[0] & 0x7f) | 1);
            Set("SerialNumber", serial);
            Set("IssuerName", "CN=pulsearena.local");
            Set("SubjectName", "CN=pulsearena.local");
            Set("SubjectPublicKey", key);
            Set("NotBefore", DateTime.UtcNow.AddMinutes(-5));
            Set("NotAfter", DateTime.UtcNow.AddDays(1));
            Set("Hash", "SHA256");
            var der = builderType.GetMethod("Sign", new[] { typeof(RSA) }).Invoke(builder, new object[] { key });
            var certType = Provider("X509Certificate");
            var certificate = Activator.CreateInstance(certType, new[] { der });

            // Mono also lacks CopyWithPrivateKey. Transfer the identity only in memory.
            var storeType = Provider("PKCS12");
            var store = Activator.CreateInstance(storeType);
            storeType.GetMethod("AddCertificate", new[] { certType }).Invoke(store, new[] { certificate });
            storeType.GetMethod("AddKeyBag", new[] { typeof(AsymmetricAlgorithm) }).Invoke(store, new object[] { key });
            byte[] bytes = (byte[])storeType.GetMethod("GetBytes", Type.EmptyTypes).Invoke(store, null);
            try
            {
                var identity = new X509Certificate2(bytes, (string)null, X509KeyStorageFlags.EphemeralKeySet);
                if (identity.HasPrivateKey) return identity;
                identity.Dispose();
                throw new CryptographicException("Missing room key.");
            }
            finally { Array.Clear(bytes, 0, bytes.Length); }
        }
#endif

        int lastId;
        public int Port { get; }

        TcpLanTransport(Socket listener, int port, X509Certificate2 prepared = null)
        {
            if (listener != null)
            {
                identity = prepared ?? NewIdentity();
                HostPin = Pin(identity);
            }
            this.listener = listener;
            Port = port;
        }

        public static bool IsLocalAddress(string address)
        {
            if (string.IsNullOrEmpty(address) || address.Length > 15 ||
                !IPAddress.TryParse(address, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork ||
                ip.ToString() != address) return false;
            var b = ip.GetAddressBytes();
            return b[0] == 127 || b[0] == 10 ||
                (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                (b[0] == 192 && b[1] == 168) ||
                (b[0] == 169 && b[1] == 254 && b[2] > 0 && b[2] < 255);
        }

        static IPEndPoint Endpoint(string address, int port)
        {
            if (!IsLocalAddress(address))
                throw new ArgumentException("Use a local IPv4 address.", nameof(address));
            return new IPEndPoint(IPAddress.Parse(address), port);
        }

        static Socket NewSocket() => new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        public static TcpLanTransport Listen(string localAddress, int port = 42740) =>
            Listen(localAddress, null, port);

        // A prepared identity transfers to the listener only after a successful bind.
        internal static TcpLanTransport Listen(string localAddress, X509Certificate2 prepared, int port = 42740)
        {
            var endpoint = Endpoint(localAddress, port);
            var socket = NewSocket();
            try
            {
                socket.Blocking = false;
                socket.Bind(endpoint);
                socket.Listen(MaxLinks);
                return new TcpLanTransport(socket, ((IPEndPoint)socket.LocalEndPoint).Port, prepared);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        public static TcpLanTransport Connect(string address, string pin, int port = 42740)
        {
            if (port == 0) throw new ArgumentOutOfRangeException(nameof(port));
            if (!ValidPin(pin)) throw new ArgumentException("Check the host key.", nameof(pin));
            var endpoint = Endpoint(address, port);
            var client = new TcpLanTransport(null, port);
            var socket = NewSocket();
            try
            {
                client.Add(socket, endpoint, pin.ToUpperInvariant());
                return client;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        void Add(Socket socket, IPEndPoint remote, string pin)
        {
            var link = new Link(++lastId, socket);
            links.Add(link);
            link.Handshake = Task.Run(() => link.Authenticate(remote, identity, pin));
        }

        // Keep one spare event per live link so a disconnect can always be reported.
        bool CanRead => events.Count < MaxEvents - MaxLinks;

        void Accept()
        {
            for (int i = 0; i < MaxLinks && CanRead && listener.Poll(0, SelectMode.SelectRead); i++)
            {
                Socket socket = null;
                try
                {
                    socket = listener.Accept();
                    if (links.Count == MaxLinks || lastId == int.MaxValue ||
                        !IsLocalAddress(((IPEndPoint)socket.RemoteEndPoint).Address.ToString())) continue;
                    socket.Blocking = true;
                    Add(socket, null, null);
                    socket = null; // Ownership passed to the link.
                }
                catch (SocketException) { return; }
                finally { socket?.Dispose(); }
            }
        }

        bool Pump(Link link)
        {
            if (!link.Established)
            {
                if (Stopwatch.GetTimestamp() >= link.Deadline) return false;
                if (!link.Handshake.IsCompleted || !CanRead) return true;
                if (!link.Handshake.GetAwaiter().GetResult()) return false;
                link.Established = true;
                events.Enqueue(new LanEvent(LanEventKind.Connected, link.Id));
            }
            if (link.Writing.IsCompleted)
            {
                if (!link.Writing.GetAwaiter().GetResult()) return false;
                link.Queued = 0;
            }
            var frame = link.Input;
            // Header and body can arrive in separate reads. Never allocate a buffer
            // based on a remote length, or consume the next frame before dispatch.
            for (int i = 0; i < FramesPerPoll * 2 && CanRead; i++)
            {
                int size = link.ReadCount < 2 ? 2 : 2 + (frame[0] << 8) + frame[1];
                link.Reading ??= link.Read(size - link.ReadCount);
                if (!link.Reading.IsCompleted) break;
                int count = link.Reading.GetAwaiter().GetResult();
                link.Reading = null;
                if (count == 0) return false;
                link.ReadCount += count;
                if (link.ReadCount != size) continue;
                if (size == 2)
                {
                    int length = (frame[0] << 8) + frame[1];
                    if (length < 1 || length > MaxPayload) return false;
                    continue;
                }
                for (int j = 2; j < size; j++)
                    if (frame[j] < 32 || frame[j] > 126) return false;
                events.Enqueue(new LanEvent(LanEventKind.Message, link.Id,
                    Encoding.ASCII.GetString(frame, 2, size - 2)));
                link.ReadCount = 0;
            }
            return true;
        }

        public void Poll()
        {
            if (disposed) return;
            if (listener != null) Accept();
            for (int i = links.Count - 1; i >= 0; i--)
            {
                try { if (Pump(links[i])) continue; }
                catch (SocketException) { }
                Drop(i, false);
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
            if (string.IsNullOrEmpty(payload) || payload.Length > MaxPayload) return false;
            foreach (char c in payload) if (c < 32 || c > 126) return false;
            foreach (var link in links)
            {
                if (link.Id != connection || !link.Established || link.Queued >= MaxPending) continue;
                var data = new byte[payload.Length + 2];
                data[0] = (byte)(payload.Length >> 8);
                data[1] = (byte)(payload.Length & 255);
                Encoding.ASCII.GetBytes(payload, 0, payload.Length, data, 2);
                link.Queued++;
                link.Writing = link.Write(link.Writing, data);
                return !link.Writing.IsCompleted || link.Writing.GetAwaiter().GetResult();
            }
            return false;
        }

        void Drop(int index, bool graceful)
        {
            var link = links[index];
            links.RemoveAt(index);
            _ = link.Stop(graceful);
            events.Enqueue(new LanEvent(LanEventKind.Disconnected, link.Id));
        }

        public void Disconnect(int connection)
        {
            for (int i = 0; i < links.Count; i++)
                if (links[i].Id == connection) { Drop(i, true); return; }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            listener?.Dispose();
            while (links.Count > 0) Drop(links.Count - 1, true);
            identity?.Dispose();
            events.Clear();
        }
    }
}
