// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// v0.3.0 services: the engine's answers (system report, IronCheats), the search for the disc image, the diagnostic
// report and the single instance of the launcher. No user interface.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace T4Launcher {

// ---- the engine's system report (T4_SYSTEM_REPORT) ----
[DataContract] public class GpuInfo {
    [DataMember(Name = "name")] public string Name;
    [DataMember(Name = "driver")] public string Driver;
    [DataMember(Name = "compatible")] public bool Compatible;
    [DataMember(Name = "missing")] public string Missing;
    [DataMember(Name = "software")] public bool Software;
    [DataMember(Name = "integrated")] public bool Integrated;
    [DataMember(Name = "api_version")] public string ApiVersion;
}
[DataContract] public class ApiInfo {
    [DataMember(Name = "api")] public string Api;
    [DataMember(Name = "built")] public bool Built;
    [DataMember(Name = "compatible")] public bool Compatible;
    [DataMember(Name = "problem")] public string Problem;
    [DataMember(Name = "adapters")] public List<GpuInfo> Adapters;
    // The backend's order; software drawing only when there is nothing else (as IronCaps).
    public GpuInfo Best {
        get {
            var ok = (Adapters ?? new List<GpuInfo>()).Where(a => a.Compatible).ToList();
            return ok.FirstOrDefault(a => !a.Software) ?? ok.FirstOrDefault();
        }
    }
}
[DataContract] public class CapsInfo { [DataMember(Name = "apis")] public List<ApiInfo> Apis; }
[DataContract] public class SystemInfo {
    [DataMember(Name = "cpu")] public string Cpu;
    [DataMember(Name = "simd")] public string Simd;
    [DataMember(Name = "physical_cores")] public int Cores;
    [DataMember(Name = "logical_cpus")] public int Threads;
    [DataMember(Name = "irongs")] public string IronGs;
    [DataMember(Name = "auto_api")] public string AutoApi;
    [DataMember(Name = "auto_adapter")] public string AutoAdapter;
    [DataMember(Name = "caps")] public CapsInfo Caps;

    public ApiInfo Find(string api) {
        return Caps == null || Caps.Apis == null ? null : Caps.Apis.FirstOrDefault(a => a.Api == api);
    }
    // "auto" is usable when some API is; the others when the engine found a card for them.
    public bool Usable(string api) {
        if (api == "auto") return !string.IsNullOrEmpty(AutoApi);
        var a = Find(api);
        return a != null && a.Compatible;
    }
    public string Effective(string api) { return api == "auto" ? AutoApi : api; }
    public string SimdName { get { return Simd == "avx2" ? "AVX2" : Simd == "sse41" ? "SSE4.1" : Simd == "sse2" ? "SSE2" : Simd ?? "?"; } }
}

// ---- IronCheats (T4_CHEATS_DO) ----
[DataContract] public class CheatSwitch {
    [DataMember(Name = "id")] public string Id;
    [DataMember(Name = "on")] public bool On;
}
[DataContract] public class CheatUnlock {
    [DataMember(Name = "id")] public string Id;
    [DataMember(Name = "done")] public bool Done;
}
[DataContract] public class CheatCard { [DataMember(Name = "save")] public string Save; }
[DataContract] public class CheatReply {
    [DataMember(Name = "ok")] public bool Ok;
    [DataMember(Name = "code")] public string Code;
    [DataMember(Name = "copy")] public string Copy;
    [DataMember(Name = "enabled")] public bool Enabled;
    [DataMember(Name = "temporary")] public List<CheatSwitch> Temporary;
    [DataMember(Name = "permanent")] public List<CheatUnlock> Permanent;
    [DataMember(Name = "card")] public CheatCard Card;
    [DataMember(Name = "copies")] public List<string> Copies;
    [DataMember(Name = "restore_pending")] public string RestorePending;
    // A cheat will act in the next session, so that session will not be saved.
    public bool Active { get { return Enabled && Temporary != null && Temporary.Any(t => t.On); } }
}

// ---- search for the disc image: exact size, then the identity of the disc. The full SHA-256 comes afterwards. ----
public static class IsoFinder {
    static readonly string[] Skip = { "windows", "program files", "program files (x86)", "programdata", "$recycle.bin",
                                       "system volume information", "appdata", "node_modules", ".git", "recovery", "perflogs" };

