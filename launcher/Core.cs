// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Tekken 4 Native Recomp launcher: services (no user interface). Architecture after the Tekken Tag Native
// Recomp launcher (MIT part): settings as versioned JSON written atomically, a bounded ISO9660 reader that
// checks the disc against its known identity, only the boot executable extracted, the engine started with
// its output in log files (no pipes to drain), automatic logs. C# 5 for the csc of the .NET Framework 4.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace T4Launcher {

public static class Product {
    public const string Version = "0.2.0";
    public const string Name = "Tekken 4 Native Recomp";
}

// The only supported disc (games/tekken4/iso.lock.json): hashes and sizes, no game data.
public static class DiscIdentity {
    public const long Size = 4476272640L;
    public const string Sha256 = "826121dcb5a85a8f085c267bcd385114e2d9c160b921291bce9d95a3376f3e6a";
    public const string Boot2 = "cdrom0:\\SCES_508.78;1";
    public const string Ver = "1.00";
    public const string VMode = "PAL";
    public const string ElfName = "SCES_508.78";
    public const uint ElfLba = 1112;
    public const uint ElfSize = 1966528;
    public const string ElfSha256 = "30caf994ee029144a95c7dfa96fd5527b2d7a447f7951e054f4eaae79158e5f4";
}

[DataContract]
public class Settings {
    [DataMember] public int Format = 1;
    [DataMember] public string IsoPath = "";
    [DataMember] public long IsoSize;
    [DataMember] public long IsoWriteTicks;
    [DataMember] public bool IsoVerified;       // full SHA-256 checked for this size and modification time
    [DataMember] public string Language = "";  // "" = from Windows the first time
    [DataMember] public bool Fullscreen;
    [DataMember] public bool VSync;
    [DataMember] public int Refresh = 60;       // F11: 60 = progressive 480p (default), 50 = PAL 50 Hz shown progressive
    [DataMember] public string Aspect = "4:3";  // F11: "4:3" (default) | "16:9" (Hor+, experimental)
    [DataMember] public string Graphics = "original";  // v0.2.0: "original" (x1, default) | "hd" (x2) | "ultra" (x3)
    [DataMember] public bool Audio = true;
    [DataMember] public int Volume = 100;
    [DataMember] public string Gamepad = "";    // "" = automatic, else part of the gamepad's name (player 1)
    [DataMember] public Dictionary<string, string> Keys = new Dictionary<string, string>();
    [DataMember] public Dictionary<string, string> Pads = new Dictionary<string, string>();
    [DataMember] public bool CloseOnPlay;

    // The serializer does not run the initialisers above: an entry missing from the file must keep its default.
    [OnDeserializing]
    void Defaults(StreamingContext c) {
        Format = 1; IsoPath = ""; Language = ""; Audio = true; Volume = 100; Gamepad = "";
        Refresh = 60; Aspect = "4:3"; Graphics = "original";
        Keys = new Dictionary<string, string>(); Pads = new Dictionary<string, string>();
    }

    public void Validate() {
        if (IsoPath == null) IsoPath = "";
        if (Language == null || !Lang.Codes.Contains(Language)) Language = "";
        if (Refresh != 50) Refresh = 60;
        if (Aspect != "16:9") Aspect = "4:3";
        if (Graphics != "hd" && Graphics != "ultra") Graphics = "original";
        if (Volume < 0) Volume = 0;
        if (Volume > 100) Volume = 100;
        if (Gamepad == null) Gamepad = "";
        Gamepad = Regex.Replace(Gamepad, "[\\r\\n=#]", "").Trim();
        if (Keys == null) Keys = new Dictionary<string, string>();
        if (Pads == null) Pads = new Dictionary<string, string>();
        foreach (var k in Keys.Keys.ToList())
            if (!Bindings.Buttons.Contains(k) || !Bindings.IsKeyName(Keys[k])) Keys.Remove(k);
        foreach (var k in Pads.Keys.ToList())
            if (!Bindings.PadButtons.Contains(k) || !Bindings.PadTargets.Contains(Pads[k])) Pads.Remove(k);
    }
}

