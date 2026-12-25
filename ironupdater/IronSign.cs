// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Isaaki87
//
// The maintainer's signing tool. Not distributed with the port.
//   IronSign keygen <key file>             a new ECDSA P-256 key, kept under a passphrase; prints the public key for product.json
//   IronSign public <key file>             prints the public key
//   IronSign sign <key file> <file>        writes <file>.sig
//   IronSign verify <public key> <file>    checks <file>.sig
// The passphrase is typed (never an argument); IRONSIGN_PASSPHRASE is for keys of the tests.
// Key file: "ironsign-key 1", salt, AES-256-CBC(PBKDF2-SHA256 of the passphrase, 600000 rounds) and HMAC-SHA256, in base64.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

static class IronSign {
    const string Head = "ironsign-key 1";
    const int Rounds = 600000;

    static int Main(string[] a) {
        try {
            if (a.Length == 2 && a[0] == "keygen") { Keygen(a[1]); return 0; }
            if (a.Length == 2 && a[0] == "public") { using (var k = Open(a[1])) Console.WriteLine(Public(k)); return 0; }
            if (a.Length == 3 && a[0] == "sign") {
                using (var k = Open(a[1])) using (var e = new ECDsaCng(k)) {
                    var data = File.ReadAllBytes(a[2]);
                    var sig = Convert.ToBase64String(e.SignData(data, HashAlgorithmName.SHA256));
                    if (!IronUpdater.Signature.Valid(data, sig, new[] { Public(k) })) throw new CryptographicException("the signature does not verify");
                    File.WriteAllText(a[2] + ".sig", sig + "\n");
                }
                return 0;
            }
            if (a.Length == 3 && a[0] == "verify") {
                bool ok = IronUpdater.Signature.Valid(File.ReadAllBytes(a[2]), File.ReadAllText(a[2] + ".sig"), new[] { a[1] });
                Console.WriteLine(ok ? "valid" : "NOT VALID");
                return ok ? 0 : 1;
            }
            Console.Error.WriteLine("IronSign keygen|public <key file> | sign <key file> <file> | verify <public key> <file>");
            return 2;
        } catch (Exception x) { Console.Error.WriteLine("IronSign: " + x.Message); return 1; }
    }

    static string Public(CngKey k) { return Convert.ToBase64String(k.Export(CngKeyBlobFormat.EccPublicBlob).Skip(8).ToArray()); }

    static void Keygen(string file) {
        if (File.Exists(file)) throw new IOException("the file exists: " + file);  // a key is never overwritten
        var p = Passphrase("New passphrase: ");
        if (p.Length < 12) throw new ArgumentException("at least 12 characters");
        if (Passphrase("Again: ") != p) throw new ArgumentException("they are not the same");
        using (var k = CngKey.Create(CngAlgorithm.ECDsaP256, null, new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.AllowPlaintextExport })) {
            var salt = new byte[32];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(salt);
            byte[] enc, mac, iv;
            using (var d = new Rfc2898DeriveBytes(p, salt, Rounds, HashAlgorithmName.SHA256))
            using (var aes = Aes.Create()) {
                aes.Key = d.GetBytes(32);
                var macKey = d.GetBytes(32);
                iv = aes.IV;
                var plain = k.Export(CngKeyBlobFormat.EccPrivateBlob);
                using (var t = aes.CreateEncryptor()) enc = t.TransformFinalBlock(plain, 0, plain.Length);
                Array.Clear(plain, 0, plain.Length);
                using (var h = new HMACSHA256(macKey)) mac = h.ComputeHash(iv.Concat(enc).ToArray());
            }
            using (var f = new FileStream(file, FileMode.CreateNew)) using (var w = new StreamWriter(f, Encoding.ASCII))
                w.Write(string.Join("\n", new[] { Head }.Concat(new[] { salt, iv, enc, mac }.Select(Convert.ToBase64String))) + "\n");
            Console.WriteLine(Public(k));
        }
        using (Open(file, p)) { }
        Console.Error.WriteLine("Keep a copy of the key file and of the passphrase in two places. Without them no update can be signed for the launchers already installed.");
    }

    static CngKey Open(string file, string p = null) {
        var l = File.ReadAllText(file).Split('\n');
        if (l.Length < 5 || l[0] != Head) throw new InvalidDataException("not a key file");
        var b = l.Skip(1).Take(4).Select(Convert.FromBase64String).ToArray();
        using (var d = new Rfc2898DeriveBytes(p ?? Passphrase("Passphrase: "), b[0], Rounds, HashAlgorithmName.SHA256))
        using (var aes = Aes.Create()) {
            aes.Key = d.GetBytes(32);
            using (var h = new HMACSHA256(d.GetBytes(32))) if (!h.ComputeHash(b[1].Concat(b[2]).ToArray()).SequenceEqual(b[3])) throw new CryptographicException("wrong passphrase or damaged key file");
            aes.IV = b[1];
            using (var t = aes.CreateDecryptor()) return CngKey.Import(t.TransformFinalBlock(b[2], 0, b[2].Length), CngKeyBlobFormat.EccPrivateBlob);
        }
    }

    static string Passphrase(string ask) {
        var env = Environment.GetEnvironmentVariable("IRONSIGN_PASSPHRASE");
        if (env != null) return env;
        Console.Error.Write(ask);
        var s = new StringBuilder();
        for (;;) {
            var k = Console.ReadKey(true);
            if (k.Key == ConsoleKey.Enter) break;
            if (k.Key == ConsoleKey.Backspace) { if (s.Length > 0) s.Length--; } else if (k.KeyChar != 0) s.Append(k.KeyChar);
        }
        Console.Error.WriteLine();
        return s.ToString();
    }
}
