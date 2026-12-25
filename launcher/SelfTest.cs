// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Launcher self-test, without the window: Launcher.exe --self-test <result file> [<iso>]
// Uses T4_LAUNCHER_DATA as the data folder when set (tests only). Exit code 0 when every check passes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Input;

namespace T4Launcher {

public static class SelfTest {
    static StringBuilder report = new StringBuilder();
    static int failures;

    static void Check(string name, bool ok, string detail = "") {
        report.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " — " + detail : ""));
        if (!ok) failures++;
    }

    static string Expect(Action a) {
        try { a(); return "no error"; } catch (DiscException e) { return e.Key; } catch (Exception e) { return e.GetType().Name; }
    }

    public static int Run(string[] args) {
        var output = args.Length > 1 ? args[1] : "selftest.txt";
        try {
            Body(args);
        } catch (Exception e) {
            Check("unexpected exception", false, e.ToString());
        }
        report.AppendLine(failures == 0 ? "RESULT PASS" : "RESULT FAIL (" + failures + ")");
        File.WriteAllText(output, report.ToString(), new UTF8Encoding(false));
        return failures == 0 ? 0 : 1;
    }

    static bool IsDefault(Settings s) {
        return s.Refresh == 60 && s.Aspect == "4:3" && s.Scale == "1" && s.Api == "d3d11" && s.Output == "native" && s.Upscale == "bilinear" && !s.SeamWeld && s.Fullscreen && s.VSync;
    }

    static void Body(string[] args) {
        report.AppendLine("Tekken 4 Native Recomp launcher " + Product.Version + " self-test " + DateTime.Now.ToString("s"));
        // Texts: five languages, same placeholders in each.
        foreach (var p in Lang.Problems()) Check("text " + p, false);
        Check("texts: 5 languages, placeholders consistent", !Lang.Problems().Any());
        Check("language from Windows is one of the five", Lang.Codes.Contains(Lang.Effective("")));
        Check("language kept when valid", Lang.Effective("de") == "de" && Lang.Effective("xx") == Lang.Effective(""));

        // Settings: JSON round trip, invalid entries dropped.
        var tmp = Path.Combine(Path.GetTempPath(), "t4l-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try {
            var s = new Settings { Language = "it", Volume = 140, Gamepad = "Pad\r\nkey_x = 1" };
            s.Keys["cross"] = "Space"; s.Keys["circle"] = "Escape"; s.Keys["bogus"] = "A";
            s.Pads["cross"] = "b"; s.Pads["l2"] = "a"; s.Pads["circle"] = "nonsense";
            s.Validate();
            var f = Path.Combine(tmp, "s.json");
            Json.Write(f, s);
            Json.Write(f, s);  // replace path: keeps .bak
            var r = Json.Read<Settings>(f);
            r.Validate();
            Check("settings round trip", r.Language == "it" && r.Volume == 100 && r.Keys.Count == 1 && r.Keys["cross"] == "Space" &&
                  r.Pads.Count == 1 && r.Pads["cross"] == "b" && File.Exists(f + ".bak"));
            Check("gamepad name cannot inject configuration lines", !r.Gamepad.Contains("\n") && !r.Gamepad.Contains("="), r.Gamepad);
            File.WriteAllText(f, "{\"Language\":\"es\"}");
            var partial = Json.Read<Settings>(f);
            Check("entries missing from the file keep their defaults", partial.Audio && partial.Volume == 100 && partial.Keys != null &&
                  partial.Language == "es");
            partial.Validate();
            Check("graphics defaults", IsDefault(partial) && IsDefault(new Settings()) && Profile.Current(partial) == "original");
            var odd = new Settings { Refresh = 75, Aspect = "21:9", Scale = "6", Api = "opengl", Output = "480", Upscale = "x\napi = d3d11" };
            odd.Validate();
            Check("unknown values fall back to the defaults", IsDefault(odd));
            // Settings of v0.2.0 (its three names), and going back to it.
            foreach (var old in new[] { "original=1", "hd=2", "ultra=3" }) {
                var kv = old.Split('=');
                File.WriteAllText(f, "{\"Format\":1,\"Graphics\":\"" + kv[0] + "\",\"Aspect\":\"16:9\",\"Refresh\":50,\"Volume\":35,\"Fullscreen\":false,\"VSync\":false,\"Keys\":{\"cross\":\"P\"}}");
                var m = Json.Read<Settings>(f);
                m.Validate();
                Check("v0.2.0 settings: " + kv[0] + " becomes x" + kv[1], m.Scale == kv[1] && m.Aspect == "16:9" && m.Refresh == 50 && m.Volume == 35 && m.Keys["cross"] == "P" &&
                      !m.SeamWeld && m.Api == "auto" && m.Upscale == "auto" && !m.Fullscreen && !m.VSync && m.Graphics == kv[0] && m.Format == Settings.CurrentFormat);
            }
            var full = new Settings { Scale = "1.75", Api = "d3d12", Output = "1440", Upscale = "ironscaler", SeamWeld = true, Fullscreen = true, VSync = true, Refresh = 50,
                                      Aspect = "16:9", Audio = false, Volume = 5, CloseOnPlay = true, Language = "de" };
            Json.Write(f, full);
            var back = Json.Read<Settings>(f);
            back.Validate();
            Check("every new setting survives the file", back.Scale == "1.75" && back.Api == "d3d12" && back.Output == "1440" && back.Upscale == "ironscaler" && back.SeamWeld &&
                  back.Fullscreen && back.VSync && back.Refresh == 50 && back.Aspect == "16:9" && !back.Audio && back.Volume == 5 && back.CloseOnPlay && back.Language == "de");
            foreach (var p in Profile.All) {
                var t = new Settings { Api = "d3d11", VSync = true, Volume = 20, Scale = "3", SeamWeld = true };
                p.Apply(t);
                Check("profile " + p.Id + " recognised, and leaves the rest", Profile.Current(t) == p.Id && t.Api == "d3d11" && t.VSync && t.Volume == 20 && !t.SeamWeld);
                if (p.Id != "original") { t.Api = "vulkan"; t.VSync = false; t.Fullscreen = false; p.Apply(t); Check("profile " + p.Id + " keeps API, VSync and window", Profile.Current(t) == p.Id && t.Api == "vulkan" && !t.VSync && !t.Fullscreen); }
            }
            File.WriteAllText(f, "{ not json");
            Check("unreadable settings detected", Expect(delegate { Json.Read<Settings>(f); }) != "no error");
        } finally {
            Directory.Delete(tmp, true);
        }

        // Names and folders that a report must not carry.
        var who = new Settings { IsoPath = @"D:\My Games\T4 mine.iso" };
        var dirty = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\x | " + Environment.MachineName + " | " + who.IsoPath + " | D:/My Games/T4 mine.iso | \"E:\\Other\\old one.ISO\" | someone@example.com | " + Environment.UserName;
        var clean = Diagnostics.Clean(dirty, who);
        Check("report without personal data", clean.IndexOf(Environment.UserName, StringComparison.OrdinalIgnoreCase) < 0 && clean.IndexOf(Environment.MachineName, StringComparison.OrdinalIgnoreCase) < 0 &&
              !clean.Contains("mine") && !clean.Contains("My Games") && !clean.Contains("old one") && !clean.Contains("example.com"), clean);

        // Updates: versions, no key in this file means no search, the shader cache goes only when its format changes.
        var order = new[] { "0.2.9", "0.3.0-f5", "0.3.0-rc.2", "0.3.0-rc.10", "0.3.0", "0.10.0", "1.0.0" }.Select(IronUpdater.SemVersion.Parse).ToList();
        Check("versions in order", Enumerable.Range(0, order.Count - 1).All(i => order[i].CompareTo(order[i + 1]) < 0) && IronUpdater.SemVersion.Parse("v0.3.0+x").CompareTo(order[4]) == 0 &&
              new[] { "0.3", "x", "", null, "01.0.0", "1.0.0-01", "1.0.0 ", "1.0.0\n", "9999999999.0.0" }.All(x => { IronUpdater.SemVersion v; return !IronUpdater.SemVersion.TryParse(x, out v); }));
        Check("updater texts: five languages", IronUpdater.Texts.Rows.All(r => r.Value.Length == 5 && r.Value.All(t => t.Length > 0)));
        var fresh = new Settings();
        Check("updates: looks at the opening, never installs by itself nor takes previews unless told", fresh.UpdateCheck && !fresh.UpdateAuto && !fresh.UpdatePreview);
        var caches = Path.Combine(Path.GetTempPath(), "t4c-" + Guid.NewGuid().ToString("N"));
        try {
            foreach (var f in new[] { @"shaders\pipelines.bin", @"cache\" + DiscIdentity.ElfName, @"cards\Card1.ps2" }) { Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(caches, f))); File.WriteAllText(Path.Combine(caches, f), f); }
            bool kept = !Caches.Check(caches) && !Caches.Check(caches) && File.Exists(Path.Combine(caches, @"shaders\pipelines.bin"));
            bool gone = Caches.Check(caches, "2") && !Directory.Exists(Path.Combine(caches, "shaders")) && File.Exists(Path.Combine(caches, @"cards\Card1.ps2")) && File.Exists(Path.Combine(caches, "cache", DiscIdentity.ElfName));
            Check("caches: kept in the same format, only the incompatible one removed", kept && gone && !Caches.Check(caches, "2"));
        } finally { Directory.Delete(caches, true); }

        // One launcher per data folder; the second calls the first.
        using (var called = new ManualResetEvent(false))
        using (var first = new SingleInstance(@"C:\t4 selftest\" + Guid.NewGuid().ToString("N"))) {
            first.OnCall(delegate { called.Set(); });
            Check("single instance: first", first.First);
        }

        // Gamepad: Xbox and Sony buttons, the stick, and one press at a time.
        Check("gamepad buttons", PadReader.FromXInput(0x1000, 0, 0) == Nav.Accept && PadReader.FromXInput(0x2000, 0, 0) == Nav.Back && PadReader.FromXInput(0x10, 0, 0) == Nav.Play &&
              PadReader.FromXInput(0x100, 0, 0) == Nav.PreviousPage && PadReader.FromXInput(0x200, 0, 0) == Nav.NextPage && PadReader.FromXInput(1, 0, 0) == Nav.Up &&
              PadReader.FromXInput(0, 0, -30000) == Nav.Down && PadReader.FromXInput(0, 30000, 9000) == Nav.Right && PadReader.FromXInput(0, 9000, 9000) == Nav.None &&
              PadReader.FromSony(2, 65535, 32768, 32768) == Nav.Accept && PadReader.FromSony(0, 18000, 32768, 32768) == Nav.Down && PadReader.FromSony(0, 0, 32768, 32768) == Nav.Up &&
              PadReader.FromSony(0, 65535, 0, 32768) == Nav.Left && PadReader.FromSony(0, 65535, 32768, 32768) == Nav.None);
        var reader = new PadReader();
        PadState live = null;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 250; i++) live = reader.Read();  // ten seconds of the window's own pace
        Check("gamepad: the real reader answers", live != null && clock.ElapsedMilliseconds < 1000,
              (live != null && live.Connected ? "one connected" : "none connected") + ", 250 reads in " + clock.ElapsedMilliseconds + " ms");
        var rep = new PadRepeater();
        var got = new[] { rep.Step(Nav.Accept, 0), rep.Step(Nav.None, 10), rep.Step(Nav.Down, 20), rep.Step(Nav.Down, 60), rep.Step(Nav.Down, 460), rep.Step(Nav.Down, 500), rep.Step(Nav.Down, 580),
                          rep.Step(Nav.None, 600), rep.Step(Nav.Accept, 610), rep.Step(Nav.Accept, 5000) };
        Check("gamepad: held button of the game ignored, directions repeat, buttons do not",
              got.SequenceEqual(new[] { Nav.None, Nav.None, Nav.Down, Nav.None, Nav.Down, Nav.None, Nav.Down, Nav.None, Nav.Accept, Nav.None }), string.Join(" ", got));

        // Why the game ended.
        var logFile = Path.Combine(Path.GetTempPath(), "t4l-" + Guid.NewGuid().ToString("N") + ".log");
        File.WriteAllText(logFile, "[host] x\n[host] IronGS init failed: no Vulkan 1.2\n");
        string detail, reason = EngineLog.Reason(logFile, out detail);
        File.Delete(logFile);
        Check("graphics failure recognised in the log", reason == "err_gfx" && detail == "no Vulkan 1.2");

        // Key names: every name the window can produce is accepted by the settings check.
        var names = Enum.GetValues(typeof(Key)).Cast<Key>().Select(k => Shell.KeyName(k)).Where(n => n != null).Distinct().ToList();
        var bad = names.Where(n => !Bindings.IsKeyName(n)).ToList();
        Check("all " + names.Count + " key names valid", bad.Count == 0, string.Join(" ", bad));
        Check("Esc and F11 refused", !Bindings.IsKeyName("Escape") && !Bindings.IsKeyName("F11") && Shell.KeyName(Key.F11) == null);
        Check("defaults cover every pad button", Bindings.PadButtons.All(b => Bindings.DefaultPads.ContainsKey(b)));

        // Command-line quoting (paths with spaces, brackets, quotes, trailing backslash).
        Check("quote", Engine.Quote(@"C:\a b\[x] (y)\t.iso") == "\"C:\\a b\\[x] (y)\\t.iso\"" && Engine.Quote(@"C:\x") == @"C:\x" &&
              Engine.Quote("a\"b") == "\"a\\\"b\"" && Engine.Quote(@"C:\a b\") == "\"C:\\a b\\\\\"");

        // Disc checks on files that are not the disc.
        var dir = Path.Combine(Path.GetTempPath(), "t4l disc [ñ] (" + Guid.NewGuid().ToString("N").Substring(0, 6) + ")");
        Directory.CreateDirectory(dir);
        try {
            var cue = Path.Combine(dir, "game.cue");
            File.WriteAllText(cue, "FILE x");
            Check("cue refused as format", Expect(delegate { Disc.CheckStructure(cue); }) == "err_format");
            var small = Path.Combine(dir, "small.iso");
            File.WriteAllBytes(small, new byte[40000]);
            Check("wrong size refused", Expect(delegate { Disc.CheckStructure(small); }) == "err_size");
            Check("search does not take other files", IsoFinder.Find(new[] { dir }, 2, TimeSpan.FromSeconds(5), CancellationToken.None).Count == 0);
            Check("missing file refused", Expect(delegate { Disc.CheckStructure(Path.Combine(dir, "none.iso")); }) == "err_notfound");
        } finally {
            Directory.Delete(dir, true);
        }

        // The Visual C++ runtime: missing, old, next to the engine, and the one of this PC.
        var vc = Path.Combine(Path.GetTempPath(), "t4l vc " + Guid.NewGuid().ToString("N").Substring(0, 6));
        Directory.CreateDirectory(Path.Combine(vc, "engine"));
        var windows = VcRuntime.Folder;
        try {
            var beside = Path.Combine(vc, "engine");
            Check("visual c++ runtime of this PC accepted", VcRuntime.Missing(beside) == null, VcRuntime.Missing(beside) ?? "");
            VcRuntime.Folder = vc;
            Check("visual c++ runtime missing: noticed", VcRuntime.Missing(beside) == "msvcp140.dll");
            foreach (var f in VcRuntime.Files) File.Copy(Path.Combine(windows, f), Path.Combine(vc, f));
            Check("visual c++ runtime complete", VcRuntime.Missing(beside) == null);
            File.WriteAllBytes(Path.Combine(vc, "vcruntime140_1.dll"), new byte[16]);  // no version: older than any
            Check("visual c++ runtime too old: noticed", VcRuntime.Missing(beside) == "vcruntime140_1.dll");
            File.WriteAllBytes(Path.Combine(beside, "vcruntime140_1.dll"), new byte[16]);
            Check("visual c++ runtime next to the engine: enough", VcRuntime.Missing(beside) == null);
        } finally { VcRuntime.Folder = windows; Directory.Delete(vc, true); }

        // Engine catalog: the files listed pass, a changed byte, a missing file or an unlisted DLL is refused,
        // and the verified files cannot be written while they are held.
        var eng = Path.Combine(Path.GetTempPath(), "t4l engine [ñ] (" + Guid.NewGuid().ToString("N").Substring(0, 6) + ")");
        Directory.CreateDirectory(eng);
        try {
            File.WriteAllBytes(Path.Combine(eng, "t4native.exe"), Encoding.ASCII.GetBytes("engine"));
            File.WriteAllBytes(Path.Combine(eng, "vcruntime140.dll"), Encoding.ASCII.GetBytes("runtime"));
            var cat = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
                {"t4native.exe", Disc.Sha256(Path.Combine(eng, "t4native.exe"), null, CancellationToken.None)},
                {"vcruntime140.dll", Disc.Sha256(Path.Combine(eng, "vcruntime140.dll"), null, CancellationToken.None)} };
            string refused = "";
            using (var held = EngineCatalog.Verify(eng, cat)) {
                Check("engine catalog: listed files pass", held.Files.Count == 2);
                Check("engine catalog: verified files locked against writing",
                      Expect(delegate { File.WriteAllText(Path.Combine(eng, "t4native.exe"), "x"); }) == "IOException");
            }
            File.WriteAllBytes(Path.Combine(eng, "t4native.exe"), Encoding.ASCII.GetBytes("enginE"));
            try { EngineCatalog.Verify(eng, cat).Dispose(); } catch (EngineIntegrityException e) { refused = e.File; }
            Check("engine catalog: modified engine refused", refused == "t4native.exe", refused);
            File.WriteAllBytes(Path.Combine(eng, "t4native.exe"), Encoding.ASCII.GetBytes("engine"));
            File.WriteAllBytes(Path.Combine(eng, "version.dll"), new byte[16]);
            refused = "";
            try { EngineCatalog.Verify(eng, cat).Dispose(); } catch (EngineIntegrityException e) { refused = e.File; }
            Check("engine catalog: unlisted DLL refused", refused == "version.dll", refused);
            File.Delete(Path.Combine(eng, "version.dll"));
            File.Delete(Path.Combine(eng, "vcruntime140.dll"));
            refused = "";
            try { EngineCatalog.Verify(eng, cat).Dispose(); } catch (EngineIntegrityException e) { refused = e.File; }
            Check("engine catalog: missing file refused", refused == "vcruntime140.dll", refused);
            var embedded = EngineCatalog.Embedded();
            report.AppendLine("embedded engine catalog: " + (embedded.Count == 0 ? "none (source build)" :
                              string.Join(", ", embedded.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + " " + k.Value.Substring(0, 8)))));
            Check("embedded engine catalog readable", embedded.Count == 0 || embedded.ContainsKey("t4native.exe"));
        } finally {
            Directory.Delete(eng, true);
        }

        // The real disc, when given: structure, preparation into a data folder, quick second check, ini.
        if (args.Length > 2) {
            var iso = args[2];
            var sw = Stopwatch.StartNew();
            Check("disc structure and boot ELF", Expect(delegate { Disc.CheckStructure(iso); }) == "no error", sw.ElapsedMilliseconds + " ms");
            var store = new Store();
            report.AppendLine("data folder: " + store.Root);
            var prep = new Preparation(store);
            store.Config.IsoVerified = false;
            sw.Restart();
            var r1 = Expect(delegate { prep.Run(iso, delegate { }, CancellationToken.None); });
            Check("preparation (full SHA-256)", r1 == "no error" && prep.Ready, r1 + ", " + sw.ElapsedMilliseconds + " ms");
            File.Delete(store.ElfPath);  // an incomplete installation: the next check restores it
            Check("missing boot ELF detected", !prep.Ready);
            sw.Restart();
            var r2 = Expect(delegate { prep.Run(iso, delegate { }, CancellationToken.None); });
            Check("recovery without the full hash", r2 == "no error" && prep.Ready && sw.ElapsedMilliseconds < 20000, r2 + ", " + sw.ElapsedMilliseconds + " ms");
            store.Config.Language = "fr";
            store.Config.Keys["cross"] = "Space";
            store.WriteIni();
            var ini = File.ReadAllText(store.IniPath);
            Check("ini: language, keys, pads", ini.Contains("language = fr") && ini.Contains("key_cross = Space") && ini.Contains("pad_cross = a") && !ini.Contains("video_mode"));
            foreach (var line in new[] { "refresh = 60", "aspect = 4:3", "scale = 1\r\n", "api = d3d11", "output = native", "upscale = bilinear", "seam_weld = 0", "fullscreen = 1", "vsync = 1" })
                Check("ini default: " + line.Trim(), ini.Contains(line));
            var reread = new Store();
            Check("settings persist", reread.Config.IsoVerified && reread.Config.IsoPath == iso);
        }
    }
}
}
