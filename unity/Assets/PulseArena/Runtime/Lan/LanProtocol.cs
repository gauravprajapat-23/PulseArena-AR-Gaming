using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PulseArena
{
    public enum LanMode { Sprint, Duel, Circuit, Reactor }
    public enum Squad { None, Sun, Tide }
    public enum LanPhase { Lobby, Playing, Finished, Closed }

    // Strict, fixed-width roster. No user text, poses, biometrics or camera buffers.
    internal static class LanProtocol
    {
        public const string ProtocolVersion = "PA3";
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

        public const int SnapshotValues = 29;
        public static int DurationFor(LanMode mode) => mode == LanMode.Sprint ? LanRoom.Duration : 90000;
        public static int StageFor(LanMode mode,int time,int hits)
        {
            if (mode == LanMode.Circuit) return Math.Min(3,1+(DurationFor(mode)-time)/30000);
            if (mode == LanMode.Reactor) return Math.Min(5,1+hits/4);
            return 1;
        }

        // PA3 S session revision round phase milliseconds objective [state score] x 4
        //       mode alignmentRevision integrity recalibrating [confidence] x 4 limit roomName [squad] x 4 guardState blocks
        public static bool Decode(string[] f, int[] values)
        {
            if (f == null || f.Length != SnapshotValues+3 || f[1] != "S" || !Hex(f[2]) ||
                values == null || values.Length < SnapshotValues) return false;
            for (int i=0; i<SnapshotValues; i++)
                if (!Number(f[3+i],int.MaxValue,out values[i])) return false;
            if (values[0] < 1 || values[1] < 1 || values[2] > 2 || values[4] < 1 ||
                values[13] > (int)LanMode.Reactor || values[14] < 1 || values[16] > 1) return false;
            var mode = (LanMode)values[13];
            var phase = (LanPhase)values[2];
            int time = values[3], integrity = values[15], duration = DurationFor(mode);
            if (time > duration || integrity > 100 || integrity%10 != 0 ||
                (mode != LanMode.Reactor && integrity != 100) ||
                (values[16] == 1 && (phase != LanPhase.Playing || mode == LanMode.Sprint))) return false;

            int limit = values[21], balance = 0;
            if (limit < 2 || limit > 4 || (mode == LanMode.Duel && limit != 2) ||
                values[22] >= LanRoom.NameCount) return false;
            int hits = 0, members = 0;
            for (int i=0;i<4;i++)
            {
                // 0 empty, 1 disconnected, 2 online, 3 placed, 4 placed and ready.
                int state = values[5+2*i], score = values[6+2*i], quality = values[17+i];
                if (state > 4 || (phase == LanPhase.Finished && state > 2) ||
                    (i == 0 && state < 2) || (state == 0 && score != 0) ||
                    (i >= limit && state != 0) ||
                    score > duration/400*100 || score % 100 != 0) return false;
                if (mode != LanMode.Sprint && state >= 3)
                {
                    if (quality < LanRoom.MinimumQuality || quality > 100) return false;
                }
                else if (quality != 0) return false;
                int squad = values[23+i];
                if (mode == LanMode.Reactor && state > 0)
                {
                    if (squad != (int)Squad.Sun && squad != (int)Squad.Tide) return false;
                    balance += squad == (int)Squad.Sun ? 1 : -1;
                }
                else if (squad != 0) return false;
                if (state > 0) members++;
                hits += score/100;
            }
            if (Math.Abs(balance) > 1) return false;
            if (phase == LanPhase.Lobby && (hits != 0 || time != duration || integrity != 100)) return false;
            if (phase != LanPhase.Lobby && members < 2) return false;
            bool reactor = mode == LanMode.Reactor;
            if (reactor && (hits > 20 || (hits == 20 && integrity == 0))) return false;
            bool finished = time == 0 || (reactor && (integrity == 0 || hits == 20));
            if (finished != (phase == LanPhase.Finished)) return false;
            int guard = values[27], blocks = values[28];
            int stage = StageFor(mode,time,hits);
            if (guard > 2 || blocks > stage || (guard == 2 && blocks == 0) ||
                (guard != 2 && blocks == stage) ||
                ((!reactor || phase == LanPhase.Lobby) && (guard != 0 || blocks != 0))) return false;
            int skipped = mode == LanMode.Circuit ? stage-1 : (100-integrity)/10+blocks;
            return values[4] == 1 + hits + skipped;
        }
    }
}