public static class Bindings {
    public static readonly string[] Buttons = { "up", "down", "left", "right", "cross", "circle", "square", "triangle",
                                                "l1", "r1", "l2", "r2", "l3", "r3", "start", "select" };
    // The engine's defaults (native/host_sdl3.cpp kKeys); l3/r3 have none on the keyboard.
    public static readonly Dictionary<string, string> DefaultKeys = new Dictionary<string, string> {
        {"up", "Up"}, {"down", "Down"}, {"left", "Left"}, {"right", "Right"}, {"cross", "Z"}, {"circle", "X"},
        {"square", "A"}, {"triangle", "S"}, {"l1", "Q"}, {"r1", "W"}, {"l2", "1"}, {"r2", "2"},
        {"start", "Return"}, {"select", "Backspace"} };
    // L2/R2 of a gamepad are its analogue triggers: not remappable.
    public static readonly string[] PadButtons = { "cross", "circle", "square", "triangle", "l1", "r1", "l3", "r3", "start", "select",
                                                   "up", "down", "left", "right" };
    public static readonly string[] PadTargets = { "a", "b", "x", "y", "leftshoulder", "rightshoulder", "leftstick", "rightstick",
                                                   "back", "start", "dpup", "dpdown", "dpleft", "dpright" };
    public static readonly Dictionary<string, string> DefaultPads = new Dictionary<string, string> {
        {"cross", "a"}, {"circle", "b"}, {"square", "x"}, {"triangle", "y"}, {"l1", "leftshoulder"}, {"r1", "rightshoulder"},
        {"l3", "leftstick"}, {"r3", "rightstick"}, {"start", "start"}, {"select", "back"},
        {"up", "dpup"}, {"down", "dpdown"}, {"left", "dpleft"}, {"right", "dpright"} };

    public static bool IsKeyName(string s) {
        return s != null && s.Length > 0 && s.Length <= 24 && Regex.IsMatch(s, "^[A-Za-z0-9 ,./;'\\[\\]\\\\`=*+\\-]+$") &&
               s != "Escape" && s != "F11";
    }

    public static string KeyFor(Settings s, string button) {
        string v;
        if (s.Keys.TryGetValue(button, out v)) return v;
        return DefaultKeys.TryGetValue(button, out v) ? v : "";
    }

    public static string PadFor(Settings s, string button) {
        string v;
        if (s.Pads.TryGetValue(button, out v)) return v;
        return DefaultPads[button];
    }
}

public static class Json {
    static DataContractJsonSerializer Serializer(Type t) {
        return new DataContractJsonSerializer(t, new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
    }

    public static T Read<T>(string path) {
        using (var f = File.OpenRead(path)) return (T)Serializer(typeof(T)).ReadObject(f);
    }

    // Atomic: a new file next to the old one, then a replace that keeps the previous version as .bak.
    public static void Write<T>(string path, T obj) {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var f = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
            Serializer(typeof(T)).WriteObject(f, obj);
            f.Flush(true);
        }
        if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
        else File.Move(tmp, path);
    }
}

// Where the launcher keeps its data: %LOCALAPPDATA%\Tekken4NativeRecomp (kept across updates), or the folder
// "user" next to the launcher when a file "portable.txt" is there.
public class Store {
    public readonly string AppDir, Root, Logs, Cards, Cache;
    public Settings Config;
    public bool ConfigWasUnreadable;
    readonly object logLock = new object();

