using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PulseArena
{
    internal sealed class GuestData
    {
        public string Id, Alias;
        public bool Onboarded, PracticeOnly, ReducedMotion, HighContrast, LowEffects, Haptics;
        public bool ReducedFlash = true;
        public int Volume = 2, Skin, Trail, Emblem;

        public static bool ValidAlias(string name)
        {
            if (name == null || name.Length < 2 || name.Length > 16 || name.Trim() != name) return false;
            bool letter = false;
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c)) letter = true;
                else if (c != ' ' && c != '-' && c != '_') return false;
            }
            return letter;
        }

        internal bool Valid => Id?.Length == 32 && Guid.TryParseExact(Id,"N",out var id) &&
            id != Guid.Empty && ValidAlias(Alias) && Volume >= 0 && Volume <= 3 &&
            Skin >= 0 && Skin <= 12 && Trail >= 0 && Trail <= 8 && Emblem >= 0 && Emblem <= 6;
    }

    // One local identity. Match receipts and mission claims live separately.
    // The checksum detects storage damage only. No online authority is implied.
    internal static class GuestStore
    {
        const string Name = "guest.profile", Version = "guest-v1";
        static readonly object Gate = new object();

        static string MainPath(string root)
        {
            if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                throw new InvalidDataException("Missing profile storage.");
            if (!Exists(root,true)) Directory.CreateDirectory(root);
            return Path.Combine(root,Name);
        }

        static bool Exists(string path, bool directory = false)
        {
            FileAttributes flags;
            try { flags = File.GetAttributes(path); }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            if ((flags & FileAttributes.ReparsePoint) != 0 ||
                ((flags & FileAttributes.Directory) != 0) != directory)
                throw new InvalidDataException("Unsafe profile path.");
            return true;
        }

        static string Encode(GuestData g,long sequence)
        {
            int flags = (g.Onboarded ? 1 : 0) | (g.PracticeOnly ? 2 : 0) |
                (g.ReducedMotion ? 4 : 0) | (g.HighContrast ? 8 : 0) |
                (g.LowEffects ? 16 : 0) | (g.ReducedFlash ? 32 : 0) | (g.Haptics ? 64 : 0);
            string payload = FormattableString.Invariant(
                $"{Version}|{sequence}|{g.Id}|{g.Alias}|{flags}|{g.Volume}|{g.Skin}|{g.Trail}|{g.Emblem}");
            using var sha = SHA256.Create();
            return payload + "|" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)));
        }

        sealed class Record
        {
            public long Sequence;
            public GuestData Data;
            public string Raw;
        }

        // null means absent, a record without Data means present but damaged.
        // Unsupported schemas and I/O errors must stop recovery before any file changes.
        static Record Read(string path)
        {
            if (!Exists(path)) return null;
            if (new FileInfo(path).Length > 512) throw new InvalidDataException("Oversized guest record.");
            var r = new Record { Raw = Encoding.UTF8.GetString(File.ReadAllBytes(path)) };
            var f = r.Raw.Split('|');
            if (f[0] != Version && f[0].Length > 7 && f[0].StartsWith("guest-v",StringComparison.Ordinal))
                throw new InvalidDataException("Unsupported guest version.");
            if (f.Length != 10 || f[0] != Version ||
                !long.TryParse(f[1],NumberStyles.None,CultureInfo.InvariantCulture,out r.Sequence) ||
                r.Sequence <= 0) return r;
            int[] v = new int[5];
            for (int i=0;i<v.Length;i++)
                if (!int.TryParse(f[i+4],NumberStyles.None,CultureInfo.InvariantCulture,out v[i])) return r;
            if (v[0] > 127) return r;
            var g = new GuestData {
                Id=f[2], Alias=f[3], Onboarded=(v[0]&1)!=0, PracticeOnly=(v[0]&2)!=0,
                ReducedMotion=(v[0]&4)!=0, HighContrast=(v[0]&8)!=0, LowEffects=(v[0]&16)!=0,
                ReducedFlash=(v[0]&32)!=0, Haptics=(v[0]&64)!=0,
                Volume=v[1], Skin=v[2], Trail=v[3], Emblem=v[4]
            };
            if (g.Valid && Encode(g,r.Sequence)==r.Raw) r.Data = g;
            return r;
        }

        static void Publish(string path)
        {
            // The complete stage becomes visible in one same-directory operation.
            // Keep it in place for recovery if the platform cannot publish it.
            try
            {
                if (Exists(path)) File.Replace(path+".tmp",path,path+".bak");
                else File.Move(path+".tmp",path);
            }
            catch (PlatformNotSupportedException ex)
            {
                throw new IOException("Atomic guest publication is unavailable.",ex);
            }
            if (!Exists(path+".bak")) File.Copy(path,path+".bak");
        }

        static Record Recover(string path,out bool recovered)
        {
            recovered = false;
            const int Backup=1, Stage=2;
            var paths = new[] { path, path+".bak", path+".tmp" };
            var records = Array.ConvertAll(paths,Read);
            Record best = null;
            foreach (var candidate in records)
            {
                if (candidate?.Data == null) continue;
                if (best != null && (candidate.Data.Id != best.Data.Id ||
                    (candidate.Sequence == best.Sequence && candidate.Raw != best.Raw)))
                    throw new InvalidDataException("Conflicting local guests.");
                if (best == null || candidate.Sequence > best.Sequence) best = candidate;
            }
            if (best == null)
            {
                if (Array.Exists(records,r => r != null))
                    throw new InvalidDataException("No intact guest record.");
                return null;
            }
            for (int i=0;i<records.Length;i++)
            {
                if (records[i] == null || records[i].Data != null) continue;
                File.Move(paths[i],path+"."+Guid.NewGuid().ToString("N")+".damaged");
                recovered = true;
            }
            // A valid stage can survive a crash after Flush(true) and before replacement.
            // An older leftover stage must never roll a committed identity back.
            if (best == records[Stage])
            {
                Publish(path);
                recovered = true;
            }
            else
            {
                if (records[Stage]?.Data != null) File.Delete(paths[Stage]);
                if (best == records[Backup])
                {
                    File.Copy(paths[Backup],paths[Stage]);
                    Publish(path);
                    recovered = true;
                }
                else if (!Exists(paths[Backup])) File.Copy(path,paths[Backup]);
            }
            return best;
        }

        static void Write(string path,GuestData data,Record current)
        {
            if (data == null || !data.Valid) throw new InvalidDataException("Invalid guest data.");
            if (current != null)
            {
                if (current.Data.Id != data.Id) throw new InvalidDataException("Guest identity changed.");
                if (current.Raw == Encode(data,current.Sequence)) return;
                if (current.Sequence == long.MaxValue) throw new InvalidDataException("Guest save limit reached.");
            }
            byte[] bytes = Encoding.UTF8.GetBytes(Encode(data,(current?.Sequence ?? 0)+1));
            using (var stream = new FileStream(path+".tmp",FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                stream.Write(bytes,0,bytes.Length);
                stream.Flush(true);
            }
            Publish(path);
        }

        public static GuestData Load(string root,GuestData legacy,out bool recovered)
        {
            lock (Gate)
            {
                string path = MainPath(root);
                var current = Recover(path,out recovered);
                if (current != null) return current.Data;
                if (legacy != null) Write(path,legacy,null);
                return legacy;
            }
        }

        public static void Save(string root,GuestData data)
        {
            lock (Gate)
            {
                string path = MainPath(root);
                Write(path,data,Recover(path,out _));
            }
        }

        static List<string> Owned(string root)
        {
            string path = MainPath(root);
            var files = new List<string>();
            foreach (string file in new[] { path+".tmp", path+".bak", path })
                if (Exists(file)) files.Add(file);
            foreach (string file in Directory.EnumerateFiles(root,Name+".*.damaged"))
            {
                string[] parts = Path.GetFileName(file).Split('.');
                if (parts.Length == 4 && Guid.TryParseExact(parts[2],"N",out _) && Exists(file))
                    files.Add(file);
            }
            return files;
        }

        public static void ValidateClear(string root)
        {
            lock (Gate) Owned(root);
        }

        public static void Clear(string root)
        {
            lock (Gate)
                foreach (var file in Owned(root)) File.Delete(file);
        }
    }
}
