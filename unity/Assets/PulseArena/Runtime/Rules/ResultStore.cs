using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PulseArena
{
    /// <summary>Immutable local solo receipts. No online authority or verified currency.</summary>
    public sealed partial class ResultStore
    {
        // The Unity player owns these directories. Serialize validation, recovery and publishing
        // across all store instances so a concurrent retry cannot issue a second reward.
        static readonly object Gate = new object();
        static readonly string[] SoloFolders = { "target-lab", "defense", "guardian" };
        const string Pending = ".pending";
        readonly string directory;

        public bool HasUnreadableResults { get; private set; }

        public ResultStore(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("A result directory is required.", nameof(directory));
            this.directory = Path.GetFullPath(directory);
        }

        static string DateKey(DateTime date) => date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        static bool ValidDay(string day) => DateTime.TryParseExact(day,"yyyy-MM-dd",
            CultureInfo.InvariantCulture,DateTimeStyles.None,out _);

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

        // Detect accidental file damage. This is not a signature.
        static string Checked(string payload)
        {
            using var sha = SHA256.Create();
            return payload + "|" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)));
        }

        static string Encode(long sequence, MatchReceipt r, string day)
        {
            string payload = FormattableString.Invariant(
                $"local-lab-v1|{sequence}|{r.MatchId}|{r.Seed}|{r.Score}|{r.Hits}|{r.Attempts}|{r.BestStreak}|{r.Xp}|{r.Credits}");
            if (r.Mode != SoloMode.TargetLab)
                payload = FormattableString.Invariant(
                    $"defense-v1|{sequence}|{r.MatchId}|{r.Seed}|{r.Score}|{r.Hits}|{r.Attempts}|{(int)r.Mode}|{(int)r.Result}|{r.ClearedStages}|{r.Defeated}|{r.Xp}|{r.Credits}");
            // Keep the original v1 event schema in a dated envelope. Undated v1 results are
            // read in place, count toward lifetime progress and never earn a daily bonus.
            return Checked(day == null ? payload : "local-v2|" + day + "|" + payload);
        }

        static MatchReceipt Read(string path, out string day)
        {
            day = null;
            long sequence = Sequence(path);
            if (sequence == 0 || new FileInfo(path).Length > 512) return null;
            string text = File.ReadAllText(path, Encoding.UTF8);
            string body = text;
            if (text.StartsWith("local-v2|", StringComparison.Ordinal))
            {
                if (text.Length < 21 || text[19] != '|') return null;
                day = text.Substring(9,10);
                if (!ValidDay(day)) return null;
                body = text.Substring(20);
            }
            string[] fields = body.Split('|');
            bool defense = fields.Length == 14 && fields[0] == "defense-v1";
            if ((!defense && (fields.Length != 11 || fields[0] != "local-lab-v1")) ||
                PublishedName(Path.GetFileName(path)) != Name(sequence, fields[2])) return null;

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
                return Encode(sequence,result,day) == text ? result : null;
            }
            catch (ArgumentException) { return null; }
        }

        static string PublishedName(string name) => name.EndsWith(Pending,StringComparison.Ordinal)
            ? name.Substring(0,name.Length-Pending.Length) : name;

        static bool MatchName(string name)
        {
            if (!name.EndsWith(".lab",StringComparison.Ordinal) || name.Length < 25 || Sequence(name) <= 0)
                return false;
            string id = name.Substring(20,name.Length-24);
            try { MatchReceipt.ValidateId(id); }
            catch (ArgumentException) { return false; }
            return Name(Sequence(name),id) == name;
        }

        static void CheckRoot(string root)
        {
            if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                throw new InvalidDataException("Missing profile storage.");
            CheckDirectory(root);
        }

        static bool CheckDirectory(string path)
        {
            FileAttributes flags;
            try { flags = File.GetAttributes(path); }
            catch (DirectoryNotFoundException) { return false; }
            catch (FileNotFoundException) { return false; }
            if ((flags & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                throw new InvalidDataException("Unsafe result directory.");
            return true;
        }

        // For reset include legacy GUID-named scratch files. Ignore unrelated files.
        static List<string> OwnedFiles(string folder,bool claims,bool reset)
        {
            var files = new List<string>();
            if (!CheckDirectory(folder)) return files;
            foreach (string file in Directory.EnumerateFiles(folder))
            {
                string name = Path.GetFileName(file);
                string published = PublishedName(name);
                bool legacyTemp = reset && !claims && name.EndsWith(".tmp",StringComparison.Ordinal)
                    && Guid.TryParseExact(Path.GetFileNameWithoutExtension(name),"N",out _);
                if (!legacyTemp && !(claims ? ClaimName(published) : MatchName(published))) continue;
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Linked result file.");
                files.Add(file);
            }
            files.Sort(StringComparer.Ordinal);
            return files;
        }

        // A kill after Flush but before Move leaves a complete pending record. Only publish
        // validated records, never replace an existing receipt, and discard torn scratch data.
        static List<string> Recover(string folder,bool claims = false)
        {
            var files = new List<string>();
            foreach (string file in OwnedFiles(folder,claims,false))
            {
                string destination = PublishedName(file);
                if (file != destination)
                {
                    if (File.Exists(destination) ||
                        (claims ? ReadClaim(file) == null : Read(file,out _) == null))
                    {
                        File.Delete(file);
                        continue;
                    }
                    File.Move(file,destination);
                }
                files.Add(destination);
            }
            return files;
        }

        static void Publish(string destination,string text)
        {
            string pending = destination + Pending;
            byte[] record = Encoding.UTF8.GetBytes(text);
            using (var stream = new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                stream.Write(record,0,record.Length);
                stream.Flush(true);
            }
            File.Move(pending,destination);
        }

        static List<string> ResetFiles(string root)
        {
            CheckRoot(root);
            var files = OwnedFiles(Path.Combine(root,ClaimFolder),true,true);
            foreach (string folder in SoloFolders) files.AddRange(OwnedFiles(Path.Combine(root,folder),false,true));
            return files;
        }

        // A restored data directory can outlive both the guest and its preferences.
        // Check for owned records without replaying or deleting staged writes.
        internal static bool HasSoloHistory(string root)
        {
            lock (Gate)
            {
                CheckRoot(root);
                if (OwnedFiles(Path.Combine(root,ClaimFolder),true,false).Count != 0) return true;
                foreach (string folder in SoloFolders)
                    if (OwnedFiles(Path.Combine(root,folder),false,false).Count != 0) return true;
                return false;
            }
        }

        internal static void ValidateClear(string root)
        {
            lock (Gate) ResetFiles(root);
        }

        internal static void ClearSoloHistory(string root)
        {
            lock (Gate)
            {
                // Validate every path before deleting the first file.
                foreach (string file in ResetFiles(root)) File.Delete(file);
            }
        }

        public MatchReceipt Latest()
        {
            lock (Gate)
            {
                HasUnreadableResults = false;
                var paths = Recover(directory);
                for (int i = paths.Count - 1; i >= 0; i--)
                {
                    var result = Read(paths[i],out _);
                    if (result != null) return result;
                    HasUnreadableResults = true;
                }
                return null;
            }
        }

        // IDs are unique across all three modes, even when two mode controllers race.
        // Limit this check to the known solo layout, leaving standalone stores independent.
        void RejectCrossModeRetry(string id)
        {
            string current = Path.GetFileName(directory);
            if (Array.IndexOf(SoloFolders,current) < 0) return;
            string root = Path.GetDirectoryName(directory);
            CheckRoot(root);
            foreach (string sibling in SoloFolders)
            {
                if (sibling == current) continue;
                string folder = Path.Combine(root,sibling);
                if (!CheckDirectory(folder)) continue;
                // IDs never contain wildcard or path characters.
                foreach (string file in Directory.EnumerateFiles(folder,"*_" + id + ".lab*"))
                {
                    string name = PublishedName(Path.GetFileName(file));
                    if (Sequence(name)>0 && name == Name(Sequence(name),id))
                        throw new InvalidDataException("A different solo mode already recorded this match.");
                }
            }
        }

        /// <returns>True for a newly committed result, false for an identical retry.</returns>
        public bool Save(MatchReceipt receipt) => Save(receipt,DateTime.Today);

        internal bool Save(MatchReceipt receipt,DateTime localDay)
        {
            if (receipt == null) throw new ArgumentNullException(nameof(receipt));
            lock (Gate)
            {
                RejectCrossModeRetry(receipt.MatchId);
                long last = 0;
                foreach (string path in Recover(directory))
                {
                    long sequence = Sequence(path);
                    last = Math.Max(last,sequence);
                    if (Path.GetFileName(path) != Name(sequence,receipt.MatchId)) continue;
                    var existing = Read(path,out string day);
                    if (existing == null || Encode(sequence,existing,day) != Encode(sequence,receipt,day))
                        throw new InvalidDataException("This match already has a damaged or conflicting result.");
                    return false;
                }

                if (last == long.MaxValue) throw new InvalidDataException("No free receipt sequence.");
                long next = last + 1;
                Directory.CreateDirectory(directory);
                Publish(Path.Combine(directory,Name(next,receipt.MatchId)),Encode(next,receipt,DateKey(localDay)));
                return true;
            }
        }
    }
}
