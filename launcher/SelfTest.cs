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
            File.WriteAllText(f, "{\"Format\":1,\"Language\":\"es\"}");
            var partial = Json.Read<Settings>(f);
            Check("entries missing from the file keep their defaults", partial.Audio && partial.Volume == 100 && partial.Keys != null &&
                  partial.Language == "es");
            Check("video selectors default to 60 Hz, 4:3 and Original", partial.Refresh == 60 && partial.Aspect == "4:3" && partial.Graphics == "original");
            var odd = new Settings { Refresh = 75, Aspect = "21:9", Graphics = "x6" };
            odd.Validate();
            Check("unknown refresh, aspect or graphics falls back to 60 Hz, 4:3 and Original", odd.Refresh == 60 && odd.Aspect == "4:3" && odd.Graphics == "original");
            File.WriteAllText(f, "{ not json");
            Check("unreadable settings detected", Expect(delegate { Json.Read<Settings>(f); }) != "no error");
        } finally {
            Directory.Delete(tmp, true);
        }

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
            Check("missing file refused", Expect(delegate { Disc.CheckStructure(Path.Combine(dir, "none.iso")); }) == "err_notfound");
        } finally {
            Directory.Delete(dir, true);
        }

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
            Check("ini: language, keys, pads", ini.Contains("language = fr") && ini.Contains("key_cross = Space") && ini.Contains("pad_cross = a") &&
                  !ini.Contains("video_mode") && ini.Contains("refresh = 60") && ini.Contains("aspect = 4:3") && ini.Contains("graphics = original"));
            store.Config.Refresh = 50;
            store.Config.Aspect = "16:9";
            store.Config.Graphics = "ultra";
            store.WriteIni();
            ini = File.ReadAllText(store.IniPath);
            Check("ini: 50 Hz, 16:9 and Ultra", ini.Contains("refresh = 50") && ini.Contains("aspect = 16:9") && ini.Contains("graphics = ultra"));
            store.Config.Graphics = "hd";
            store.WriteIni();
            Check("ini: HD", File.ReadAllText(store.IniPath).Contains("graphics = hd"));
            store.Config.Graphics = "original";
            store.Config.Refresh = 60;
            store.Config.Aspect = "4:3";
            var reread = new Store();
            Check("settings persist", reread.Config.IsoVerified && reread.Config.IsoPath == iso);
        }
    }
}
}
