// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// IronBuilder: makes engine\t4native.exe on the user's computer, from the user's own disc image. The package carries the engine
// with holes (engine.part) where the code translated from the game goes; this program reads the game's executable from the
// disc, translates it (eerecomp, vurecomp), compiles the translation (clang) and puts each piece in its place. The recipe
// (recipe.json, tools/make_builder.py) has the SHA-256 of every tool, source, object and of the engine: nothing that differs is used.
//
//   IronBuilder --disc <image.iso> --out <folder> --cache <folder> [--jobs n]
//
// Result: <out>\engine\t4native.exe, written whole or not at all. Finished objects stay in <cache> under their SHA-256, so an
// interrupted run goes on where it was and an update of the engine compiles only what changed.
// Standard output: "PROGRESS <percent> <step> [done total]". Errors: one line on standard error and the exit code of enum Exit.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

[assembly: System.Reflection.AssemblyTitle("IronBuilder")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace IronBuilder {

public enum Exit { Ok = 0, Failed = 1, Usage = 2, WrongDisc = 3, NoSpace = 4, Damaged = 5, Compiler = 6, Mismatch = 7, Busy = 8 }

public sealed class BuildException : Exception {
    public readonly Exit Code;
    public BuildException(Exit code, string message, Exception inner = null) : base(message, inner) { Code = code; }
}

[DataContract] public class Unit {
    [DataMember(Name = "n")] public string Name;
    [DataMember(Name = "s")] public string Source;
    [DataMember(Name = "g")] public string Group;
    [DataMember(Name = "h")] public string Sha256;
    [DataMember(Name = "z")] public int Size;
    [DataMember(Name = "c")] public int Cost;      // measured compile time, for the order and the progress
    [DataMember(Name = "p")] public uint[] Pieces; // section, offset, length, RVA
    [DataMember(Name = "x")] public uint[] Symbols; // symbol index, RVA
}

[DataContract] public class Recipe {
    [DataMember(Name = "engine")] public string Engine;
    [DataMember(Name = "engineSize")] public int EngineSize;
    [DataMember(Name = "engineSha256")] public string EngineSha256;
    [DataMember(Name = "elf")] public string Elf;
    [DataMember(Name = "elfSize")] public int ElfSize;
    [DataMember(Name = "elfSha256")] public string ElfSha256;
    [DataMember(Name = "vuImageSha256")] public string VuImageSha256;
    [DataMember(Name = "vuEntries")] public string[] VuEntries;
    [DataMember(Name = "files")] public Dictionary<string, string> Files;      // of the builder folder
    [DataMember(Name = "sources")] public Dictionary<string, string> Sources;  // of the translation
    [DataMember(Name = "flags")] public string[] Flags;
    [DataMember(Name = "groups")] public Dictionary<string, string[]> Groups;
    [DataMember(Name = "sections")] public uint[] Sections;                    // of the engine: RVA, length, file offset
    [DataMember(Name = "units")] public Unit[] Units;
}

public static class Program {
    static readonly string Home = Path.GetDirectoryName(Path.GetFullPath(System.Reflection.Assembly.GetExecutingAssembly().Location));
    static readonly object Out = new object();
    static int shown = -1;

    static void Progress(double percent, string step) {
        lock (Out) {
            int n = Math.Min(100, Math.Max(shown, (int)percent));  // never backwards
            shown = n;
            Console.WriteLine("PROGRESS " + n + " " + step);
        }
    }

    public static int Main(string[] args) {
        try {
            var o = new Dictionary<string, string>();
            for (int i = 0; i + 1 < args.Length; i += 2) o[args[i]] = args[i + 1];
            if (args.Length % 2 != 0 || !o.ContainsKey("--disc") || !o.ContainsKey("--out") || !o.ContainsKey("--cache") ||
                o.Keys.Any(k => k != "--disc" && k != "--out" && k != "--cache" && k != "--jobs"))
                throw new BuildException(Exit.Usage, "IronBuilder --disc <image.iso> --out <folder> --cache <folder> [--jobs n]\n" +
                    "The launcher uses this program by itself: open Tekken4Launcher.exe and choose the disc image.");
            int jobs;
            if (!o.ContainsKey("--jobs") || !int.TryParse(o["--jobs"], out jobs) || jobs < 1 || jobs > 64) jobs = Machine.Jobs();
            Machine.OneFamily();
            Run(o["--disc"], Path.GetFullPath(o["--out"]), Path.GetFullPath(o["--cache"]), jobs);
            return (int)Exit.Ok;
        } catch (BuildException x) {
            Console.Error.WriteLine(x.Message);
            return (int)x.Code;
        } catch (IOException x) {
            Console.Error.WriteLine(x.Message);
            int low = x.HResult & 0xFFFF;
            return (int)(low == 112 || low == 39 ? Exit.NoSpace : Exit.Failed);  // ERROR_DISK_FULL, ERROR_HANDLE_DISK_FULL
        } catch (Exception x) {
            Console.Error.WriteLine(x.Message);
            return (int)Exit.Failed;
        }
    }

    static void Run(string disc, string output, string cache, int jobs) {
        var clock = Stopwatch.StartNew();
        var r = ReadRecipe();
        var engine = Path.Combine(output, r.Engine.Replace('/', '\\'));
        if (File.Exists(engine) && new FileInfo(engine).Length == r.EngineSize && Sha(engine) == r.EngineSha256) { Progress(100, "done"); return; }
        Progress(0, "check");
        Directory.CreateDirectory(cache);
        FileStream alone;
        try { alone = new FileStream(Path.Combine(cache, "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
        catch (IOException x) { throw new BuildException(Exit.Busy, "another IronBuilder is working in " + cache, x); }
        using (alone) {
            var work = Path.Combine(cache, "work");
            Wipe(work);
            foreach (var f in Directory.GetFiles(cache, "*.tmp")) File.Delete(f);
            foreach (var f in r.Files) {
                var p = Path.Combine(Home, f.Key.Replace('/', '\\'));
                if (!File.Exists(p) || Sha(p) != f.Value) throw new BuildException(Exit.Damaged, "builder/" + f.Key + " is missing or has changed: extract the whole package again");
            }
            var elf = Disc.Executable(disc, r);
            var store = new Store(cache);
            var todo = r.Units.Where(u => !store.Has(u)).OrderByDescending(u => u.Cost).ToList();
            Space(cache, 32L * 1048576 + 24L * 1048576 + todo.Sum(u => (long)u.Size));
            Space(output, 32L * 1048576 + r.EngineSize + (Same(cache, output) ? todo.Sum(u => (long)u.Size) : 0));
            try {
                if (todo.Count > 0) {
                    Progress(2, "translate");
                    Directory.CreateDirectory(work);
                    Translation.Make(r, elf, Home, work);
                    Progress(4, "compile " + (r.Units.Length - todo.Count) + " " + r.Units.Length);
                    Compile(r, store, todo, work, jobs);
                }
                Progress(97, "link");
                var image = Link(r, store);
                Progress(98, "verify");
                if (Sha(image) != r.EngineSha256) throw new BuildException(Exit.Mismatch, "the engine made is not the certified one");
                Directory.CreateDirectory(Path.GetDirectoryName(engine));
                var part = engine + ".new";
                using (var f = new FileStream(part, FileMode.Create, FileAccess.Write)) { f.Write(image, 0, image.Length); f.Flush(true); }
                if (Sha(part) != r.EngineSha256) { File.Delete(part); throw new BuildException(Exit.Mismatch, "the engine was not written well: check the disk"); }
                if (!MoveFileExW(part, engine, 1 | 8)) { var x = new Win32Exception(); File.Delete(part); throw new BuildException(Exit.Failed, x.Message, x); }
                store.Keep(r);
            } finally { Wipe(work); }
        }
        Console.WriteLine("STATS seconds " + (clock.ElapsedMilliseconds / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " jobs " + jobs +
                          " peak-mb " + Machine.PeakMegabytes() + " cpu-seconds " + Machine.CpuSeconds());
        Progress(100, "done");
    }

    static Recipe ReadRecipe() {
        try {
            using (var f = File.OpenRead(Path.Combine(Home, "recipe.json")))
                return (Recipe)new DataContractJsonSerializer(typeof(Recipe), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(f);
        } catch (Exception x) { throw new BuildException(Exit.Damaged, "builder/recipe.json cannot be read: " + x.Message, x); }
    }

    static bool Same(string a, string b) { return string.Equals(Path.GetPathRoot(a), Path.GetPathRoot(b), StringComparison.OrdinalIgnoreCase); }

    static void Space(string folder, long need) {
        ulong free, total, all;
        var d = folder;
        while (!Directory.Exists(d)) d = Path.GetDirectoryName(d);
        if (!GetDiskFreeSpaceExW(d, out free, out total, out all)) return;  // unknown: a full disk is reported when it happens
#if IRONBUILDER_TEST
        long fake;
        if (long.TryParse(Environment.GetEnvironmentVariable("IRONBUILDER_TEST_FREE"), out fake)) free = (ulong)fake;
#endif
        if (free < (ulong)need) throw new BuildException(Exit.NoSpace, "not enough space in " + d + ": " + (need + 1048575) / 1048576 + " MB are needed and there are " + free / 1048576);
    }

    // ---- compilation
    static void Compile(Recipe r, Store store, List<Unit> todo, string work, int jobs) {
        double total = r.Units.Sum(u => (double)u.Cost), made = total - todo.Sum(u => (double)u.Cost);
        int next = 0, finished = r.Units.Length - todo.Count, running = 0;
        Exception failure = null;
        var gate = new object();
        ThreadStart worker = delegate {
            while (true) {
                Unit u;
                lock (gate) {
                    // A new compiler only starts with memory to spare; one always goes on.
                    while (failure == null && next < todo.Count && running > 0 && Machine.FreeMegabytes() < 700) Monitor.Wait(gate, 250);
                    if (failure != null || next >= todo.Count) return;
                    u = todo[next++];
                    running++;
                }
                Exception bad = null;
                try { One(r, store, u, work); } catch (Exception x) { bad = x; }
                lock (gate) {
                    running--;
                    if (bad != null) { if (failure == null) failure = bad; }
                    else {
                        made += u.Cost;
                        finished++;
                        Progress(4 + 92 * made / total, "compile " + finished + " " + r.Units.Length);
                    }
                    Monitor.PulseAll(gate);
                }
            }
        };
        var threads = Enumerable.Range(0, Math.Min(jobs, todo.Count)).Select(i => new Thread(worker)).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());
        if (failure is BuildException) throw failure;
        if (failure != null) throw new IOException(failure.Message, failure.HResult);
    }

    static void One(Recipe r, Store store, Unit u, string work) {
        var tmp = store.Name(u) + ".tmp";
        var args = r.Flags.Concat(r.Groups[u.Group]).Concat(new[] { "-c", u.Source, "-o", "..\\" + tmp });
        for (int attempt = 1; ; attempt++) {
            Tool.Run(Path.Combine(Home, "bin", "clang.exe"), args, work, Exit.Compiler);
            var p = Path.Combine(Path.GetDirectoryName(work), tmp);
            if (Sha(p) == u.Sha256) { File.Move(p, store.At(u)); return; }
            File.Delete(p);
            if (attempt == 2) throw new BuildException(Exit.Mismatch, u.Name + " did not compile to the certified object, twice: check the memory of the computer");
        }
    }

    // ---- the pieces to their places
    const ulong Base = 0x140000000;

    static byte[] Link(Recipe r, Store store) {
        var image = File.ReadAllBytes(Path.Combine(Home, "engine.part"));
        foreach (var u in r.Units) {
            var b = store.Read(u);
            var symbols = new Dictionary<uint, long>();
            for (int i = 0; i < u.Symbols.Length; i += 2) symbols[u.Symbols[i]] = u.Symbols[i + 1];
            for (int i = 0; i < u.Pieces.Length; i += 4) {
                int section = 20 + 40 * (int)u.Pieces[i];
                uint start = u.Pieces[i + 1], size = u.Pieces[i + 2], rva = u.Pieces[i + 3];
                int raw = BitConverter.ToInt32(b, section + 20), rel = BitConverter.ToInt32(b, section + 24), count = BitConverter.ToUInt16(b, section + 32);
                if ((BitConverter.ToUInt32(b, section + 36) & 0x01000000) != 0) { count = BitConverter.ToInt32(b, rel) - 1; rel += 10; }
                int to = Offset(r, rva, size);
                Buffer.BlockCopy(b, raw + (int)start, image, to, (int)size);
                for (int k = 0; k < count; k++, rel += 10) {
                    uint va = BitConverter.ToUInt32(b, rel);
                    if (va < start || va >= start + size) continue;
                    long target = symbols[BitConverter.ToUInt32(b, rel + 4)];
                    int type = BitConverter.ToUInt16(b, rel + 8), at = to + (int)(va - start);
                    if (type == 1) Put(image, at, BitConverter.GetBytes(BitConverter.ToUInt64(image, at) + (ulong)target + Base));
                    else Put(image, at, BitConverter.GetBytes((int)(BitConverter.ToInt32(image, at) + target - (type == 3 ? 0 : (long)rva + va - start + type))));
                }
            }
        }
        return image;
    }

    static void Put(byte[] image, int at, byte[] v) { Buffer.BlockCopy(v, 0, image, at, v.Length); }

    static int Offset(Recipe r, uint rva, uint size) {
        for (int i = 0; i < r.Sections.Length; i += 3)
            if (rva >= r.Sections[i] && rva + size <= r.Sections[i] + r.Sections[i + 1]) return (int)(r.Sections[i + 2] + rva - r.Sections[i]);
        throw new BuildException(Exit.Damaged, "address outside the engine");
    }

    // ---- shared
    public static string Sha(byte[] b) { using (var s = SHA256.Create()) return Hex(s.ComputeHash(b)); }
    public static string Sha(string path) {
        using (var s = SHA256.Create())
        using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan)) return Hex(s.ComputeHash(f));
    }
    static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }

    static void Wipe(string folder) {  // only the work folder of this program
        for (int i = 0; Directory.Exists(folder); i++)
            try { Directory.Delete(folder, true); }
            catch (IOException) { if (i == 20) throw; Thread.Sleep(100); }
            catch (UnauthorizedAccessException) { if (i == 20) throw; Thread.Sleep(100); }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileExW(string from, string to, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDiskFreeSpaceExW(string folder, out ulong free, out ulong total, out ulong all);
}

// Finished objects, each under its own SHA-256: what is there is checked before it counts.
sealed class Store {
    readonly string folder;
    public Store(string cache) { folder = cache; }
    public string Name(Unit u) { return u.Sha256 + ".obj"; }
    public string At(Unit u) { return Path.Combine(folder, Name(u)); }
    public bool Has(Unit u) {
        var p = At(u);
        if (!File.Exists(p)) return false;
        if (new FileInfo(p).Length == u.Size && Program.Sha(p) == u.Sha256) return true;
        File.Delete(p);
        return false;
    }
    public byte[] Read(Unit u) {
        var b = File.ReadAllBytes(At(u));
        if (Program.Sha(b) != u.Sha256) { File.Delete(At(u)); throw new BuildException(Exit.Mismatch, "an object changed on the disk: " + u.Name); }
        return b;
    }
    // Only the objects of this engine stay, for the next update.
    public void Keep(Recipe r) {
        var mine = new HashSet<string>(r.Units.Select(u => Name(u)), StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.GetFiles(folder, "*.obj"))
            if (!mine.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

static class Disc {
    // The game's executable from an ISO 9660 image, which is only read.
    public static byte[] Executable(string path, Recipe r) {
        try {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                var v = Read(f, 16 * 2048L, 2048);
                if (v[0] != 1 || Encoding.ASCII.GetString(v, 1, 5) != "CD001") throw Wrong("it is not an ISO 9660 image");
                uint size = BitConverter.ToUInt32(v, 166);
                if (size > 1 << 20) throw Wrong("its root folder is not valid");
                var d = Read(f, BitConverter.ToUInt32(v, 158) * 2048L, (int)size);
                for (int o = 0; o + 33 < d.Length; ) {
                    if (d[o] == 0) { o = (o / 2048 + 1) * 2048; continue; }
                    if (o + 33 + d[o + 32] > d.Length) break;
                    if (Encoding.ASCII.GetString(d, o + 33, d[o + 32]).Split(';')[0] == r.Elf) {
                        if (BitConverter.ToUInt32(d, o + 10) != r.ElfSize) throw Wrong("another version of the game");
                        var elf = Read(f, BitConverter.ToUInt32(d, o + 2) * 2048L, r.ElfSize);
                        if (Program.Sha(elf) != r.ElfSha256) throw Wrong("another version of the game, or a damaged image");
                        return elf;
                    }
                    o += d[o];
                }
                throw Wrong(r.Elf + " is not in it");
            }
        } catch (IOException x) { throw new BuildException(Exit.WrongDisc, "the disc image cannot be read: " + x.Message, x); }
        catch (UnauthorizedAccessException x) { throw new BuildException(Exit.WrongDisc, "the disc image cannot be read: " + x.Message, x); }
    }
    static BuildException Wrong(string why) { return new BuildException(Exit.WrongDisc, "this is not the disc image of Tekken 4 PAL (SCES-50878): " + why); }
    static byte[] Read(FileStream f, long at, int size) {
        var b = new byte[size];
        f.Position = at;
        for (int n = 0, k; n < size; n += k) if ((k = f.Read(b, n, size - n)) == 0) throw new EndOfStreamException("the file is cut short");
        return b;
    }
}

static class Translation {
    public static void Make(Recipe r, byte[] elf, string home, string work) {
        foreach (var f in Directory.GetFiles(Path.Combine(home, "include"), "*", SearchOption.AllDirectories)) {
            var to = Path.Combine(work, f.Substring(home.Length + 1));
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.Copy(f, to);
        }
        File.WriteAllBytes(Path.Combine(work, "game.elf"), elf);
        File.WriteAllBytes(Path.Combine(work, "entries.txt"), new byte[0]);
        File.Copy(Path.Combine(home, "probes.txt"), Path.Combine(work, "probes.txt"));
        var image = VuImage(elf);
        if (Program.Sha(image) != r.VuImageSha256) throw new BuildException(Exit.Mismatch, "unexpected VU1 program memory");
        foreach (var d in new[] { "ee", "vu", "programs" }) Directory.CreateDirectory(Path.Combine(work, d));
        foreach (var e in r.VuEntries) File.WriteAllBytes(Path.Combine(work, "programs", e + ".bin"), image);
        Exception bad = null;
        var ee = new Thread(delegate() {
            try { Tool.Run(Path.Combine(home, "bin", "eerecomp.exe"), new[] { "game.elf", "--entries", "entries.txt", "--out", "ee", "--stats", "--probes", "probes.txt" }, work, Exit.Failed); }
            catch (Exception x) { bad = x; }
        });
        ee.Start();
        try { Tool.Run(Path.Combine(home, "bin", "vurecomp.exe"), new[] { "programs", "vu" }, work, Exit.Failed); } finally { ee.Join(); }
        if (bad != null) throw bad as BuildException ?? new BuildException(Exit.Failed, bad.Message, bad);
        var there = new[] { "ee", "vu" }.SelectMany(d => Directory.GetFiles(Path.Combine(work, d)).Select(f => d + "/" + Path.GetFileName(f))).ToList();
        if (there.Count != r.Sources.Count) throw new BuildException(Exit.Mismatch, "the translation has " + there.Count + " files and not " + r.Sources.Count);
        foreach (var s in r.Sources) {
            var p = Path.Combine(work, s.Key.Replace('/', '\\'));
            if (!File.Exists(p) || Program.Sha(p) != s.Value) throw new BuildException(Exit.Mismatch, "unexpected translation: " + s.Key);
        }
    }

    // The 16 KiB of VU1 program memory: the MPG packets of the .vudata section up to those of VU0 (tools/vu_aot.py).
    static byte[] VuImage(byte[] b) {
        var image = new byte[16384];
        uint table = BitConverter.ToUInt32(b, 0x20);
        int size = BitConverter.ToUInt16(b, 0x2E), count = BitConverter.ToUInt16(b, 0x30), names = BitConverter.ToUInt16(b, 0x32);
        uint text = BitConverter.ToUInt32(b, (int)table + names * size + 16);
        for (int i = 0; i < count; i++) {
            int h = (int)table + i * size, name = (int)(text + BitConverter.ToUInt32(b, h));
            if (Encoding.ASCII.GetString(b, name, 8) != ".vudata\0") continue;
            int p = BitConverter.ToInt32(b, h + 16), end = p + BitConverter.ToInt32(b, h + 20);
            bool first = true;
            while (p + 4 <= end) {
                uint w = BitConverter.ToUInt32(b, p);
                p += 4;
                if ((w >> 24 & 0x7F) != 0x4A) continue;
                int n = (int)(w >> 16 & 0xFF), at = (int)(w & 0xFFFF) * 8;
                n = (n == 0 ? 256 : n) * 8;
                if (!first && at == 0) return image;
                Buffer.BlockCopy(b, p, image, at, n);
                first = false;
                p += n;
            }
        }
        return image;
    }
}

static class Tool {
    static readonly string[] Unwanted = { "CPATH", "C_INCLUDE_PATH", "CPLUS_INCLUDE_PATH", "INCLUDE", "CL", "_CL_", "CCC_OVERRIDE_OPTIONS", "CLANG_CONFIG_FILE_SYSTEM_DIR", "CLANG_CONFIG_FILE_USER_DIR", "SOURCE_DATE_EPOCH" };

    public static void Run(string exe, IEnumerable<string> args, string folder, Exit code) {
        var i = new ProcessStartInfo(exe, string.Join(" ", args.Select(a => a.IndexOf(' ') < 0 ? a : "\"" + a + "\""))) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = folder };
        foreach (var k in Unwanted) i.EnvironmentVariables.Remove(k);
        i.EnvironmentVariables["TMP"] = i.EnvironmentVariables["TEMP"] = folder;
        var said = new StringBuilder();
        DataReceivedEventHandler line = (s, e) => { if (e.Data != null) lock (said) if (said.Length < 3000) said.AppendLine(e.Data); };
        try {
            using (var p = new Process { StartInfo = i }) {
                p.OutputDataReceived += line;
                p.ErrorDataReceived += line;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new BuildException(said.ToString().IndexOf("no space left", StringComparison.OrdinalIgnoreCase) >= 0 ? Exit.NoSpace : code,
                                                              Path.GetFileName(exe) + " ended with code " + p.ExitCode + ": " + said);
            }
        } catch (Win32Exception x) { throw new BuildException(Exit.Damaged, Path.GetFileName(exe) + " does not start: " + x.Message, x); }
    }
}

static class Machine {
    [StructLayout(LayoutKind.Sequential)] struct Basic { public long a, b; public uint flags; public UIntPtr c, d; public uint e; public UIntPtr f; public uint g, h; }
    [StructLayout(LayoutKind.Sequential)] struct Extended { public Basic basic; public ulong r1, r2, r3, r4, r5, r6; public UIntPtr m1, m2, m3, PeakJob; }
    [StructLayout(LayoutKind.Sequential)] struct Accounting { public long User, Kernel, a, b; public uint c, d, e, f; }
    [StructLayout(LayoutKind.Sequential)] class Memory { public uint size = 64, load; public ulong total, free, a, b, c, d, e; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr a, string n);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr j, int c, ref Extended i, int n);
    [DllImport("kernel32.dll")] static extern bool QueryInformationJobObject(IntPtr j, int c, out Extended i, int n, IntPtr r);
    [DllImport("kernel32.dll")] static extern bool QueryInformationJobObject(IntPtr j, int c, out Accounting i, int n, IntPtr r);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] Memory m);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    static IntPtr job;

    // This program and its compilers: they end together, however it ends, and give way to the other programs.
    public static void OneFamily() {
        try { using (var me = Process.GetCurrentProcess()) me.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Win32Exception) { }
        job = CreateJobObjectW(IntPtr.Zero, null);
        var x = new Extended();
        x.basic.flags = 0x2000;  // KILL_ON_JOB_CLOSE
        SetInformationJobObject(job, 9, ref x, Marshal.SizeOf(typeof(Extended)));
        AssignProcessToJobObject(job, GetCurrentProcess());
    }

    public static long PeakMegabytes() {
        Extended x;
        return QueryInformationJobObject(job, 9, out x, Marshal.SizeOf(typeof(Extended)), IntPtr.Zero) ? (long)((ulong)x.PeakJob / 1048576) : 0;
    }
    public static long CpuSeconds() {
        Accounting x;
        return QueryInformationJobObject(job, 1, out x, Marshal.SizeOf(typeof(Accounting)), IntPtr.Zero) ? (x.User + x.Kernel) / 10000000 : 0;
    }
    public static long FreeMegabytes() {
        var m = new Memory();
        return GlobalMemoryStatusEx(m) ? (long)(m.free / 1048576) : long.MaxValue;
    }

    // Half of the logical processors (about one per core), 2 to 8, and no more than the free memory allows.
    public static int Jobs() {
        int n = Math.Min(8, Math.Max(2, Environment.ProcessorCount / 2));
        return (int)Math.Max(1, Math.Min(n, (FreeMegabytes() - 1000) / 400));
    }
}
}
