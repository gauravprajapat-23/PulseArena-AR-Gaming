using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PulseArena
{
    /// <summary>Immutable receipts for one local solo profile. No online authority or wallet.</summary>
    public sealed class ResultStore
    {
        // The Unity player owns the directory. Serialize writes from all instances in this process.
        static readonly object Gate = new object();
        const string Version = "local-lab-v1";
        readonly string directory;

        public bool HasUnreadableResults { get; private set; }

        public ResultStore(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("A result directory is required.", nameof(directory));
            this.directory = Path.GetFullPath(directory);
        }

        // A sortable sequence survives clock changes. Match IDs are restricted by MatchReceipt.
        static string Name(long sequence, string id) =>
            sequence.ToString("D19", CultureInfo.InvariantCulture) + "_" + id + ".lab";

        static long Sequence(string path)
        {
            string name = Path.GetFileName(path);
            return name.Length > 20 && name[19] == '_' &&
                long.TryParse(name.Substring(0, 19), NumberStyles.None, CultureInfo.InvariantCulture, out long n)
                ? n : 0;
        }

        static string Encode(long sequence, MatchReceipt r)
        {
            string payload = FormattableString.Invariant(
                $"{Version}|{sequence}|{r.MatchId}|{r.Seed}|{r.Score}|{r.Hits}|{r.Attempts}|{r.BestStreak}|{r.Xp}|{r.Credits}");
            if (r.Mode != SoloMode.TargetLab)
                payload = FormattableString.Invariant(
                    $"defense-v1|{sequence}|{r.MatchId}|{r.Seed}|{r.Score}|{r.Hits}|{r.Attempts}|{(int)r.Mode}|{(int)r.Result}|{r.ClearedStages}|{r.Defeated}|{r.Xp}|{r.Credits}");
            // Check accidental damage to local files. This is not a signature.
            using var sha = SHA256.Create();
            return payload + "|" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)));
        }

        static MatchReceipt Read(string path)
        {
            long sequence = Sequence(path);
            if (sequence == 0 || new FileInfo(path).Length > 512) return null;
            string text = File.ReadAllText(path, Encoding.UTF8);
            string[] fields = text.Split('|');
            bool defense = fields.Length == 14 && fields[0] == "defense-v1";
            if ((!defense && (fields.Length != 11 || fields[0] != Version)) ||
                Path.GetFileName(path) != Name(sequence, fields[2])) return null;

            int[] values = new int[defense ? 8 : 5];
            for (int i = 0; i < values.Length; i++)
                if (!int.TryParse(fields[3+i], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                    return null;

            try
            {
                var result = defense ?
                    new MatchReceipt(fields[2], values[0], (SoloMode)values[4], (Outcome)values[5],
                        values[1], values[2], values[3], values[6], values[7]) :
                    new MatchReceipt(fields[2], values[0], values[1], values[2], values[3], values[4]);
                return Encode(sequence, result) == text ? result : null;
            }
            catch (ArgumentException) { return null; }
        }

        public MatchReceipt Latest()
        {
            lock (Gate)
            {
                HasUnreadableResults = false;
                if (!Directory.Exists(directory)) return null;
                var paths = Directory.GetFiles(directory, "*.lab");
                Array.Sort(paths, StringComparer.Ordinal);
                for (int i = paths.Length - 1; i >= 0; i--)
                {
                    var result = Read(paths[i]);
                    if (result != null) return result;
                    HasUnreadableResults = true;
                }
                return null;
            }
        }

        /// <returns>True for a newly committed result, false for an identical retry.</returns>
        public bool Save(MatchReceipt receipt)
        {
            if (receipt == null) throw new ArgumentNullException(nameof(receipt));
            lock (Gate)
            {
                Directory.CreateDirectory(directory);
                long last = 0;
                foreach (string path in Directory.EnumerateFiles(directory, "*.lab"))
                {
                    long sequence = Sequence(path);
                    last = Math.Max(last, sequence);
                    if (Path.GetFileName(path) != Name(sequence, receipt.MatchId)) continue;
                    var existing = Read(path);
                    if (existing == null || Encode(sequence, existing) != Encode(sequence, receipt))
                        throw new InvalidDataException("This match already has a damaged or conflicting result.");
                    return false;
                }

                if (last == long.MaxValue) throw new InvalidDataException("No free receipt sequence.");
                long next = last + 1;
                string destination = Path.Combine(directory, Name(next, receipt.MatchId));
                string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
                byte[] record = Encoding.UTF8.GetBytes(Encode(next, receipt));
                try
                {
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(record, 0, record.Length);
                        stream.Flush(true);
                    }
                    // Same-directory rename publishes only a complete file. Never overwrite prior history.
                    File.Move(temp, destination);
                    return true;
                }
                finally
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
            }
        }
    }
}
