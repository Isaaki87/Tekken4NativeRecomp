// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Isaaki87
//
// The window of IronUpdater and its start. It copies itself to <installation>\.ironupdater\run and works from there: that is how
// it can replace itself.
//   IronUpdater.exe                        looks for a version, shows the news and asks
//   --accept X.Y.Z                         the user already said yes in the launcher to that version (another one is asked)
//   --recover                              undoes an unfinished installation
//   --previous                             goes back to the version before the last update
//   --preview                              previews are welcome too
//   --disc <file>                          the user's disc image, for versions that make files from it
//   --target <folder> --wait <pid> --lang <code> --quiet     (quiet: no window; code 0 done, 1 failed, 2 nothing to do)
//   -- <arguments>                         given back to the launcher when it is opened again
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("IronUpdater")]
[assembly: AssemblyProduct("IronUpdater")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Isaaki87")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace IronUpdater {

public sealed class Options {
    public string Target, Accept, Disc;
    public bool Quiet, Recover, Previous, Preview;
    public int Wait, After;
    public string[] Pass = new string[0];

    public static Options Parse(string[] a) {
        var o = new Options();
        for (int i = 0; i < a.Length; i++) {
            Func<string> next = () => { if (++i >= a.Length) throw new ArgumentException("missing value"); return a[i]; };
            switch (a[i]) {
                case "--": o.Pass = a.Skip(i + 1).ToArray(); return o;
                case "--target": o.Target = next(); break;
                case "--accept": o.Accept = next(); break;
                case "--disc": o.Disc = next(); break;
                case "--wait": o.Wait = int.Parse(next()); break;
                case "--after": o.After = int.Parse(next()); break;
                case "--lang": { var l = next(); if (Texts.Codes.Contains(l)) Texts.Lang = l; break; }
                case "--quiet": o.Quiet = true; break;
                case "--recover": o.Recover = true; break;
                case "--previous": o.Previous = true; break;
                case "--preview": o.Preview = true; break;
                default: throw new ArgumentException("unknown option");
            }
        }
        return o;
    }
}

public static class Program {
    [STAThread]
    public static int Main(string[] args) {
        var win = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        Texts.Lang = Texts.Codes.Contains(win) ? win : "en";
        Options o;
        try { o = Options.Parse(args); } catch (Exception) { return 3; }
        var me = Assembly.GetExecutingAssembly().Location;
        var here = Path.GetDirectoryName(me);
        bool moved = here.EndsWith("\\" + Installation.WorkName + "\\run", StringComparison.OrdinalIgnoreCase);
        try {
            var product = Product.Load();
            var inst = new Installation(product, o.Target ?? (moved ? Path.GetDirectoryName(Path.GetDirectoryName(here)) : here));
            if (!moved || !here.StartsWith(inst.Work, StringComparison.OrdinalIgnoreCase)) {  // from the installation: go on from the copy
                if (inst.Busy()) throw new UpdateException("busy", "another updater is running");
                if (!inst.Pending) inst.Installed();
                inst.Prepare(1 << 20);
                var to = Path.Combine(inst.Work, "run", product.Updater);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                try { File.Copy(me, to, true); } catch (IOException) { if (!File.Exists(to) || Sums.Of(to) != Sums.Of(me)) throw; }
                var rest = new List<string> { "--after", Process.GetCurrentProcess().Id.ToString(), "--target", inst.Root, "--lang", Texts.Lang };
                rest.AddRange(args);
                using (var p = Process.Start(new ProcessStartInfo(to, string.Join(" ", rest.Select(Installation.Quote))) { UseShellExecute = false, WorkingDirectory = inst.Work }))
                    return 0;  // without waiting: this file is going to be replaced too
            }
            WaitFor(o.After);
            bool first;
            using (new Mutex(true, inst.MutexName, out first)) {
                if (!first) throw new UpdateException("busy", "another updater is running");
                return o.Quiet ? Silent(inst, o) : new Application().Run(new Face(inst, o).Window);
            }
        } catch (Exception x) {
            if (o.Quiet) { Console.Error.WriteLine(x.Message); return 1; }
            MessageBox.Show(Texts.Of(x), "IronUpdater", MessageBoxButton.OK, MessageBoxImage.Information);
            return 1;
        }
    }

    public static void WaitFor(int pid) {
        if (pid <= 0) return;
        try {
            using (var p = Process.GetProcessById(pid)) if (!p.WaitForExit(30000)) throw new UpdateException("inUse", "the launcher is still open");
        } catch (ArgumentException) { } catch (InvalidOperationException) { }
    }

    public static void Reopen(Installation i, Options o) {
        var a = new[] { "--updated", Process.GetCurrentProcess().Id.ToString() }.Concat(o.Pass);
#if IRONUPDATER_TEST
        var pass = Environment.GetEnvironmentVariable("IRONUPDATER_TEST_PASS");
        if (pass != null) a = a.Concat(pass.Split('|'));
#endif
        Process.Start(new ProcessStartInfo(Path.Combine(i.Root, i.P.Launcher), string.Join(" ", a.Select(Installation.Quote))) { UseShellExecute = false, WorkingDirectory = i.Root }).Dispose();
    }

    // Not the user's or the network's fault: that version is not tried again without being asked.
    public static void Remember(Installation i, string version, Exception x) {
        var u = x as UpdateException;
        if (version == null || u != null && new[] { "canceled", "offline", "interrupted", "limited", "inUse", "needDisc", "noSpace" }.Contains(u.Key)) return;
        i.Failed = version;
    }

    static int Silent(Installation i, Options o) {
        string trying = null;
        try {
            WaitFor(o.Wait);
            if (i.Pending || o.Recover) { Console.WriteLine("recovered " + i.Recover()); if (o.Recover) return 0; }
            if (o.Previous) { i.RestorePrevious(p => { }); Console.WriteLine("went back to " + i.Installed().Text); return 0; }
            var c = Catalog.Check(i.P, i.Installed(), o.Preview, CancellationToken.None);
            if (c.Refused != null) Console.WriteLine("refused " + c.Refused + " " + c.Why);
            if (c.Offer == null || o.Accept != null && o.Accept != c.Offer.Version.Text) { Console.WriteLine("nothing to install"); return 2; }
            trying = c.Offer.Version.Text;
            var files = i.Unpack(i.Download(c.Offer, p => { }, CancellationToken.None), c.Offer.Manifest, p => { }, CancellationToken.None);
            i.Make(files, c.Offer.Manifest, o.Disc, p => { }, CancellationToken.None);
            i.Install(files, c.Offer.Version, p => { });
            Console.WriteLine("installed " + trying);
            return 0;
        } catch (Exception x) {
            i.Log("error: " + x);
            Remember(i, trying, x);
            var u = x as UpdateException;
            Console.Error.WriteLine((u == null ? "unknown" : u.Key) + ": " + x.Message);
            return 1;
        }
    }
}

public sealed class Face {
    public readonly Window Window;
    readonly Installation inst;
    readonly Options opt;
    readonly TextBlock title = Text("", 22, "#F2F2F4"), info = Text("", 15, "#A5A9B2"), detail = Text("", 13.5, "#A5A9B2"), notes = Text("", 14.5, "#D8DAE0");
    readonly Border bar = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = B("#D42C34"), HorizontalAlignment = HorizontalAlignment.Left };
    readonly Border track, notesBox;
    readonly ScrollViewer scroll;
    readonly WrapPanel buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
    readonly ScaleTransform zoom = new ScaleTransform(1, 1);
    CancellationTokenSource cancel;
    bool locked;     // files are being replaced: the window stays
    double part;
    ushort padWas = 0xFFFF;
    Offer offer;

    static Brush B(string c) { return (Brush)new BrushConverter().ConvertFromString(c); }
    static TextBlock Text(string s, double size, string color) { return new TextBlock { Text = s, FontSize = size, Foreground = B(color), TextWrapping = TextWrapping.Wrap }; }
    static string T(string k) { return Texts.T(k); }
    static string Mb(double b) { return (b / 1048576).ToString("0.0") + " MB"; }

    public Face(Installation i, Options o) {
        inst = i;
        opt = o;
        title.FontWeight = FontWeights.SemiBold;
        info.Margin = new Thickness(0, 6, 0, 0);
        detail.Margin = new Thickness(0, 8, 0, 0);
        var work = SystemParameters.WorkArea;
        Window = new Window { Title = i.P.Name + " — IronUpdater", Width = Math.Min(760, work.Width - 24), Height = Math.Min(520, work.Height - 24), MinWidth = 480, MinHeight = 320,
                              WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = B("#101114"), FontFamily = new FontFamily("Segoe UI"), UseLayoutRounding = true };
        using (var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico"))
            if (icon != null) Window.Icon = BitmapFrame.Create(icon, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var brand = Text(i.P.Name.ToUpperInvariant() + "  ·  IRONUPDATER", 12, "#FF6A70");
        brand.FontWeight = FontWeights.SemiBold;
        brand.Margin = new Thickness(0, 0, 0, 12);
        track = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = B("#2A2D35"), Child = bar, Margin = new Thickness(0, 18, 0, 0) };
        track.SizeChanged += (s, e) => Bar(part);
        scroll = new ScrollViewer { Content = notes, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        notesBox = new Border { Child = scroll, Background = B("#1C1E24"), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12, 10, 12), Margin = new Thickness(0, 14, 0, 0) };
        var top = new StackPanel();
        foreach (UIElement x in new UIElement[] { brand, title, info, track, detail }) top.Children.Add(x);
        DockPanel.SetDock(top, Dock.Top);
        buttons.Margin = new Thickness(0, 12, 0, 0);
        DockPanel.SetDock(buttons, Dock.Bottom);
        var root = new DockPanel { Margin = new Thickness(28, 22, 28, 20), LayoutTransform = zoom, LastChildFill = true };
        root.Children.Add(top);
        root.Children.Add(buttons);
        root.Children.Add(notesBox);
        Window.Content = new Border { Background = Window.Background, Child = root };
        Window.SizeChanged += (s, e) => { var z = Math.Max(0.8, Math.Min(2.2, Math.Min(e.NewSize.Width / 760, e.NewSize.Height / 520))); zoom.ScaleX = zoom.ScaleY = z; };
        Window.Closing += (s, e) => { if (locked) e.Cancel = true; else if (cancel != null) cancel.Cancel(); };
        Window.PreviewKeyDown += (s, e) => {
            if (e.Key == Key.Escape) { Back(); e.Handled = true; }
            else if (e.Key == Key.Up || e.Key == Key.Down) { Scroll(e.Key == Key.Up); e.Handled = true; }
            else if (e.Key == Key.Left || e.Key == Key.Right) { Move(e.Key == Key.Right); e.Handled = true; }
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        timer.Tick += (s, e) => Pad();
        Window.Loaded += async (s, e) => { timer.Start(); await Go(opt.Accept); };
        Window.Closed += (s, e) => timer.Stop();
#if IRONUPDATER_TEST
        shots = Environment.GetEnvironmentVariable("IRONUPDATER_TEST_SHOTS");
        if (shots != null) { Window.WindowStartupLocation = WindowStartupLocation.Manual; Window.Left = Window.Top = -20000; Window.ShowActivated = Window.ShowInTaskbar = false; }
#endif
    }

#if IRONUPDATER_TEST
    // The tests see the window without showing it: a picture of each screen, and the first button pressed.
    readonly string shots;
    int shot;
    void Seen(string head) {
        if (shots == null) return;
        Window.UpdateLayout();
        var c = (FrameworkElement)Window.Content;
        var b = new RenderTargetBitmap((int)c.ActualWidth, (int)c.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        b.Render(c);
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(b));
        using (var f = File.Create(Path.Combine(shots, (++shot).ToString("00") + "_" + Texts.Lang + ".png"))) e.Save(f);
        File.AppendAllText(Path.Combine(shots, "screens.txt"), head + " | " + info.Text + " | " + string.Join(", ", buttons.Children.Cast<Button>().Select(x => x.Content)) + "\n");
        if (buttons.Children.Count == 0 || cancel != null) return;
        var press = (Button)buttons.Children[head == T("failed") ? buttons.Children.Count - 1 : 0];
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        t.Tick += (s, x) => { t.Stop(); Press(press); };
        t.Start();
    }
#endif

    // ---- screens
    void Show(string head, string sub, string small, double progress, string text, params Tuple<string, Action>[] picks) {
        title.Text = head;
        info.Text = sub;
        info.Visibility = sub == "" ? Visibility.Collapsed : Visibility.Visible;
        detail.Text = small;
        detail.Visibility = small == "" ? Visibility.Collapsed : Visibility.Visible;
        track.Visibility = progress < 0 ? Visibility.Collapsed : Visibility.Visible;
        Bar(progress);
        notes.Text = text ?? "";
        notesBox.Visibility = string.IsNullOrEmpty(text) ? Visibility.Hidden : Visibility.Visible;
        scroll.ScrollToTop();
        buttons.Children.Clear();
        foreach (var x in picks) {
            var act = x.Item2;
            var b = new Button { Content = x.Item1, FontSize = 15.5, MinWidth = 130, MinHeight = 42, Padding = new Thickness(18, 6, 18, 6), Margin = new Thickness(10, 4, 0, 0), Foreground = B("#FFFFFF"),
                                 Background = B(x == picks[0] ? "#D42C34" : "#2A2D35"), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Template = Shape(), FocusVisualStyle = null };
            b.GotKeyboardFocus += (s, e) => b.BorderBrush = Brushes.White;
            b.LostKeyboardFocus += (s, e) => b.BorderBrush = Brushes.Transparent;
            b.Click += (s, e) => act();
            System.Windows.Automation.AutomationProperties.SetName(b, x.Item1);
            buttons.Children.Add(b);
        }
        if (buttons.Children.Count > 0) { Window.UpdateLayout(); ((Button)buttons.Children[0]).Focus(); }
#if IRONUPDATER_TEST
        Seen(head);
#endif
    }
    static ControlTemplate Shape() {
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='7' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>");
    }
    static Tuple<string, Action> P(string key, Action a) { return Tuple.Create(T(key), a); }
    void Bar(double v) { part = v; if (v >= 0 && track.ActualWidth > 0) bar.Width = track.ActualWidth * Math.Min(1, v); }

    int percent = -1;
    Action<double> Progress(string key, long size) {
        percent = -1;
        return v => {
            int now = (int)(v * 100);
            if (now == percent) return;
            percent = now;
            Window.Dispatcher.BeginInvoke(new Action(() => {
                if (title.Text != T(key)) return;
                Bar(v);
                detail.Text = now + " %" + (size > 0 ? "  ·  " + Mb(v * size) + " / " + Mb(size) : "");
            }));
        };
    }

    void Fail(Exception x) {
        locked = false;
        inst.Log("error: " + x);
        var u = x as UpdateException;
        if (u != null && u.Key == "canceled") { Leave(); return; }
        if (u != null && u.Key == "recoverFailed") { Show(T("failed"), Texts.Of(x), "", -1, null, P("retry", async () => await Go(null)), P("close", Window.Close)); return; }
        Show(T("failed"), Texts.Of(x), T("same"), -1, null, P("retry", async () => await Go(null)), P("open", Leave));
    }
    void Leave() {
        try { if (inst.Running().Length == 0) Program.Reopen(inst, opt); } catch (Exception x) { inst.Log("reopen: " + x); }
        Window.Close();
    }
    void Back() {
        if (locked) return;
        if (cancel != null) { cancel.Cancel(); return; }
        if (buttons.Children.Count > 0) Press((Button)buttons.Children[buttons.Children.Count - 1]);
    }

    // ---- work
    async Task Go(string accepted) {
        Exception error = null;
        try {
            if (inst.Pending || opt.Recover || opt.Previous) {
                bool back = opt.Previous && !inst.Pending;
                opt.Recover = opt.Previous = false;
                locked = true;
                Show(T(back ? "goingBack" : "recovering"), T("dontClose"), "", back ? 0 : -1, null);
                var progress = Progress("goingBack", 0);
                await Task.Run(() => { Program.WaitFor(opt.Wait); if (back) inst.RestorePrevious(progress); else inst.Recover(); });
                locked = false;
                Show(inst.P.Name, T("recovered") + " " + inst.Installed().Text, T("safe"), -1, null, P("open", Leave));
                return;
            }
            cancel = new CancellationTokenSource();
            var ct = cancel.Token;
            Show(T("checking"), "", "", -1, null, P("cancel", Back));
            var installed = inst.Installed();
            var c = await Task.Run(() => Catalog.Check(inst.P, installed, opt.Preview, ct));
            cancel = null;
            offer = c.Offer;
            if (offer == null) {
                Show(c.Refused == null ? T("none") : T("found") + ": " + c.Refused, c.Refused == null ? T("installed") + ": " + installed.Text : T(c.Why), "", -1, null, P("open", Leave));
                return;
            }
            if (accepted != offer.Version.Text) {
                Show(T("found"), T("installed") + ": " + installed.Text + "     " + T("new") + ": " + offer.Version.Text + "     " + Mb(offer.Manifest.Size), T("safe"), -1,
                     offer.Manifest.NotesFor(Texts.Lang), P("update", async () => await Do()), P("cancel", Leave));
                return;
            }
        } catch (Exception x) { cancel = null; error = x; }
        if (error != null) Fail(error); else await Do();
    }

    async Task Do() {
        Exception error = null;
        try {
            var m = offer.Manifest;
            var way = inst.Installed().Text + "  →  " + m.Version;
            cancel = new CancellationTokenSource();
            var ct = cancel.Token;
            Show(T("downloading"), way, "0 %", 0, null, P("cancel", Back));
            var step = Progress("downloading", m.Size);
            var zip = await Task.Run(() => inst.Download(offer, step, ct));
            Show(T("unpacking"), way, "0 %", 0, null, P("cancel", Back));
            step = Progress("unpacking", 0);
            var files = await Task.Run(() => inst.Unpack(zip, m, step, ct));
            if (await Task.Run(() => inst.NeedsDisc(m))) Show(T("making"), way, "0 %", 0, null, P("cancel", Back));
            step = Progress("making", 0);
            await Task.Run(() => inst.Make(files, m, opt.Disc, step, ct));
            cancel = null;
            locked = true;
            Show(T("waiting"), way, "", -1, null);
            await Task.Run(() => Program.WaitFor(opt.Wait));
            Show(T("installing"), way + "     " + T("dontClose"), "0 %", 0, null);
            step = Progress("installing", 0);
            await Task.Run(() => inst.Install(files, offer.Version, step));
            Show(T("done"), m.Version, "", 1, null);
            await Task.Delay(900);
            locked = false;
            Leave();
        } catch (Exception x) { cancel = null; error = x; }
        if (error != null) { Program.Remember(inst, offer.Version.Text, error); Fail(error); }
    }

    // ---- gamepad (XInput) and keyboard: up and down move the news; left and right, the buttons; A accepts; B goes back
    void Scroll(bool up) { scroll.ScrollToVerticalOffset(scroll.VerticalOffset + (up ? -60 : 60)); }
    void Move(bool right) {
        int n = buttons.Children.Count;
        if (n == 0) return;
        var f = Keyboard.FocusedElement as Button;
        int i = f == null ? 0 : buttons.Children.IndexOf(f) + (right ? 1 : -1);
        ((Button)buttons.Children[Math.Max(0, Math.Min(n - 1, i))]).Focus();
    }
    static void Press(Button b) { ((System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(b)).Invoke(); }

    [StructLayout(LayoutKind.Sequential)] struct PadState { public uint Packet; public ushort Buttons; public byte L, R; public short X, Y, X2, Y2; }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint n, out PadState s);
    void Pad() {
        if (!Window.IsActive) { padWas = 0xFFFF; return; }
        ushort now = 0;
        try {
            for (uint n = 0; n < 4; n++) {
                PadState s;
                if (XInputGetState(n, out s) != 0) continue;
                now |= s.Buttons;
                if (s.Y > 18000) now |= 1;
                if (s.Y < -18000) now |= 2;
            }
        } catch (DllNotFoundException) { return; }
        int fresh = now & ~padWas;
        padWas = now;
        if ((now & 1) != 0) Scroll(true);
        if ((now & 2) != 0) Scroll(false);
        if ((fresh & 4) != 0) Move(false);
        if ((fresh & 8) != 0) Move(true);
        if ((fresh & 0x1000) != 0) { var b = Keyboard.FocusedElement as Button; if (b != null) Press(b); }
        else if ((fresh & 0x2000) != 0) Back();
    }
}
}
