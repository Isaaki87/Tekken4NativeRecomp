// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// The launcher window (WPF, built in code: no package). Four sections: Play, Graphics, IronCheats and System. Every row is a
// button, so the mouse, a finger, the keyboard and a gamepad do the same things; lists, questions and messages are
// panels inside the window, never separate ones. Every change is saved at once. The launcher waits for the game hidden
// (nothing runs meanwhile) and comes back when it closes, or closes itself on start if the player chose so.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace T4Launcher {

public class Shell : Window {
    static readonly Brush Bg = Hex("#121317"), Card = Hex("#1D2026"), Fg = Hex("#ECEEF1"), Muted = Hex("#A3ABB5"),
                          Accent = Hex("#D42C34"), Good = Hex("#5FBF77"), Bad = Hex("#FF8A80"), Warn = Hex("#F2B84B"), Line = Hex("#333842"),
                          WarnBg = Hex("#2E2615"), Shade = Hex("#C8000000");
    static Brush Hex(string s) { var b = (Brush)new BrushConverter().ConvertFromString(s); b.Freeze(); return b; }

    // The look of every button and of the scroll bar. Tag "on" marks the control the keyboard or the gamepad is at.
    const string Styles =
        "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
        "<Style TargetType='Button'><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Cursor' Value='Hand'/>" +
        "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>" +
        "<Border x:Name='o' CornerRadius='9' BorderThickness='2' BorderBrush='Transparent' Padding='1' SnapsToDevicePixels='True'>" +
        "<Border x:Name='b' CornerRadius='6' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' " +
        "BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>" +
        "<ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border></Border>" +
        "<ControlTemplate.Triggers>" +
        "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.86'/></Trigger>" +
        "<Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.7'/></Trigger>" +
        "<Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.4'/></Trigger>" +
        "<Trigger Property='Tag' Value='on'><Setter TargetName='o' Property='BorderBrush' Value='#FFFFFF'/></Trigger>" +
        "</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>" +
        "<Style TargetType='ScrollBar'><Setter Property='Width' Value='12'/><Setter Property='MinWidth' Value='12'/><Setter Property='Template'><Setter.Value>" +
        "<ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb>" +
        "<Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='#4A505C' CornerRadius='4' Margin='3,2'/></ControlTemplate></Thumb.Template></Thumb>" +
        "</Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Style></ResourceDictionary>";

    readonly Store store;
    readonly Preparation prep;
    readonly Engine engine;
    readonly Generator generator;
    readonly PadReader padReader;
    readonly PadRepeater repeater = new PadRepeater();
    readonly DispatcherTimer padTimer;
    internal string page = "play", tab = "general";
    string statusKey = "";
    object[] statusArgs = new object[0];
    bool statusError;
    internal bool busy, playing, compact;
    internal bool making;        // the engine is being made
    int madePercent, madeDone, madeAll, madeFrom = -1;
    Stopwatch madeClock;
    int progress = -1;
    List<string> pads = new List<string>();
    bool padsDetected, padSeen;
    CancellationTokenSource cts;
    EngineProcess game;

    internal SystemInfo sys;
    internal bool sysFailed;
    internal CheatReply cheats;
    internal bool cheatsFailed;
    int cheatWork;  // orders sent and not answered yet
    Task cheatQueue = Task.FromResult(0);

    Grid root, main;
    Panel nav;
    StackPanel body;
    ScrollViewer scroll;
    FrameworkElement bottom;
    TextBlock statusText, hint;
    ProgressBar bar;
    Button playButton;
    internal Border overlay;     // the open panel, or null
    Action overlayBack;          // what B / Esc does in it
    TextBox overlayText;         // its long text, if it has one
    Button cursor;
    string beforeOverlay = "";
    Action<Key> capture;         // the keyboard page waits for a key

    public Shell(Store s) : this(s, new PadReader()) { }

    internal Shell(Store s, PadReader reader) {
        store = s;
        prep = new Preparation(s);
        engine = new Engine(s);
        generator = new Generator(s);
        updates = new Updates(s);
        padReader = reader;
        if (store.Config.Language.Length == 0) {
            store.Config.Language = Lang.Effective("");
            TrySave();
        }
        Lang.Current = store.Config.Language;
        Title = Product.Name;
        var work = SystemParameters.WorkArea;
        Width = Math.Min(1080, work.Width - 16);
        Height = Math.Min(760, work.Height - 16);
        MinWidth = 480;
        MinHeight = 320;
        if (work.Height < 700) WindowState = WindowState.Maximized;  // handhelds and small screens
        Background = Bg;
        Foreground = Fg;
        FontFamily = new FontFamily("Segoe UI");
        UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Resources = (ResourceDictionary)XamlReader.Parse(Styles);
        try {
            using (var st = typeof(Shell).Assembly.GetManifestResourceStream("t4.ico"))
                Icon = BitmapDecoder.Create(st, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderByDescending(f => f.PixelWidth).First();
        } catch (Exception e) { store.Log("icon: " + e.Message); }
        compact = Width < 820;
        PreviewKeyDown += OnKey;
        SizeChanged += delegate { bool c = ActualWidth < 820; if (c != compact) { compact = c; Build(); } };
        Activated += delegate { repeater.Reset(); RuntimeBack(); };
        AllowDrop = true;
        Drop += delegate(object o, DragEventArgs e) {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length == 1 && !busy && !playing && overlay == null) Prepare(files[0]);
        };
        padTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
        padTimer.Tick += delegate { PadTick(); };
        Closed += delegate { padTimer.Stop(); if (cts != null) cts.Cancel(); };
        Build();
        Loaded += delegate { Begin(); };
    }

    void Begin() {
        padTimer.Start();
        if (store.Config.IsoPath.Length == 0) Search(true);
        else if (prep.Ready) SetStatus(NeedsMaking ? "gen_waiting" : "st_ready", false);
        else Prepare(store.Config.IsoPath);
        if (store.ConfigWasUnreadable) Message(Lang.T("notice"), Lang.T("err_settings_old"));
        else if (!engine.Present && !generator.Available) Message(Lang.T("error"), Lang.T("err_engine", engine.Path_));
        else if (NoRuntime) AskRuntime();
        if (store.Config.UpdateCheck) CheckUpdates();
        if (engine.Present) AskEngine();
        else { sysFailed = cheatsFailed = padsDetected = true; Build(); }
    }

    // What only the engine can answer: this computer, the cheats and the gamepads.
    void AskEngine() {
        if (NoRuntime) { runtimeAsked = sysFailed = cheatsFailed = padsDetected = true; Build(); return; }
        sysFailed = cheatsFailed = padsDetected = false;
        ReadSystem();
        SendCheats("status", null);
        DetectPads();
    }

    // ---- the Visual C++ runtime: Microsoft's installer, in the browser, only if the player says so ----
    bool runtimeAsked, runtimePanel;
    bool NoRuntime { get { return VcRuntime.Missing(Path.GetDirectoryName(engine.Path_)) != null; } }

    internal void AskRuntime() {
        runtimeAsked = runtimePanel = true;
        store.Log("the Visual C++ runtime is missing or old: " + VcRuntime.Missing(Path.GetDirectoryName(engine.Path_)));
        Panel_(Lang.T("vc_title"), Lang.T("vc_missing") + "\n\n" + Lang.T("vc_how"), null, new[] {
            Tuple.Create("yes", Lang.T("vc_get"), new Action(delegate {
                try { using (Process.Start(VcRuntime.Url)) { } } catch (Exception e) { store.Log("browser: " + e.Message); Message(Lang.T("vc_title"), VcRuntime.Url); }
            })),
            Tuple.Create("cancel", Lang.T("close"), new Action(delegate { runtimePanel = false; CloseOverlay(); })) }, 0);
    }

    // Back from installing it: what only the engine knows is asked now.
    internal void RuntimeBack() {
        if (!runtimeAsked || busy || playing || NoRuntime) return;
        runtimeAsked = false;
        store.Log("the Visual C++ runtime is installed");
        if (runtimePanel && overlay != null) CloseOverlay();
        runtimePanel = false;
        if (engine.Present) AskEngine();
    }

    // ---- the engine, made here from the player's disc ----
    internal bool NeedsMaking { get { return !engine.Present && generator.Available; } }

