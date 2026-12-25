// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Isaaki87
//
// IronUpdater: updates from GitHub Releases for any port. It knows nothing of the game: what belongs to the product is in
// product.json, embedded when it is compiled, so neither the official repository nor the keys can be changed by editing a file.
//
// Order of trust: the signature of update.json is checked before anything in it is used; the package must have the size and the
// SHA-256 that update.json gives; the manifest inside the package must have the SHA-256 that update.json gives; every file must
// be in that manifest with its size and SHA-256. What comes from GitHub without a signature (names, notes, sums) proves nothing.
// Grown from the IronUpdater of Tekken Tag Tournament Native Recomp (MIT). C# 5, .NET Framework 4.8.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace IronUpdater {

// Key names the text the user sees (Texts.cs); the message goes to the log.
public class UpdateException : Exception {
    public readonly string Key;
    public UpdateException(string key, string message, Exception inner = null) : base(message, inner) { Key = key; }
}

public sealed class SemVersion : IComparable<SemVersion> {
    static readonly Regex Shape = new Regex(@"^v?(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z",
                                            RegexOptions.CultureInvariant);
    readonly int[] n;
    public readonly string Pre, Text;

    SemVersion(int[] n, string pre) { this.n = n; Pre = pre; Text = n[0] + "." + n[1] + "." + n[2] + (pre == "" ? "" : "-" + pre); }

    static bool Number(string s) { return s.All(c => c >= '0' && c <= '9'); }

    public static bool TryParse(string text, out SemVersion v) {
        v = null;
        var m = Shape.Match(text ?? "");
        if (!m.Success) return false;
        var pre = m.Groups[4].Value;
        if (pre.Split('.').Any(x => x.Length > 1 && x[0] == '0' && Number(x))) return false;
        v = new SemVersion(new[] { int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value) }, pre);
        return true;
    }

    public static SemVersion Parse(string text) {
        SemVersion v;
        if (!TryParse(text, out v)) throw new InvalidDataException("not a version: " + text);
        return v;
    }

    public int CompareTo(SemVersion b) {
        for (int i = 0; i < 3; i++) if (n[i] != b.n[i]) return n[i].CompareTo(b.n[i]);
        if (Pre == b.Pre) return 0;
        if (Pre == "") return 1;  // a release comes after its previews
        if (b.Pre == "") return -1;
        string[] x = Pre.Split('.'), y = b.Pre.Split('.');
        for (int i = 0; i < Math.Min(x.Length, y.Length); i++) {
            bool p = Number(x[i]), q = Number(y[i]);
            int c = p && q ? (x[i].Length != y[i].Length ? x[i].Length.CompareTo(y[i].Length) : string.CompareOrdinal(x[i], y[i]))
                  : p != q ? (p ? -1 : 1) : string.CompareOrdinal(x[i], y[i]);
            if (c != 0) return c;
        }
        return x.Length.CompareTo(y.Length);
    }
}

public static class Json {
    static DataContractJsonSerializer For(Type t) {
        return new DataContractJsonSerializer(t, new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
    }
    // Any unreadable text is one kind of error, with the key the caller gives.
    public static T Read<T>(byte[] data, string key) where T : class {
        try {
            using (var s = new MemoryStream(data)) {
                var v = (T)For(typeof(T)).ReadObject(s);
                if (v != null) return v;
            }
        } catch (SerializationException x) { throw new UpdateException(key, x.Message, x); }
        catch (FormatException x) { throw new UpdateException(key, x.Message, x); }
        catch (System.Xml.XmlException x) { throw new UpdateException(key, x.Message, x); }
        throw new UpdateException(key, "empty");
    }
    public static byte[] Write<T>(T v) {
        using (var s = new MemoryStream()) { For(typeof(T)).WriteObject(s, v); return s.ToArray(); }
    }
}

[DataContract] public class Product {
    [DataMember(Name = "id")] public string Id;
    [DataMember(Name = "name")] public string Name;
    [DataMember(Name = "owner")] public string Owner;
    [DataMember(Name = "repository")] public string Repository;
    [DataMember(Name = "package")] public string Package;       // exact name of the ZIP; {version} is replaced
    [DataMember(Name = "launcher")] public string Launcher;
    [DataMember(Name = "updater")] public string Updater;
    [DataMember(Name = "health")] public string Health;         // the new launcher must answer this order with code 0
    [DataMember(Name = "keys")] public string[] Keys;           // ECDSA P-256 public keys, base64 of X||Y; any of them may sign
    [DataMember(Name = "protected")] public string[] Protected; // names at the top of the installation that belong to the user
    [DataMember(Name = "forbidden")] public string[] Forbidden; // endings that a package cannot bring (contents of the game)
    [DataMember(Name = "never")] public string[] Never;         // files made on the user's computer: a package that brings them is refused
    [DataMember(Name = "max_bytes")] public long MaxBytes;

    public string Api { get { return "https://api.github.com/repos/" + Owner + "/" + Repository + "/releases?per_page=30"; } }

    public static Product Load() {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("product.json"))
        using (var m = new MemoryStream()) { s.CopyTo(m); return Check(Json.Read<Product>(m.ToArray(), "unknown")); }
    }
    public static Product Check(Product p) {
        if (string.IsNullOrEmpty(p.Id) || !Regex.IsMatch(p.Owner ?? "", @"^[A-Za-z0-9][A-Za-z0-9-]{0,38}\z") || !Regex.IsMatch(p.Repository ?? "", @"^[A-Za-z0-9_.-]{1,100}\z") ||
            p.Repository.Trim('.') == "" || !(p.Package ?? "").Contains("{version}") || p.Launcher == null || p.Updater == null || p.Keys == null || p.Protected == null ||
            p.Forbidden == null || p.Never == null || p.MaxBytes <= 0) throw new InvalidDataException("product.json");
        return p;
    }
}

