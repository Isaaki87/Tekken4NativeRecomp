// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Tests of the real window, never shown: it is placed outside the screen, without taking the focus, and moved with a
// gamepad of the test. Launcher.exe --ui-test layout|flow <folder for pictures and result> [<iso> [<memory card>]]
// with T4_LAUNCHER_DATA. The engine runs with its window hidden and a silent audio device.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace T4Launcher {

public static class UiTest {
    class TestPad : PadReader {
        public Nav Held;
        public override PadState Read() { return new PadState { Connected = true, Held = Held }; }
    }

    static readonly StringBuilder report = new StringBuilder();
    static int failures;
    static string dir;
    static TestPad pad;
    static Shell shell;
    static Store store;

    static void Check(string name, bool ok, string detail = "") {
        var line = (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " — " + detail : "");
        report.AppendLine(line);
        File.WriteAllText(Path.Combine(dir, "result.txt"), report.ToString(), new UTF8Encoding(false));
        if (!ok) failures++;
    }

    static bool Wait(Func<bool> done, int ms) {
        var clock = Stopwatch.StartNew();
        while (!done()) {
            if (clock.ElapsedMilliseconds > ms) return false;
            var frame = new DispatcherFrame();
            var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(15) };
            t.Tick += delegate { t.Stop(); frame.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(frame);
        }
        return true;
    }

    static Shell Open(double w, double h) {
        pad = new TestPad();
        shell = new Shell(store, pad) { testing = true, WindowState = WindowState.Normal, WindowStartupLocation = WindowStartupLocation.Manual, WindowStyle = WindowStyle.None,
                                        ResizeMode = ResizeMode.NoResize, Left = -20000, Top = -20000, Width = w, Height = h, ShowActivated = false, ShowInTaskbar = false };
        shell.Show();
        return shell;
    }

    // One press of the test pad through the whole path: reader, repeater, window.
    static void Pad(params Nav[] list) {
        foreach (var n in list) {
            pad.Held = Nav.None; shell.PadTick();
            pad.Held = n; shell.PadTick();
            pad.Held = Nav.None; shell.PadTick();
            shell.UpdateLayout();
        }
    }

    static void Picture(string name, double dpi) {
        shell.UpdateLayout();
        var r = shell.Picture;
        var b = new RenderTargetBitmap((int)Math.Round(r.ActualWidth * dpi), (int)Math.Round(r.ActualHeight * dpi), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
        b.Render(r);
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(b));
        using (var f = File.Create(Path.Combine(dir, name + ".png"))) e.Save(f);
    }

