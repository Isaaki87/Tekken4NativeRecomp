// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// The launcher window (WPF, built in code: no XAML, no package). Every change is saved at once; the language
// rebuilds the window immediately. The launcher waits for the game hidden (no polling) and comes back when it
// closes, or closes itself on start if the player chose so: nothing stays running beside the game.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace T4Launcher {

public static class Program {
    [STAThread]
    public static int Main(string[] args) {
        if (args.Length > 0 && args[0] == "--self-test") return SelfTest.Run(args);
        if (args.Length > 0 && (args[0] == "--prepare" || args[0].StartsWith("--game=", StringComparison.Ordinal)))
            return RunDirect(args);
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        Store store;
        try {
            store = new Store();
        } catch (Exception e) {
            MessageBox.Show("The data folder cannot be used: " + e.Message, Product.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            return 1;
        }
        AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) {
            store.Log("unhandled: " + e.ExceptionObject);
        };
        app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e) {
            store.Log("unhandled: " + e.Exception);
            MessageBox.Show(e.Exception.Message, Product.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
        return app.Run(new Shell(store));
    }

    static int RunDirect(string[] args) {
        // A Windows GUI executable may have redirected handles but no console to set an encoding on.
        using (var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true })
        using (var error = new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true })
            return RunDirect(args, output, error);
    }

    static int RunDirect(string[] args, TextWriter output, TextWriter error) {
        const string gameOption = "--game=";
        bool setup = args[0] == "--prepare";
        int gameArg = setup ? 1 : 0;
        if (args.Length <= gameArg || !args[gameArg].StartsWith(gameOption, StringComparison.Ordinal) ||
            args[gameArg].Length == gameOption.Length) {
            error.WriteLine("Specify the disc image with --game=<ISO path>.");
            return 1;
        }

        Store store = null;
        try {
            store = new Store();
            var engine = new Engine(store);
            if (!engine.Present) throw new FileNotFoundException("The package is missing engine/t4native.exe.");
            string iso = Path.GetFullPath(args[gameArg].Substring(gameOption.Length));
            var prep = new Preparation(store);
            // The disc is still needed at runtime. The cached ELF is valid only for the checked copy.
            if (store.Config.IsoPath == iso && prep.Ready &&
                Disc.Sha256(store.ElfPath, null, CancellationToken.None) == DiscIdentity.ElfSha256) {
                if (setup) output.WriteLine("progress 1 Already built");
            } else {
                prep.Run(iso, (stage, percent) => {
                    if (!setup) return;
                    string fraction = stage == "st_hashing" ? (percent * 0.009).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)
                                    : stage == "st_preparing" ? "0.95" : "0";
                    output.WriteLine("progress " + fraction + " " + Lang.T(stage));
                }, CancellationToken.None);
                if (setup) output.WriteLine("progress 1 Disc ready");
            }
            if (setup) return 0;

            string logPath;
            using (var process = engine.Start(out logPath)) {
                process.Wait(uint.MaxValue);
                return process.ExitCode;
            }
        } catch (DiscException e) {
            string message = Lang.T(e.Key, e.Args);
            if (store != null) store.Log(message);
            error.WriteLine((setup ? "wrong-input game " : "") + message);
            return 1;
        } catch (Exception e) {
            if (store != null) store.Log(e.Message);
            error.WriteLine(e.Message);
            return 1;
        }
    }
}

public class Shell : Window {
    static readonly Brush Bg = Hex("#16181C"), Panel = Hex("#1F2228"), Fg = Hex("#E6E8EB"), Muted = Hex("#9AA3AD"),
                          Accent = Hex("#D42C34"), Good = Hex("#5FBF77"), Bad = Hex("#F06A6A"), Line = Hex("#2E333B");

    static Brush Hex(string s) { var b = (Brush)new BrushConverter().ConvertFromString(s); b.Freeze(); return b; }

    readonly Store store;
    readonly Preparation prep;
    readonly Engine engine;
    string page = "game";
    string statusKey = "";
    object[] statusArgs = new object[0];
    bool statusError, busy, playing;
    int progress = -1;
    List<string> pads = new List<string>();
    bool padsDetected;
    string capturing;  // keyboard button waiting for its key
    CancellationTokenSource cts;