// ---- signature: ECDSA P-256 with SHA-256, by Windows (CNG). The .sig file is the base64 of r||s.
public static class Signature {
    public static bool Valid(byte[] data, string sig, IEnumerable<string> keys) {
        byte[] s;
        try { s = Convert.FromBase64String((sig ?? "").Trim()); } catch (FormatException) { return false; }
        if (s.Length != 64) return false;
        foreach (var k in keys) {
            var xy = Convert.FromBase64String(k);
            if (xy.Length != 64) throw new InvalidDataException("public key");
            var blob = new byte[72];
            Encoding.ASCII.GetBytes("ECS1").CopyTo(blob, 0);  // BCRYPT_ECDSA_PUBLIC_P256_MAGIC
            blob[4] = 32;
            xy.CopyTo(blob, 8);
            using (var key = CngKey.Import(blob, CngKeyBlobFormat.EccPublicBlob))
            using (var e = new ECDsaCng(key))
                if (e.VerifyData(data, s, HashAlgorithmName.SHA256)) return true;
        }
        return false;
    }
}

public static class Sums {
    public static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
    public static string Of(byte[] b) { using (var s = SHA256.Create()) return Hex(s.ComputeHash(b)); }
    public static string Of(string path) {
        using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20))
        using (var s = SHA256.Create()) return Hex(s.ComputeHash(f));
    }
    public static bool IsHash(string h) { return h != null && Regex.IsMatch(h, @"^[0-9a-f]{64}\z"); }
}

// ---- what is signed
[DataContract] public class Made {  // a file made on the user's computer from the user's own disc
    [DataMember(Name = "path")] public string Path;
    [DataMember(Name = "sha256")] public string Sha256;
    [DataMember(Name = "size")] public long Size;
}
[DataContract] public class Recipe {  // the program of the package that makes them: {disc} {work} {out} {cache} are replaced; {cache} stays between updates
    [DataMember(Name = "program")] public string Program;
    [DataMember(Name = "arguments")] public string[] Arguments;
    [DataMember(Name = "space")] public long Space;
    [DataMember(Name = "files")] public Made[] Files;
}
[DataContract] public class UpdateManifest {
    [DataMember(Name = "format")] public int Format;
    [DataMember(Name = "product")] public string Product;
    [DataMember(Name = "version")] public string Version;
    [DataMember(Name = "preview")] public bool Preview;
    [DataMember(Name = "min_from")] public string MinFrom;
    [DataMember(Name = "package")] public string Package;
    [DataMember(Name = "size")] public long Size;
    [DataMember(Name = "sha256")] public string Sha256;
    [DataMember(Name = "manifest")] public string Manifest;     // SHA-256 of manifest.json inside the package
    [DataMember(Name = "build")] public Recipe Build;           // null: the package is complete
    [DataMember(Name = "notes")] public Dictionary<string, string> Notes;

    public string NotesFor(string lang) {
        string t;
        if (Notes == null) return "";
        return Notes.TryGetValue(lang, out t) || Notes.TryGetValue("en", out t) ? t ?? "" : "";
    }
}
[DataContract] public class PackageFile {
    [DataMember(Name = "size")] public long Size;
    [DataMember(Name = "sha256")] public string Sha256;
}
[DataContract] public class PackageManifest {  // manifest.json, inside the package and in the installation
    public const string FileName = "manifest.json";
    [DataMember(Name = "version")] public string Version;
    [DataMember(Name = "private")] public bool Private;
    [DataMember(Name = "files")] public Dictionary<string, PackageFile> Files;
}

// ---- what GitHub answers
[DataContract] public class Asset {
    [DataMember(Name = "name")] public string Name;
    [DataMember(Name = "size")] public long Size;
    [DataMember(Name = "browser_download_url")] public string Url;
}
[DataContract] public class Release {
    [DataMember(Name = "tag_name")] public string Tag;
    [DataMember(Name = "draft")] public bool Draft;
    [DataMember(Name = "prerelease")] public bool Prerelease;
    [DataMember(Name = "assets")] public Asset[] Assets;
}
public class Offer { public SemVersion Version; public UpdateManifest Manifest; public string Url; }
public class CheckResult {
    public Offer Offer;                 // null: nothing to install
    public string Refused, Why;         // a newer version that cannot be installed, and the key of the reason
}

public static class Net {
    // Only the API and the downloads of the official repository; GitHub's redirections, only to its own storage.
    public static bool Allowed(Product p, Uri u, bool redirect) {
        if (u.Scheme != "https" || !u.IsDefaultPort || u.UserInfo != "") return false;
        var repo = "/" + p.Owner + "/" + p.Repository + "/releases";
        if (u.Host == "api.github.com") return u.AbsolutePath.Equals("/repos" + repo, StringComparison.OrdinalIgnoreCase);
        if (u.Host == "github.com") return u.AbsolutePath.StartsWith(repo + "/download/", StringComparison.OrdinalIgnoreCase) && !u.AbsolutePath.Contains("..") && u.AbsolutePath.IndexOf('%') < 0;
        return redirect && u.Host.EndsWith(".githubusercontent.com", StringComparison.Ordinal);
    }

    static Uri Real(Uri u) {
#if IRONUPDATER_TEST
        var root = Environment.GetEnvironmentVariable("IRONUPDATER_TEST_ROOT");  // the server of the tests; not in the real program
        if (!string.IsNullOrEmpty(root)) return new Uri(root + "/" + u.Host + u.PathAndQuery);
#endif
        return u;
    }

