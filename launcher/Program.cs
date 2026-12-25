// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Entry point: the window, or the orders without a window (RecompLauncher, tests, package check).
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;

namespace T4Launcher {

public static class Program {
    [STAThread]
    public static int Main(string[] args) {
        int updater = 0;
        if (args.Length > 1 && args[0] == "--updated") { int.TryParse(args[1], out updater); args = args.Skip(2).ToArray(); }
        // The updater itself runs --self-check in the middle of an installation.
        if (args.Length == 0 || args[0] != "--self-check") {
            var dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            bool window = args.Length == 0;
            try {
                var start = Updates.AtStart(dir, updater);
                if (start != Updates.Start.Go) {
                    if (window && start == Updates.Start.Recover) Updates.Recover(dir);
                    else if (window) MessageBox.Show(IronUpdater.Texts.T("busy"), Product.Name, MessageBoxButton.OK, MessageBoxImage.Information);
                    else using (var error = new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false))) error.WriteLine("An update is unfinished: open the launcher window first.");
                    return 1;
                }
            } catch (Exception e) {
                if (window) MessageBox.Show(e.Message, Product.Name, MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
        if (args.Length > 0 && args[0] == "--self-test") return SelfTest.Run(args);
        if (args.Length > 0 && args[0] == "--ui-test") return UiTest.Run(args);
        if (args.Length > 0 && args[0] == "--self-check") return SelfCheck();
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
        using (var single = new SingleInstance(store.Root)) {
            if (!single.First) {
                store.Log("another launcher is open: called to the front");
                single.CallFirst();
                return 0;
            }
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) {
                store.Log("unhandled: " + e.ExceptionObject);
            };
            app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e) {
                store.Log("unhandled: " + e.Exception);
                MessageBox.Show(e.Exception.Message, Product.Name, MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
            };
            var shell = new Shell(store);
            single.OnCall(delegate { shell.Dispatcher.BeginInvoke(new Action(shell.ComeToFront)); });
            return app.Run(shell);
        }
    }

    // For IronUpdater: 0 when every file of the package is there and unchanged; 3 without a manifest.
    static int SelfCheck() {
        try {
            var bad = PackageManifest.Problems(Path.GetDirectoryName(Path.GetFullPath(System.Reflection.Assembly.GetExecutingAssembly().Location)));
            return bad == null ? 3 : bad.Count == 0 ? 0 : 2;
        } catch (Exception) { return 1; }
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
            var generator = new Generator(store);
            if (!engine.Present && !generator.Available) throw new FileNotFoundException("The package is missing engine/t4native.exe.");
            double share = engine.Present ? 1 : 0.1;  // the disc is a small part when the engine has to be made too
            string iso = Path.GetFullPath(args[gameArg].Substring(gameOption.Length));
            var prep = new Preparation(store);
            // The disc is still needed at runtime. The cached ELF is valid only for the checked copy.
            if (store.Config.IsoPath == iso && prep.Ready &&
                Disc.Sha256(store.ElfPath, null, CancellationToken.None) == DiscIdentity.ElfSha256) {
                if (setup && engine.Present) output.WriteLine("progress 1 Already built");
            } else {
                prep.Run(iso, (stage, percent) => {
                    if (!setup) return;
                    double fraction = stage == "st_hashing" ? percent * 0.009 : stage == "st_preparing" ? 0.95 : 0;
                    output.WriteLine("progress " + (fraction * share).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " + Lang.T(stage, percent));
                }, CancellationToken.None);
                if (setup && engine.Present) output.WriteLine("progress 1 Disc ready");
            }
            if (!engine.Present) {
                generator.Run(iso, (percent, done, all) => {
                    if (setup) output.WriteLine("progress " + (0.1 + percent * 0.009).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " +
                                                Lang.T(all > 0 ? "gen_compile" : percent >= 96 ? "gen_finish" : "gen_start", percent, done, all, ""));
                }, CancellationToken.None);
                if (setup) output.WriteLine("progress 1 Engine ready");
            }
            if (setup) return 0;

            string logPath;
            using (var process = engine.Start(out logPath)) {
                process.Wait(uint.MaxValue);
                string detail, why = EngineLog.Reason(logPath, out detail);
                if (process.ExitCode != 0 && why.Length > 0) error.WriteLine(Lang.T(why, detail));
                return process.ExitCode;
            }
        } catch (DiscException e) {
            string message = Lang.T(e.Key, e.Args);
            if (store != null) store.Log(message);
            error.WriteLine((setup ? "wrong-input game " : "") + message);
            return 1;
        } catch (GeneratorException e) {
            error.WriteLine(Lang.T(e.Key));
            return 1;
        } catch (Exception e) {
            if (store != null) store.Log(e.Message);
            error.WriteLine(e.Message);
            return 1;
        }
    }
}
}