    internal void MakeEngine() {
        if (busy || playing || !generator.Available) return;
        busy = making = true;
        madePercent = madeDone = madeAll = 0;
        madeFrom = -1;
        madeClock = Stopwatch.StartNew();
        cts = new CancellationTokenSource();
        var token = cts.Token;
        page = "play";
        ShowMaking();
        Build();
        MoveTo(Find("gen_stop"));
        var iso = store.Config.IsoPath;
        Task.Factory.StartNew(delegate {
            string bad = null;
            bool stopped = false;
            try {
                generator.Run(iso, (percent, done, all) => Dispatcher.BeginInvoke(new Action(delegate {
                    if (!making) return;
                    madePercent = percent; madeDone = done; madeAll = all;
                    ShowMaking();
                })), token);
            } catch (OperationCanceledException) { stopped = true; }
            catch (GeneratorException e) { bad = e.Key; }
            catch (Exception e) { bad = "gen_failed"; store.Log("generator: " + e); }
            Dispatcher.BeginInvoke(new Action(delegate {
                busy = making = false;
                progress = -1;
                SetStatus(stopped ? "gen_stopped" : bad ?? "gen_done", bad != null);
                Build();
                if (stopped) { MoveTo(playButton); return; }
                if (bad != null) { Message(Lang.T("gen_title"), Lang.T(bad)); return; }
                AskEngine();
                MoveTo(playButton);
            }));
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    void ShowMaking() {
        string left = "";
        if (madeAll > 0) {
            if (madeFrom < 0) { madeFrom = madePercent; madeClock.Restart(); }
            double seconds = madeClock.Elapsed.TotalSeconds;
            // The time left, from what this computer has done so far in this run.
            if (seconds > 12 && madePercent >= madeFrom + 4) left = Lang.T("gen_left", Math.Max(1, (int)Math.Ceiling(seconds * (97 - madePercent) / (madePercent - madeFrom) / 60)));
        }
        statusKey = madeAll > 0 ? "gen_compile" : madePercent >= 96 ? "gen_finish" : "gen_start";
        statusArgs = new object[] { madePercent, madeDone, madeAll, left };
        statusError = false;
        progress = madePercent;
        RefreshStatus();
    }

    // ---- updates ----
    internal Updates updates;
    DispatcherTimer autoTimer;

    internal void CheckUpdates() {
        if (!updates.Enabled || updates.State == UpdateState.Checking) return;
        updates.State = UpdateState.Checking;
        if (page == "system") Build();
        bool preview = store.Config.UpdatePreview;
        Task.Factory.StartNew(delegate {
            var result = updates.Check(preview);
            Dispatcher.BeginInvoke(new Action(delegate {
                result();
                if (overlay == null) Build();
                if (updates.State != UpdateState.Found || !store.Config.UpdateAuto || updates.FailedBefore || autoTimer != null) return;
                autoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };  // by itself, once nothing else is going on
                autoTimer.Tick += delegate {
                    if (!store.Config.UpdateAuto || updates.State != UpdateState.Found) { autoTimer.Stop(); autoTimer = null; }
                    else if (overlay == null && Free) { autoTimer.Stop(); RunUpdater("--accept", updates.Offer.Version.Text); }
                };
                autoTimer.Start();
            }));
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    bool Free { get { return !busy && !playing && cheatWork == 0 && !engine.Asking && engine.Running() == 0; } }

    void ShowUpdate() {
        var m = updates.Offer.Manifest;
        Panel_(Lang.T("upd_title", updates.Offer.Version.Text), Lang.T("upd_ask", Product.Version, updates.Offer.Version.Text, (m.Size / 1048576.0).ToString("0.0")),
               m.NotesFor(Lang.Current).Length > 0 ? m.NotesFor(Lang.Current) : null, new[] {
            Tuple.Create("yes", Lang.T("upd_install"), new Action(delegate { CloseOverlay(); RunUpdater("--accept", updates.Offer.Version.Text); })),
            Tuple.Create("cancel", Lang.T("upd_later"), new Action(CloseOverlay)) }, 1);
    }

    // The launcher closes at once; the updater waits for it and opens it again.
    void RunUpdater(params string[] order) {
        if (!Free) { Message(Lang.T("notice"), Lang.T(busy ? "upd_busy" : "upd_playing")); return; }
        try {
            updates.Launch(order);  // the settings were saved with each change: nothing of the player is written here
        } catch (Exception e) {
            store.Log("updater failed: " + e);
            Message(Lang.T("error"), Lang.T("err_start", e.Message));
            return;
        }
        Close();
    }

    void BuildUpdates() {
        var cfg = store.Config;
        Group("upd_group");
        body.Children.Add(Text(Lang.T("upd_installed", Product.Version), 14, true));
        if (!updates.Enabled) { Note(Lang.T("upd_off")); return; }
        IronUpdater.Texts.Lang = Lang.Current;
        var s = updates.State;
        Note(s == UpdateState.Found ? Lang.T("upd_found", updates.Offer.Version.Text) : s == UpdateState.None ? Lang.T("upd_none") : s == UpdateState.Checking ? Lang.T("upd_checking") :
             s == UpdateState.Refused ? Lang.T("upd_refused", updates.Refused, IronUpdater.Texts.T(updates.Why)) : s == UpdateState.Failed ? IronUpdater.Texts.T(updates.Why) : Lang.T("upd_idle"),
             s == UpdateState.Found ? Good : s == UpdateState.Refused ? Warn : Muted);
        var look = Make("upd_check", Lang.T("upd_check"), false, CheckUpdates);
        look.IsEnabled = s != UpdateState.Checking;
        if (s == UpdateState.Found) Buttons(Make("upd_show", Lang.T("upd_show"), true, ShowUpdate), look);
        else Buttons(look);
        Toggle("upd_open", Lang.T("upd_open"), "", cfg.UpdateCheck, v => cfg.UpdateCheck = v);
        Toggle("upd_auto", Lang.T("upd_auto"), Lang.T("upd_auto_note"), cfg.UpdateAuto, v => cfg.UpdateAuto = v);
        Toggle("upd_preview", Lang.T("upd_preview"), Lang.T("upd_preview_note"), cfg.UpdatePreview, delegate(bool v) {
            cfg.UpdatePreview = v;
            if (updates.State != UpdateState.Checking) { updates.State = UpdateState.Idle; updates.Offer = null; }  // what was found followed the other rule
        });
        if (updates.Previous != null)
            body.Children.Add(Row("upd_back", Lang.T("upd_back"), Lang.T("upd_back_note"), updates.Previous, null, delegate {
                Ask(Lang.T("upd_back"), Lang.T("upd_back_ask", updates.Previous), Lang.T("upd_back_yes"), delegate { RunUpdater("--previous"); });
            }, null));
    }

    // Called by a second launcher, or after the game.
    internal void ComeToFront() {
        if (playing) {
            if (game == null) return;
            try {
                using (var p = Process.GetProcessById(game.Id)) if (p.MainWindowHandle != IntPtr.Zero) SetForegroundWindow(p.MainWindowHandle);
            } catch (ArgumentException) { } catch (InvalidOperationException) { }
            return;
        }
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    bool TrySave() {
        try {
            store.Save();
            return true;
        } catch (Exception e) {
            store.Log("save failed: " + e.Message);
            if (root != null) Message(Lang.T("error"), Lang.T("err_save", e.Message));
            return false;
        }
    }

    // ---- building blocks ----
    static TextBlock Text(string s, double size = 14, bool bold = false, Brush color = null) {
        return new TextBlock { Text = s, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                               Foreground = color ?? Fg, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
    }

    void Group(string key) {
        var t = Text(Lang.T(key), 17, true);
        t.Margin = new Thickness(4, body.Children.Count == 0 ? 2 : 20, 0, 6);
        body.Children.Add(t);
    }

    void Note(string text, Brush color = null) {
        var t = Text(text, 13, false, color ?? Muted);
        t.Margin = new Thickness(6, 4, 6, 6);
        body.Children.Add(t);
    }

    void Banner(string text) {
        body.Children.Add(new Border { Background = WarnBg, BorderBrush = Warn, BorderThickness = new Thickness(4, 0, 0, 0), CornerRadius = new CornerRadius(4),
                                       Padding = new Thickness(14, 9, 14, 9), Margin = new Thickness(3, 4, 3, 8), Child = Text(text, 14, false, Warn) });
    }

    Button Make(string id, object content, bool primary, Action click) {
        var b = new Button { Uid = id, Content = content, Padding = new Thickness(16, 9, 16, 9), FontSize = 14.5, Foreground = primary ? Brushes.White : Fg,
                             Background = primary ? Accent : Card, BorderBrush = primary ? Accent : Line, BorderThickness = new Thickness(1),
                             HorizontalAlignment = HorizontalAlignment.Left, MinHeight = 46 };
        b.Click += delegate { SetCursor(b); click(); };
        b.GotKeyboardFocus += delegate { SetCursor(b); };
        var text = content as string;
        if (text != null) AutomationProperties.SetName(b, text);
        return b;
    }

    // A row: name and note on the left, the value on the right. Left and right change it; pressing it opens the list.
    Button Row(string id, string label, string note, string value, Brush valueColor, Action click, Action<int> step) {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(Text(label, 15));
        if (note.Length > 0) left.Children.Add(Text(note, 12.5, false, Muted));
        g.Children.Add(left);
        var right = Text(value, 14.5, true, valueColor ?? Fg);
        right.VerticalAlignment = VerticalAlignment.Center;
        right.TextAlignment = TextAlignment.Right;
        right.Margin = new Thickness(14, 0, 0, 0);
        right.MaxWidth = compact ? 210 : 320;
        Grid.SetColumn(right, 1);
        g.Children.Add(right);
        var b = Make(id, g, false, click);
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        b.Margin = new Thickness(0, 1, 0, 1);
        b.MinHeight = 52;
        AutomationProperties.SetName(b, label + ": " + value.Replace("  ▾", ""));
        if (step != null) steps[b] = step;
        return b;
    }
    readonly Dictionary<Button, Action<int>> steps = new Dictionary<Button, Action<int>>();

    class Option {
        public string Value, Name, Note = "";
        public bool Enabled = true;
        public Option(string value, string name, string note = "") { Value = value; Name = name; Note = note; }
    }

    void Choice(string id, string label, string note, List<Option> all, string current, Action<string> set, Brush color = null) {
        var now = all.FirstOrDefault(o => o.Value == current);
        Action<string> change = delegate(string v) { if (v == current) return; set(v); store.Log(id + " " + v); TrySave(); Build(); };
        body.Children.Add(Row(id, label, note, (now == null ? current : now.Name) + "  ▾", color,
            delegate { Pick(label, all, current, change); },
            delegate(int d) {
                int i = all.FindIndex(o => o.Value == current);
                for (i += d; i >= 0 && i < all.Count; i += d) if (all[i].Enabled) { change(all[i].Value); return; }
            }));
    }

    void Toggle(string id, string label, string note, bool value, Action<bool> set, bool save = true) {
        Action flip = delegate { set(!value); store.Log(id + " " + (value ? 0 : 1)); if (save) TrySave(); Build(); };
        body.Children.Add(Row(id, label, note, Lang.T(value ? "on" : "off"), value ? Good : Muted, flip,
            delegate(int d) { if (d > 0 != value) flip(); }));
    }

    void Buttons(params Button[] list) {
        var w = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        foreach (var b in list) { b.Margin = new Thickness(0, 2, 6, 2); w.Children.Add(b); }
        body.Children.Add(w);
    }

    // ---- window ----
    internal void Build() {
        string keep = cursor == null ? "" : cursor.Uid, old = root == null ? "" : (string)root.Tag;
        double offset = scroll == null ? 0 : scroll.VerticalOffset;
        steps.Clear();
        if (root == null) {
            root = new Grid { Background = Bg };
            main = new Grid();
            root.Children.Add(main);
            Content = root;
        }
        main.Children.Clear();
        main.ColumnDefinitions.Clear();
        main.RowDefinitions.Clear();
        nav = compact ? (Panel)new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Background = Card } : new StackPanel { Background = Card };
        if (!compact) {
            nav.Children.Add(new Image { Width = 84, Height = 84, Margin = new Thickness(0, 22, 0, 4), Source = Icon });
            var name = Text("TEKKEN 4", 23, true);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            nav.Children.Add(name);
            var sub = Text("Native Recomp", 13, false, Muted);
            sub.HorizontalAlignment = HorizontalAlignment.Center;
            sub.Margin = new Thickness(0, 0, 0, 18);
            nav.Children.Add(sub);
        }
        foreach (var p in Pages) {
            var key = p;
            var b = Make("nav_" + p, Lang.T("nav_" + p), false, delegate { Go(key); });
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            b.FontSize = 15;
            b.FontWeight = p == page ? FontWeights.SemiBold : FontWeights.Normal;
            b.Foreground = p == page ? Fg : Muted;
            b.Background = p == page ? Bg : Card;
            b.BorderBrush = p == page ? Accent : Card;
            b.BorderThickness = compact ? new Thickness(0, 0, 0, 3) : new Thickness(4, 0, 0, 0);
            b.Margin = compact ? new Thickness(1) : new Thickness(6, 1, 6, 1);
            if (compact) b.Padding = new Thickness(4, 6, 4, 6);
            nav.Children.Add(b);
        }
        if (compact) {
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition());
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        } else {
            main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
            main.ColumnDefinitions.Add(new ColumnDefinition());
            main.RowDefinitions.Add(new RowDefinition());
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var v = Text("v" + Product.Version, 12, false, Muted);
            v.Margin = new Thickness(24, 18, 0, 0);
            nav.Children.Add(v);
            Grid.SetRowSpan(nav, 2);
        }
        main.Children.Add(nav);

        body = new StackPanel { MaxWidth = 960, Margin = compact ? new Thickness(10, 10, 10, 14) : new Thickness(26, 18, 26, 20) };
        if (page == "play") BuildPlay();
        else if (page == "graphics") BuildGraphics();
        else if (page == "cheats") BuildCheats();
        else BuildSystem();
        scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, PanningMode = PanningMode.VerticalOnly };
        Place(scroll, compact ? 0 : 1, compact ? 1 : 0);
        BuildBottom();
        root.Tag = page + "/" + tab;
        if ((string)root.Tag == old) scroll.ScrollToVerticalOffset(offset);
        RefreshStatus();
        main.IsEnabled = overlay == null;
        if (overlay != null) return;
        cursor = null;
        var again = Focusables(main).FirstOrDefault(b => b.Uid == keep && b.IsEnabled) ?? (page == "play" ? playButton : page == "system" ? Find("tab_" + tab) : Focusables(body).FirstOrDefault(b => b.IsEnabled));
        if (again != null) SetCursor(again);
        FocusCursor();
    }
    static readonly string[] Pages = { "play", "graphics", "cheats", "system" };

    void Place(UIElement e, int column, int row) {
        Grid.SetColumn(e, column);
        Grid.SetRow(e, row);
        main.Children.Add(e);
    }

    void BuildBottom() {
        var g = new Grid { Background = Card };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Margin = new Thickness(compact ? 12 : 26, 8, 10, 8), VerticalAlignment = VerticalAlignment.Center };
        statusText = Text("", 13);
        statusText.MaxHeight = 58;
        statusText.TextTrimming = TextTrimming.CharacterEllipsis;
        AutomationProperties.SetLiveSetting(statusText, AutomationLiveSetting.Polite);
        bar = new ProgressBar { Height = 6, Minimum = 0, Maximum = 100, Margin = new Thickness(0, 5, 0, 0), Foreground = Accent, Background = Bg, BorderThickness = new Thickness(0) };
        hint = Text(Lang.T("pad_hint"), 12, false, Muted);
        hint.Visibility = padSeen ? Visibility.Visible : Visibility.Collapsed;
        left.Children.Add(statusText);
        left.Children.Add(bar);
        left.Children.Add(hint);
        g.Children.Add(left);
        playButton = Make("play", Lang.T(NeedsMaking ? "gen_button" : "play"), true, Play);
        playButton.FontSize = NeedsMaking ? (compact ? 14 : 18) : compact ? 20 : 26;
        playButton.FontWeight = FontWeights.Bold;
        playButton.MinWidth = compact ? 150 : 250;
        playButton.MinHeight = compact ? 56 : 76;
        playButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        playButton.Margin = new Thickness(6, 8, compact ? 10 : 24, 8);
        Grid.SetColumn(playButton, 1);
        g.Children.Add(playButton);
        bottom = g;
        Place(g, compact ? 0 : 1, compact ? 2 : 1);
    }

    internal void Go(string p) { page = p; cursor = null; Build(); }

    // ---- Play ----
    void BuildPlay() {
        var cfg = store.Config;
        if (NeedsMaking || making) {
            Group("gen_title");
            Note(Lang.T(making ? "gen_now" : "gen_why"));
            if (making) Buttons(Make("gen_stop", Lang.T("gen_stop"), false, delegate { if (cts != null) cts.Cancel(); }));
        }
        Group("iso_label");
        bool exists = cfg.IsoPath.Length > 0 && File.Exists(cfg.IsoPath);
        var card = new StackPanel();
        card.Children.Add(Text(cfg.IsoPath.Length == 0 ? Lang.T("iso_none") : Path.GetFileName(cfg.IsoPath), 15, true));
        if (cfg.IsoPath.Length > 0) card.Children.Add(Text(Path.GetDirectoryName(cfg.IsoPath) ?? "", 12.5, false, Muted));
        if (cfg.IsoPath.Length > 0 && !busy)
            card.Children.Add(Text(Lang.T(prep.Ready ? "iso_ok" : exists ? "iso_bad" : "iso_missing"), 13.5, false, prep.Ready ? Good : Bad));
        body.Children.Add(new Border { Background = Card, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
                                       Padding = new Thickness(16, 10, 16, 10), Margin = new Thickness(3, 1, 3, 3), Child = card });
        var choose = Make("iso_choose", Lang.T("iso_choose"), false, ChooseIso);
        var find = Make("iso_find", Lang.T("iso_find"), false, delegate { Search(false); });
        choose.IsEnabled = find.IsEnabled = !busy && !playing;
        Buttons(choose, find);
        if (updates.State == UpdateState.Found) {
            Note(Lang.T("upd_found", updates.Offer.Version.Text), Good);
            Buttons(Make("upd_show", Lang.T("upd_show"), false, ShowUpdate));
        }
        Group("next_game");
        BuildProfile("play_profile");
        bool wide = cfg.Aspect == "16:9";
        var parts = new List<string> { ApiText(cfg.Api), "x" + cfg.Scale + " (" + Choices.ScaleSize(cfg.Scale) + ")", wide ? "16:9" : "4:3", cfg.Refresh + " Hz",
                                       Lang.T(cfg.Fullscreen ? "fullscreen" : "window") };
        Note(string.Join("  ·  ", parts));
        Warnings();
    }

    string ApiText(string api) {
        if (api != "auto") return Choices.ApiName(api);
        return Lang.T("auto_short") + (sys != null && !string.IsNullOrEmpty(sys.AutoApi) ? " (" + Choices.ApiName(sys.AutoApi) + ")" : "");
    }

    void Warnings() {
        if (sys != null && !sys.Usable(store.Config.Api)) Banner(Lang.T("api_unusable", ApiText(store.Config.Api)));
        if (cheats != null && cheats.Active) Banner(Lang.T("cheats_on_warning"));
        if (cheats != null && !string.IsNullOrEmpty(cheats.RestorePending)) Banner(Lang.T("restore_waits", cheats.RestorePending));
    }

    void BuildProfile(string id) {
        var cfg = store.Config;
        var now = Profile.Current(cfg);
        var list = Profile.All.Select(p => new Option(p.Id, Lang.T("profile_" + p.Id), Lang.T("profile_" + p.Id + "_note"))).ToList();
        list.Add(new Option("custom", Lang.T("profile_custom"), Lang.T("profile_custom_note")) { Enabled = now == "custom" });
        Choice(id, Lang.T("profile"), Lang.T("profile_" + now + "_note"), list, now, delegate(string v) {
            var p = Profile.All.FirstOrDefault(x => x.Id == v);
            if (p != null) p.Apply(cfg);
            if (v == "original" && cheats != null && cheats.Enabled) SetSwitch("enabled", false);
        });
    }

    // ---- Graphics ----
    void BuildGraphics() {
        var cfg = store.Config;
        Group("profile_group");
        BuildProfile("profile");

        Group("quality_group");
        Note(Lang.T("quality_note"));
        Choice("scale", Lang.T("scale"), "", Choices.Scales.Select(v => new Option(v, "x" + v + " (" + Choices.ScaleSize(v) + ")" +
               (v == "3" ? " · " + Lang.T("advanced") : ""), v == "1" ? Lang.T("scale_1") : v == "2" ? Lang.T("scale_2") : v == "3" ? Lang.T("scale_3") : "")).ToList(),
               cfg.Scale, v => cfg.Scale = v);
        Toggle("seam_weld", Lang.T("seam_weld"), Lang.T("seam_weld_note"), cfg.SeamWeld, v => cfg.SeamWeld = v);

        Group("output_group");
        Note(Lang.T("output_note"));
        Choice("output", Lang.T("output"), "", Choices.Outputs.Select(v => new Option(v, v == "native" ? Lang.T("output_auto") : v + "p", v == "native" ? Lang.T("output_auto_note") : "")).ToList(),
               cfg.Output, v => cfg.Output = v);
        Choice("upscale", Lang.T("upscale"), "", Choices.Upscales.Select(v => new Option(v, Lang.T("upscale_" + v), Lang.T("upscale_" + v + "_note"))).ToList(),
               cfg.Upscale, v => cfg.Upscale = v);
        Toggle("fullscreen", Lang.T("fullscreen"), Lang.T("fs_note"), cfg.Fullscreen, v => cfg.Fullscreen = v);
        Toggle("vsync", "VSync", Lang.T("vsync_note"), cfg.VSync, v => cfg.VSync = v);

        Group("picture_group");
        Choice("aspect", Lang.T("aspect"), Lang.T(cfg.Aspect == "16:9" ? "aspect_169_note" : "aspect_43_note"),
               new List<Option> { new Option("4:3", "4:3", Lang.T("aspect_43_note")), new Option("16:9", "16:9", Lang.T("aspect_169_note")) }, cfg.Aspect, v => cfg.Aspect = v);
        Choice("refresh", Lang.T("refresh"), "", new List<Option> { new Option("60", Lang.T("refresh_60"), Lang.T("refresh_60_note")),
               new Option("50", Lang.T("refresh_50"), Lang.T("refresh_50_note")) }, cfg.Refresh.ToString(), v => cfg.Refresh = int.Parse(v));

        Group("api_group");
        var apis = Choices.Apis.Select(v => {
            var o = new Option(v, v == "auto" ? ApiText(v) : Choices.ApiName(v), v == "auto" ? Lang.T("api_auto_note") : "");
            if (sys == null) o.Note = v == "auto" ? o.Note : Lang.T(sysFailed ? "api_unknown" : "api_checking");
            else if (v != "auto") {
                var a = sys.Find(v);
                o.Enabled = a != null && a.Compatible;
                o.Note = o.Enabled ? Lang.T("api_ok", a.Best.Name + (a.Best.Software ? " (CPU)" : "")) : Lang.T("api_no") + (a == null || string.IsNullOrEmpty(a.Problem) ? "" : ": " + a.Problem);
            }
            return o;
        }).ToList();
        bool usable = sys == null || sys.Usable(cfg.Api);
        var chosen = apis.First(o => o.Value == cfg.Api);
        Choice("api", Lang.T("api"), chosen.Note, apis, cfg.Api, v => cfg.Api = v, usable ? null : Bad);

        Buttons(Make("graphics_reset", Lang.T("reset"), false, delegate {
            Ask(Lang.T("reset"), Lang.T("reset_graphics_ask"), Lang.T("reset_do"), delegate {
                var d = new Settings();
                cfg.Scale = d.Scale; cfg.SeamWeld = d.SeamWeld; cfg.Output = d.Output; cfg.Upscale = d.Upscale; cfg.Fullscreen = d.Fullscreen;
                cfg.VSync = d.VSync; cfg.Aspect = d.Aspect; cfg.Refresh = d.Refresh; cfg.Api = d.Api;
                store.Log("graphics settings restored");
                TrySave();
                Build();
            });
        }));
    }

    // ---- IronCheats ----
    void BuildCheats() {
        if (cheats == null) {
            Group("nav_cheats");
            Note(Lang.T(cheatsFailed ? "cheats_failed" : "cheats_wait"), cheatsFailed ? Bad : Muted);
            return;
        }
        var c = cheats;
        Group("cheats_temp");
        Banner(Lang.T("cheats_nosave"));
        Toggle("cheats_enabled", Lang.T("cheats_enabled"), Lang.T(c.Active ? "cheats_state_on" : c.Enabled ? "cheats_state_none" : "cheats_state_off"), c.Enabled, delegate(bool v) {
            if (v) Ask(Lang.T("cheats_enabled"), Lang.T("cheats_nosave"), Lang.T("cheats_enable_do"), delegate { SetSwitch("enabled", true); });
            else SetSwitch("enabled", false);
        }, false);
        foreach (var t in c.Temporary) {
            var id = t.Id;
            Toggle("cheat_" + id, Lang.T("cheat_" + id), Lang.T("cheat_" + id + "_note"), t.On, v => SetSwitch(id, v), false);
        }

        Group("cheats_perm");
        Note(Lang.T("cheats_perm_note"));
        bool save = c.Card != null && (c.Card.Save == "none" || c.Card.Save == "ok"), waits = !string.IsNullOrEmpty(c.RestorePending);
        if (!save) Note(Lang.T(CardProblem(c)), Warn);
        foreach (var u in c.Permanent) {
            var id = u.Id;
            var row = Row("unlock_" + id, Lang.T("cheat_" + id), "", Lang.T(u.Done ? "unlocked" : "unlock"), u.Done ? Good : Fg, delegate { Unlock(id); }, null);
            row.IsEnabled = save && !u.Done && !waits && cheatWork == 0;
            body.Children.Add(row);
        }
        var all = Make("unlock_all", Lang.T("unlock_all"), false, delegate { Unlock("all"); });
        all.IsEnabled = save && !waits && cheatWork == 0 && c.Permanent.Any(u => !u.Done);
        Buttons(all);

        Group("copies");
        Note(Lang.T("copies_note"));
        if (waits) {
            Banner(Lang.T("restore_waits", c.RestorePending));
            Buttons(Make("cancel_restore", Lang.T("cancel_restore"), false, delegate { SendCheats("cancel-restore", Result); }));
        }
        var copy = Make("backup", Lang.T("backup"), false, delegate { SendCheats("backup", Result); });
        copy.IsEnabled = cheatWork == 0 && c.Card != null && c.Card.Save != "bad_card";
        Buttons(copy);
        foreach (var n in (c.Copies ?? new List<string>()).OrderByDescending(x => x, StringComparer.Ordinal)) {
            var name = n;
            var row = Row("restore_" + name, name, "", Lang.T("restore"), Fg, delegate {
                Ask(Lang.T("restore"), Lang.T("restore_ask", name), Lang.T("restore"), delegate { SendCheats("restore:" + name, Result); });
            }, null);
            row.IsEnabled = cheatWork == 0 && !waits;
            body.Children.Add(row);
        }
    }

    static string CardProblem(CheatReply c) {
        return c.Card != null && c.Card.Save == "no_save" ? "card_no_save" : c.Card != null && c.Card.Save == "bad_save" ? "card_bad_save" : "card_none";
    }

    internal void SetSwitch(string id, bool v) {
        // Shown at once; the engine's answer corrects it if it was not written.
        if (id == "enabled") cheats.Enabled = v;
        else foreach (var t in cheats.Temporary) if (t.Id == id) t.On = v;
        SendCheats("set:" + id + "=" + (v ? 1 : 0), delegate(CheatReply r) { if (r == null || !r.Ok) Result(r); });
        Build();
    }

    void Unlock(string id) {
        var names = cheats.Permanent.Where(u => !u.Done && (id == "all" || u.Id == id)).Select(u => "•  " + Lang.T("cheat_" + u.Id));
        Ask(Lang.T("unlock_title"), Lang.T("unlock_ask", string.Join("\n", names)), Lang.T("unlock_do"), delegate { SendCheats("unlock:" + id, Result); });
    }

    void Result(CheatReply r) {
        if (r == null) { Message(Lang.T("error"), Lang.T("cheats_failed")); return; }
        if (!r.Ok) { Message(Lang.T("error"), Lang.T("code_" + r.Code)); return; }
        if (r.Code == "already") Message(Lang.T("done"), Lang.T("code_already"));
        else if (lastOrder.StartsWith("restore", StringComparison.Ordinal)) Message(Lang.T("done"), Lang.T("restore_done"));
        else if (lastOrder.StartsWith("unlock", StringComparison.Ordinal)) Message(Lang.T("done"), Lang.T("unlock_done", r.Copy ?? "-"));
        else if (lastOrder == "backup") Message(Lang.T("done"), Lang.T("backup_done", r.Copy ?? "-"));
    }
    string lastOrder = "";

    // One order after another, outside the window's thread; `then` receives null when the engine gave no answer.
    internal void SendCheats(string order, Action<CheatReply> then) {
        cheatWork++;
        cheatQueue = cheatQueue.ContinueWith(delegate {
            CheatReply r = null;
            try { r = engine.Cheats(order); } catch (Exception e) { store.Log("ironcheats " + order + " failed: " + e.Message); }
            Dispatcher.BeginInvoke(new Action(delegate {
                cheatWork--;
                lastOrder = order;
                if (r != null) { if (cheatWork == 0) cheats = r; cheatsFailed = false; } else cheatsFailed = true;
                Build();
                if (then != null) then(r);
            }));
        }, TaskScheduler.Default);
    }

    // ---- System ----
    void BuildSystem() {
        var tabs = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 10) };
        foreach (var t in Tabs) {
            var key = t;
            var b = Make("tab_" + t, Lang.T("tab_" + t), false, delegate { tab = key; Build(); });
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
            b.BorderThickness = new Thickness(0, 0, 0, 3);
            b.BorderBrush = t == tab ? Accent : Card;
            b.Padding = new Thickness(4, 6, 4, 6);
            tabs.Children.Add(b);
        }
        body.Children.Add(tabs);
        if (tab == "controls") BuildControls();
        else if (tab == "diagnostics") BuildDiagnostics();
        else BuildGeneral();
    }
    static readonly string[] Tabs = { "general", "controls", "diagnostics" };

    void BuildGeneral() {
        var cfg = store.Config;
        Group("language");
        Choice("language", Lang.T("language"), Lang.T("language_note"), Lang.Codes.Select((v, i) => new Option(v, Lang.Names[i])).ToList(), Lang.Current,
               delegate(string v) { cfg.Language = v; Lang.Current = v; });
        Group("sound");
        Toggle("audio", Lang.T("audio_on"), "", cfg.Audio, v => cfg.Audio = v);
        var volumes = Enumerable.Range(0, 21).Select(i => i * 5).Concat(new[] { cfg.Volume }).Distinct().OrderBy(v => v).Select(v => new Option(v.ToString(), v + " %")).ToList();
        Choice("volume", Lang.T("volume"), "", volumes, cfg.Volume.ToString(), v => cfg.Volume = int.Parse(v));
        Group("launcher_group");
        Choice("on_play", Lang.T("on_play"), "", new List<Option> { new Option("hide", Lang.T("on_play_hide")), new Option("close", Lang.T("on_play_close")) },
               cfg.CloseOnPlay ? "close" : "hide", v => cfg.CloseOnPlay = v == "close");
        Buttons(Make("open_data", Lang.T("open_data"), false, delegate { Open(store.Root); }));
        Note(Lang.T("data_note"));
        BuildUpdates();
        Group("about");
        Note(Lang.T("about_text"));
    }

    void BuildControls() {
        var cfg = store.Config;
        Group("gamepads");
        Note(!padsDetected ? Lang.T("detecting") : pads.Count == 0 ? Lang.T("pads_none") : Lang.T("pads_found", string.Join(", ", pads)));
        var names = new List<string>(pads);
        if (cfg.Gamepad.Length > 0 && !names.Contains(cfg.Gamepad)) names.Add(cfg.Gamepad);
        var list = new List<Option> { new Option("", Lang.T("auto")) };
        list.AddRange(names.Distinct().Select(n => new Option(n, n)));
        Choice("p1pad", Lang.T("p1pad"), Lang.T("p2note"), list, cfg.Gamepad, v => cfg.Gamepad = v);
        Buttons(Make("detect", Lang.T("detect"), false, delegate { padsDetected = false; Build(); DetectPads(); }));

        Group("padmap");
        Note(Lang.T("padmap_note"));
        foreach (var btn in Bindings.PadButtons) {
            var b = btn;
            Choice("pad_" + b, Lang.T("btn_" + b), "", Bindings.PadTargets.Select(t => new Option(t, PadLabel(t))).ToList(), Bindings.PadFor(cfg, b), delegate(string v) {
                var old = Bindings.PadFor(cfg, b);
                foreach (var other in Bindings.PadButtons)  // a target belongs to one button: swap
                    if (other != b && Bindings.PadFor(cfg, other) == v) cfg.Pads[other] = old;
                cfg.Pads[b] = v;
            });
        }

        Group("keyboard");
        Note(Lang.T("keyboard_note"));
        foreach (var btn in Bindings.Buttons) {
            var b = btn;
            var key = Bindings.KeyFor(cfg, b);
            body.Children.Add(Row("key_" + b, Lang.T("btn_" + b), "", key.Length == 0 ? Lang.T("none") : key, null, delegate { CaptureKey(b); }, null));
        }
        Buttons(Make("controls_reset", Lang.T("reset"), false, delegate {
            Ask(Lang.T("reset"), Lang.T("reset_controls_ask"), Lang.T("reset_do"), delegate {
                cfg.Keys.Clear();
                cfg.Pads.Clear();
                cfg.Gamepad = "";
                store.Log("controls restored");
                TrySave();
                Build();
            });
        }));
    }

    void BuildDiagnostics() {
        Group("diag_pc");
        Action<string, string> fact = delegate(string key, string value) {
            var g = new Grid { Margin = new Thickness(6, 3, 6, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(compact ? 130 : 190) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(Text(Lang.T(key), 14, false, Muted));
            var v = Text(value, 14, true);
            Grid.SetColumn(v, 1);
            g.Children.Add(v);
            body.Children.Add(g);
        };
        if (sys == null) Note(Lang.T(sysFailed ? "diag_failed" : "api_checking"), sysFailed ? Bad : Muted);
        else {
            fact("diag_cpu", Lang.T("diag_cores", sys.Cpu, sys.Cores, sys.Threads));
            fact("diag_simd", sys.SimdName);
            var effective = sys.Find(sys.Effective(store.Config.Api) ?? "");
            var gpu = effective == null ? null : effective.Best;
            fact("diag_gpu", gpu == null ? "-" : gpu.Name + " (" + gpu.Driver + ")");
            fact("diag_api", ApiText(store.Config.Api) + (sys.Usable(store.Config.Api) ? "" : " — " + Lang.T("api_no")));
            foreach (var a in sys.Caps.Apis) {
                var best = a.Best;
                fact("api_" + a.Api, a.Compatible ? Lang.T("compatible") + (best != null && best.Software ? " (CPU)" : "") : Lang.T("api_no") + (string.IsNullOrEmpty(a.Problem) ? "" : ": " + a.Problem));
            }
        }
        fact("diag_versions", Product.Version + (sys == null ? "" : " · " + sys.IronGs));

        Group("diag_logs");
        Note(Lang.T("diag_note"));
        var last = Diagnostics.LatestEngineLog(store);
        var open = Make("last_log", Lang.T("last_log"), false, delegate { ShowLog(Diagnostics.LatestEngineLog(store)); });
        open.IsEnabled = last != null;
        Buttons(Make("report", Lang.T("report"), true, MakeReport), open, Make("open_logs", Lang.T("open_logs"), false, delegate { Open(store.Logs); }));
    }

    void MakeReport() {
        try {
            var text = Diagnostics.Report(store, engine, sys, cheats);
            var file = Diagnostics.Save(store, text);
            store.Log("diagnostic report written");
            Panel_(Lang.T("report"), Lang.T("report_done", Path.GetFileName(file)), text, new[] {
                Tuple.Create("copy", Lang.T("copy_text"), new Action(delegate { try { Clipboard.SetText(text); } catch (COMException) { } CloseOverlay(); })),
                Tuple.Create("folder", Lang.T("open_folder"), new Action(delegate { CloseOverlay(); Open(Path.GetDirectoryName(file)); })),
                Tuple.Create("close", Lang.T("close"), new Action(CloseOverlay)) }, 2);
        } catch (Exception e) {
            store.Log("report failed: " + e.Message);
            Message(Lang.T("error"), Lang.T("err_save", e.Message));
        }
    }

    void ShowLog(string file) {
        if (file == null) return;
        string text;
        try {
            var lines = EngineLog.ReadShared(file);
            text = string.Join("\r\n", lines.Skip(Math.Max(0, lines.Count - 200)));
        } catch (IOException e) { text = e.Message; } catch (UnauthorizedAccessException e) { text = e.Message; }
        Panel_(Lang.T("last_log"), Path.GetFileName(file), text, new[] {
            Tuple.Create("folder", Lang.T("open_folder"), new Action(delegate { CloseOverlay(); Open(store.Logs); })),
            Tuple.Create("close", Lang.T("close"), new Action(CloseOverlay)) }, 1);
    }

    // Explorer from the Windows folder (never found through the search path).
    void Open(string dir) {
        try {
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), Engine.Quote(dir)).Dispose();
        } catch (Exception e) { store.Log("open folder: " + e.Message); }
    }

    // ---- panels over the window: lists, questions, messages ----
    void ShowOverlay(UIElement content, Action back, Button focus) {
        if (overlay == null) beforeOverlay = cursor == null ? "" : cursor.Uid;
        else root.Children.Remove(overlay);
        overlay = new Border { Background = Shade, Child = new Border {
            Background = Bg, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(compact ? 14 : 24),
            Margin = new Thickness(compact ? 10 : 40, compact ? 8 : 28, compact ? 10 : 40, compact ? 8 : 28), MaxWidth = 700,
            VerticalAlignment = VerticalAlignment.Center, Child = content } };
        overlayBack = back;
        overlayText = null;
        root.Children.Add(overlay);
        main.IsEnabled = false;
        root.UpdateLayout();
        if (focus != null) { SetCursor(focus); focus.BringIntoView(); }
        FocusCursor();
    }

    internal void CloseOverlay() {
        if (overlay == null) return;
        root.Children.Remove(overlay);
        overlay = null;
        overlayBack = null;
        capture = null;
        main.IsEnabled = true;
        cursor = null;
        var again = Focusables(main).FirstOrDefault(b => b.Uid == beforeOverlay && b.IsEnabled) ?? playButton;
        SetCursor(again);
        FocusCursor();
    }

    static DockPanel Titled(string title, UIElement bottomPart, UIElement content) {
        var d = new DockPanel();
        var t = Text(title, 19, true);
        t.Margin = new Thickness(4, 0, 4, 10);
        DockPanel.SetDock(t, Dock.Top);
        d.Children.Add(t);
        if (bottomPart != null) { DockPanel.SetDock(bottomPart, Dock.Bottom); d.Children.Add(bottomPart); }
        d.Children.Add(content);
        return d;
    }

    void Pick(string title, List<Option> all, string current, Action<string> set) {
        var list = new StackPanel();
        Button focus = null;
        foreach (var o in all) {
            var v = o.Value;
            var text = new StackPanel();
            text.Children.Add(Text((v == current ? "●  " : "○  ") + o.Name, 15, v == current));
            if (o.Note.Length > 0) { var n = Text(o.Note, 12.5, false, Muted); n.Margin = new Thickness(22, 0, 0, 2); text.Children.Add(n); }
            var b = Make("pick_" + v, text, false, delegate { CloseOverlay(); set(v); });
            AutomationProperties.SetName(b, o.Name);
            b.IsEnabled = o.Enabled;
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Margin = new Thickness(0, 1, 0, 1);
            list.Children.Add(b);
            if (v == current && o.Enabled || focus == null && o.Enabled) focus = b;
        }
        var cancel = Make("cancel", Lang.T("cancel"), false, CloseOverlay);
        cancel.Margin = new Thickness(0, 10, 0, 0);
        ShowOverlay(Titled(title, cancel, new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, PanningMode = PanningMode.VerticalOnly }),
                    CloseOverlay, focus);
    }