    static HttpWebResponse Open(Product p, string url, long from, CancellationToken ct, out HttpWebRequest used) {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288;  // TLS 1.2 and 1.3
        Uri u;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u)) throw new UpdateException("server", "bad address");
        for (int hop = 0; hop < 5; hop++) {
            ct.ThrowIfCancellationRequested();
            if (!Allowed(p, u, hop > 0)) throw new UpdateException("notOfficial", "address outside the official repository: " + u.Host);
            var q = (HttpWebRequest)WebRequest.Create(Real(u));
            q.UserAgent = "IronUpdater/2.0";
            q.AllowAutoRedirect = false;
            q.Timeout = 15000;
            q.ReadWriteTimeout = 20000;
            if (u.Host == "api.github.com") q.Accept = "application/vnd.github+json";
            if (from > 0) q.AddRange(from);
            HttpWebResponse r;
            using (ct.Register(q.Abort)) r = (HttpWebResponse)q.GetResponse();
            int code = (int)r.StatusCode;
            if (code == 200 || code == 206) { used = q; return r; }
            var to = r.Headers["Location"];
            r.Close();
            if (code < 300 || code > 399 || string.IsNullOrEmpty(to)) throw new UpdateException("server", "HTTP " + code);
            u = new Uri(u, to);
        }
        throw new UpdateException("server", "too many redirections");
    }

    static UpdateException Explain(Exception x, CancellationToken ct) {
        var known = x as UpdateException;
        if (known != null) return known;
        if (ct.IsCancellationRequested) return new UpdateException("canceled", "canceled");
        var w = x as WebException;
        if (w != null && w.Response != null) {
            int c = (int)((HttpWebResponse)w.Response).StatusCode;
            return new UpdateException(c == 403 || c == 429 ? "limited" : "server", "HTTP " + c, x);
        }
        return new UpdateException("offline", x.Message, x);
    }

    // The answer goes to `to` from its present end. Never more than `max` bytes; `size`, when known, is met exactly.
    public static void Get(Product p, string url, Stream to, long max, long size, Action<long> progress, CancellationToken ct) {
        try {
            HttpWebRequest q;
            using (var r = Open(p, url, to.Length, ct, out q))
            using (ct.Register(q.Abort))
            using (var s = r.GetResponseStream()) {
                if (to.Length > 0 && (r.StatusCode != HttpStatusCode.PartialContent || !(r.Headers["Content-Range"] ?? "").StartsWith("bytes " + to.Length + "-", StringComparison.Ordinal)))
                    to.SetLength(0);  // everything again
                to.Position = to.Length;
                long n = to.Length, expect = size >= 0 ? size : r.ContentLength;
                var b = new byte[1 << 16];
                int k;
                while ((k = s.Read(b, 0, b.Length)) > 0) {
                    ct.ThrowIfCancellationRequested();
                    n += k;
                    if (n > max || size >= 0 && n > size) throw new UpdateException("badPackage", "more data than announced");
                    try { to.Write(b, 0, k); } catch (IOException x) { throw new UpdateException("noSpace", x.Message, x); }
                    if (progress != null) progress(n);
                }
                if (expect >= 0 && n != expect) throw new UpdateException("interrupted", "received " + n + " of " + expect);
            }
        } catch (WebException x) { throw Explain(x, ct); }
        catch (IOException x) { throw Explain(x, ct); }
        catch (OperationCanceledException x) { throw Explain(x, ct); }
        catch (ObjectDisposedException x) { throw Explain(x, ct); }
    }

    public static byte[] Bytes(Product p, string url, long max, CancellationToken ct) {
        using (var m = new MemoryStream()) { Get(p, url, m, max, -1, null, ct); return m.ToArray(); }
    }
}

public static class Catalog {
    public const string ManifestName = "update.json", SignatureName = "update.json.sig";

    static Asset Find(Product p, Release r, string name) {
        var all = (r.Assets ?? new Asset[0]).Where(a => a != null && a.Name == name).ToArray();
        Uri u;
        return all.Length == 1 && Uri.TryCreate(all[0].Url, UriKind.Absolute, out u) && Net.Allowed(p, u, false) &&
               u.AbsolutePath.EndsWith("/releases/download/" + r.Tag + "/" + name, StringComparison.Ordinal) ? all[0] : null;
    }

    // The newest version above the installed one whose signed description is right.
    public static CheckResult Check(Product p, SemVersion installed, bool preview, CancellationToken ct) {
        var result = new CheckResult();
        var list = new List<KeyValuePair<SemVersion, Release>>();
        foreach (var r in Json.Read<Release[]>(Net.Bytes(p, p.Api, 8 << 20, ct), "server")) {
            SemVersion v;
            if (r == null || r.Draft || !SemVersion.TryParse(r.Tag, out v) || v.CompareTo(installed) <= 0) continue;
            if (!preview && (r.Prerelease || v.Pre != "")) continue;
            list.Add(new KeyValuePair<SemVersion, Release>(v, r));
        }
        foreach (var c in list.OrderByDescending(x => x.Key).Take(5)) {
            string why;
            try {
                var offer = Read(p, c.Key, c.Value, installed, preview, ct, out why);
                if (offer != null) { result.Offer = offer; return result; }
            } catch (UpdateException x) {
                if (x.Key == "canceled" || x.Key == "offline" || x.Key == "limited" || x.Key == "interrupted") throw;
                why = x.Key;
            }
            if (why != null && result.Refused == null) { result.Refused = c.Key.Text; result.Why = why; }
        }
        return result;
    }

    static Offer Read(Product p, SemVersion v, Release r, SemVersion installed, bool preview, CancellationToken ct, out string why) {
        why = null;
        var name = p.Package.Replace("{version}", v.Text);
        Asset zip = Find(p, r, name), man = Find(p, r, ManifestName), sig = Find(p, r, SignatureName);
        if (man == null || sig == null) { why = "unsigned"; return null; }
        var data = Net.Bytes(p, man.Url, 1 << 20, ct);
        var text = Encoding.ASCII.GetString(Net.Bytes(p, sig.Url, 4096, ct));
        var m = Verify(p, data, text);
        if (m.Version != v.Text || m.Package != name) throw new UpdateException("badSignature", "signed for " + m.Version + ", published as " + v.Text);
        if (m.Preview && !preview) return null;  // the signed word counts, whatever the release page says
        if (zip == null || zip.Size != m.Size) { why = "badPackage"; return null; }
        SemVersion min;
        if (!string.IsNullOrEmpty(m.MinFrom) && (!SemVersion.TryParse(m.MinFrom, out min) || installed.CompareTo(min) < 0)) { why = "tooOld"; return null; }
        return new Offer { Version = v, Manifest = m, Url = zip.Url };
    }