    public Store() {
        AppDir = Path.GetDirectoryName(Path.GetFullPath(System.Reflection.Assembly.GetExecutingAssembly().Location));
        var forced = Environment.GetEnvironmentVariable("T4_LAUNCHER_DATA");  // tests only
        var managed = Environment.GetEnvironmentVariable("RECOMPLAUNCHER_DATA");
        Root = !string.IsNullOrEmpty(managed) ? Path.GetFullPath(managed)
             : !string.IsNullOrEmpty(forced) ? Path.GetFullPath(forced)
             : File.Exists(Path.Combine(AppDir, "portable.txt")) ? Path.Combine(AppDir, "user")
             : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tekken4NativeRecomp");
        Logs = Path.Combine(Root, "logs");
        Cards = Path.Combine(Root, "cards");
        Cache = Path.Combine(Root, "cache");
        foreach (var d in new[] { Root, Logs, Cards, Cache }) Directory.CreateDirectory(d);
        var p = SettingsPath;
        try {
            Config = File.Exists(p) ? Json.Read<Settings>(p) : new Settings();
        } catch (Exception e) {
            // Unreadable: kept aside (never overwritten) and defaults used.
            ConfigWasUnreadable = true;
            try { File.Copy(p, p + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), false); } catch { }
            Log("settings unreadable (" + e.GetType().Name + "), defaults used; the file was kept aside");
            Config = new Settings();
        }
        Config.Validate();
        Log("launcher " + Product.Version + " started; data in " + Root);
    }

    public string SettingsPath { get { return Path.Combine(Root, "settings.json"); } }
    public string IniPath { get { return Path.Combine(Root, "t4native.ini"); } }
    public string ElfPath { get { return Path.Combine(Cache, DiscIdentity.ElfName); } }
    public string CardPath { get { return Path.Combine(Cards, "Card1.ps2"); } }

    public void Save() {
        Config.Validate();
        Json.Write(SettingsPath, Config);
    }

    public void Log(string text) {
        lock (logLock) {
            try {
                File.AppendAllText(Path.Combine(Logs, "launcher.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + text +
                                   Environment.NewLine, Encoding.UTF8);
            } catch { }
        }
    }

    // The engine reads this file (T4_CONFIG); written from the settings before every start.
    public void WriteIni() {
        var c = Config;
        var b = new StringBuilder();
        b.AppendLine("# Written by the Tekken 4 Native Recomp launcher " + Product.Version + " (changes here are replaced on the next start)");
        b.AppendLine("language = " + Lang.Effective(c.Language));
        b.AppendLine("fullscreen = " + (c.Fullscreen ? 1 : 0));
        b.AppendLine("vsync = " + (c.VSync ? 1 : 0));
        b.AppendLine("refresh = " + c.Refresh);
        b.AppendLine("aspect = " + c.Aspect);
        b.AppendLine("graphics = " + c.Graphics);
        b.AppendLine("audio = " + (c.Audio ? 1 : 0));
        b.AppendLine("volume = " + c.Volume);
        b.AppendLine("gamepad = " + (c.Gamepad.Length == 0 ? "auto" : c.Gamepad));
        b.AppendLine("gs_thread = 1");
        foreach (var btn in Bindings.Buttons) {
            var k = Bindings.KeyFor(c, btn);
            if (k.Length > 0) b.AppendLine("key_" + btn + " = " + k);
        }
        foreach (var btn in Bindings.PadButtons) b.AppendLine("pad_" + btn + " = " + Bindings.PadFor(c, btn));
        var tmp = IniPath + ".tmp";
        File.WriteAllText(tmp, b.ToString(), new UTF8Encoding(false));
        if (File.Exists(IniPath)) File.Delete(IniPath);
        File.Move(tmp, IniPath);
    }

    // Before each start: a copy of the memory card when it changed since the last copy (the newest 5 kept).
    public void BackupCard() {
        if (!File.Exists(CardPath)) return;
        var dir = Path.Combine(Cards, "backups");
        Directory.CreateDirectory(dir);
        var hash = Disc.Sha256(CardPath, null, CancellationToken.None);
        var last = Directory.GetFiles(dir, "Card1-*.ps2").OrderBy(x => x, StringComparer.Ordinal).LastOrDefault();
        if (last != null && Disc.Sha256(last, null, CancellationToken.None) == hash) return;
        var dst = Path.Combine(dir, "Card1-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".ps2");
        File.Copy(CardPath, dst, false);
        foreach (var old in Directory.GetFiles(dir, "Card1-*.ps2").OrderByDescending(x => x, StringComparer.Ordinal).Skip(5))
            File.Delete(old);
        Log("memory card copied to " + Path.GetFileName(dst));
    }
}

public class DiscException : Exception {
    public readonly string Key;
    public readonly object[] Args;
    public DiscException(string key, params object[] args) : base(key) { Key = key; Args = args; }
}

// Bounded ISO9660 reader: the primary volume descriptor, the root directory, SYSTEM.CNF and the boot ELF.
public class Disc {
    static readonly string[] Unsupported = { ".bin", ".cue", ".img", ".mdf", ".mds", ".nrg", ".chd", ".cso", ".zso", ".gz", ".zip", ".7z", ".rar" };

    static byte[] Read(FileStream f, long pos, int len) {
        if (pos < 0 || len < 0 || pos + len > f.Length) throw new DiscException("err_struct", "range outside the image");
        f.Position = pos;
        var b = new byte[len];
        int n = 0, r;
        while (n < len && (r = f.Read(b, n, len - n)) > 0) n += r;
        if (n != len) throw new DiscException("err_struct", "short read");
        return b;
    }

    public static string Sha256(string path, Action<int> progress, CancellationToken ct) {
        using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan))
            return Sha256(f, progress, ct);
    }

    // From the start of an open stream (EngineCatalog hashes through the handle it keeps).
    public static string Sha256(Stream f, Action<int> progress, CancellationToken ct) {
        f.Position = 0;
        using (var sha = SHA256.Create()) {
            var buf = new byte[4 << 20];
            long done = 0;
            int n, last = -1;
            while ((n = f.Read(buf, 0, buf.Length)) > 0) {
                ct.ThrowIfCancellationRequested();
                sha.TransformBlock(buf, 0, n, buf, 0);
                done += n;
                int pct = f.Length == 0 ? 100 : (int)(done * 100 / f.Length);
                if (pct != last && progress != null) { progress(pct); last = pct; }
            }
            sha.TransformFinalBlock(new byte[0], 0, 0);
            return BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
        }
    }

    static string Hex(byte[] data) {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    // Structure, identity and boot ELF; returns the ELF bytes. Throws DiscException with a message key.
    public static byte[] CheckStructure(string path) {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) throw new DiscException("err_notfound", path ?? "");
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (Unsupported.Contains(ext)) throw new DiscException("err_format", ext);
        long size = new FileInfo(path).Length;
        if (size != DiscIdentity.Size) throw new DiscException("err_size", size.ToString("N0"), DiscIdentity.Size.ToString("N0"));
        try {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                var pvd = Read(f, 16 * 2048, 2048);
                if (pvd[0] != 1 || Encoding.ASCII.GetString(pvd, 1, 5) != "CD001") throw new DiscException("err_struct", "no ISO9660 volume");
                uint rootLba = BitConverter.ToUInt32(pvd, 158), rootLen = BitConverter.ToUInt32(pvd, 166);
                if (rootLen == 0 || rootLen > 1 << 20) throw new DiscException("err_struct", "root directory size");
                var root = Read(f, (long)rootLba * 2048, (int)rootLen);
                uint cnfLba = 0, cnfSize = 0, elfLba = 0, elfSize = 0;
                for (int i = 0; i < root.Length;) {
                    int n = root[i];
                    if (n == 0) { i = (i / 2048 + 1) * 2048; continue; }
                    if (n < 34 || i + n > root.Length || root[i + 32] > n - 33) throw new DiscException("err_struct", "damaged directory");
                    var name = Encoding.ASCII.GetString(root, i + 33, root[i + 32]).Split(';')[0];
                    if (name == "SYSTEM.CNF") { cnfLba = BitConverter.ToUInt32(root, i + 2); cnfSize = BitConverter.ToUInt32(root, i + 10); }
                    if (name == DiscIdentity.ElfName) { elfLba = BitConverter.ToUInt32(root, i + 2); elfSize = BitConverter.ToUInt32(root, i + 10); }
                    i += n;
                }
                if (cnfSize == 0 || cnfSize > 4096) throw new DiscException("err_game", "SYSTEM.CNF");
                var cnf = Encoding.ASCII.GetString(Read(f, (long)cnfLba * 2048, (int)cnfSize));
                var values = new Dictionary<string, string>();
                foreach (Match m in Regex.Matches(cnf, "(?m)^\\s*([A-Z0-9]+)\\s*=\\s*(.*?)\\s*$")) values[m.Groups[1].Value] = m.Groups[2].Value;
                string v;
                if (!values.TryGetValue("BOOT2", out v) || v != DiscIdentity.Boot2) throw new DiscException("err_game", "BOOT2 " + (v ?? "-"));
                if (!values.TryGetValue("VER", out v) || v != DiscIdentity.Ver) throw new DiscException("err_game", "VER " + (v ?? "-"));
                if (!values.TryGetValue("VMODE", out v) || v != DiscIdentity.VMode) throw new DiscException("err_game", "VMODE " + (v ?? "-"));
                if (elfLba != DiscIdentity.ElfLba || elfSize != DiscIdentity.ElfSize) throw new DiscException("err_game", DiscIdentity.ElfName);
                var elf = Read(f, (long)elfLba * 2048, (int)elfSize);
                if (Hex(elf) != DiscIdentity.ElfSha256) throw new DiscException("err_hash");
                return elf;
            }
        } catch (IOException e) {
            throw new DiscException("err_read", e.Message);
        } catch (UnauthorizedAccessException e) {
            throw new DiscException("err_read", e.Message);
        }
    }
}

