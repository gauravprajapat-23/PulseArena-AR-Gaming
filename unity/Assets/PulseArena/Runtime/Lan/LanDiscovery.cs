using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace PulseArena
{
    // Discovery is opt-in and never admits a player. Only a version, game port and
    // per-query challenge go on the wire. The reply address comes from the UDP source.
    public sealed class LanDiscovery : IDisposable
    {
        const int Interval = 1000, Lifetime = 3500, MaxRooms = 16;
        readonly Socket receiver, sender;
        readonly IPEndPoint destination;
        readonly bool hosting;
        readonly IPAddress local;
        readonly byte[] network, mask, prefix;
        readonly byte[] buffer = new byte[96];
        readonly Dictionary<string,long> seen = new Dictionary<string,long>();
        readonly List<string> expired = new List<string>(MaxRooms);
        byte[] expected;
        long lastPoll = -1, lastQuery = -Interval, lastWindow = -Interval;
        int replies;
        bool disposed;

        public int DiscoveryPort { get; }
        public string[] Found
        {
            get
            {
                if (seen.Count == 0) return Array.Empty<string>();
                var addresses = new string[seen.Count];
                seen.Keys.CopyTo(addresses, 0);
                Array.Sort(addresses, StringComparer.Ordinal);
                return addresses;
            }
        }

        public static bool ValidCode(string code)
        {
            if (code == null || code.Length != 6) return false;
            foreach (char c in code) if (c < '0' || c > '9') return false;
            return true;
        }

        static bool Unavailable(Exception e) => e is NetworkInformationException ||
            e is NotSupportedException || e is NotImplementedException || e is SocketException;

        // Avoid DNS, which may select an unrelated adapter or require Internet access.
        static SortedDictionary<string,IPAddress> Interfaces()
        {
            var result = new SortedDictionary<string,IPAddress>(StringComparer.Ordinal);
            NetworkInterface[] adapters;
            try { adapters = NetworkInterface.GetAllNetworkInterfaces(); }
            catch (Exception e) when (Unavailable(e)) { return result; }
            foreach (var adapter in adapters)
            {
                try
                {
                    if (adapter.OperationalStatus == OperationalStatus.Down) continue;
                    foreach (var entry in adapter.GetIPProperties().UnicastAddresses)
                    {
                        var address = entry.Address;
                        if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address))
                            continue;
                        string ip = address.ToString();
                        if (!TcpLanTransport.IsLocalAddress(ip)) continue;
                        result[ip] = null;
                        try { result[ip] = entry.IPv4Mask; }
                        catch (Exception e) when (Unavailable(e)) { }
                    }
                }
                catch (Exception e) when (Unavailable(e)) { }
            }
            return result;
        }

        public static string[] LocalAddresses() => new List<string>(Interfaces().Keys).ToArray();

        public LanDiscovery(string localAddress, bool hosting, int discoveryPort = 42741, int gamePort = 42740)
        {
            if (!TcpLanTransport.IsLocalAddress(localAddress))
                throw new ArgumentException("Choose a private IPv4 interface.", nameof(localAddress));
            if (discoveryPort < 0 || discoveryPort > 65535) throw new ArgumentOutOfRangeException(nameof(discoveryPort));
            if (gamePort < 1 || gamePort > 65535) throw new ArgumentOutOfRangeException(nameof(gamePort));
            this.hosting = hosting;
            local = IPAddress.Parse(localAddress);
            bool loopback = IPAddress.IsLoopback(local);
            network = local.GetAddressBytes();
            IPAddress subnet = null;
            if (!loopback) Interfaces().TryGetValue(localAddress, out subnet);
            // Restrict unknown masks to nearby /24 peers. Manual TCP remains available.
            mask = loopback ? new byte[] { 255,0,0,0 } :
                subnet == null || subnet.Equals(IPAddress.Any) ? new byte[] { 255,255,255,0 } : subnet.GetAddressBytes();
            prefix = Encoding.ASCII.GetBytes(LanProtocol.ProtocolVersion+"?" + gamePort.ToString(CultureInfo.InvariantCulture) + "|");

            try
            {
                // Broadcast reception requires a wildcard bind. Reply only to the selected
                // subnet, always sourcing replies from the selected local interface.
                receiver = Bind(hosting && !loopback ? IPAddress.Any : local, hosting ? discoveryPort : 0);
                DiscoveryPort = ((IPEndPoint)receiver.LocalEndPoint).Port;
                if (hosting) sender = Bind(local, 0);
                else
                {
                    sender = receiver;
                    sender.EnableBroadcast = !loopback;
                    IPAddress target = loopback ? IPAddress.Loopback : IPAddress.Broadcast;
                    if (!loopback && subnet != null && !subnet.Equals(IPAddress.Any) && mask[3] <= 252)
                    {
                        var broadcast = new byte[4];
                        for (int i=0; i<4; i++) broadcast[i] = (byte)(network[i] | (255-mask[i]));
                        target = new IPAddress(broadcast);
                    }
                    destination = new IPEndPoint(target, discoveryPort == 0 ? 42741 : discoveryPort);
                }
            }
            catch { Dispose(); throw; }
        }

        static Socket Bind(IPAddress ip, int port)
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                socket.Blocking = false;
                socket.Ttl = 1;
                socket.Bind(new IPEndPoint(ip,port));
                return socket;
            }
            catch { socket.Dispose(); throw; }
        }

        bool OnLink(IPAddress ip)
        {
            if (!TcpLanTransport.IsLocalAddress(ip.ToString())) return false;
            if (ip.Equals(local) && !IPAddress.IsLoopback(local)) return false;
            byte[] bytes = ip.GetAddressBytes();
            for (int i=0; i<4; i++)
                if ((network[i] & mask[i]) != (bytes[i] & mask[i])) return false;
            return true;
        }

        static bool Transient(SocketException e) => e.SocketErrorCode == SocketError.WouldBlock ||
            e.SocketErrorCode == SocketError.ConnectionReset || e.SocketErrorCode == SocketError.ConnectionRefused ||
            e.SocketErrorCode == SocketError.NoBufferSpaceAvailable || e.SocketErrorCode == SocketError.MessageSize;

        public void Poll(long nowMs)
        {
            if (disposed) return;
            if (nowMs < 0 || nowMs < lastPoll) throw new ArgumentOutOfRangeException(nameof(nowMs));
            lastPoll = nowMs;
            if (hosting)
            {
                if (nowMs - lastWindow >= Interval) { replies = 0; lastWindow = nowMs; }
            }
            else
            {
                expired.Clear();
                foreach (var room in seen) if (nowMs - room.Value >= Lifetime) expired.Add(room.Key);
                foreach (string key in expired) seen.Remove(key);
            }

            // Drain replies to the last query before rotating the challenge on a slow frame.
            for (int i=0; i<16 && receiver.Poll(0, SelectMode.SelectRead); ++i)
            {
                EndPoint source = new IPEndPoint(IPAddress.Any,0);
                try
                {
                    int size = receiver.ReceiveFrom(buffer, ref source);
                    var peer = (IPEndPoint)source;
                    if (size != prefix.Length + 32 || !OnLink(peer.Address)) continue;
                    if (hosting)
                    {
                        if (replies >= 16 || !ValidQuery()) continue;
                        buffer[3] = (byte)'!';
                        replies++;
                        sender.SendTo(buffer,size,SocketFlags.None,peer);
                    }
                    else if (expected != null && Matches(expected))
                    {
                        string ip = peer.Address.ToString();
                        if (seen.Count < MaxRooms || seen.ContainsKey(ip)) seen[ip] = nowMs;
                    }
                }
                catch (SocketException e) when (Transient(e)) { break; }
            }

            if (!hosting && nowMs - lastQuery >= Interval)
            {
                lastQuery = nowMs;
                expected = new byte[prefix.Length + 32];
                prefix.CopyTo(expected,0);
                Encoding.ASCII.GetBytes(Guid.NewGuid().ToString("N")).CopyTo(expected,prefix.Length);
                try { sender.SendTo(expected,destination); }
                catch (SocketException e) when (Transient(e)) { }
                expected[3] = (byte)'!';
            }
        }

        bool Matches(byte[] bytes)
        {
            for (int i=0; i<bytes.Length; ++i)
                if (bytes[i] != buffer[i]) return false;
            return true;
        }

        bool ValidQuery()
        {
            if (!Matches(prefix)) return false;
            for (int i=prefix.Length; i<prefix.Length+32; i++)
            {
                byte b = buffer[i];
                if (!(b >= '0' && b <= '9' || b >= 'a' && b <= 'f')) return false;
            }
            return true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            seen.Clear();
            receiver?.Dispose();
            if (hosting) sender?.Dispose();
        }
    }
}