    static IEnumerable<T> Under<T>(DependencyObject d) where T : DependencyObject {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) {
            var c = VisualTreeHelper.GetChild(d, i);
            if (c is T) yield return (T)c;
            foreach (var x in Under<T>(c)) yield return x;
        }
    }

    // What does not fit sideways: buttons out of the window, words cut, texts wider than their place.
    static List<string> Misfits() {
        shell.UpdateLayout();
        var bad = new List<string>();
        var root = shell.Picture;
        foreach (var t in Under<TextBlock>(root)) {
            if (!t.IsVisible || t.ActualWidth == 0 || string.IsNullOrEmpty(t.Text)) continue;
            var r = t.TransformToAncestor(root).TransformBounds(new Rect(t.RenderSize));
            var wordWidth = t.Text.Split(' ', '\n').Max(w => new FormattedText(w, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, Brushes.White, 1.0).WidthIncludingTrailingWhitespace);
            if (r.Left < -0.5 || r.Right > root.ActualWidth + 0.5) bad.Add("outside: " + t.Text);
            else if (System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(t) != null) bad.Add("cut: " + t.Text);
            else if (wordWidth > t.ActualWidth + 1.5 && t.TextWrapping == TextWrapping.Wrap) bad.Add("word split: " + t.Text);
        }
        return bad;
    }

    // Every enabled control can be reached with the directions alone, starting at the page's own cursor.
    static List<string> Unreachable() {
        var seen = new HashSet<string>();
        var todo = new Queue<string>();
        todo.Enqueue(shell.CursorId);
        while (todo.Count > 0) {
            var id = todo.Dequeue();
            if (!seen.Add(id)) continue;
            foreach (var n in new[] { Nav.Up, Nav.Down, Nav.Left, Nav.Right }) {
                shell.PutCursor(id);
                if ((n == Nav.Left || n == Nav.Right) && shell.Steps(id)) continue;
                Pad(n);
                if (!seen.Contains(shell.CursorId)) todo.Enqueue(shell.CursorId);
            }
        }
        return shell.All().Where(b => b.IsEnabled && !seen.Contains(b.Uid)).Select(b => b.Uid).ToList();
    }

    static void Choose(string page, string id, string value) {
        if (shell.page != page) shell.Go(page);
        shell.UpdateLayout();
        shell.PutCursor(id);
        Pad(Nav.Accept);
        shell.PutCursor("pick_" + value);
        if (shell.CursorId != "pick_" + value) { Check("option " + id + " = " + value, false, "at " + shell.CursorId); return; }
        Pad(Nav.Accept);
    }

    public static int Run(string[] args) {
        dir = Path.GetFullPath(args[2]);
        Directory.CreateDirectory(dir);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Engine.TestEnvironment["T4_HIDDEN"] = "1";
        Engine.TestEnvironment["SDL_AUDIO_DRIVER"] = "dummy";
        try {
            store = new Store();
            if (args[1] == "layout") Layout();
            else if (args[1] == "generate") Generate(args[3]);
            else if (args[1].StartsWith("update-", StringComparison.Ordinal)) Update(args[1].Substring(7));
            else Flow(args[3], args.Length > 4 ? args[4] : null);
        } catch (Exception e) { Check("unexpected exception", false, e.ToString()); }
        report.AppendLine(failures == 0 ? "RESULT PASS" : "RESULT FAIL (" + failures + ")");
        File.WriteAllText(Path.Combine(dir, "result.txt"), report.ToString(), new UTF8Encoding(false));
        return failures == 0 ? 0 : 1;
    }

    static void Layout() {
        Shell.SearchPlaces = () => new List<string>();
        store.Config.Language = "es";
        Open(1080, 760);
        Check("engine answers (system, cheats, gamepads)", Wait(() => shell.Idle, 30000) && shell.sys != null && shell.cheats != null);
        // As with a version found and another one kept: the page has all its controls.
        shell.updates.State = UpdateState.Found;
        shell.updates.Previous = "0.3.0-rc.10";
        shell.updates.Offer = new IronUpdater.Offer { Version = IronUpdater.SemVersion.Parse("0.10.0-rc.10"), Manifest = new IronUpdater.UpdateManifest { Size = 28543636, Notes = new Dictionary<string, string> {
            { "en", string.Join("\n", Enumerable.Repeat("- A line of the news, long enough to need a second one in a small window.", 20)) } } } };
        // width, height, scale of the screen, name
        var sizes = new[] { Tuple.Create(1080.0, 744.0, 1.0, "pc"), Tuple.Create(1280.0, 720.0, 1.5, "allyx-150"), Tuple.Create(960.0, 540.0, 2.0, "allyx-200"),
                            Tuple.Create(853.0, 480.0, 1.5, "720p-150"), Tuple.Create(640.0, 400.0, 1.0, "640x400"), Tuple.Create(480.0, 320.0, 2.0, "min") };
        var pages = new[] { "play", "graphics", "cheats", "system/general", "system/controls", "system/diagnostics" };
        foreach (var size in sizes) {
            shell.Width = size.Item1; shell.Height = size.Item2;
            foreach (var lang in Lang.Codes) {
                Lang.Current = lang;
                var bad = new List<string>();
                foreach (var p in pages) {
                    var parts = p.Split('/');
                    if (parts.Length > 1) shell.tab = parts[1];
                    shell.Go(parts[0]);
                    bad.AddRange(Misfits().Select(x => p + " " + x));
                    if (lang == "es") {
                        Picture(size.Item4 + "_" + p.Replace('/', '-'), size.Item3);
                        var lost = Unreachable();
                        Check("gamepad reaches everything: " + size.Item4 + " " + p, lost.Count == 0, string.Join(" ", lost));
                    } else if (size.Item4 == "pc" && p == "graphics") Picture("lang-" + lang, 1);
                }
                Check("texts fit: " + size.Item4 + " " + lang, bad.Count == 0, string.Join(" | ", bad.Take(6)));
            }
        }
        Lang.Current = "es";
        // Panels at the smallest size: they fit and their buttons are inside the window.
        foreach (var id in new[] { "graphics/profile", "graphics/api", "graphics/graphics_reset", "cheats/cheats_enabled", "play/iso_find", "play/upd_show", "system/upd_back" }) {
            var parts = id.Split('/');
            shell.tab = "general";
            shell.Go(parts[0]);
            shell.UpdateLayout();
            shell.PutCursor(parts[1]);
            Pad(Nav.Accept);
            Wait(() => shell.overlay != null, 3000);
            bool inside = shell.overlay != null && shell.All().Where(b => b.Uid == "cancel" || b.Uid == "ok" || b.Uid == "yes").All(b => {
                var r = b.TransformToAncestor(shell.Picture).TransformBounds(new Rect(b.RenderSize));
                return r.Bottom <= shell.Picture.ActualHeight + 0.5 && r.Right <= shell.Picture.ActualWidth + 0.5 && r.Top >= 0; });
            var bad = Misfits();
            Check("panel at 480x320: " + parts[1], inside && bad.Count == 0, string.Join(" | ", bad.Take(3)));
            Picture("panel-" + parts[1], 2);
            var lost = Unreachable();
            Check("gamepad inside the panel: " + parts[1], lost.Count == 0, string.Join(" ", lost));
            Pad(Nav.Back);
            Check("B closes the panel and returns to its control: " + parts[1], shell.overlay == null && shell.CursorId == parts[1], shell.CursorId);
        }
        // Without the Visual C++ runtime: explained with Microsoft's installer, in every language, nothing starts; and back after installing it.
        var windows = VcRuntime.Folder;
        VcRuntime.Folder = dir;
        shell.Go("play");
        foreach (var lang in Lang.Codes) {
            Lang.Current = lang;
            shell.AskRuntime();
            var bad = Misfits();
            Check("no Visual C++ runtime: explained, " + lang, shell.overlay != null && shell.Find("yes") != null && !shell.playing && bad.Count == 0, string.Join(" | ", bad.Take(3)));
            if (lang == "es") Picture("panel-runtime", 2);
            Pad(Nav.Back);
        }
        Lang.Current = "es";
        shell.AskRuntime();
        VcRuntime.Folder = windows;
        shell.RuntimeBack();
        Check("the runtime is there again: the panel closes and the engine is asked", shell.overlay == null && Wait(() => shell.Idle, 30000) && shell.sys != null);
        // The reasons not to update, all of them, in every language and at the smallest size.
        shell.tab = "general";
        shell.updates.State = UpdateState.Refused;
        shell.updates.Refused = "0.10.0";
        foreach (var lang in Lang.Codes) {
            Lang.Current = lang;
            var bad = new List<string>();
            foreach (var why in IronUpdater.Texts.Rows.Keys.SkipWhile(k => k != "unknown")) { shell.updates.Why = why; shell.Go("system"); bad.AddRange(Misfits()); }
            Check("reasons of the updater fit: " + lang, bad.Count == 0, string.Join(" | ", bad.Take(3)));
        }
        Lang.Current = "es";
        shell.Go("play");
        Wait(() => false, 3000);  // the hundreds of pages just built are collected first
        // What the open window costs while nobody touches it (its own gamepad clock included).
        var self = Process.GetCurrentProcess();
        var cpu = self.TotalProcessorTime;
        var quiet = new DispatcherFrame();
        var end = new Timer(delegate { quiet.Continue = false; }, null, 6000, Timeout.Infinite);
        Dispatcher.PushFrame(quiet);
        end.Dispose();
        self.Refresh();
        var ms = (self.TotalProcessorTime - cpu).TotalMilliseconds / 6;
        Check("idle window: under 1 % of one core", ms < 10, ms.ToString("0.0") + " ms of CPU per second");
        // Sections with LB and RB, B to the sections, keyboard names.
        shell.Go("play");
        var order = new List<string>();
        for (int i = 0; i < 4; i++) { Pad(Nav.NextPage); order.Add(shell.page); }
        Pad(Nav.PreviousPage);
        Check("LB and RB change the section", string.Join(",", order) == "graphics,cheats,system,play" && shell.page == "system");
        Pad(Nav.Back);
        Check("B goes to the sections", shell.CursorId == "nav_system");
        shell.Close();
    }

    // ---- the public package on a clean computer: disc, engine and to play, with a stop in the middle and an engine changed later
    static void Generate(string iso) {
        Shell.SearchPlaces = () => new List<string>();
        var engine = Path.Combine(store.AppDir, "engine", "t4native.exe");
        var cache = new Generator(store).CacheDir;
        Func<int> compilers = () => Process.GetProcessesByName("clang").Count(p => { using (p) try { return p.MainModule.FileName.StartsWith(store.AppDir, StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; } });
        store.Config.Language = "es";
        Open(1080, 760);
        Wait(() => shell.Idle, 20000);
        Check("no engine: explained without an error", !File.Exists(engine) && shell.NeedsMaking && shell.overlay == null);
        Picture("gen-first", 1);
        foreach (var size in new[] { Tuple.Create(1080.0, 744.0), Tuple.Create(853.0, 480.0), Tuple.Create(480.0, 320.0) }) {
            shell.Width = size.Item1; shell.Height = size.Item2;
            var bad = new List<string>();
            foreach (var lang in Lang.Codes) {
                Lang.Current = lang;
                shell.making = false; shell.Go("play"); bad.AddRange(Misfits());
                shell.making = shell.busy = true; shell.Go("play");
                foreach (var key in new[] { "gen_start", "gen_finish", "gen_done", "gen_waiting", "gen_stopped", "gen_failed" }) { shell.TestStatus(key); bad.AddRange(Misfits()); }
                shell.TestStatus("gen_compile", 88, 188, 240, Lang.T("gen_left", 12)); bad.AddRange(Misfits());
                if (lang == "es") Picture("gen-now-" + size.Item1, 1);
                shell.making = shell.busy = false;
            }
            Check("texts fit: " + size.Item1 + " x " + size.Item2, bad.Count == 0, string.Join(" | ", bad.Take(4)));
        }
        Lang.Current = "es";
        shell.Width = 1080; shell.Height = 744;
        shell.Go("play");
        var lost = Unreachable();
        Check("gamepad reaches everything", lost.Count == 0, string.Join(" ", lost));
        Pad(Nav.Play);
        Check("without a disc: it is asked for", Wait(() => shell.overlay != null, 3000) && !shell.making);
        Pad(Nav.Accept);
        var small = Path.Combine(dir, "wrong.iso");
        File.WriteAllBytes(small, new byte[5000]);
        shell.Prepare(small);
        Check("wrong ISO explained, nothing starts", Wait(() => shell.overlay != null, 10000) && !shell.making && !File.Exists(engine));
        Pad(Nav.Accept);
        shell.Prepare(iso);
        Check("disc verified, the engine starts by itself", Wait(() => shell.making, 90000));
        Check("compiling", Wait(() => shell.StatusKey == "gen_compile" && Directory.GetFiles(cache, "*.obj").Length > 25, 120000), shell.StatusKey);
        Picture("gen-real", 1);
        var clock = Stopwatch.StartNew();
        double last = 0, gap = 0;
        Wait(() => { double t = clock.Elapsed.TotalMilliseconds; gap = Math.Max(gap, t - last); last = t; return t > 5000; }, 9000);
        Check("the window goes on answering", gap < 400, gap.ToString("0") + " ms at most");
        Pad(Nav.Back);
        shell.PutCursor("gen_stop");
        Pad(Nav.Accept);
        Check("stopped with the gamepad", Wait(() => !shell.busy && shell.StatusKey == "gen_stopped", 10000), shell.StatusKey);
        Wait(() => compilers() == 0, 5000);
        int kept = Directory.GetFiles(cache, "*.obj").Length;
        Check("no compiler left, no engine, the work kept", compilers() == 0 && !File.Exists(engine) && kept > 25, kept + " pieces");
        Picture("gen-stopped", 1);
        clock.Restart();
        Pad(Nav.Play);
        Check("goes on where it was", Wait(() => shell.making && shell.StatusKey == "gen_compile", 20000) && Directory.GetFiles(cache, "*.obj").Length >= kept);
        Check("engine made and verified", Wait(() => !shell.busy, 900000) && shell.StatusKey == "gen_done" && File.Exists(engine), shell.StatusKey + ", " + clock.Elapsed.TotalSeconds.ToString("0") + " s");
        Check("the engine answers", Wait(() => shell.Idle, 30000) && shell.sys != null && shell.cheats != null);
        Picture("gen-done", 1);
        string title;
        var log = PlayOnce(4000, out title);
        Check("the game starts", title != null && log.Contains("VU1 AOT programs"), title ?? "no window");
        var first = new[] { ", d3d11 on ", "scale 1,", "output 0,", "upscale bilinear,", "present fifo", "format 4:3,", "seam weld 0", "fullscreen", "vsync on", "video mode progressive" };
        Check("new installation: the engine receives the initial settings", first.All(log.Contains) && Profile.Current(store.Config) == "original" && !shell.cheats.Enabled, string.Join(" / ", first.Where(x => !log.Contains(x))));
        using (var f = new FileStream(engine, FileMode.Open, FileAccess.ReadWrite)) { f.Position = 5000000; int b = f.ReadByte(); f.Position = 5000000; f.WriteByte((byte)(b ^ 1)); }
        Pad(Nav.Play);
        Check("changed engine refused, a new one offered", Wait(() => shell.overlay != null, 5000) && shell.Find("yes") != null && !shell.playing);
        Picture("gen-repair", 1);
        shell.PutCursor("yes");
        clock.Restart();
        Pad(Nav.Accept);
        Check("made again from the pieces kept", Wait(() => shell.StatusKey == "gen_done" && !shell.busy, 60000), clock.Elapsed.TotalSeconds.ToString("0.0") + " s");
        Wait(() => shell.Idle, 30000);
        log = PlayOnce(3000, out title);
        Check("and it starts", title != null);
        shell.Close();
    }

    // ---- updates, with the local server of the tests (build/…/lab.py). Each part is one start of the launcher.
    static void Update(string part) {
        Shell.SearchPlaces = () => new List<string>();
        bool closed = false;
        Open(1080, 760);
        shell.Closed += delegate { closed = true; };
        shell.tab = "general";
        if (part == "auto") {
            Check("installs by itself: the launcher closes", Wait(() => closed, 60000));
            return;
        }
        var clock = Stopwatch.StartNew();
        double last = 0, gap = 0;
        bool looked = Wait(() => { double t = clock.Elapsed.TotalMilliseconds; if (shell.updates.State == UpdateState.Checking) gap = Math.Max(gap, t - last); last = t; return shell.updates.State > UpdateState.Checking; }, 40000);
        Check("looked by itself at the opening", looked, shell.updates.State + " " + shell.updates.Why);
        Wait(() => shell.Idle, 30000);
        Check("the window was never blocked meanwhile", gap < 400, gap.ToString("0") + " ms at most");
        shell.Go("system");
        Picture(part + "-system", 1);
        Check("version " + Product.Version + ", " + shell.updates.State + ", previous " + (shell.updates.Previous ?? "none"), true);
        if (part == "found") {
            shell.Go("play");
            shell.UpdateLayout();
            Picture("found-play", 1);
            shell.PutCursor("upd_show");
            Pad(Nav.Accept);
            Picture("found-news", 1);
            Check("the safe answer has the cursor", shell.CursorId == "cancel");
            Pad(Nav.Left);
            Check("gamepad reaches Update", shell.CursorId == "yes", shell.CursorId);
            Pad(Nav.Accept);
            Check("the launcher closes for the updater", Wait(() => closed, 5000), closed ? "" : "open");
        } else if (part == "back") {
            shell.PutCursor("upd_back");
            Pad(Nav.Accept);
            Picture("back-ask", 1);
            shell.PutCursor("yes");
            Pad(Nav.Accept);
            Check("the launcher closes to go back", Wait(() => closed, 5000));
        } else if (part == "playing") {
            shell.PutCursor("upd_show");
            Pad(Nav.Accept);
            shell.PutCursor("yes");
            Pad(Nav.Accept);
            Check("the game is open: refused, the launcher stays", !closed && shell.overlay != null && shell.CursorId == "ok");
            Picture("playing", 1);
            shell.Close();
        } else shell.Close();
    }

    // ---- with the engine and the disc ----
    delegate bool EnumProc(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

    static string CloseGame(int pid) {
        string title = null;
        EnumWindows(delegate(IntPtr h, IntPtr p) {
            uint owner;
            GetWindowThreadProcessId(h, out owner);
            var s = new StringBuilder(200);
            if (owner == pid && GetWindowText(h, s, 200) > 0 && s.ToString().StartsWith("Tekken 4", StringComparison.Ordinal)) { title = s.ToString(); PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }
            return true;
        }, IntPtr.Zero);
        return title;
    }

    // Plays for `ms`, closes the game's window as the player would, and returns its log.
    static string PlayOnce(int ms, out string title) {
        title = null;
        var before = Diagnostics.LatestEngineLog(store);
        Wait(() => before == null || string.CompareOrdinal(Path.GetFileName(before), "engine-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log") < 0, 3000);
        Pad(Nav.Play);
        if (!Wait(() => shell.playing || shell.overlay != null, 5000) || !shell.playing) return "";
        bool hidden = !shell.IsVisible;
        int pid = new Engine(store).Running();
        Wait(() => false, ms);
        for (int i = 0; i < 40 && title == null; i++) { title = CloseGame(pid); if (title == null) Wait(() => false, 250); }
        if (!Wait(() => !shell.playing, 15000)) return "";
        Wait(() => shell.Idle, 10000);
        var log = File.ReadAllText(Diagnostics.LatestEngineLog(store));
        return hidden && shell.IsVisible ? log : "";
    }

    static void Flow(string iso, string card) {
        string title;
        Shell.SearchPlaces = () => new List<string> { Path.GetDirectoryName(iso) };
        Open(1080, 760);
        // First run: finds the disc, asks, checks it, remembers it.
        Check("first run: disc found by itself", Wait(() => shell.overlay != null && shell.Find("pick_" + iso) != null, 30000));
        Picture("found", 1);
        Pad(Nav.Accept);
        Check("disc verified with its full SHA-256", Wait(() => shell.StatusKey == "st_ready" && !shell.busy, 90000), shell.StatusKey);
        Check("disc remembered", new Store().Config.IsoPath == iso && new Store().Config.IsoVerified);
        Wait(() => shell.Idle, 20000);
        shell.Go("play");
        Picture("ready", 1);

        // A PC without the Visual C++ runtime: PLAY explains it, no engine is started; nor by the direct mode.
        var windows = VcRuntime.Folder;
        VcRuntime.Folder = dir;
        Pad(Nav.Play);
        Check("no Visual C++ runtime: PLAY offers Microsoft's installer", shell.Find("yes") != null && !shell.playing);
        Pad(Nav.Back);
        string said = "";
        try { new Engine(store).ReadSystem(); } catch (VcRuntimeException e) { said = e.Message; }
        Check("no Visual C++ runtime: the engine is not started and the message has the address", said.Contains(VcRuntime.Url), said);
        VcRuntime.Folder = windows;
        shell.RuntimeBack();
        Check("runtime installed meanwhile: all goes on", Wait(() => shell.Idle, 20000) && shell.sys != null);
        shell.Go("play");

        // Every value of every setting, through the window, to the file and to the engine's own words.
        var sets = new[] {
            // api, scale, output, upscale, aspect, refresh, fullscreen, vsync, seam, language, volume
            "d3d11 1 native bilinear 4:3 60 1 1 0 es 100", "auto 1 native auto 4:3 60 0 0 0 es 100", "vulkan 1.25 720 lanczos 16:9 50 0 1 1 en 0", "d3d12 1.5 900 ironscaler 4:3 60 0 0 1 fr 35",
            "d3d11 1.75 1080 bilinear 16:9 60 1 1 0 de 5", "vulkan 2 1440 auto 16:9 60 0 0 1 it 70", "d3d12 3 2160 lanczos 4:3 50 0 1 0 es 95" };
        foreach (var line in sets) {
            var v = line.Split(' ');
            Choose("graphics", "api", v[0]); Choose("graphics", "scale", v[1]); Choose("graphics", "output", v[2]); Choose("graphics", "upscale", v[3]);
            Choose("graphics", "aspect", v[4]); Choose("graphics", "refresh", v[5]);
            var c = store.Config;
            foreach (var t in new[] { Tuple.Create("fullscreen", c.Fullscreen, v[6]), Tuple.Create("vsync", c.VSync, v[7]), Tuple.Create("seam_weld", c.SeamWeld, v[8]) })
                if (t.Item2 != (t.Item3 == "1")) { shell.PutCursor(t.Item1); Pad(Nav.Accept); }
            shell.tab = "general";
            Choose("system", "language", v[9]); Choose("system", "volume", v[10]);
            var d = new Store().Config;
            Check("saved: " + line, d.Api == v[0] && d.Scale == v[1] && d.Output == v[2] && d.Upscale == v[3] && d.Aspect == v[4] && d.Refresh.ToString() == v[5] && d.Fullscreen == (v[6] == "1") &&
                  d.VSync == (v[7] == "1") && d.SeamWeld == (v[8] == "1") && d.Language == v[9] && d.Volume.ToString() == v[10]);
            var log = PlayOnce(2500, out title);
            var api = v[0] == "auto" ? shell.sys.AutoApi : v[0];
            var want = new[] { ", " + api + " on ", "scale " + v[1] + ",", "output " + (v[2] == "native" ? "0" : v[2]) + ",", "upscale " + v[3] + ",", "format " + v[4] + ",", "seam weld " + v[8],
                               "present " + (v[7] == "1" ? "fifo" : "mailbox"), "video mode " + (v[5] == "50" ? "pal50p" : "progressive"), v[6] == "1" ? "fullscreen" : "windowed", "vsync " + (v[7] == "1" ? "on" : "off"),
                               "(volume " + v[10] + " %)", "language " + new Dictionary<string, int> { { "en", 1 }, { "fr", 2 }, { "es", 3 }, { "de", 4 }, { "it", 5 } }[v[9]] };
            var miss = want.Where(w => !log.Contains(w)).ToList();
            var wrong = log.Split('\n').Where(l => l.Contains("unknown") || l.Contains("not understood")).ToList();
            Check("engine obeys: " + line, miss.Count == 0 && wrong.Count == 0, string.Join(" / ", miss.Concat(wrong)) + (log.Length == 0 ? " no log" : ""));
            Check("game closed, launcher back: " + line, title != null && shell.IsVisible && shell.overlay == null && shell.StatusKey == "st_ready", title ?? "no window");
        }

        // Restore the defaults (after a question).
        shell.Go("graphics");
        shell.UpdateLayout();
        shell.PutCursor("graphics_reset");
        Pad(Nav.Accept);
        bool safe = shell.CursorId == "cancel";
        shell.PutCursor("yes");
        Pad(Nav.Accept);
        Check("defaults restored after a question", safe && Profile.Current(store.Config) == "original" && store.Config.Api == "d3d11" && store.Config.Upscale == "bilinear" && store.Config.Fullscreen && store.Config.VSync);
        foreach (var p in Profile.All) { Choose("graphics", "profile", p.Id); Check("profile " + p.Id, Profile.Current(new Store().Config) == p.Id); }
        shell.PutCursor("vsync"); Pad(Nav.Left);
        Check("changing one thing by hand keeps or leaves the profile rightly", Profile.Current(store.Config) == "high");
        shell.PutCursor("scale"); Pad(Nav.Left);
        Check("left lowers the scale; the profile is now custom", store.Config.Scale == "1.75" && Profile.Current(store.Config) == "custom");
        Choose("graphics", "profile", "original");

        Wait(() => shell.Idle, 10000);
        shell.SetSwitch("enabled", true);
        Wait(() => shell.Idle && shell.cheats != null && shell.cheats.Enabled, 10000);
        bool on = shell.cheats.Enabled;
        Choose("graphics", "profile", "low"); Choose("graphics", "profile", "original");
        Check("the original profile turns the cheats off", on && Wait(() => shell.Idle && !shell.cheats.Enabled, 10000) && Profile.Current(new Store().Config) == "original");

        // Keyboard and gamepad buttons.
        shell.tab = "controls";
        shell.Go("system");
        shell.UpdateLayout();
        shell.PutCursor("key_cross"); Pad(Nav.Accept); shell.TestKey(Key.Space);
        shell.PutCursor("key_circle"); Pad(Nav.Accept); shell.TestKey(Key.F11);
        Check("reserved key refused", shell.overlay != null && !store.Config.Keys.ContainsKey("circle"));
        Pad(Nav.Accept);
        Choose("system", "pad_cross", "b");
        store.WriteIni();
        var ini = File.ReadAllText(store.IniPath);
        Check("controls reach the engine's file, swapped", ini.Contains("key_cross = Space") && ini.Contains("pad_cross = b") && ini.Contains("pad_circle = a"));

        // Errors with the disc.
        shell.Go("play");
        var small = Path.Combine(dir, "wrong.iso");
        File.WriteAllBytes(small, new byte[5000]);
        shell.Prepare(small);
        Check("wrong ISO explained, the good one kept", Wait(() => shell.overlay != null, 10000) && store.Config.IsoPath == iso && new Store().Config.IsoVerified);
        Picture("error-iso", 1);
        Pad(Nav.Accept);
        store.Config.IsoPath = Path.Combine(dir, "moved.iso");
        Pad(Nav.Play);
        Check("missing ISO explained", Wait(() => shell.overlay != null && shell.StatusKey == "err_notfound", 10000), shell.StatusKey);
        Pad(Nav.Accept);
        store.Config.IsoPath = iso; store.Config.IsoVerified = true; store.Save();
        shell.Build();

        // Graphics API: one this PC does not have, and one that fails when the game starts.
        store.Config.Api = "d3d11";
        shell.sys.Find("d3d11").Compatible = false; shell.sys.Find("d3d11").Problem = "test";
        shell.Go("graphics");
        shell.UpdateLayout();
        shell.PutCursor("api"); Pad(Nav.Accept);
        Check("API without support cannot be chosen", !shell.Find("pick_d3d11").IsEnabled && shell.Find("pick_d3d12").IsEnabled);
        Picture("api-missing", 1);
        Pad(Nav.Back, Nav.Play);
        Check("API without support: explained before starting", shell.overlay != null && !shell.playing && shell.CursorId == "use_auto");
        Pad(Nav.Accept);
        Check("a compatible API is one press away", store.Config.Api == shell.sys.AutoApi && store.Config.Api != "d3d11" && new Store().Config.Api == store.Config.Api, store.Config.Api);
        shell.sys.Find("d3d11").Compatible = true;
        store.Config.Api = "vulkan";
        Engine.TestEnvironment["VK_LOADER_DRIVERS_DISABLE"] = "*";
        Pad(Nav.Play);
        Check("graphics failure of the engine explained", Wait(() => shell.overlay != null && !shell.playing, 30000) && shell.Find("use_auto") != null && shell.Find("log") != null);
        Picture("error-api", 1);
        Pad(Nav.Back);
        Engine.TestEnvironment.Remove("VK_LOADER_DRIVERS_DISABLE");
        store.Config.Api = "auto"; store.Save();
        Wait(() => shell.Idle, 10000);

        // The game already open; another launcher.
        string log2;
        using (var other = new Engine(store).Start(out log2)) {
            Pad(Nav.Play);
            Check("game already open: said, not started twice", shell.overlay != null && !shell.playing);
            Pad(Nav.Accept);
            Wait(() => false, 1500);
            string t2 = null;
            for (int i = 0; i < 40 && t2 == null; i++) { t2 = CloseGame(other.Id); if (t2 == null) Wait(() => false, 250); }
            other.Wait(15000);
            Check("the other game closed", other.ExitCode == 0);
        }
        using (var single = new SingleInstance(store.Root)) {
            bool called = false;
            single.OnCall(delegate { called = true; });
            using (var second = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location) { UseShellExecute = false })) {
                bool ended = second.WaitForExit(15000);
                if (!ended) second.Kill();
                Check("a second launcher calls the first and ends", ended && second.ExitCode == 0 && Wait(() => called, 3000));
            }
        }

        // IronCheats without a card, then with one.
        shell.Go("cheats");
        shell.UpdateLayout();
        Check("no card: unlocking not offered", shell.cheats.Card.Save != "ok" == !shell.Find("unlock_all").IsEnabled, shell.cheats.Card.Save);
        if (card != null) Cheats(card);

        // The report.
        shell.tab = "diagnostics";
        shell.Go("system");
        shell.UpdateLayout();
        Picture("diagnostics", 1);
        shell.PutCursor("report"); Pad(Nav.Accept);
        var file = Directory.GetFiles(Path.Combine(store.Root, "reports"), "*.txt").Last();
        var text = File.ReadAllText(file);
        Check("report: complete and without personal data", shell.overlay != null && text.Contains("simd in use") && text.Contains("d3d12: compatible") && text.Contains("[engine-") &&
              text.IndexOf(Environment.UserName, StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf(Environment.MachineName, StringComparison.OrdinalIgnoreCase) < 0 && !text.Contains(Path.GetFileName(iso)));
        Picture("report", 1);
        Pad(Nav.Back);

        // Close on start.
        store.Config.CloseOnPlay = true;
        bool closed = false;
        shell.Closed += delegate { closed = true; };
        shell.Go("play");
        Pad(Nav.Play);
        Check("launcher closes itself when asked to", Wait(() => closed, 5000));
        int pid = new Engine(store).Running();
        string t3 = null;
        for (int i = 0; i < 60 && t3 == null; i++) { t3 = CloseGame(pid); if (t3 == null) Wait(() => false, 250); }
        Check("and the game goes on alone", pid != 0 && t3 != null && Wait(() => new Engine(store).Running() == 0, 15000));
    }

    static string Hash(string f) { return Disc.Sha256(f, null, CancellationToken.None); }

    static void Order(string id) {  // presses the control, says yes, and waits for the result
        shell.PutCursor(id);
        if (shell.CursorId != id) { Check("control " + id, false, "at " + shell.CursorId); return; }
        Pad(Nav.Accept);
        if (shell.Find("yes") != null) { shell.PutCursor("yes"); Pad(Nav.Accept); }
        Wait(() => shell.Idle, 10000);
    }

    static void Cheats(string card) {
        string title;
        File.Copy(card, store.CardPath, false);
        var original = Hash(store.CardPath);
        shell.SendCheats("status", null);
        Wait(() => shell.Idle, 10000);
        Check("card with a save recognised", shell.cheats.Card.Save == "ok" && shell.cheats.Permanent.All(u => !u.Done), shell.cheats.Card.Save);
        Check("all cheats off at first", !shell.cheats.Enabled && shell.cheats.Temporary.Count == 7 && shell.cheats.Temporary.All(t => !t.On));
        // The seven, one by one.
        foreach (var id in shell.cheats.Temporary.Select(t => t.Id).ToList()) {
            Order("cheat_" + id);
            Check("cheat " + id + " alone, kept", shell.cheats.Temporary.All(t => t.On == (t.Id == id)) && !shell.cheats.Active);
            Order("cheat_" + id);
        }
        Order("cheat_time");
        shell.PutCursor("cheats_enabled"); Pad(Nav.Accept);
        Check("turning cheats on asks first and warns", shell.overlay != null && !shell.cheats.Enabled && shell.CursorId == "cancel");
        Picture("cheats-ask", 1);
        shell.PutCursor("yes"); Pad(Nav.Accept);
        Wait(() => shell.Idle, 10000);
        Check("cheats on", shell.cheats.Active);
        Picture("cheats-on", 1);
        shell.Go("play");
        Picture("play-cheats", 1);
        var log = PlayOnce(3000, out title);
        Check("engine: only that cheat, and the session is not saved", log.Contains("[cheats] on: time. The memory card file is not written") && title != null && title.Contains("IronCheats"), title ?? "");
        Check("card untouched after a session with cheats", Hash(store.CardPath) == original);
        shell.Go("cheats");
        shell.UpdateLayout();
        Order("cheats_enabled");
        Check("cheats off", !shell.cheats.Enabled);
        log = PlayOnce(3000, out title);
        Check("engine: no cheats", log.Length > 0 && !log.Contains("[cheats] on"));

        // Permanent: refused by default, then done, with its copy; then the copy restored.
        shell.Go("cheats");
        shell.UpdateLayout();
        shell.PutCursor("unlock_characters"); Pad(Nav.Accept);
        Picture("unlock-ask", 1);
        bool cancel = shell.CursorId == "cancel";
        Pad(Nav.Accept);
        Check("permanent unlock asks, and the safe answer changes nothing", cancel && shell.overlay == null && Hash(store.CardPath) == original);
        Order("unlock_characters");
        Check("one group unlocked, copy made and shown", shell.overlay != null && shell.cheats.Permanent.First(u => u.Id == "characters").Done && shell.cheats.Permanent.Count(u => u.Done) == 1 &&
              shell.cheats.Copies.Count == 1 && Hash(store.CardPath) != original);
        Picture("unlock-done", 1);
        Pad(Nav.Accept);
        Order("unlock_all");
        Check("everything unlocked", shell.cheats.Permanent.All(u => u.Done) && shell.cheats.Copies.Count == 2);
        Pad(Nav.Accept);
        shell.UpdateLayout();
        Order("backup");
        Check("copy by hand", shell.overlay != null && shell.cheats.Copies.Count >= 2);
        Pad(Nav.Accept);
        shell.UpdateLayout();
        var first = shell.cheats.Copies.First(c => Directory.GetFiles(store.Cards, c, SearchOption.AllDirectories).Any(f => Hash(f) == original));
        Order("restore_" + first);
        Pad(Nav.Accept);
        Check("restore waits for the next start, and says so", shell.cheats.RestorePending == first && Hash(store.CardPath) != original);
        Order("cancel_restore");
        Check("restore cancelled", string.IsNullOrEmpty(shell.cheats.RestorePending));
        Order("restore_" + first);
        Pad(Nav.Accept);
        log = PlayOnce(3000, out title);
        Check("restored when the game starts: the first card, byte for byte", Hash(store.CardPath) == original && string.IsNullOrEmpty(shell.cheats.RestorePending) && shell.cheats.Permanent.All(u => !u.Done));
        // The card in use by the game.
        string log2;
        using (var other = new Engine(store).Start(out log2)) {
            Wait(() => false, 2500);
            shell.Go("cheats");
            shell.UpdateLayout();
            Order("unlock_characters");
            Check("unlock refused while the game is open", shell.overlay != null && Hash(store.CardPath) == original);
            Picture("in-use", 1);
            Pad(Nav.Accept);
            string t = null;
            for (int i = 0; i < 40 && t == null; i++) { t = CloseGame(other.Id); if (t == null) Wait(() => false, 250); }
            other.Wait(15000);
        }
        // The card damaged.
        File.WriteAllBytes(store.CardPath, new byte[1000]);
        shell.SendCheats("status", null);
        Wait(() => shell.Idle, 10000);
        shell.Go("cheats");
        shell.UpdateLayout();
        Check("damaged card: explained and not offered", !shell.Find("unlock_all").IsEnabled && new FileInfo(store.CardPath).Length == 1000);
        File.Delete(store.CardPath);
        shell.SendCheats("status", null);
        Wait(() => shell.Idle, 10000);
    }
}
}