// Disc check and preparation (the boot ELF into the data folder). Recoverable: an interrupted run leaves
// only a .part file, which the next run replaces.
public class Preparation {
    readonly Store store;
    public Preparation(Store s) { store = s; }

    public bool Ready {
        get {
            var c = store.Config;
            if (!c.IsoVerified || !File.Exists(c.IsoPath) || !File.Exists(store.ElfPath)) return false;
            var fi = new FileInfo(c.IsoPath);
            return fi.Length == c.IsoSize && fi.LastWriteTimeUtc.Ticks == c.IsoWriteTicks;
        }
    }

    // Full check when the image is new or changed (SHA-256 of the whole image); otherwise structure and ELF only.
    public void Run(string iso, Action<string, int> progress, CancellationToken ct) {
        var c = store.Config;
        store.Log("disc check: " + iso);
        progress("st_checking", -1);
        var elf = Disc.CheckStructure(iso);
        var fi = new FileInfo(iso);
        bool known = c.IsoVerified && c.IsoPath == iso && c.IsoSize == fi.Length && c.IsoWriteTicks == fi.LastWriteTimeUtc.Ticks;
        if (!known) {
            c.IsoVerified = false;
            var sha = Disc.Sha256(iso, delegate(int p) { progress("st_hashing", p); }, ct);
            if (sha != DiscIdentity.Sha256) {
                store.Log("disc sha256 " + sha + " does not match");
                throw new DiscException("err_hash");
            }
            store.Log("disc sha256 verified");
        }
        progress("st_preparing", -1);
        bool elfOk = File.Exists(store.ElfPath) && Disc.Sha256(store.ElfPath, null, ct) == DiscIdentity.ElfSha256;
        if (!elfOk) {
            var part = store.ElfPath + ".part";
            File.WriteAllBytes(part, elf);
            if (File.Exists(store.ElfPath)) File.Delete(store.ElfPath);
            File.Move(part, store.ElfPath);
            if (Disc.Sha256(store.ElfPath, null, ct) != DiscIdentity.ElfSha256) throw new DiscException("err_read", "boot executable");
            store.Log("boot executable extracted to the data folder");
        }
        c.IsoPath = iso;
        c.IsoSize = fi.Length;
        c.IsoWriteTicks = fi.LastWriteTimeUtc.Ticks;
        c.IsoVerified = true;
        store.Save();
    }
}