    // A text, perhaps a longer one in a box, and buttons (id, text, action); `at` is the one the cursor starts on.
    void Panel_(string title, string text, string box, Tuple<string, string, Action>[] buttons, int at) {
        var content = new DockPanel();
        TextBox longText = null;
        var t = Text(text, 14.5);
        t.Margin = new Thickness(4, 0, 4, 6);
        if (box != null) {
            DockPanel.SetDock(t, Dock.Top);
            content.Children.Add(t);
            content.Children.Add(longText = new TextBox { Text = box, IsReadOnly = true, Background = Card, Foreground = Muted, BorderBrush = Line, FontFamily = new FontFamily("Consolas"), FontSize = 12,
                                               Padding = new Thickness(8), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                                               TextWrapping = TextWrapping.Wrap, MaxHeight = 380, IsTabStop = false, Focusable = false });
        } else content.Children.Add(new ScrollViewer { Content = t, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        var made = buttons.Select((x, i) => { var b = Make(x.Item1, x.Item2, i == 0 && buttons.Length > 1, x.Item3); b.Margin = new Thickness(0, 2, 6, 2); row.Children.Add(b); return b; }).ToList();
        ShowOverlay(Titled(title, row, content), buttons[buttons.Length - 1].Item3, made[at]);
        overlayText = longText;
    }

    internal void Message(string title, string text) {
        store.Log("message: " + text.Replace("\n", " "));
        Panel_(title, text, null, new[] { Tuple.Create("ok", Lang.T("ok"), new Action(CloseOverlay)) }, 0);
    }

    // The safe answer has the cursor.
    void Ask(string title, string text, string yes, Action action) {
        Panel_(title, text, null, new[] { Tuple.Create("yes", yes, new Action(delegate { CloseOverlay(); action(); })), Tuple.Create("cancel", Lang.T("cancel"), new Action(CloseOverlay)) }, 1);
    }

    // ---- moving with the keyboard and the gamepad ----
    void SetCursor(Button b) {
        if (cursor != null && cursor != b) cursor.Tag = null;
        cursor = b;
        if (b != null) b.Tag = IsActive || testing ? "on" : null;
    }
    internal bool testing;
    internal Button Find(string id) { return Focusables(overlay != null ? (DependencyObject)overlay : main).FirstOrDefault(b => b.Uid == id); }
    internal List<Button> All() { return Focusables(overlay != null ? (DependencyObject)overlay : main); }
    internal bool Steps(string id) { return steps.Keys.Any(b => b.Uid == id); }
    internal void PutCursor(string id) { MoveTo(Find(id)); }
    internal Grid Picture { get { return root; } }
    internal bool Idle { get { return !busy && !playing && cheatWork == 0 && padsDetected && (sys != null || sysFailed); } }
    internal string CursorId { get { return cursor == null ? "" : cursor.Uid; } }

    void FocusCursor() {
        if (cursor != null && cursor.IsEnabled && IsActive) cursor.Focus();
    }

    static List<Button> Focusables(DependencyObject from) {
        var list = new List<Button>();
        var todo = new Stack<DependencyObject>();
        todo.Push(from);
        while (todo.Count > 0) {
            var d = todo.Pop();
            var b = d as Button;
            if (b != null) { list.Add(b); continue; }
            var c = d as ContentControl;
            var panel = d as Panel;
            var border = d as Decorator;
            if (panel != null) for (int i = panel.Children.Count - 1; i >= 0; i--) todo.Push(panel.Children[i]);
            else if (border != null && border.Child != null) todo.Push(border.Child);
            else if (c != null && c.Content is DependencyObject) todo.Push((DependencyObject)c.Content);
        }
        return list;
    }

    Rect Place(Button b) { return b.TransformToAncestor(root).TransformBounds(new Rect(b.RenderSize)); }

    // The nearest control in that direction among `list`, or null.
    Button Nearest(List<Button> list, Rect at, Nav way) {
        Button best = null;
        double score = double.MaxValue;
        foreach (var b in list) {
            if (b == cursor || !b.IsEnabled) continue;
            var r = Place(b);
            double ahead, side;
            if (way == Nav.Up || way == Nav.Down) {
                ahead = way == Nav.Down ? r.Top - at.Bottom : at.Top - r.Bottom;
                side = Math.Max(0, Math.Max(r.Left - at.Right, at.Left - r.Right)) + Math.Abs(r.Left - at.Left) * 0.01;
            } else {
                ahead = way == Nav.Right ? r.Left - at.Right : at.Left - r.Right;
                side = Math.Max(0, Math.Max(r.Top - at.Bottom, at.Top - r.Bottom)) * 20;
            }
            if (ahead < -3) continue;
            double s = ahead + side * 2;
            if (s < score) { score = s; best = b; }
        }
        return best;
    }

    internal void Press(Nav n) {
        if (capture != null) { if (n == Nav.Back) CloseOverlay(); return; }
        if (overlay != null) {
            if (n == Nav.Back) overlayBack();
            else if (n == Nav.Accept) Click(cursor);
            else if (n >= Nav.Up && n <= Nav.Right) {
                var to = Nearest(Focusables(overlay), Place(cursor), n);
                if (to != null || overlayText == null) MoveTo(to);
                else for (int i = 0; i < 6; i++) if (n == Nav.Up) overlayText.LineUp(); else if (n == Nav.Down) overlayText.LineDown();
            }
            return;
        }
        if (n == Nav.Play) { if (playButton.IsEnabled) Play(); return; }
        if (n == Nav.PreviousPage || n == Nav.NextPage) {
            int i = Array.IndexOf(Pages, page) + (n == Nav.NextPage ? 1 : -1);
            Go(Pages[(i + Pages.Length) % Pages.Length]);
            return;
        }
        if (cursor == null) { MoveTo(playButton); return; }
        if (n == Nav.Accept) { Click(cursor); return; }
        bool inNav = nav.Children.Contains(cursor), inBody = !inNav && cursor != playButton;
        if (n == Nav.Back) { MoveTo(nav.Children.OfType<Button>().First(b => b.Uid == "nav_" + page)); return; }
        Action<int> step;
        if ((n == Nav.Left || n == Nav.Right) && steps.TryGetValue(cursor, out step)) { step(n == Nav.Right ? 1 : -1); return; }
        var at = Place(cursor);
        var here = inNav ? nav.Children.OfType<Button>().ToList() : inBody ? Focusables(body) : new List<Button>();
        var next = Nearest(here, at, n);
        if (next == null) {
            var inside = Focusables(body).Where(b => b.IsEnabled).ToList();
            var tabNow = nav.Children.OfType<Button>().First(b => b.Uid == "nav_" + page);
            var into = compact ? Nav.Down : Nav.Right;
            if (inNav && n == into) next = inside.FirstOrDefault() ?? playButton;
            else if (inNav && n == Nav.Down) next = playButton;
            else if (inBody && n == Nav.Down) next = playButton;
            else if (inBody && (n == Nav.Left && !compact || n == Nav.Up && compact)) next = tabNow;
            else if (cursor == playButton && n == Nav.Up) next = inside.LastOrDefault() ?? tabNow;
            else if (cursor == playButton && n == Nav.Left) next = tabNow;
        }
        MoveTo(next);
    }

    void MoveTo(Button b) {
        if (b == null || !b.IsEnabled) return;
        SetCursor(b);
        b.BringIntoView();
        FocusCursor();
    }

    static void Click(Button b) {
        if (b == null || !b.IsEnabled) return;
        b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, b));
    }