    TextBlock statusText;
    ProgressBar bar;
    Button playButton;

    public Shell(Store s) {
        store = s;
        prep = new Preparation(s);
        engine = new Engine(s);
        if (store.Config.Language.Length == 0) {
            store.Config.Language = Lang.Effective("");
            TrySave();
        }
        Lang.Current = store.Config.Language;
        Title = Product.Name;
        Width = 980;
        Height = 700;
        MinWidth = 860;
        MinHeight = 600;
        Background = Bg;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        try {
            using (var st = typeof(Shell).Assembly.GetManifestResourceStream("t4.ico"))
                Icon = BitmapFrame.Create(st, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        } catch { }
        PreviewKeyDown += OnPreviewKeyDown;
        Build();
        Loaded += delegate {
            if (store.Config.IsoPath.Length == 0) SetStatus("iso_none", false);
            else if (prep.Ready) SetStatus("st_ready", false);
            else Prepare(store.Config.IsoPath);
            if (store.ConfigWasUnreadable)
                MessageBox.Show(this, Lang.T("err_settings_old"), Product.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            DetectPads(false);
        };
    }

    void TrySave() {
        try {
            store.Save();
        } catch (Exception e) {
            store.Log("save failed: " + e.Message);
            MessageBox.Show(Lang.T("err_save", e.Message), Product.Name, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ---- building blocks ----
    static TextBlock Text(string s, double size = 14, bool bold = false, Brush color = null) {
        return new TextBlock { Text = s, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                               Foreground = color ?? Fg, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
    }

    static TextBlock Header(string s) {
        var t = Text(s, 18, true);
        t.Margin = new Thickness(0, 18, 0, 8);
        return t;
    }

    static Button Btn(string s, bool primary = false) {
        return new Button { Content = s, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 4, 8, 4), FontSize = 14,
                            Background = primary ? Accent : Panel, Foreground = Fg, BorderBrush = Line,
                            HorizontalAlignment = HorizontalAlignment.Left, Cursor = Cursors.Hand };
    }

    static CheckBox Check(string s, bool value, Action<bool> changed) {
        var c = new CheckBox { Content = Text(s), IsChecked = value, Margin = new Thickness(0, 6, 0, 2), VerticalContentAlignment = VerticalAlignment.Center };
        c.Checked += delegate { changed(true); };
        c.Unchecked += delegate { changed(false); };
        return c;
    }

    // ---- window ----
    void Build() {
        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        root.ColumnDefinitions.Add(new ColumnDefinition());
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var side = new StackPanel { Background = Panel };
        Grid.SetRowSpan(side, 2);
        var logo = new Image { Width = 96, Height = 96, Margin = new Thickness(0, 26, 0, 8), Source = Icon };
        side.Children.Add(logo);
        var name = Text("TEKKEN 4", 24, true);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        side.Children.Add(name);
        var sub = Text("Native Recomp", 14, false, Muted);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        sub.Margin = new Thickness(0, 0, 0, 24);
        side.Children.Add(sub);
        foreach (var p in new[] { "game", "display", "controls", "about" }) {
            var key = p;
            var b = new Button { Content = Lang.T("nav_" + p), FontSize = 15, Padding = new Thickness(22, 10, 10, 10),
                                 HorizontalContentAlignment = HorizontalAlignment.Left, BorderThickness = new Thickness(4, 0, 0, 0),
                                 Background = p == page ? Bg : Panel, Foreground = Fg, Cursor = Cursors.Hand,
                                 BorderBrush = p == page ? Accent : Panel };
            b.Click += delegate { page = key; Build(); };
            side.Children.Add(b);
        }
        var ver = Text(Lang.T("about_version", Product.Version), 12, false, Muted);
        ver.Margin = new Thickness(22, 30, 10, 0);
        side.Children.Add(ver);
        root.Children.Add(side);

        var content = new StackPanel { Margin = new Thickness(36, 10, 36, 20) };
        if (page == "game") BuildGame(content);
        else if (page == "display") BuildDisplay(content);
        else if (page == "controls") BuildControls(content);
        else BuildAbout(content);
        var scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetColumn(scroll, 1);
        root.Children.Add(scroll);

        var bottom = new Grid { Background = Panel, Margin = new Thickness(0) };
        bottom.ColumnDefinitions.Add(new ColumnDefinition());
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Margin = new Thickness(24, 12, 12, 12), VerticalAlignment = VerticalAlignment.Center };
        statusText = Text("", 13);
        bar = new ProgressBar { Height = 6, Minimum = 0, Maximum = 100, Margin = new Thickness(0, 6, 0, 0), Foreground = Accent,
                                Background = Bg, BorderThickness = new Thickness(0) };
        left.Children.Add(statusText);
        left.Children.Add(bar);
        bottom.Children.Add(left);
        playButton = new Button { Content = Lang.T("play"), FontSize = 22, FontWeight = FontWeights.Bold, Width = 220, Height = 58,
                                  Margin = new Thickness(12, 12, 24, 12), Background = Accent, Foreground = Brushes.White,
                                  BorderBrush = Accent, Cursor = Cursors.Hand };
        playButton.Click += delegate { Play(); };
        Grid.SetColumn(playButton, 1);
        bottom.Children.Add(playButton);
        Grid.SetColumn(bottom, 1);
        Grid.SetRow(bottom, 1);
        root.Children.Add(bottom);
        Content = root;
        RefreshStatus();
    }

    void BuildGame(StackPanel c) {
        c.Children.Add(Header(Lang.T("iso_label")));
        var row = new DockPanel();
        var choose = Btn(Lang.T("iso_choose"));
        choose.IsEnabled = !busy && !playing;
        choose.Click += delegate { ChooseIso(); };
        DockPanel.SetDock(choose, Dock.Right);
        row.Children.Add(choose);
        var path = new TextBox { Text = store.Config.IsoPath, IsReadOnly = true, FontSize = 13, Padding = new Thickness(6),
                                 Margin = new Thickness(0, 4, 8, 4), Background = Panel, Foreground = Fg, BorderBrush = Line };
        row.Children.Add(path);
        c.Children.Add(row);

        c.Children.Add(Header(Lang.T("language")));
        var combo = new ComboBox { Width = 260, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 14 };
        for (int i = 0; i < Lang.Codes.Length; i++) combo.Items.Add(Lang.Names[i]);
        combo.SelectedIndex = Array.IndexOf(Lang.Codes, Lang.Current);
        combo.SelectionChanged += delegate {
            if (combo.SelectedIndex < 0) return;
            store.Config.Language = Lang.Codes[combo.SelectedIndex];
            Lang.Current = store.Config.Language;
            TrySave();
            store.Log("language " + Lang.Current);
            Dispatcher.BeginInvoke(new Action(Build));
        };
        c.Children.Add(combo);
        c.Children.Add(Text(Lang.T("language_note"), 13, false, Muted));
        c.Children.Add(Header(Lang.T("display")));
        c.Children.Add(Text(Lang.T("mode_note"), 14));
    }

    void BuildDisplay(StackPanel c) {
        var cfg = store.Config;
        c.Children.Add(Header(Lang.T("display")));
        c.Children.Add(Check(Lang.T("fullscreen"), cfg.Fullscreen, v => { cfg.Fullscreen = v; TrySave(); }));
        c.Children.Add(Text(Lang.T("fs_note"), 13, false, Muted));
        c.Children.Add(Check(Lang.T("vsync"), cfg.VSync, v => { cfg.VSync = v; TrySave(); }));
        c.Children.Add(Text(Lang.T("vsync_note"), 13, false, Muted));
        // v0.2.0: graphics profile (IronGS internal scale); the picture is fitted to the window with FSR1 EASU / Lanczos-2.
        c.Children.Add(Text(Lang.T("graphics"), 14));
        var graphics = new ComboBox { Width = 360, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 14 };
        graphics.Items.Add(Lang.T("graphics_original"));
        graphics.Items.Add(Lang.T("graphics_hd"));
        graphics.Items.Add(Lang.T("graphics_ultra"));
        graphics.SelectedIndex = cfg.Graphics == "ultra" ? 2 : cfg.Graphics == "hd" ? 1 : 0;
        graphics.SelectionChanged += delegate {
            if (graphics.SelectedIndex < 0) return;
            cfg.Graphics = graphics.SelectedIndex == 2 ? "ultra" : graphics.SelectedIndex == 1 ? "hd" : "original";
            TrySave();
            store.Log("graphics " + cfg.Graphics);
        };
        c.Children.Add(graphics);
        c.Children.Add(Text(Lang.T("graphics_note"), 13, false, Muted));
        // F11: two independent selectors (refresh, picture format); 60 Hz + 4:3 is the original reference mode.
        c.Children.Add(Text(Lang.T("refresh"), 14));
        var refresh = new ComboBox { Width = 360, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 14 };
        refresh.Items.Add(Lang.T("refresh_60"));
        refresh.Items.Add(Lang.T("refresh_50"));
        refresh.SelectedIndex = cfg.Refresh == 50 ? 1 : 0;
        refresh.SelectionChanged += delegate {
            if (refresh.SelectedIndex < 0) return;
            cfg.Refresh = refresh.SelectedIndex == 1 ? 50 : 60;
            TrySave();
            store.Log("refresh " + cfg.Refresh);
        };
        c.Children.Add(refresh);
        c.Children.Add(Text(Lang.T("refresh_note"), 13, false, Muted));
        c.Children.Add(Text(Lang.T("aspect"), 14));
        var aspect = new ComboBox { Width = 360, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 14 };
        aspect.Items.Add(Lang.T("aspect_43"));
        aspect.Items.Add(Lang.T("aspect_169"));
        aspect.SelectedIndex = cfg.Aspect == "16:9" ? 1 : 0;
        aspect.SelectionChanged += delegate {
            if (aspect.SelectedIndex < 0) return;
            cfg.Aspect = aspect.SelectedIndex == 1 ? "16:9" : "4:3";
            TrySave();
            store.Log("aspect " + cfg.Aspect);
        };
        c.Children.Add(aspect);
        c.Children.Add(Text(Lang.T("aspect_note"), 13, false, Muted));
        c.Children.Add(Text(Lang.T("mode_note"), 13, false, Muted));
        c.Children.Add(Header(Lang.T("sound")));
        c.Children.Add(Check(Lang.T("audio_on"), cfg.Audio, v => { cfg.Audio = v; TrySave(); }));
        var label = Text(Lang.T("volume", cfg.Volume));
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = cfg.Volume, Width = 320, HorizontalAlignment = HorizontalAlignment.Left,
                                  IsSnapToTickEnabled = true, TickFrequency = 5, Margin = new Thickness(0, 4, 0, 4) };
        slider.ValueChanged += delegate { cfg.Volume = (int)slider.Value; label.Text = Lang.T("volume", cfg.Volume); };
        slider.LostMouseCapture += delegate { TrySave(); };
        slider.KeyUp += delegate { TrySave(); };
        c.Children.Add(label);
        c.Children.Add(slider);
    }

    static string PadLabel(string target) {
        switch (target) {
            case "a": return "A (↓)";
            case "b": return "B (→)";
            case "x": return "X (←)";
            case "y": return "Y (↑)";
            case "leftshoulder": return "LB / L1";
            case "rightshoulder": return "RB / R1";
            case "leftstick": return "L3 (stick)";
            case "rightstick": return "R3 (stick)";
            case "back": return "Back / Select";
            case "start": return "Start / Menu";
            case "dpup": return "D-pad ↑";
            case "dpdown": return "D-pad ↓";
            case "dpleft": return "D-pad ←";
            case "dpright": return "D-pad →";
        }
        return target;
    }

    void BuildControls(StackPanel c) {
        var cfg = store.Config;
        c.Children.Add(Header(Lang.T("gamepads")));
        var detect = Btn(Lang.T("detect"));
        detect.Click += delegate { DetectPads(true); };
        c.Children.Add(detect);
        c.Children.Add(Text(!padsDetected ? Lang.T("detecting") : pads.Count == 0 ? Lang.T("pads_none")
                            : Lang.T("pads_found", string.Join(", ", pads)), 13, false, Muted));
        c.Children.Add(Text(Lang.T("p1pad")));
        var p1 = new ComboBox { Width = 360, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 14 };
        p1.Items.Add(Lang.T("auto"));
        var names = new List<string>(pads);
        if (cfg.Gamepad.Length > 0 && !names.Contains(cfg.Gamepad)) names.Add(cfg.Gamepad);
        foreach (var n in names) p1.Items.Add(n);
        p1.SelectedIndex = cfg.Gamepad.Length == 0 ? 0 : names.IndexOf(cfg.Gamepad) + 1;
        p1.SelectionChanged += delegate {
            cfg.Gamepad = p1.SelectedIndex <= 0 ? "" : names[p1.SelectedIndex - 1];
            TrySave();
        };
        c.Children.Add(p1);
        c.Children.Add(Text(Lang.T("p2note"), 13, false, Muted));

        c.Children.Add(Header(Lang.T("padmap")));
        c.Children.Add(Text(Lang.T("padmap_note"), 13, false, Muted));
        var padGrid = new UniformGrid { Columns = 2, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var btn in Bindings.PadButtons) {
            var b = btn;
            var line = new DockPanel { Margin = new Thickness(0, 2, 24, 2), Width = 300 };
            var t = Text(Lang.T("btn_" + b));
            t.Width = 130;
            line.Children.Add(t);
            var combo = new ComboBox { Width = 160, FontSize = 13 };
            foreach (var target in Bindings.PadTargets) combo.Items.Add(PadLabel(target));
            combo.SelectedIndex = Array.IndexOf(Bindings.PadTargets, Bindings.PadFor(cfg, b));
            combo.SelectionChanged += delegate {
                if (combo.SelectedIndex < 0) return;
                var target = Bindings.PadTargets[combo.SelectedIndex];
                var old = Bindings.PadFor(cfg, b);
                foreach (var other in Bindings.PadButtons)  // a target belongs to one button: swap
                    if (other != b && Bindings.PadFor(cfg, other) == target) cfg.Pads[other] = old;
                cfg.Pads[b] = target;
                TrySave();
                Dispatcher.BeginInvoke(new Action(Build));
            };
            line.Children.Add(combo);
            padGrid.Children.Add(line);
        }
        c.Children.Add(padGrid);

        c.Children.Add(Header(Lang.T("keyboard")));
        c.Children.Add(Text(Lang.T("keyboard_note"), 13, false, Muted));
        var keyGrid = new UniformGrid { Columns = 2, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var btn in Bindings.Buttons) {
            var b = btn;
            var line = new DockPanel { Margin = new Thickness(0, 2, 24, 2), Width = 300 };
            var t = Text(Lang.T("btn_" + b));
            t.Width = 130;
            line.Children.Add(t);
            var key = Bindings.KeyFor(cfg, b);
            var kb = Btn(capturing == b ? Lang.T("press_key") : key.Length == 0 ? Lang.T("none") : key);
            kb.Width = 160;
            kb.Height = 28;
            kb.Padding = new Thickness(6, 0, 6, 0);
            kb.FontSize = 13;
            kb.Margin = new Thickness(0, 1, 0, 1);
            t.VerticalAlignment = VerticalAlignment.Center;
            if (capturing == b) kb.Background = Accent;
            kb.Click += delegate { capturing = b; Build(); };
            line.Children.Add(kb);
            keyGrid.Children.Add(line);
        }
        c.Children.Add(keyGrid);
        var reset = Btn(Lang.T("reset"));
        reset.Margin = new Thickness(0, 14, 0, 0);
        reset.Click += delegate {
            cfg.Keys.Clear();
            cfg.Pads.Clear();
            cfg.Gamepad = "";
            capturing = null;
            TrySave();
            Build();
        };
        c.Children.Add(reset);
    }

    void BuildAbout(StackPanel c) {
        c.Children.Add(Header(Product.Name));
        c.Children.Add(Text(Lang.T("about_version", Product.Version), 14, true));
        string engineInfo;
        if (engine.Present) {
            var fi = new FileInfo(engine.Path_);
            var ver = FileVersionInfo.GetVersionInfo(engine.Path_).ProductVersion ?? "";
            engineInfo = ver + " · " + fi.Length.ToString("N0") + " bytes · " + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
        } else engineInfo = Lang.T("about_missing");
        c.Children.Add(Text(Lang.T("about_engine", engineInfo), 13, false, Muted));
        c.Children.Add(Text(Lang.T("about_text"), 13));
        c.Children.Add(Text(Lang.T("data_note", store.Root), 13, false, Muted));
        c.Children.Add(Check(Lang.T("close_on_play"), store.Config.CloseOnPlay, v => { store.Config.CloseOnPlay = v; TrySave(); }));
        var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        var data = Btn(Lang.T("open_data"));
        data.Click += delegate { OpenFolder(store.Root); };
        var logs = Btn(Lang.T("open_logs"));
        logs.Click += delegate { OpenFolder(store.Logs); };
        row.Children.Add(data);
        row.Children.Add(logs);
        c.Children.Add(row);
    }

    // Explorer from the Windows folder (never found through the search path).
    static void OpenFolder(string dir) {
        Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), Engine.Quote(dir));
    }

    // ---- status ----
    void SetStatus(string key, bool error, params object[] args) {
        statusKey = key;
        statusArgs = args;
        statusError = error;
        if (key != "st_hashing") progress = -1;
        RefreshStatus();
    }

    void RefreshStatus() {
        if (statusText == null) return;
        statusText.Text = playing ? Lang.T("playing") : statusKey.Length == 0 ? "" : Lang.T(statusKey, statusArgs);
        statusText.Foreground = statusError ? Bad : statusKey == "st_ready" ? Good : Fg;
        bar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        bar.IsIndeterminate = busy && progress < 0;
        if (progress >= 0) bar.Value = progress;
        playButton.IsEnabled = !busy && !playing && prep.Ready;
    }

    // ---- actions ----
    void ChooseIso() {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = Lang.T("iso_filter") + " (*.iso)|*.iso|* (*.*)|*.*", CheckFileExists = true };
        if (store.Config.IsoPath.Length > 0) {
            try { d.InitialDirectory = Path.GetDirectoryName(store.Config.IsoPath); } catch { }
        }
        if (d.ShowDialog(this) == true) Prepare(d.FileName);
    }