// The engine: engine\t4native.exe next to the launcher (package), or ..\runtime\t4native.exe (build tree).
public class Engine {
    readonly Store store;
    public Engine(Store s) { store = s; }

    // A package (manifest.json next to the launcher) only ever uses its own engine folder; the build-tree
    // fallback (build\launcher -> build\runtime) is for source builds, which have no manifest.
    public string Path_ {
        get {
            var a = Path.Combine(store.AppDir, "engine", "t4native.exe");
            if (File.Exists(a) || File.Exists(Path.Combine(store.AppDir, "manifest.json"))) return a;
            var b = Path.GetFullPath(Path.Combine(store.AppDir, "..", "runtime", "t4native.exe"));
            return File.Exists(b) ? b : a;
        }
    }

    public bool Present { get { return File.Exists(Path_); } }

    // The launcher's environment without the engine's lab switches (T4_*, PS2_*, COREGS_*): a clean start.
    static Dictionary<string, string> CleanEnvironment() {
        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables()) {
            var k = (string)e.Key;
            if (k.StartsWith("T4_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("PS2_", StringComparison.OrdinalIgnoreCase) ||
                k.StartsWith("COREGS_", StringComparison.OrdinalIgnoreCase)) continue;
            env[k] = (string)e.Value;
        }
        return env;
    }

