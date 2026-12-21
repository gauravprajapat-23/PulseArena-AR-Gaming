using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PulseArena
{
    // The client has a public verification key only. No Play receipt, order or
    // purchase token is needed on disk. Keep signed revocations as tombstones.
    internal sealed class GrantCache
    {
        const string Scope = "com.gamingworld.pulsearena.test.v1";
        readonly string root;
        readonly RSAParameters publicKey;
        readonly Dictionary<string,Grant> records = new Dictionary<string,Grant>();
        public readonly string Guest;
        public bool Damaged { get; private set; }

        sealed class Grant
        {
            public string Payload;
            public long Revision;
            public bool Owned;
        }

        public GrantCache(string root,string guest,RSAParameters key)
        {
            if (!Guid.TryParseExact(guest,"N",out var id) || id == Guid.Empty ||
                !Path.IsPathRooted(root)) throw new ArgumentException("Invalid grant scope.");
            this.root = root;
            Guest = guest;
            publicKey = new RSAParameters { Modulus=key.Modulus, Exponent=key.Exponent };
            foreach (string product in new[] { StoreIds.Aurora, StoreIds.AdFree })
            {
                try
                {
                    string path = PathFor(root,product);
                    if (!Exists(path)) continue;
                    if (new FileInfo(path).Length > 2048) { Damaged = true; continue; }
                    var grant = Parse(File.ReadAllText(path),product,null);
                    if (grant == null) Damaged = true;
                    else records[product] = grant;
                }
                catch (Exception ex) when (StorageError(ex)) { Damaged = true; }
            }
        }

        public bool Owns(string product) => records.TryGetValue(product,out var g) && g.Owned;

        public static string Payload(string guestId,string productId,string transactionId,long revision,bool owned)
        {
            using var sha = SHA256.Create();
            string digest = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(transactionId)));
            return FormattableString.Invariant($"{Scope}|{guestId}|{productId}|{digest}|{revision}|{(owned ? 1 : 0)}");
        }

        Grant Parse(string raw,string product,string transaction)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length > 2048) return null;
            var f = raw.Split('|');
            if (f.Length != 7 || f[0] != Scope || f[1] != Guest || f[2] != product ||
                !long.TryParse(f[4],NumberStyles.None,CultureInfo.InvariantCulture,out long revision) ||
                revision <= 0 || (f[5] != "1" && f[5] != "0")) return null;
            bool owned = f[5] == "1";
            var payload = string.Join("|",f,0,6);
            if (transaction != null && Payload(Guest,product,transaction,revision,owned) != payload) return null;
            try
            {
                using var rsa = RSA.Create();
                rsa.ImportParameters(publicKey);
                if (rsa.KeySize < 2048 || !rsa.VerifyData(Encoding.UTF8.GetBytes(payload),
                    Convert.FromBase64String(f[6]),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1)) return null;
            }
            catch (Exception e) when (e is CryptographicException || e is FormatException ||
                e is ArgumentException || e is NotSupportedException) { return null; }
            return new Grant { Payload=payload, Revision=revision, Owned=owned };
        }

        public bool Apply(string product,string transaction,string raw)
        {
            if (!StoreIds.Known(product) || string.IsNullOrWhiteSpace(transaction)) return false;
            var next = Parse(raw,product,transaction);
            if (next == null) return false;
            if (records.TryGetValue(product,out var current) && next.Revision <= current.Revision &&
                next.Payload != current.Payload) return false;
            try
            {
                string path = PathFor(root,product);
                bool replace = Exists(path);
                // A retry may follow an interrupted acknowledgement. Memory alone
                // cannot prove the grant is still present after a storage failure.
                if (replace && new FileInfo(path).Length <= 2048 && File.ReadAllText(path) == raw)
                {
                    records[product] = next;
                    return true;
                }
                string stage = path+".tmp";
                if (Exists(stage)) File.Delete(stage);
                using (var file = new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(raw);
                    file.Write(bytes,0,bytes.Length);
                    file.Flush(true);
                }
                if (replace) File.Replace(stage,path,null);
                else File.Move(stage,path);
                records[product] = next;
                return true;
            }
            catch (Exception ex) when (StorageError(ex)) { return false; }
        }

        static bool StorageError(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is NotSupportedException || e is System.Security.SecurityException || e is InvalidDataException;

        static string PathFor(string root,string product) => Path.Combine(root,product+".test-grant");

        static bool Exists(string file)
        {
            try
            {
                if ((File.GetAttributes(file) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                    throw new InvalidDataException("Unsafe grant path.");
                return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
        }

        public static void Clear(string root,bool validateOnly)
        {
            foreach (string product in new[] { StoreIds.Aurora, StoreIds.AdFree })
            {
                string path = PathFor(root,product);
                foreach (string file in new[] { path, path+".tmp" })
                    if (Exists(file) && !validateOnly) File.Delete(file);
            }
        }
    }
}