    void Prepare(string iso) {
        if (busy) return;
        busy = true;
        cts = new CancellationTokenSource();
        var token = cts.Token;
        SetStatus("st_checking", false);
        Task.Factory.StartNew(delegate {
            try {
                prep.Run(iso, (key, pct) => Dispatcher.BeginInvoke(new Action(delegate {
                    progress = pct;
                    if (pct >= 0) { statusKey = key; statusArgs = new object[] { pct }; RefreshStatus(); }
                    else SetStatus(key, false);
                })), token);
                Dispatcher.BeginInvoke(new Action(delegate { busy = false; SetStatus("st_ready", false); Build(); }));
            } catch (DiscException e) {
                store.Log("disc: " + e.Key + " " + string.Join(" ", e.Args.Select(a => Convert.ToString(a))));
                if (iso != store.Config.IsoPath) { store.Config.IsoPath = iso; store.Config.IsoVerified = false; TrySaveQuiet(); }
                Dispatcher.BeginInvoke(new Action(delegate { busy = false; SetStatus(e.Key, true, e.Args); Build(); }));
            } catch (Exception e) {
                store.Log("preparation failed: " + e);
                Dispatcher.BeginInvoke(new Action(delegate { busy = false; SetStatus("err_read", true, e.Message); Build(); }));
            }
        }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    void TrySaveQuiet() { try { store.Save(); } catch { } }

    void DetectPads(bool rebuild) {
        if (!engine.Present) { padsDetected = true; return; }
        padsDetected = false;
        if (rebuild) Build();
        Task.Factory.StartNew(delegate {
            List<string> found;
            try { found = engine.ListGamepads(); } catch (Exception e) { store.Log("gamepad detection failed: " + e.Message); found = new List<string>(); }
            Dispatcher.BeginInvoke(new Action(delegate {
                pads = found;
                padsDetected = true;
                if (page == "controls") Build();
            }));
        });
    }

    void Play() {
        if (busy || playing) return;
        if (!engine.Present) { SetStatus("err_engine", true, engine.Path_); return; }
        if (!prep.Ready) { Prepare(store.Config.IsoPath); return; }
        EngineProcess proc;
        string log;
        try {
            TrySave();
            proc = engine.Start(out log);
        } catch (Exception e) {
            store.Log("start failed: " + e);
            SetStatus("err_start", true, e.Message);
            return;
        }
        if (store.Config.CloseOnPlay) {
            proc.Dispose();
            Close();
            return;
        }
        playing = true;
        RefreshStatus();
        Hide();
        Task.Factory.StartNew(delegate {
            proc.Wait(0xFFFFFFFF);
            int code = proc.ExitCode;
            proc.Dispose();
            store.Log("game ended, code " + code);
            Dispatcher.BeginInvoke(new Action(delegate {
                playing = false;
                Show();
                Activate();
                if (code != 0) {
                    SetStatus("err_exit", true, code, log);
                    MessageBox.Show(this, Lang.T("err_exit", code, log) + "\n\n" + Tail(log), Product.Name, MessageBoxButton.OK, MessageBoxImage.Error);
                } else SetStatus("st_ready", false);
            }));
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    static string Tail(string path) {
        try {
            var lines = File.ReadAllLines(path).Where(l => l.Contains("[host]") || l.Contains("rror") || l.Contains("halt")).ToList();
            return string.Join("\n", lines.Skip(Math.Max(0, lines.Count - 8)));
        } catch { return ""; }
    }

    // ---- key capture ----
    void OnPreviewKeyDown(object sender, KeyEventArgs e) {
        if (capturing == null) return;
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var btn = capturing;
        if (key == Key.Escape || key == Key.F11) {
            capturing = null;
            Build();
            SetStatus("key_reserved", true);
            return;
        }
        var name = KeyName(key);
        if (name == null) { SetStatus("key_unsupported", true); return; }
        var cfg = store.Config;
        var old = Bindings.KeyFor(cfg, btn);
        foreach (var other in Bindings.Buttons)  // a key belongs to one button: swap
            if (other != btn && Bindings.KeyFor(cfg, other) == name) {
                if (old.Length > 0) cfg.Keys[other] = old; else cfg.Keys.Remove(other);
            }
        cfg.Keys[btn] = name;
        capturing = null;
        TrySave();
        store.Log("key " + btn + " = " + name);
        Build();
    }

    // WPF key -> the key name the engine looks up in the user's layout (SDL key names).
    internal static string KeyName(Key k) {
        if (k >= Key.A && k <= Key.Z) return ((char)('A' + (k - Key.A))).ToString();
        if (k >= Key.D0 && k <= Key.D9) return ((char)('0' + (k - Key.D0))).ToString();
        if (k >= Key.NumPad0 && k <= Key.NumPad9) return "Keypad " + (k - Key.NumPad0);
        if (k >= Key.F1 && k <= Key.F12 && k != Key.F11) return "F" + (k - Key.F1 + 1);
        switch (k) {
            case Key.Return: return "Return";
            case Key.Space: return "Space";
            case Key.Back: return "Backspace";
            case Key.Tab: return "Tab";
            case Key.Up: return "Up";
            case Key.Down: return "Down";
            case Key.Left: return "Left";
            case Key.Right: return "Right";
            case Key.LeftShift: return "Left Shift";
            case Key.RightShift: return "Right Shift";
            case Key.LeftCtrl: return "Left Ctrl";
            case Key.RightCtrl: return "Right Ctrl";
            case Key.LeftAlt: return "Left Alt";
            case Key.RightAlt: return "Right Alt";
            case Key.Insert: return "Insert";
            case Key.Delete: return "Delete";
            case Key.Home: return "Home";
            case Key.End: return "End";
            case Key.PageUp: return "PageUp";
            case Key.PageDown: return "PageDown";
            case Key.OemComma: return ",";
            case Key.OemPeriod: return ".";
            case Key.OemMinus: return "-";
            case Key.OemPlus: return "=";
            case Key.Oem2: return "/";
            case Key.Oem1: return ";";
            case Key.Oem7: return "'";
            case Key.Oem4: return "[";
            case Key.Oem6: return "]";
            case Key.Oem5: return "\\";
            case Key.Oem3: return "`";
            case Key.Multiply: return "Keypad *";
            case Key.Add: return "Keypad +";
            case Key.Subtract: return "Keypad -";
            case Key.Divide: return "Keypad /";
        }
        return null;
    }
}
}
