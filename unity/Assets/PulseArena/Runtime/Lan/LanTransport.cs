using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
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

    /// <summary>Reliable local channel with a two-byte big-endian length before each ASCII frame.</summary>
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
            public readonly Queue<byte[]> Output = new Queue<byte[]>();
            public readonly long Deadline = Stopwatch.GetTimestamp() + 5L * Stopwatch.Frequency;
            public bool Pending;
            public int ReadCount, Written, Submitted;

            public Link(int id, Socket socket, bool pending)
            {
                Id = id;
                Socket = socket;
                Pending = pending;
            }
        }

        readonly List<Link> links = new List<Link>(MaxLinks);
        readonly Queue<LanEvent> events = new Queue<LanEvent>();
        readonly Socket listener;
        bool disposed;
        int lastId;
        public int Port { get; }

        TcpLanTransport(Socket listener, int port)
        {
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

        public static TcpLanTransport Listen(string localAddress, int port = 42740)
        {
            var endpoint = Endpoint(localAddress, port);
            var socket = NewSocket();
            try
            {
                socket.Blocking = false;
                socket.Bind(endpoint);
                socket.Listen(MaxLinks);
                return new TcpLanTransport(socket, ((IPEndPoint)socket.LocalEndPoint).Port);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        public static TcpLanTransport Connect(string address, int port = 42740)
        {
            if (port == 0) throw new ArgumentOutOfRangeException(nameof(port));
            var endpoint = Endpoint(address, port);
            var client = new TcpLanTransport(null, port);
            var socket = NewSocket();
            try
            {
                socket.NoDelay = true;
                socket.Blocking = false;
                try
                {
                    socket.Connect(endpoint);
                    client.Add(socket, false);
                }
                catch (SocketException ex) when (Waiting(ex.SocketErrorCode))
                {
                    client.Add(socket, true);
                }
                return client;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        static bool Waiting(SocketError status) => status == SocketError.WouldBlock ||
            status == SocketError.InProgress || status == SocketError.AlreadyInProgress;

        void Add(Socket socket, bool pending)
        {
            var link = new Link(++lastId, socket, pending);
            links.Add(link);
            if (!pending) events.Enqueue(new LanEvent(LanEventKind.Connected, link.Id));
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
                    socket.Blocking = false;
                    socket.NoDelay = true;
                    Add(socket, false);
                    socket = null; // Ownership passed to the link.
                }
                catch (SocketException) { return; }
                finally { socket?.Dispose(); }
            }
        }

        bool Pump(Link link)
        {
            var socket = link.Socket;
            if (link.Pending)
            {
                if (Stopwatch.GetTimestamp() >= link.Deadline || socket.Poll(0, SelectMode.SelectError))
                    return false;
                if (!CanRead || !socket.Poll(0, SelectMode.SelectWrite)) return true;
                if ((int)socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error) != 0)
                    return false;
                link.Pending = false;
                events.Enqueue(new LanEvent(LanEventKind.Connected, link.Id));
            }
            link.Submitted = 0;
            if (!Flush(link, FramesPerPoll)) return false;
            var frame = link.Input;
            // Header and body can arrive in separate reads. Never allocate a buffer
            // based on a remote length, or consume the next frame before dispatch.
            for (int i = 0; i < FramesPerPoll * 2 && CanRead; i++)
            {
                int size = link.ReadCount < 2 ? 2 : 2 + (frame[0] << 8) + frame[1];
                int count = socket.Receive(frame, link.ReadCount, size - link.ReadCount,
                    SocketFlags.None, out var error);
                if (Waiting(error)) break;
                if (error != SocketError.Success || count == 0) return false;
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

        static bool Flush(Link link, int budget)
        {
            while (budget-- > 0 && link.Output.Count != 0)
            {
                byte[] data = link.Output.Peek();
                int count = link.Socket.Send(data, link.Written, data.Length - link.Written,
                    SocketFlags.None, out var error);
                if (Waiting(error)) break;
                if (error != SocketError.Success || count == 0) return false;
                link.Written += count;
                if (link.Written == data.Length)
                {
                    link.Output.Dequeue();
                    link.Written = 0;
                }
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
                if (link.Id != connection || link.Pending || link.Output.Count >= MaxPending ||
                    link.Submitted >= MaxPending) continue;
                var data = new byte[payload.Length + 2];
                data[0] = (byte)(payload.Length >> 8);
                data[1] = (byte)(payload.Length & 255);
                Encoding.ASCII.GetBytes(payload, 0, payload.Length, data, 2);
                link.Output.Enqueue(data);
                // A hit can arrive after the frame's Poll. Try one nonblocking write
                // now, preserving FIFO order and partial writes for the next poll.
                if (++link.Submitted > FramesPerPoll || link.Output.Count > 1) return true;
                try { return Flush(link,1); }
                catch (SocketException) { return false; }
            }
            return false;
        }

        void Drop(int index, bool graceful)
        {
            var link = links[index];
            links.RemoveAt(index);
            try
            {
                if (graceful && !link.Pending)
                {
                    Flush(link, MaxPending);
                    link.Socket.Shutdown(SocketShutdown.Send);
                }
            }
            catch (SocketException) { }
            finally { link.Socket.Dispose(); }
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
            events.Clear();
        }
    }
}