    // Nothing of update.json is read before its signature is known to be good.
    public static UpdateManifest Verify(Product p, byte[] data, string sig) {
        if (!Signature.Valid(data, sig, p.Keys)) throw new UpdateException("badSignature", "the signature of update.json is not valid");
        var m = Json.Read<UpdateManifest>(data, "badSignature");
        if (m.Format != 1) throw new UpdateException("tooNew", "update.json format " + m.Format);
        if (m.Product != p.Id) throw new UpdateException("badSignature", "signed for another product: " + m.Product);
        if (!Sums.IsHash(m.Sha256) || !Sums.IsHash(m.Manifest) || m.Size <= 0 || m.Size > p.MaxBytes) throw new UpdateException("badPackage", "incomplete update.json");
        if (m.Build != null && (string.IsNullOrEmpty(m.Build.Program) || m.Build.Arguments == null || m.Build.Files == null || m.Build.Files.Length == 0 ||
                                m.Build.Files.Any(f => f == null || !Sums.IsHash(f.Sha256) || f.Size <= 0))) throw new UpdateException("badPackage", "incomplete build in update.json");
        return m;
    }
}

[DataContract] public class Change {
    [DataMember] public string Path;
    [DataMember] public string Old;     // null: the file did not exist
    [DataMember] public string New;     // null: the file goes away
}
[DataContract] public class Journal {
    public const string Installing = "installing", Committed = "committed";
    [DataMember] public string State, From, To;
    [DataMember] public Change[] Changes;
}

// All the work is in <installation>\.ironupdater, on the same disk: putting a file in place is one rename.
public sealed class Installation {
    public const string WorkName = ".ironupdater";
    public readonly Product P;
    public readonly string Root, Work, Staging, Old, Previous, JournalPath, PreviousPath, FailedPath;

    public Installation(Product p, string root) {
        P = p;
        Root = Path.GetFullPath(root).TrimEnd('\\');
        if (Root.Length < 4) throw new UpdateException("noTarget", "the root of a disk");
        Work = Path.Combine(Root, WorkName);
        Staging = Path.Combine(Work, "new");
        Old = Path.Combine(Work, "old");
        Previous = Path.Combine(Work, "previous");
        JournalPath = Path.Combine(Work, "journal.json");
        PreviousPath = Path.Combine(Work, "previous.json");
        FailedPath = Path.Combine(Work, "failed.txt");
    }

    string At(string rel) { return Path.Combine(Root, rel.Replace('/', '\\')); }
    static string In(string folder, string rel) { return Path.Combine(folder, rel.Replace('/', '\\')); }

    static void Step(string at) {
#if IRONUPDATER_TEST
        // die: the program ends there, as in a power cut. throw: an error there. wait: time for a test to do something.
        var t = Environment.GetEnvironmentVariable("IRONUPDATER_TEST_AT");
        if (t == null) return;
        var log = Environment.GetEnvironmentVariable("IRONUPDATER_TEST_STEPS");
        if (log != null) File.AppendAllText(log, at + "\n");
        if (t == "die " + at) { Process.GetCurrentProcess().Kill(); Thread.Sleep(Timeout.Infinite); }
        if (t == "throw " + at) throw new IOException("test failure");
        if (t == "wait " + at) Thread.Sleep(6000);
#endif
    }

