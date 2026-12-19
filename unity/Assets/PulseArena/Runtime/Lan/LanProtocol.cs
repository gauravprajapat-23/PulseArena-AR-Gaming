using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PulseArena
{
    public enum LanPhase { Lobby, Playing, Finished, Closed }

    // Strict, fixed-width roster. No user text, poses, biometrics or camera buffers.
    internal static class LanProtocol
    {
        public const string ProtocolVersion = "PA1";
        public static string Secret()
        {
            byte[] bytes = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", "");
        }

        public static string NewCode()
        {
            var b = new byte[4];
            using var random = RandomNumberGenerator.Create();
            uint sample;
            do { random.GetBytes(b); sample = BitConverter.ToUInt32(b,0); }
            while (sample >= 4294000000u);
            return (sample % 1000000).ToString("D6",CultureInfo.InvariantCulture);
        }

        // The fresh server challenge binds a join proof to one connection. This keeps
        // the code out of packets. The room still requires a trusted private LAN.
        public static string Proof(string key, string session, string challenge, int seat)
        {
            using var hmac = new HMACSHA256(Encoding.ASCII.GetBytes(key));
            byte[] bytes = Encoding.ASCII.GetBytes($"{ProtocolVersion} {session} {challenge} {seat}");
            return BitConverter.ToString(hmac.ComputeHash(bytes)).Replace("-", "");
        }

        public static bool Equal(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i=0; i<a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public static bool Hex(string text, int length = 32)
        {
            if (text == null || text.Length != length) return false;
            foreach (char c in text)
                if (!(c >= 'A' && c <= 'F' || c >= '0' && c <= '9')) return false;
            return true;
        }

        public static bool Number(string text, int max, out int value)
        {
            value = 0;
            return !string.IsNullOrEmpty(text) && (text.Length == 1 || text[0] != '0') &&
                int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out value) && value <= max;
        }

        public static string[] Fields(string text)
        {
            if (text == null || text.Length < 5 || text.Length > 1024) return null;
            foreach (char c in text) if (c < ' ' || c > '~') return null;
            string[] fields = text.Split(' ');
            if (fields.Length < 2 || fields[0] != ProtocolVersion || fields[1].Length != 1 ||
                Array.IndexOf(fields,"") >= 0) return null;
            return fields;
        }

        // PA1 S session revision round phase milliseconds objective [flags score] x 4
        public static bool Decode(string[] f, int[] values)
        {
            if (f == null || f.Length != 16 || f[1] != "S" || !Hex(f[2])) return false;
            for (int i=0; i<13; i++)
                if (!Number(f[3+i],int.MaxValue,out values[i])) return false;
            if (values[0] < 1 || values[1] < 1 || values[2] > 2 ||
                values[3] > LanRoom.Duration || values[4] < 1) return false;
            if ((values[2] == (int)LanPhase.Finished) != (values[3] == 0)) return false;
            int total = 0;
            for (int i=5;i<13;i+=2)
            {
                // 0 empty, 1 disconnected, 2 online, 3 placed, 4 placed and ready.
                int state = values[i], score = values[i+1];
                if (state > 4 || (values[2] == (int)LanPhase.Finished && state > 2) || (i == 5 && state < 2) || (state == 0 && score != 0) ||
                    score > 15000 || score % 100 != 0) return false;
                total += score;
            }
            return values[4] == 1 + total / 100 &&
                (values[2] != (int)LanPhase.Lobby || (total == 0 && values[3] == LanRoom.Duration));
        }
    }
}