    internal void PadTick() {
        if (playing || (!IsActive && !testing)) { repeater.Reset(); return; }
        var s = padReader.Read();
        if (s.Connected != padSeen) { padSeen = s.Connected; if (hint != null) hint.Visibility = padSeen ? Visibility.Visible : Visibility.Collapsed; }
        var n = repeater.Step(s.Held, Environment.TickCount);
        if (n != Nav.None) Press(n);
    }

    void OnKey(object sender, KeyEventArgs e) {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (capture != null) { e.Handled = true; if (!e.IsRepeat) capture(key); return; }
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        var n = key == Key.Up ? Nav.Up : key == Key.Down ? Nav.Down : key == Key.Left ? Nav.Left : key == Key.Right ? Nav.Right :
                key == Key.Escape ? Nav.Back : key == Key.PageUp ? Nav.PreviousPage : key == Key.PageDown ? Nav.NextPage : Nav.None;
        if (n == Nav.None) return;  // Enter, Space and Tab: as in any window
        e.Handled = true;
        Press(n);
    }

    void CaptureKey(string btn) {
        Panel_(Lang.T("btn_" + btn), Lang.T("press_key"), null, new[] { Tuple.Create("cancel", Lang.T("cancel"), new Action(CloseOverlay)) }, 0);
        capture = delegate(Key key) {
            if (key == Key.Escape || key == Key.F11) { CloseOverlay(); Message(Lang.T("notice"), Lang.T("key_reserved")); return; }
            var name = KeyName(key);
            if (name == null) { CloseOverlay(); Message(Lang.T("notice"), Lang.T("key_unsupported")); return; }
            var cfg = store.Config;
            var old = Bindings.KeyFor(cfg, btn);
            foreach (var other in Bindings.Buttons)  // a key belongs to one button: swap
                if (other != btn && Bindings.KeyFor(cfg, other) == name) { if (old.Length > 0) cfg.Keys[other] = old; else cfg.Keys.Remove(other); }
            cfg.Keys[btn] = name;
            CloseOverlay();
            store.Log("key " + btn + " = " + name);
            TrySave();
            Build();
        };
    }
    internal void TestKey(Key k) { capture(k); }

