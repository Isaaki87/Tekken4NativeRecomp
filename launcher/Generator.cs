// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// The public package has no engine: builder\IronBuilder.exe makes it on this computer from the player's own disc (docs/BUILDING.md).
// What is finished stays in .ironbuilder, next to the launcher: stopping, closing the window or a power cut lose nothing but the
// pieces in progress. The engine appears whole and with the certified SHA-256, or it does not appear.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace T4Launcher {

public class GeneratorException : Exception {
    public readonly string Key;
    public GeneratorException(string key, string message) : base(message) { Key = key; }
}

public class Generator {
    public const string CacheName = ".ironbuilder";
    readonly Store store;
    public Generator(Store s) { store = s; }
    public string Exe { get { return Path.Combine(store.AppDir, "builder", "IronBuilder.exe"); } }
    public bool Available { get { return File.Exists(Exe); } }
    public string CacheDir { get { return Path.Combine(store.AppDir, CacheName); } }

    // The text of each way it can end (enum Exit in builder/IronBuilder.cs).
    static string KeyFor(int code) { return code == 3 ? "gen_disc" : code == 4 ? "gen_space" : code == 5 ? "gen_damaged" : code == 8 ? "gen_busy" : "gen_failed"; }

    // progress: percent, pieces done and pieces in all (0 when it is not compiling).
    public void Run(string iso, Action<int, int, int> progress, CancellationToken ct) {
        try {
            Directory.CreateDirectory(CacheDir);
            new DirectoryInfo(CacheDir).Attributes |= FileAttributes.Hidden;
            Directory.CreateDirectory(Path.Combine(store.AppDir, "engine"));
        } catch (UnauthorizedAccessException e) { throw new GeneratorException("gen_write", e.Message); }
        catch (IOException e) { throw new GeneratorException("gen_write", e.Message); }
        var said = new StringBuilder();
        var info = new ProcessStartInfo(Exe, string.Join(" ", new[] { "--disc", iso, "--out", store.AppDir, "--cache", CacheDir }.Select(Engine.Quote))) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = store.AppDir };
        DataReceivedEventHandler line = delegate(object s, DataReceivedEventArgs e) {
            if (e.Data == null) return;
            var w = e.Data.Split(' ');
            int percent, done = 0, all = 0;
            if (w.Length > 1 && w[0] == "PROGRESS" && int.TryParse(w[1], out percent)) {
                if (w.Length == 5) { int.TryParse(w[3], out done); int.TryParse(w[4], out all); }
                progress(percent, done, all);
            } else lock (said) if (said.Length < 8000) said.AppendLine(e.Data);
        };
        store.Log("generator started");
        try {
            using (var family = new Family())
            using (var p = new Process { StartInfo = info }) {
                p.OutputDataReceived += line;
                p.ErrorDataReceived += line;
                p.Start();
                family.Add(p);
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                while (!p.WaitForExit(100))
                    if (ct.IsCancellationRequested) {
                        family.End();
                        p.WaitForExit(10000);
                        store.Log("generator stopped by the player");
                        throw new OperationCanceledException(ct);
                    }
                p.WaitForExit();
                store.Log("generator ended, code " + p.ExitCode + ": " + said.ToString().Trim());
                if (p.ExitCode != 0) throw new GeneratorException(KeyFor(p.ExitCode), said.ToString());
            }
        } catch (Win32Exception e) {
            store.Log("generator: " + e.Message);
            throw new GeneratorException("gen_damaged", e.Message);
        }
        if (!File.Exists(Path.Combine(store.AppDir, "engine", "t4native.exe"))) throw new GeneratorException("gen_failed", "no engine");
    }

    // The generator and its compilers end with the launcher, however it ends.
    sealed class Family : IDisposable {
        [StructLayout(LayoutKind.Sequential)] struct Basic { public long a, b; public uint flags; public UIntPtr c, d; public uint e; public UIntPtr f; public uint g, h; }
        [StructLayout(LayoutKind.Sequential)] struct Extended { public Basic basic; public ulong r1, r2, r3, r4, r5, r6; public UIntPtr m1, m2, m3, m4; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string n);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr j, int c, ref Extended i, uint n);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
        [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr j, uint c);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        readonly IntPtr h = CreateJobObject(IntPtr.Zero, null);
        public Family() {
            var x = new Extended();
            x.basic.flags = 0x2000;  // KILL_ON_JOB_CLOSE
            SetInformationJobObject(h, 9, ref x, (uint)Marshal.SizeOf(typeof(Extended)));
        }
        public void Add(Process p) { AssignProcessToJobObject(h, p.Handle); }
        public void End() { TerminateJobObject(h, 1); }
        public void Dispose() { CloseHandle(h); }
    }
}
}