    public void Log(string s) {
        try {
            Directory.CreateDirectory(Work);
            var f = Path.Combine(Work, "ironupdater.log");
            if (File.Exists(f) && new FileInfo(f).Length > 262144) File.Delete(f);
            File.AppendAllText(f, DateTime.UtcNow.ToString("o") + " " + s + Environment.NewLine);
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    public SemVersion Installed() {
        SemVersion v;
        var f = At(PackageManifest.FileName);
        if (File.Exists(At(P.Launcher))) {
            if (File.Exists(f) && new FileInfo(f).Length < 4 << 20)
                try { if (SemVersion.TryParse(Json.Read<PackageManifest>(File.ReadAllBytes(f), "noTarget").Version, out v)) return v; } catch (UpdateException) { }
            var i = FileVersionInfo.GetVersionInfo(At(P.Launcher));
            if (SemVersion.TryParse(i.FileMajorPart + "." + i.FileMinorPart + "." + i.FileBuildPart, out v)) return v;
        }
        throw new UpdateException("noTarget", "no installation in " + Root);
    }

    // ---- one updater for each installation
    public string MutexName { get { return @"Local\IronUpdater-" + Sums.Of(Encoding.UTF8.GetBytes(Root.ToLowerInvariant())).Substring(0, 24); } }
    public bool Busy() {
        Mutex m;
        if (!Mutex.TryOpenExisting(MutexName, out m)) return false;
        m.Dispose();
        return true;
    }
    public bool Pending { get { return File.Exists(JournalPath); } }

    // Programs of this installation that are open (the game included), without the updater's own copy.
    public string[] Running() {
        var r = new List<string>();
        int me = Process.GetCurrentProcess().Id;
        foreach (var p in Process.GetProcesses())
            using (p) {
                if (p.Id == me) continue;
                var name = new StringBuilder(1024);
                int n = name.Capacity;
                var h = OpenProcess(0x1000, false, p.Id);  // PROCESS_QUERY_LIMITED_INFORMATION
                if (h == IntPtr.Zero) continue;
                bool ok = QueryFullProcessImageName(h, 0, name, ref n);
                CloseHandle(h);
                var f = name.ToString();
                if (ok && f.StartsWith(Root + "\\", StringComparison.OrdinalIgnoreCase) && !f.StartsWith(Work + "\\", StringComparison.OrdinalIgnoreCase)) r.Add(Path.GetFileName(f));
            }
        return r.ToArray();
    }
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")] static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder name, ref int size);

    void NotRunning() {
        var run = Running();
        if (run.Length > 0) throw new UpdateException("inUse", string.Join(", ", run));
    }

    // ---- paths
    static readonly Regex Device = new Regex(@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[0-9¹²³]|LPT[0-9¹²³])(\..*)?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static UpdateException Bad(string rel) { return new UpdateException("badPackage", "path not allowed: " + rel); }

    public void CheckPath(string rel) {
        if (string.IsNullOrEmpty(rel) || rel.Length > 180) throw Bad(rel);
        foreach (var s in rel.Split('/'))
            if (s == "" || s == "." || s == ".." || s.EndsWith(".") || s.EndsWith(" ") || s.StartsWith(" ") || s.Any(c => c < 32 || "<>:\"|?*\\".IndexOf(c) >= 0) ||
                Device.IsMatch(s) || Regex.IsMatch(s, @"~\d")) throw Bad(rel);
        var top = rel.Split('/')[0];
        if (top.Equals(WorkName, StringComparison.OrdinalIgnoreCase) || P.Protected.Any(x => x.Equals(top, StringComparison.OrdinalIgnoreCase))) throw Bad(rel);
        if (P.Forbidden.Any(x => rel.EndsWith(x, StringComparison.OrdinalIgnoreCase))) throw Bad(rel);
        if (!Path.GetFullPath(At(rel)).StartsWith(Root + "\\", StringComparison.OrdinalIgnoreCase)) throw Bad(rel);
    }

    // A link inside the installation could take a write somewhere else.
    void NoLinks(string rel) {
        for (var p = At(rel); p != null && p.Length > Root.Length; p = Path.GetDirectoryName(p))
            if ((File.Exists(p) || Directory.Exists(p)) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0) throw new UpdateException("links", "link inside the installation: " + rel);
    }

    // The folder can be written and the disk has room.
    public void Prepare(long need) {
        try {
            Directory.CreateDirectory(Work);
            if ((File.GetAttributes(Work) & FileAttributes.ReparsePoint) != 0) throw new UpdateException("links", "the work folder is a link");
            new DirectoryInfo(Work).Attributes |= FileAttributes.Hidden;
            var t = Path.Combine(Root, WorkName + ".test");
            File.WriteAllText(t, "");
            File.Delete(t);
        } catch (UnauthorizedAccessException x) { throw new UpdateException("noWrite", x.Message, x); }
        catch (IOException x) { throw new UpdateException("noWrite", x.Message, x); }
        long free;
        try { free = new DriveInfo(Path.GetPathRoot(Root)).AvailableFreeSpace; } catch (ArgumentException) { return; }  // a network folder: not known
#if IRONUPDATER_TEST
        var fake = Environment.GetEnvironmentVariable("IRONUPDATER_TEST_FREE");
        if (fake != null) free = long.Parse(fake);
#endif
        if (free < need + (64L << 20)) throw new UpdateException("noSpace", "free " + free + ", needed " + need);
    }

    // ---- download: goes on from where an earlier attempt stopped; what does not match the signed SHA-256 is thrown away
    public string Download(Offer o, Action<double> progress, CancellationToken ct) {
        var m = o.Manifest;
        Prepare(m.Size * 5);
        var dir = Path.Combine(Work, "download");
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir)) if (!Path.GetFileName(f).StartsWith(m.Sha256, StringComparison.Ordinal)) File.Delete(f);
        string zip = Path.Combine(dir, m.Sha256 + ".zip"), part = zip + ".part";
        if (File.Exists(zip) && Sums.Of(zip) == m.Sha256) return zip;
        for (int attempt = 0; ; attempt++) {
            bool resumed;
            try {
                using (var f = new FileStream(part, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1 << 16)) {
                    if (f.Length >= m.Size) f.SetLength(0);
                    resumed = f.Length > 0;
                    Net.Get(P, o.Url, f, P.MaxBytes, m.Size, n => progress((double)n / m.Size), ct);
                    f.Flush(true);
                }
            } catch (UpdateException x) {
                if (x.Key != "interrupted" && x.Key != "offline" || attempt == 2) throw;
                Log("download stopped (" + x.Message + "), going on");
                if (ct.WaitHandle.WaitOne(1000)) throw new UpdateException("canceled", "canceled");
                continue;
            } catch (IOException x) { throw new UpdateException("noSpace", x.Message, x); }
            if (Sums.Of(part) == m.Sha256) break;
            File.Delete(part);
            if (!resumed || attempt == 2) throw new UpdateException("badPackage", "the SHA-256 is not the signed one");
        }
        File.Delete(zip);
        File.Move(part, zip);
        return zip;
    }