    // The connected gamepads as the engine (SDL) names them.
    public List<string> ListGamepads() {
        var list = new List<string>();
        var file = Path.Combine(store.Root, "gamepads.txt");
        if (File.Exists(file)) File.Delete(file);
        var env = CleanEnvironment();
        env["T4_LIST_GAMEPADS"] = file;
        using (Check())
        using (var proc = NativeSpawn.Start(Path_, "none --window", Path.GetDirectoryName(Path_), env, null)) {
            if (!proc.Wait(8000)) proc.Kill();
        }
        if (File.Exists(file))
            foreach (var line in File.ReadAllLines(file, Encoding.UTF8))
                if (line.Trim().Length > 0) list.Add(line.Trim());
        store.Log("gamepads: " + (list.Count == 0 ? "none" : string.Join(" | ", list)));
        return list;
    }

    public static string Quote(string s) {
        if (s.Length > 0 && s.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return s;
        var b = new StringBuilder("\"");
        int slashes = 0;
        foreach (char ch in s) {
            if (ch == '\\') { slashes++; continue; }
            if (ch == '"') { b.Append('\\', slashes * 2 + 1); b.Append('"'); }
            else { b.Append('\\', slashes); b.Append(ch); }
            slashes = 0;
        }
        b.Append('\\', slashes * 2);
        b.Append('"');
        return b.ToString();
    }

    // Starts the game with its output in logs\engine-<time>.log (the newest 10 kept). Returns the process.
    // Before every start of the engine: its files against the catalog built into this launcher. A launcher built
    // without a catalog (a source build: build_launcher.py without --engine) has nothing to check against.
    public EngineLock Check() {
        var catalog = EngineCatalog.Embedded();
        if (catalog.Count == 0) {
            store.Log("engine check skipped: this launcher was built without an engine catalog");
            return new EngineLock();
        }
        var held = EngineCatalog.Verify(Path.GetDirectoryName(Path_), catalog);
        store.Log("engine files verified: " + string.Join(", ", catalog.Keys.OrderBy(k => k, StringComparer.Ordinal)));
        return held;
    }

    public EngineProcess Start(out string logPath) {
        var c = store.Config;
        store.WriteIni();
        store.BackupCard();
        logPath = Path.Combine(store.Logs, "engine-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
        foreach (var old in Directory.GetFiles(store.Logs, "engine-*.log").OrderByDescending(x => x, StringComparer.Ordinal).Skip(9))
            try { File.Delete(old); } catch { }
        var args = Quote(store.ElfPath) + " --disc " + Quote(c.IsoPath) + " --memcard " + Quote(store.CardPath) + " --window";
        var env = CleanEnvironment();
        env["T4_CONFIG"] = store.IniPath;
        env["T4_GS"] = "irongs";
        var held = Check();
        try {
            store.Log("start: " + Path_ + " " + args);
            var proc = NativeSpawn.Start(Path_, args, Path.GetDirectoryName(Path_), env, logPath);
            proc.Hold(held);  // released when the launcher lets go of the process
            return proc;
        } catch {
            held.Dispose();
            throw;
        }
    }
}

// The started engine: its process handle, kept to wait for it and read its exit code.
public class EngineProcess : IDisposable {
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out uint code);
    IntPtr handle;
    EngineLock held;
    public readonly int Id;
    public EngineProcess(IntPtr h, int id) { handle = h; Id = id; }
    // The verified engine files stay locked against changes while the launcher keeps this process.
    public void Hold(EngineLock l) { held = l; }
    // true when it ended within ms (0xFFFFFFFF = wait for ever)
    public bool Wait(uint ms) { return WaitForSingleObject(handle, ms) == 0; }
    public int ExitCode { get { uint c; GetExitCodeProcess(handle, out c); return unchecked((int)c); } }
    // Only for the gamepad probe that does not answer in time: ends the process this launcher started.
    public void Kill() { if (handle != IntPtr.Zero) NativeSpawn.TerminateProcess(handle, 1); }
    public void Dispose() {
        if (handle != IntPtr.Zero) { NativeSpawn.CloseHandle(handle); handle = IntPtr.Zero; }
        if (held != null) { held.Dispose(); held = null; }
    }
}

public class EngineIntegrityException : Exception {
    public readonly string File;
    public EngineIntegrityException(string file) : base(Lang.T("err_integrity", file)) { File = file; }
}

// The verified engine files, open for reading: others may read them (the loader too) but nobody may write,
// rename or delete them until this is disposed.
public class EngineLock : IDisposable {
    public readonly List<FileStream> Files = new List<FileStream>();
    public void Dispose() { foreach (var f in Files) f.Dispose(); Files.Clear(); }
}

// SHA-256 of engine\t4native.exe and of the DLLs next to it, fixed when the launcher is built
// (tools/build_launcher.py --engine --crt writes the resource engine-catalog.json). Like the catalog of the
// Tekken Tag Native Recomp launcher: a modified or foreign engine file is refused before it runs.
public static class EngineCatalog {
    public static Dictionary<string, string> Embedded() {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using (var s = typeof(EngineCatalog).Assembly.GetManifestResourceStream("engine-catalog.json")) {
            if (s == null) return result;
            var d = (Dictionary<string, string>)new DataContractJsonSerializer(typeof(Dictionary<string, string>),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(s);
            foreach (var kv in d) result[kv.Key] = kv.Value.ToLowerInvariant();
        }
        return result;
    }

    // Every listed file opened (kept open in the returned lock) and hashed through that handle; a DLL in the
    // folder that the catalog does not list is refused too, since the engine would load it.
    public static EngineLock Verify(string dir, Dictionary<string, string> catalog) {
        var held = new EngineLock();
        try {
            if (!catalog.ContainsKey("t4native.exe")) throw new EngineIntegrityException("t4native.exe");
            if (Directory.Exists(dir))
                foreach (var dll in Directory.GetFiles(dir, "*.dll"))
                    if (!catalog.ContainsKey(Path.GetFileName(dll))) throw new EngineIntegrityException(Path.GetFileName(dll));
            foreach (var kv in catalog.OrderBy(k => k.Key, StringComparer.Ordinal)) {
                if (kv.Key != Path.GetFileName(kv.Key)) throw new EngineIntegrityException(kv.Key);
                FileStream f;
                try {
                    f = new FileStream(Path.Combine(dir, kv.Key), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
                } catch (IOException) {
                    throw new EngineIntegrityException(kv.Key);
                } catch (UnauthorizedAccessException) {
                    throw new EngineIntegrityException(kv.Key);
                }
                held.Files.Add(f);
                if (Disc.Sha256(f, null, CancellationToken.None) != kv.Value) throw new EngineIntegrityException(kv.Key);
            }
            return held;
        } catch {
            held.Dispose();
            throw;
        }
    }
}

// CreateProcess with the child's stdout and stderr in one log file (inherited handle): nothing for the launcher
// to drain, so it can wait or close. The child inherits exactly the handles in PROC_THREAD_ATTRIBUTE_HANDLE_LIST
// (NUL for input and the log, or NUL alone when there is no log): no other handle of the launcher.
static class NativeSpawn {
    [StructLayout(LayoutKind.Sequential)]
    struct SecurityAttributes { public int Length; public IntPtr Descriptor; [MarshalAs(UnmanagedType.Bool)] public bool Inherit; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo {
        public int cb; public string Reserved, Desktop, Title;
        public int X, Y, XSize, YSize, XChars, YChars, Fill, Flags;
        public short ShowWindow, Reserved2; public IntPtr Reserved3, StdInput, StdOutput, StdError;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfoEx { public StartupInfo Info; public IntPtr AttributeList; }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInformation { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

    const uint GenericRead = 0x80000000, GenericWrite = 0x40000000;
    const uint ExtendedStartupInfoPresent = 0x00080000, CreateUnicodeEnvironment = 0x00000400, CreateNoWindow = 0x08000000;
    static readonly IntPtr HandleListAttribute = new IntPtr(0x00020002);  // PROC_THREAD_ATTRIBUTE_HANDLE_LIST
    static readonly IntPtr Invalid = new IntPtr(-1);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateFile(string name, uint access, uint share, ref SecurityAttributes sa, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env,
                                     string dir, ref StartupInfoEx si, out ProcessInformation pi);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returned);
    [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32.dll")] internal static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] internal static extern bool TerminateProcess(IntPtr h, uint code);

    // log == null: the child's output goes to NUL.
    public static EngineProcess Start(string exe, string args, string dir, Dictionary<string, string> env, string log) {
        var sa = new SecurityAttributes { Length = Marshal.SizeOf(typeof(SecurityAttributes)), Inherit = true };
        IntPtr nul = CreateFile("NUL", GenericRead | GenericWrite, 3, ref sa, 3, 0x80, IntPtr.Zero);
        IntPtr outh = log == null ? Invalid : CreateFile(log, GenericWrite, 1, ref sa, 2, 0x80, IntPtr.Zero);
        IntPtr block = IntPtr.Zero, handles = IntPtr.Zero, attributes = IntPtr.Zero;
        bool listReady = false;
        try {
            if (nul == Invalid || (log != null && outh == Invalid)) throw new System.ComponentModel.Win32Exception();
            IntPtr output = log == null ? nul : outh;
            var inherited = log == null ? new[] { nul } : new[] { nul, outh };
            handles = Marshal.AllocHGlobal(IntPtr.Size * inherited.Length);
            for (int i = 0; i < inherited.Length; i++) Marshal.WriteIntPtr(handles, i * IntPtr.Size, inherited[i]);
            IntPtr size = IntPtr.Zero;
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);  // asks for the size only
            attributes = Marshal.AllocHGlobal(size);
            if (!InitializeProcThreadAttributeList(attributes, 1, 0, ref size)) throw new System.ComponentModel.Win32Exception();
            listReady = true;
            if (!UpdateProcThreadAttribute(attributes, 0, HandleListAttribute, handles, new IntPtr(IntPtr.Size * inherited.Length),
                                           IntPtr.Zero, IntPtr.Zero))
                throw new System.ComponentModel.Win32Exception();
            var si = new StartupInfoEx { AttributeList = attributes };
            si.Info = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfoEx)), Flags = 0x100, StdInput = nul, StdOutput = output, StdError = output };
            var text = string.Join("\0", env.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).Select(k => k + "=" + env[k])) + "\0\0";
            block = Marshal.StringToHGlobalUni(text);
            ProcessInformation pi;
            // The engine opens its own window; no console.
            if (!CreateProcess(exe, new StringBuilder(Engine.Quote(exe) + " " + args), IntPtr.Zero, IntPtr.Zero, true,
                               ExtendedStartupInfoPresent | CreateUnicodeEnvironment | CreateNoWindow, block, dir, ref si, out pi))
                throw new System.ComponentModel.Win32Exception();
            CloseHandle(pi.Thread);
            return new EngineProcess(pi.Process, pi.ProcessId);
        } finally {
            if (listReady) DeleteProcThreadAttributeList(attributes);
            if (attributes != IntPtr.Zero) Marshal.FreeHGlobal(attributes);
            if (handles != IntPtr.Zero) Marshal.FreeHGlobal(handles);
            if (nul != Invalid) CloseHandle(nul);
            if (outh != Invalid) CloseHandle(outh);
            if (block != IntPtr.Zero) Marshal.FreeHGlobal(block);
        }
    }
}
}