    public static List<string> Places(string known, string appDir) {
        var list = new List<string>();
        Action<string> add = delegate(string p) {
            if (!string.IsNullOrEmpty(p) && Directory.Exists(p) && !list.Contains(p, StringComparer.OrdinalIgnoreCase)) list.Add(p);
        };
        if (!string.IsNullOrEmpty(known)) try { add(Path.GetDirectoryName(known)); } catch (ArgumentException) { }
        add(appDir);
        add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
        add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        foreach (var d in DriveInfo.GetDrives())
            try { if (d.IsReady && (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable)) add(d.RootDirectory.FullName); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        return list;
    }

    static bool Matches(string file) {
        try {
            if (new FileInfo(file).Length != DiscIdentity.Size) return false;
            Disc.CheckStructure(file);
            return true;
        } catch (DiscException) { return false; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
    }

    // Level by level, so the likely places come first; ends at the first level that has one, or at the time limit.
    public static List<string> Find(IEnumerable<string> places, int depth, TimeSpan limit, CancellationToken ct) {
        var found = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var clock = Stopwatch.StartNew();
        var queue = new Queue<KeyValuePair<string, int>>(places.Select(p => new KeyValuePair<string, int>(p, 0)));
        int level = 0;
        while (queue.Count > 0 && clock.Elapsed < limit) {
            ct.ThrowIfCancellationRequested();
            var at = queue.Dequeue();
            if (at.Value > level) {
                if (found.Count > 0) break;
                level = at.Value;
            }
            if (!seen.Add(at.Key.TrimEnd('\\'))) continue;
            try {
                foreach (var f in Directory.EnumerateFiles(at.Key, "*.iso"))
                    if (!found.Contains(f, StringComparer.OrdinalIgnoreCase) && Matches(f)) found.Add(f);
                if (at.Value < depth)
                    foreach (var d in new DirectoryInfo(at.Key).EnumerateDirectories())
                        if ((d.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) == 0 && !Skip.Contains(d.Name.ToLowerInvariant()))
                            queue.Enqueue(new KeyValuePair<string, int>(d.FullName, at.Value + 1));
            } catch (UnauthorizedAccessException) { } catch (IOException) { }
        }
        return found;
    }
}

// ---- why the game ended, from its log ----
public static class EngineLog {
    // "" (nothing known), or the key of a message; detail: the engine's own words.
    public static string Reason(string log, out string detail) {
        detail = "";
        try {
            foreach (var line in ReadShared(log)) {
                foreach (var mark in new[] { "IronGS init failed: ", "IronGS attach_window failed: " }) {
                    int i = line.IndexOf(mark, StringComparison.Ordinal);
                    if (i >= 0) { detail = line.Substring(i + mark.Length).Trim(); return "err_gfx"; }
                }
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return "";
    }

    public static List<string> ReadShared(string file) {
        var lines = new List<string>();
        using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(f, Encoding.UTF8)) {
            string l;
            while ((l = r.ReadLine()) != null) lines.Add(l);
        }
        return lines;
    }
}

// ---- diagnostic report: versions, the PC, the settings and the end of the logs, without anything that names the player ----
public static class Diagnostics {
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus {
        public uint Length, Load;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);

    // Every text that could name the player, their PC or their files, longest first.
    public static string Clean(string text, Settings s) {
        var map = new List<KeyValuePair<string, string>>();
        Action<string, string> add = delegate(string from, string to) {
            if (string.IsNullOrEmpty(from) || from.Length < 2) return;
            map.Add(new KeyValuePair<string, string>(from, to));
            if (from.Contains("\\")) {
                map.Add(new KeyValuePair<string, string>(from.Replace('\\', '/'), to));
                map.Add(new KeyValuePair<string, string>(from.Replace("\\", "\\\\"), to));
            }
        };
        add(s.IsoPath, "<disc image>");
        try { add(Path.GetFileName(s.IsoPath), "<disc image>"); add(Path.GetDirectoryName(s.IsoPath), "<disc folder>"); } catch (ArgumentException) { }
        add(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%");
        add(Environment.UserName, "<user>");
        add(Environment.MachineName, "<computer>");
        foreach (var kv in map.OrderByDescending(k => k.Key.Length))
            text = Regex.Replace(text, Regex.Escape(kv.Key), kv.Value.Replace("$", "$$"), RegexOptions.IgnoreCase);
        // An older image's path in the logs, and e-mail addresses.
        text = Regex.Replace(text, "[A-Za-z]:\\\\[^\"\\r\\n]*?\\.iso", "<disc image>", RegexOptions.IgnoreCase);
        return Regex.Replace(text, @"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", "<e-mail>");
    }

    static IEnumerable<string> Tail(string file, int count) {
        try {
            var lines = EngineLog.ReadShared(file);
            return lines.Skip(Math.Max(0, lines.Count - count));
        } catch (IOException e) { return new[] { "(" + e.Message + ")" }; } catch (UnauthorizedAccessException e) { return new[] { "(" + e.Message + ")" }; }
    }

    public static string LatestEngineLog(Store store) {
        return Directory.GetFiles(store.Logs, "engine-*.log").OrderByDescending(x => x, StringComparer.Ordinal).FirstOrDefault();
    }

    public static string Report(Store store, Engine engine, SystemInfo sys, CheatReply cheats) {
        var c = store.Config;
        var b = new StringBuilder();
        Action<string> L = delegate(string line) { b.Append(line).Append("\r\n"); };
        L(Product.Name + " - diagnostic report");
        L("date (UTC): " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        L("launcher: " + Product.Version + "; language " + Lang.Current);
        L("engine: " + (engine.Present ? Disc.Sha256(engine.Path_, null, CancellationToken.None) : "missing"));
        L("");
        L("[pc]");
        L("windows: " + Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " 64-bit" : " 32-bit"));
        var m = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
        if (GlobalMemoryStatusEx(ref m)) L("memory: " + (m.TotalPhys >> 20) + " MiB (" + (m.AvailPhys >> 20) + " free)");
        if (sys == null) L("the engine gave no system report");
        else {
            L("cpu: " + sys.Cpu + "; " + sys.Cores + " cores, " + sys.Threads + " threads");
            L("simd in use: " + sys.SimdName);
            L("graphics core: " + sys.IronGs);
            L("automatic api: " + sys.AutoApi + " on " + sys.AutoAdapter);
            foreach (var a in sys.Caps.Apis) {
                L(a.Api + ": " + (a.Compatible ? "compatible" : "not usable: " + a.Problem));
                foreach (var g in a.Adapters) L("  " + g.Name + "; driver " + g.Driver + "; version " + g.ApiVersion + (g.Compatible ? "" : "; missing: " + g.Missing));
            }
        }
        L("visual c++ runtime: " + (VcRuntime.Missing(Path.GetDirectoryName(engine.Path_)) ?? "ready"));
        L("");
        L("[settings]");
        L("profile " + Profile.Current(c) + "; api " + c.Api + "; internal x" + c.Scale + "; output " + c.Output + "; scaler " + c.Upscale + "; seam weld " + c.SeamWeld);
        L("refresh " + c.Refresh + "; format " + c.Aspect + "; fullscreen " + c.Fullscreen + "; vsync " + c.VSync + "; audio " + c.Audio + " " + c.Volume + " %");
        L("keys changed " + c.Keys.Count + "; gamepad buttons changed " + c.Pads.Count);
        L("disc image: " + (c.IsoPath.Length == 0 ? "not chosen" : !File.Exists(c.IsoPath) ? "missing" : c.IsoVerified ? "verified" : "not verified"));
        L("ironcheats: " + (cheats == null ? "no answer" : (cheats.Active ? "on: " + string.Join(", ", cheats.Temporary.Where(t => t.On).Select(t => t.Id)) : "off") +
                             "; card " + (cheats.Card == null ? "?" : cheats.Card.Save) + "; copies " + (cheats.Copies == null ? 0 : cheats.Copies.Count)));
        L("");
        var log = LatestEngineLog(store);
        if (log != null) {
            L("[" + Path.GetFileName(log) + ", last 120 lines]");
            foreach (var line in Tail(log, 120)) L(line);
            L("");
        }
        L("[launcher.log, last 60 lines]");
        foreach (var line in Tail(Path.Combine(store.Logs, "launcher.log"), 60)) L(line);
        return Clean(b.ToString(), c);
    }

    public static string Save(Store store, string report) {
        var dir = Path.Combine(store.Root, "reports");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "diagnostic-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
        File.WriteAllText(file, report, new UTF8Encoding(true));
        return file;
    }
}

// ---- one launcher per data folder: a second one only calls the first to the front ----
public sealed class SingleInstance : IDisposable {
    readonly Mutex mutex;
    readonly EventWaitHandle call;
    RegisteredWaitHandle wait;
    public readonly bool First;

    public SingleInstance(string root) {
        string id;
        using (var sha = SHA256.Create())
            id = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(root.TrimEnd('\\').ToLowerInvariant())), 0, 8).Replace("-", "");
        bool created;
        mutex = new Mutex(false, "Local\\Tekken4NativeRecompLauncher-" + id, out created);
        First = created;
        call = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\Tekken4NativeRecompLauncherCall-" + id);
    }
    public void CallFirst() { call.Set(); }
    public void OnCall(Action action) {
        wait = ThreadPool.RegisterWaitForSingleObject(call, delegate { action(); }, null, Timeout.Infinite, false);
    }
    public void Dispose() {
        if (wait != null) wait.Unregister(null);
        call.Dispose();
        mutex.Dispose();
    }
}
}