    // ---- check and unpack into .ironupdater\new. The installation is not touched. Returns path -> SHA-256.
    public Dictionary<string, string> Unpack(string zip, UpdateManifest m, Action<double> progress, CancellationToken ct) {
        Wipe(Staging);
        try {
            if (new FileInfo(zip).Length != m.Size || Sums.Of(zip) != m.Sha256) throw new UpdateException("badPackage", "the SHA-256 is not the signed one");
            using (var z = ZipFile.OpenRead(zip)) {
                if (z.Entries.Count > 5000) throw new UpdateException("badPackage", "too many entries");
                var marks = z.Entries.Where(e => e.Name == PackageManifest.FileName && e.FullName.Split('/').Length <= 2).ToArray();
                if (marks.Length != 1 || marks[0].Length > 4 << 20) throw new UpdateException("badPackage", "no " + PackageManifest.FileName);
                byte[] text;
                using (var s = marks[0].Open()) using (var b = new MemoryStream()) { s.CopyTo(b); text = b.ToArray(); }
                if (Sums.Of(text) != m.Manifest) throw new UpdateException("badPackage", PackageManifest.FileName + " is not the signed one");
                var list = Json.Read<PackageManifest>(text, "badPackage");
                if (list.Version != m.Version || list.Files == null) throw new UpdateException("badPackage", "the package says version " + list.Version);
                if (list.Private) throw new UpdateException("badPackage", "a private package is not an update");

                var prefix = marks[0].FullName.Substring(0, marks[0].FullName.Length - PackageManifest.FileName.Length);
                var files = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
                var never = P.Never.Concat(m.Build == null ? new string[0] : m.Build.Files.Select(f => f.Path)).ToArray();
                long total = 0;
                foreach (var e in z.Entries) {
                    if (!e.FullName.StartsWith(prefix, StringComparison.Ordinal)) throw Bad(e.FullName);
                    var rel = e.FullName.Substring(prefix.Length);
                    if (((e.ExternalAttributes >> 16) & 0xF000) == 0xA000) throw Bad(rel + " (link)");
                    if (rel == "" || rel.EndsWith("/")) { if (rel != "") CheckPath(rel.TrimEnd('/')); if (e.Length != 0) throw Bad(rel); continue; }
                    CheckPath(rel);
                    if (never.Contains(rel, StringComparer.OrdinalIgnoreCase)) throw new UpdateException("badPackage", "it brings a file that is only made on the user's computer: " + rel);
                    PackageFile want;
                    if (rel != PackageManifest.FileName && (!list.Files.TryGetValue(rel, out want) || want == null || want.Size != e.Length)) throw new UpdateException("badPackage", "file not in the manifest: " + rel);
                    if (files.ContainsKey(rel)) throw Bad(rel + " (twice)");
                    files.Add(rel, e);
                    total += e.Length;
                    if (total > P.MaxBytes * 4) throw new UpdateException("badPackage", "too large");
                }
                foreach (var f in list.Files.Keys) if (!files.ContainsKey(f)) throw new UpdateException("badPackage", "missing " + f);
                foreach (var f in new[] { P.Launcher, P.Updater }) if (!files.ContainsKey(f)) throw new UpdateException("badPackage", "missing " + f);
                foreach (var a in files.Keys) for (int i = a.LastIndexOf('/'); i > 0; i = a.LastIndexOf('/', i - 1)) if (files.ContainsKey(a.Substring(0, i))) throw Bad(a);
                Prepare(total * 2);

                var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var buffer = new byte[1 << 17];
                long done = 0;
                foreach (var f in files) {
                    ct.ThrowIfCancellationRequested();
                    var to = In(Staging, f.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    using (var i = f.Value.Open())
                    using (var o = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (var s = SHA256.Create()) {
                        long n = 0;
                        int k;
                        while ((k = i.Read(buffer, 0, buffer.Length)) > 0) {
                            n += k;
                            if (n > f.Value.Length) throw new UpdateException("badPackage", "entry larger than declared: " + f.Key);
                            s.TransformBlock(buffer, 0, k, null, 0);
                            o.Write(buffer, 0, k);
                            done += k;
                            progress(total == 0 ? 1 : (double)done / total);
                        }
                        s.TransformFinalBlock(buffer, 0, 0);
                        o.Flush(true);
                        var h = Sums.Hex(s.Hash);
                        if (h != (f.Key == PackageManifest.FileName ? m.Manifest : list.Files[f.Key].Sha256)) throw new UpdateException("badPackage", "changed file: " + f.Key);
                        hashes.Add(f.Key, h);
                    }
                }
                return hashes;
            }
        } catch (Exception x) {
            Try(() => Wipe(Staging));
            if (x is UpdateException) throw;
            if (x is OperationCanceledException) throw new UpdateException("canceled", "canceled");
            if (x is InvalidDataException || x is NotSupportedException || x is EndOfStreamException || x is ArgumentException) throw new UpdateException("badPackage", x.Message, x);
            if (x is IOException) throw new UpdateException("noSpace", x.Message, x);
            throw;
        }
    }

    // ---- files made on this computer from the user's disc, before the installation is touched. One that the installed version
    // already has, byte for byte, is not made again. The result has to be the signed one.
    public bool NeedsDisc(UpdateManifest m) {
        return m.Build != null && m.Build.Files.Any(f => { CheckPath(f.Path); return !File.Exists(At(f.Path)) || new FileInfo(At(f.Path)).Length != f.Size || Sums.Of(At(f.Path)) != f.Sha256; });
    }

    public void Make(Dictionary<string, string> files, UpdateManifest m, string disc, Action<double> progress, CancellationToken ct) {
        if (m.Build == null) return;
        if (!NeedsDisc(m)) { foreach (var f in m.Build.Files) files[f.Path] = f.Sha256; return; }
        if (string.IsNullOrEmpty(disc) || !File.Exists(disc)) throw new UpdateException("needDisc", "the disc image is needed to make " + m.Build.Files[0].Path);
        if (!files.ContainsKey(m.Build.Program)) throw new UpdateException("badPackage", "missing " + m.Build.Program);
        Prepare(m.Build.Space + m.Build.Files.Sum(f => f.Size) * 2);
        string work = Path.Combine(Work, "build"), result = Path.Combine(Work, "made");
        Wipe(work);
        Wipe(result);
        Directory.CreateDirectory(result);
        try {
            var arguments = string.Join(" ", m.Build.Arguments.Select(a => Quote(a.Replace("{disc}", Path.GetFullPath(disc)).Replace("{work}", work).Replace("{out}", result).Replace("{cache}", Path.Combine(Root, ".ironbuilder")))));
            var info = new ProcessStartInfo(In(Staging, m.Build.Program), arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Staging };
            var log = new StringBuilder();
            using (var job = new Job())
            using (var q = new Process { StartInfo = info }) {
                DataReceivedEventHandler line = (s, e) => {
                    int n;
                    if (e.Data == null) return;
                    var w = e.Data.Split(' ');
                    if (w.Length > 1 && w[0] == "PROGRESS" && int.TryParse(w[1], out n)) progress(n / 100.0);
                    else lock (log) if (log.Length < 20000) log.AppendLine(e.Data);
                };
                q.OutputDataReceived += line;
                q.ErrorDataReceived += line;
                q.Start();
                job.Add(q);
                try { q.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { }
                q.BeginOutputReadLine();
                q.BeginErrorReadLine();
                while (!q.WaitForExit(150)) if (ct.IsCancellationRequested) { job.Kill(); q.WaitForExit(10000); throw new UpdateException("canceled", "canceled"); }
                q.WaitForExit();
                if (q.ExitCode != 0) { Log("the builder said: " + log); throw new UpdateException(q.ExitCode == 3 ? "needDisc" : q.ExitCode == 4 ? "noSpace" : "buildFailed", "the builder ended with code " + q.ExitCode); }  // enum Exit of builder/IronBuilder.cs
            }
            foreach (var f in m.Build.Files) {
                var made = In(result, f.Path);
                if (!File.Exists(made) || Sums.Of(made) != f.Sha256) throw new UpdateException("buildFailed", "the file made is not the signed one: " + f.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(In(Staging, f.Path)));
                File.Move(made, In(Staging, f.Path));
                files[f.Path] = f.Sha256;
            }
        } catch (Win32Exception x) { throw new UpdateException("buildFailed", x.Message, x); }
        finally { Try(() => Wipe(work)); Try(() => Wipe(result)); }
    }

    // ---- installation: either the whole new version or the one before
    public void Install(Dictionary<string, string> files, SemVersion version, Action<double> progress) {
        if (Pending) throw new UpdateException("recoverFirst", "an earlier update is unfinished");
        var from = Installed();
        if (version.CompareTo(from) <= 0) throw new UpdateException("badPackage", version.Text + " is not newer than " + from.Text);
        var plan = new List<Change>();
        foreach (var f in files) {
            CheckPath(f.Key);
            var t = At(f.Key);
            var old = File.Exists(t) ? Sums.Of(t) : null;
            if (old != f.Value) plan.Add(new Change { Path = f.Key, Old = old, New = f.Value });
        }
        // Of the version before, only what it installed itself and nobody has changed goes away.
        var had = At(PackageManifest.FileName);
        if (File.Exists(had)) {
            PackageManifest list = null;
            try { list = Json.Read<PackageManifest>(File.ReadAllBytes(had), "noTarget"); } catch (UpdateException) { }
            if (list != null && list.Files != null)
                foreach (var f in list.Files) {
                    if (files.ContainsKey(f.Key) || f.Value == null) continue;
                    try { CheckPath(f.Key); } catch (UpdateException) { continue; }
                    if (File.Exists(At(f.Key)) && Sums.Of(At(f.Key)) == f.Value.Sha256) plan.Add(new Change { Path = f.Key, Old = f.Value.Sha256 });
                }
        }
        Apply(plan, from.Text, version.Text, progress);
    }

    // The version before the last update, back: the same way, with its copy as the new files.
    public string PreviousVersion() {
        if (Pending || !File.Exists(PreviousPath) || !Directory.Exists(Previous)) return null;
        try {
            var j = Json.Read<Journal>(File.ReadAllBytes(PreviousPath), "noPrevious");
            return j.To == Installed().Text ? j.From : null;
        } catch (UpdateException) { return null; } catch (IOException) { return null; }
    }

    public void RestorePrevious(Action<double> progress) {
        var to = PreviousVersion();
        if (to == null) throw new UpdateException("noPrevious", "there is no copy of an earlier version");
        var j = Json.Read<Journal>(File.ReadAllBytes(PreviousPath), "noPrevious");
        Prepare(new DirectoryInfo(Previous).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) * 2);
        Wipe(Staging);
        Directory.CreateDirectory(Staging);
        var plan = new List<Change>();
        foreach (var c in j.Changes) {
            CheckPath(c.Path);
            var now = File.Exists(At(c.Path)) ? Sums.Of(At(c.Path)) : null;
            if (now == c.Old) continue;
            if (c.Old != null) {
                var kept = In(Previous, c.Path);
                if (!File.Exists(kept) || Sums.Of(kept) != c.Old) throw new UpdateException("noPrevious", "the copy is damaged: " + c.Path);
                Copy(kept, In(Staging, c.Path));
            }
            plan.Add(new Change { Path = c.Path, Old = now, New = c.Old });
        }
        Apply(plan, j.To, j.From, progress);
        Failed = j.To;  // the user left it: it does not come back by itself
    }

    void Apply(List<Change> plan, string from, string to, Action<double> progress) {
        NotRunning();
        // The launcher last, and before it the updater and the manifest: until then a launcher that knows how to undo is there.
        Func<string, int> late = x => x.Equals(P.Launcher, StringComparison.OrdinalIgnoreCase) ? 3 : x.Equals(P.Updater, StringComparison.OrdinalIgnoreCase) ? 2 :
                                      x.Equals(PackageManifest.FileName, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        plan = plan.OrderBy(x => late(x.Path)).ToList();
        long room = 0;
        foreach (var x in plan) {
            NoLinks(x.Path);
            var t = At(x.Path);
            if (Directory.Exists(t)) throw new UpdateException("installFailed", "a folder is in the way: " + x.Path);
            if (x.New != null && Sums.Of(In(Staging, x.Path)) != x.New) throw new UpdateException("badPackage", "changed while waiting: " + x.Path);
            if (x.Old == null) continue;
            room += new FileInfo(t).Length;
            try {
                var a = File.GetAttributes(t);
                if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(t, a & ~FileAttributes.ReadOnly);
                using (new FileStream(t, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            } catch (IOException e) { throw new UpdateException("inUse", x.Path, e); }
            catch (UnauthorizedAccessException e) { throw new UpdateException("noWrite", x.Path, e); }
        }
        Prepare(room);
        Wipe(Old);
        Directory.CreateDirectory(Old);
        var j = new Journal { State = Journal.Installing, From = from, To = to, Changes = plan.ToArray() };
        Save(JournalPath, j);
        Log("installing " + from + " -> " + to + ", " + plan.Count + " files");
        try {
            Step("begin");
            for (int i = 0; i < plan.Count; i++) {
                var x = plan[i];
                if (x.Old != null) Copy(At(x.Path), In(Old, x.Path));  // first the copy: the file itself is never missing
                Step("copied " + x.Path);
                if (x.New == null) File.Delete(At(x.Path));
                else Replace(In(Staging, x.Path), At(x.Path));
                Step("placed " + x.Path);
                progress((i + 1.0) / (plan.Count + 1));
            }
            foreach (var x in plan) if (x.New != null && Sums.Of(At(x.Path)) != x.New) throw new IOException("installed file differs: " + x.Path);
            Step("placed all");
            CheckHealth();
            Step("healthy");
            j.State = Journal.Committed;
            Save(JournalPath, j);
        } catch (Exception x) {
            Log("failed: " + x);
            Recover();
            throw new UpdateException(x.Message.StartsWith("health: ", StringComparison.Ordinal) ? "unhealthy" : "installFailed", x.Message, x);
        }
        Step("committed");
        Finish(j);
        progress(1);
        Log("installed " + to);
    }

    // The new version runs once, without a window, before it is accepted.
    void CheckHealth() {
        if (string.IsNullOrEmpty(P.Health)) return;
        try {
            using (var p = Process.Start(new ProcessStartInfo(At(P.Launcher), P.Health) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Root })) {
                if (!p.WaitForExit(HealthTime)) {
                    try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { }
                    throw new IOException("health: the new version does not answer");
                }
                if (p.ExitCode != 0) throw new IOException("health: the new version answers " + p.ExitCode);
            }
        } catch (Win32Exception x) { throw new IOException("health: " + x.Message, x); }
    }
#if IRONUPDATER_TEST
    const int HealthTime = 8000;
#else
    const int HealthTime = 60000;
#endif

    static void Save(string path, Journal j) {
        var t = path + ".tmp";
        using (var f = new FileStream(t, FileMode.Create, FileAccess.Write, FileShare.None)) {
            var b = Json.Write(j);
            f.Write(b, 0, b.Length);
            f.Flush(true);
        }
        Replace(t, path);
    }

    // Undoes an installation that stopped half-way, or ends one that was already accepted. It may be repeated. Returns the version
    // that stays, or null when there was nothing to do.
    public string Recover() {
        if (!Pending) return null;
        var j = Json.Read<Journal>(File.ReadAllBytes(JournalPath), "recoverFailed");
        if (j.State == Journal.Committed) { Finish(j); return j.To; }
        NotRunning();
        try {
            foreach (var x in j.Changes.Reverse()) {
                CheckPath(x.Path);
                NoLinks(x.Path);
                string t = At(x.Path), b = In(Old, x.Path);
                Step("undo " + x.Path);
                if (x.Old != null) {
                    if (File.Exists(t) && Sums.Of(t) == x.Old) continue;  // never changed, whatever its copy is
                    if (!File.Exists(b) || Sums.Of(b) != x.Old) throw new IOException("no good copy of " + x.Path);
                    Again(() => { var c = b + ".back"; Copy(b, c); Replace(c, t); });
                } else if (File.Exists(t) && Sums.Of(t) == x.New) {
                    Again(() => File.Delete(t));
                    for (var d = Path.GetDirectoryName(t); d.Length > Root.Length && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) Directory.Delete(d);
                }
            }
        } catch (Exception x) {
            Log("recovery failed: " + x);
            throw new UpdateException("recoverFailed", x.Message, x);
        }
        File.Delete(JournalPath);
        Try(() => Wipe(Old));
        Try(() => Wipe(Staging));
        Log("restored " + j.From);
        return j.From;
    }

    // An accepted installation: the replaced files become the copy of the version before.
    void Finish(Journal j) {
        if (Directory.Exists(Old)) {
            File.Delete(PreviousPath);
            Wipe(Previous);
            Again(() => Directory.Move(Old, Previous));
        }
        Step("kept");
        Save(PreviousPath, j);
        File.Delete(JournalPath);
        foreach (var x in j.Changes.Where(x => x.New == null))
            for (var d = Path.GetDirectoryName(At(x.Path)); d.Length > Root.Length && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) { var e = d; Try(() => Directory.Delete(e)); }
        Clean();
    }

    // Its own temporary files. The program that is running cannot delete itself: the launcher does it the next time.
    public void Clean() {
        if (Pending || !Directory.Exists(Work)) return;
        foreach (var d in new[] { Staging, Old, "download", "build", "made", "run" }) { var e = Path.Combine(Work, d); Try(() => Wipe(e)); }
    }

    // A version that could not be installed is not tried again by itself.
    public string Failed {
        get { try { return File.Exists(FailedPath) ? File.ReadAllText(FailedPath).Trim() : ""; } catch (IOException) { return ""; } }
        set { Try(() => { Directory.CreateDirectory(Work); File.WriteAllText(FailedPath, value); }); }
    }

    // ---- files
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileExW(string from, string to, uint flags);
    static void Replace(string from, string to) {  // one rename over the old file: at every moment one of the two is there
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        for (int i = 0; ; i++) {
            if (MoveFileExW(from, to, 1 | 8)) return;  // REPLACE_EXISTING, WRITE_THROUGH
            int e = Marshal.GetLastWin32Error();
            if (e != 5 && e != 32 || i == 12) throw new IOException("cannot replace " + Path.GetFileName(to) + ": " + new Win32Exception(e).Message);
            Thread.Sleep(250);  // an antivirus lets the file go soon
        }
    }
    static void Copy(string from, string to) {
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        using (var i = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var o = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None)) { i.CopyTo(o, 1 << 20); o.Flush(true); }
    }
    static void Again(Action a) {
        for (int i = 0; ; i++) {
            try { a(); return; } catch (IOException) { if (i == 12) throw; } catch (UnauthorizedAccessException) { if (i == 12) throw; }
            Thread.Sleep(250);
        }
    }
    static void Try(Action a) { try { a(); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    static void Wipe(string d) { if (Directory.Exists(d)) Directory.Delete(d, true); }

    public static string Quote(string s) {
        if (s != "" && !s.Any(c => c == ' ' || c == '\t' || c == '"')) return s;
        var b = new StringBuilder("\"");
        int n = 0;
        foreach (var c in s) {
            if (c == '\\') { n++; continue; }
            b.Append('\\', c == '"' ? n * 2 + 1 : n);
            n = 0;
            b.Append(c);
        }
        return b.Append('\\', n * 2).Append('"').ToString();
    }

    // The builder and what it starts end together.
    sealed class Job : IDisposable {
        [StructLayout(LayoutKind.Sequential)] struct Basic { public long a, b; public uint flags; public UIntPtr c, d; public uint e; public UIntPtr f; public uint g, h; }
        [StructLayout(LayoutKind.Sequential)] struct Extended { public Basic basic; public ulong r1, r2, r3, r4, r5, r6; public UIntPtr m1, m2, m3, m4; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string n);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr j, int c, ref Extended i, uint n);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
        [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr j, uint c);
        readonly IntPtr h = CreateJobObject(IntPtr.Zero, null);
        public Job() {
            var x = new Extended();
            x.basic.flags = 0x2000;  // KILL_ON_JOB_CLOSE
            SetInformationJobObject(h, 9, ref x, (uint)Marshal.SizeOf(typeof(Extended)));
        }
        public void Add(Process p) { AssignProcessToJobObject(h, p.Handle); }
        public void Kill() { TerminateJobObject(h, 1); }
        public void Dispose() { CloseHandle(h); }
    }
}
}