    // ---- status ----
    void SetStatus(string key, bool error, params object[] args) {
        statusKey = key;
        statusArgs = args;
        statusError = error;
        if (key != "st_hashing" && !making) progress = -1;
        RefreshStatus();
    }
    internal string StatusKey { get { return statusKey; } }
    internal void TestStatus(string key, params object[] args) { SetStatus(key, false, args); }

    void RefreshStatus() {
        if (statusText == null) return;
        statusText.Text = playing ? Lang.T("playing") : statusKey.Length == 0 ? "" : Lang.T(statusKey, statusArgs);
        statusText.Foreground = statusError ? Bad : statusKey == "st_ready" || statusKey == "gen_done" ? Good : Fg;
        bar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        bar.IsIndeterminate = busy && progress < 0;
        if (progress >= 0) bar.Value = progress;
        playButton.IsEnabled = !busy && !playing;
    }

    // ---- actions ----
    void ChooseIso() {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = Lang.T("iso_filter") + " (*.iso)|*.iso|* (*.*)|*.*", CheckFileExists = true };
        if (store.Config.IsoPath.Length > 0) {
            try { d.InitialDirectory = Path.GetDirectoryName(store.Config.IsoPath); } catch (ArgumentException) { }
        }
        if (d.ShowDialog(this) == true) Prepare(d.FileName);
    }

    internal static Func<List<string>> SearchPlaces;  // tests

    // `quiet`: by itself when there is no image yet; then finding nothing is no error.
    internal void Search(bool quiet) {
        if (busy) return;
        busy = true;
        cts = new CancellationTokenSource();
        var token = cts.Token;
        SetStatus("iso_searching", false);
        Build();
        var places = SearchPlaces != null ? SearchPlaces() : IsoFinder.Places(store.Config.IsoPath, store.AppDir);
        Task.Factory.StartNew(delegate {
            var found = new List<string>();
            try { found = IsoFinder.Find(places, 4, TimeSpan.FromSeconds(20), token); }
            catch (OperationCanceledException) { return; }
            catch (Exception e) { store.Log("search failed: " + e); }
            store.Log("search: " + found.Count + " disc image(s)");
            Dispatcher.BeginInvoke(new Action(delegate {
                busy = false;
                SetStatus(store.Config.IsoPath.Length == 0 ? "" : !prep.Ready ? "iso_missing" : NeedsMaking ? "gen_waiting" : "st_ready", false);
                Build();
                if (!quiet && overlay == null && page == "play") MoveTo(Find("iso_find"));
                if (found.Count == 0) { if (!quiet) Message(Lang.T("iso_find"), Lang.T("iso_not_found")); return; }
                if (overlay != null) return;
                Pick(Lang.T("iso_found"), found.Take(8).Select(f => new Option(f, Path.GetFileName(f), Path.GetDirectoryName(f))).ToList(), "", Prepare);
            }));
        }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    internal void Prepare(string iso) {
        if (busy) return;
        busy = true;
        cts = new CancellationTokenSource();
        var token = cts.Token;
        SetStatus("st_checking", false);
        Build();
        Task.Factory.StartNew(delegate {
            string key = "st_ready";
            object[] args = new object[0];
            try {
                prep.Run(iso, (stage, pct) => Dispatcher.BeginInvoke(new Action(delegate {
                    if (!busy) return;
                    progress = pct;
                    if (pct >= 0) { statusKey = stage; statusArgs = new object[] { pct }; RefreshStatus(); }
                    else SetStatus(stage, false);
                })), token);
            } catch (OperationCanceledException) { return; } catch (DiscException e) {
                key = e.Key;
                args = e.Args;
                store.Log("disc: " + e.Key + " " + string.Join(" ", e.Args.Select(a => Convert.ToString(a))));
            } catch (Exception e) {
                key = "err_read";
                args = new object[] { e.Message };
                store.Log("preparation failed: " + e);
            }
            Dispatcher.BeginInvoke(new Action(delegate {
                busy = false;
                bool ok = key == "st_ready";
                // A wrong file never takes the place of a disc that was fine.
                if (!ok && prep.Ready && iso != store.Config.IsoPath) SetStatus("st_ready", false);
                else {
                    if (!ok && iso != store.Config.IsoPath) { store.Config.IsoPath = iso; store.Config.IsoVerified = false; TrySave(); }
                    SetStatus(key, !ok, args);
                }
                Build();
                if (!ok) Message(Lang.T("iso_error"), Lang.T(key, args));
                else if (NeedsMaking) MakeEngine();  // the first time: disc, engine and to play
            }));
        }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    void DetectPads() {
        Task.Factory.StartNew(delegate {
            List<string> found;
            try { found = engine.ListGamepads(); } catch (Exception e) { store.Log("gamepad detection failed: " + e.Message); found = new List<string>(); }
            Dispatcher.BeginInvoke(new Action(delegate { pads = found; padsDetected = true; if (page == "system") Build(); }));
        });
    }

    void ReadSystem() {
        Task.Factory.StartNew(delegate {
            SystemInfo info = null;
            try { info = engine.ReadSystem(); } catch (Exception e) { store.Log("system report failed: " + e.Message); }
            Dispatcher.BeginInvoke(new Action(delegate {
                sys = info;
                sysFailed = info == null;
                if (info != null) store.Log("system: " + info.SimdName + ", automatic api " + info.AutoApi + " on " + info.AutoAdapter);
                Build();
            }));
        });
    }

    internal void Play() {
        if (busy || playing) return;
        if (!engine.Present && !generator.Available) { Message(Lang.T("error"), Lang.T("err_engine", engine.Path_)); return; }
        if (store.Config.IsoPath.Length == 0) { Message(Lang.T("iso_label"), Lang.T("iso_none")); return; }
        if (!prep.Ready) { Prepare(store.Config.IsoPath); return; }
        if (!engine.Present) { MakeEngine(); return; }
        if (NoRuntime) { AskRuntime(); return; }
        RuntimeBack();
        if (engine.Running() != 0) { Message(Lang.T("notice"), Lang.T("already_running")); return; }
        if (sys != null && !sys.Usable(store.Config.Api)) { GraphicsFailed(Lang.T("api_unusable", ApiText(store.Config.Api)), null); return; }
        // The switches just pressed reach their file before the game reads it.
        if (cheatWork > 0) { SendCheats("status", delegate { Play(); }); return; }
        string log;
        try {
            store.Save();
            game = engine.Start(out log);
        } catch (EngineIntegrityException e) {
            store.Log("start refused: " + e.Message);
            // The generator replaces an engine that is not the certified one; a DLL is for the package.
            if (e.File == "t4native.exe" && generator.Available) Ask(Lang.T("gen_title"), Lang.T("gen_repair"), Lang.T("gen_button"), MakeEngine);
            else Message(Lang.T("error"), Lang.T("err_start", e.Message));
            return;
        } catch (Exception e) {
            store.Log("start failed: " + e);
            Message(Lang.T("error"), Lang.T("err_start", e.Message));
            return;
        }
        if (store.Config.CloseOnPlay) {
            game.Dispose();
            Close();
            return;
        }
        playing = true;
        RefreshStatus();
        Hide();
        var proc = game;
        Task.Factory.StartNew(delegate {
            proc.Wait(0xFFFFFFFF);
            int code = proc.ExitCode;
            store.Log("game ended, code " + code);
            Dispatcher.BeginInvoke(new Action(delegate {
                proc.Dispose();
                game = null;
                playing = false;
                repeater.Reset();
                SetStatus("st_ready", false);
                ComeToFront();
                SendCheats("status", null);  // a waiting restore is done now
                if (code == 0) return;
                string detail, why = EngineLog.Reason(log, out detail);
                if (why.Length > 0) GraphicsFailed(Lang.T(why, detail), log);
                else Panel_(Lang.T("error"), Lang.T("err_exit", code), null, new[] {
                    Tuple.Create("log", Lang.T("last_log"), new Action(delegate { ShowLog(log); })),
                    Tuple.Create("ok", Lang.T("ok"), new Action(CloseOverlay)) }, 1);
            }));
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    // The graphics API does not work here: another one only if the player says so.
    void GraphicsFailed(string text, string log) {
        store.Log("graphics: " + text);
        var list = new List<Tuple<string, string, Action>>();
        // The one offered: the default, else the engine's choice, else any other this PC can use.
        var now = sys == null ? store.Config.Api : sys.Effective(store.Config.Api);
        var other = sys == null ? (now == "auto" ? null : "auto") : new[] { "d3d11", sys.AutoApi, "vulkan", "d3d12" }.FirstOrDefault(v => !string.IsNullOrEmpty(v) && v != now && sys.Usable(v));
        if (other != null) list.Add(Tuple.Create("use_auto", Lang.T("use_auto", ApiText(other)), new Action(delegate {
            CloseOverlay();
            store.Config.Api = other;
            TrySave();
            Build();
        })));
        if (log != null) list.Add(Tuple.Create("log", Lang.T("last_log"), new Action(delegate { ShowLog(log); })));
        list.Add(Tuple.Create("ok", Lang.T("close"), new Action(CloseOverlay)));
        Panel_(Lang.T("error"), text, null, list.ToArray(), 0);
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
