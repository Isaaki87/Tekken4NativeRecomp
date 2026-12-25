// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Updates, seen from the launcher: it looks for a signed version (ironupdater/Core.cs, the same code as the updater), shows it,
// and gives the work to IronUpdater.exe, since a running launcher cannot replace itself. The launcher downloads and replaces nothing.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading;
using Iron = IronUpdater;

namespace T4Launcher {

public enum UpdateState { Off, Idle, Checking, None, Found, Refused, Failed }

public sealed class Updates {
    public UpdateState State = UpdateState.Off;
    public Iron.Offer Offer;
    public string Refused = "", Why = "";   // a version that cannot be installed; the key of the reason (IronUpdater.Texts)
    public string Previous;                  // the version of the copy kept by the last update, or null
    public readonly Iron.Installation Place;
    readonly Store store;

    // Off without an official key, without the updater or in a source build: then nothing is asked to anybody.
    public Updates(Store s) {
        store = s;
        try {
            Place = new Iron.Installation(Iron.Product.Load(), s.AppDir);
            if (!File.Exists(UpdaterPath) || !File.Exists(Path.Combine(s.AppDir, Iron.PackageManifest.FileName))) return;
            Previous = Place.PreviousVersion();
            if (Place.P.Keys.Length > 0) State = UpdateState.Idle;
        } catch (Exception e) { s.Log("updates: " + e.Message); }
    }

    public bool Enabled { get { return State != UpdateState.Off; } }
    string UpdaterPath { get { return Path.Combine(Place.Root, Place.P.Updater); } }

    // On a background thread. Without internet it is one line in the log.
    public Action Check(bool preview) {
        try {
            var r = Iron.Catalog.Check(Place.P, Place.Installed(), preview, CancellationToken.None);
            store.Log("updates: " + (r.Offer != null ? r.Offer.Version.Text + " available" : r.Refused != null ? r.Refused + " refused, " + r.Why : "none"));
            return delegate {
                Offer = r.Offer; Refused = r.Refused ?? ""; Why = r.Why ?? "";
                State = Offer != null ? UpdateState.Found : Refused.Length > 0 ? UpdateState.Refused : UpdateState.None;
            };
        } catch (Exception e) {
            var u = e as Iron.UpdateException;
            store.Log("updates: " + (u == null ? "" : u.Key + ", ") + e.Message);
            return delegate { Offer = null; Refused = ""; Why = u == null ? "unknown" : u.Key; State = UpdateState.Failed; };
        }
    }

    public bool FailedBefore { get { return Offer != null && Place.Failed == Offer.Version.Text; } }

    // Starts the updater, which waits for this launcher to end.
    public void Launch(params string[] order) {
        var a = new List<string> { "--target", Place.Root, "--wait", Process.GetCurrentProcess().Id.ToString(), "--lang", Lang.Current };
        a.AddRange(order);
        if (store.Config.UpdatePreview) a.Add("--preview");
        if (store.Config.IsoPath.Length > 0) { a.Add("--disc"); a.Add(store.Config.IsoPath); }
        store.Log("updater started: " + string.Join(" ", order));
        Process.Start(new ProcessStartInfo(UpdaterPath, string.Join(" ", a.Select(Iron.Installation.Quote))) { UseShellExecute = false, WorkingDirectory = Place.Root }).Dispose();
    }

    // ---- when a launcher starts
    public enum Start { Go, Wait, Recover }

    // An update that stopped half-way (a power cut) is undone before anything else; one that is running is left alone.
    public static Start AtStart(string dir, int updater) {
        if (!Directory.Exists(Path.Combine(dir, Iron.Installation.WorkName))) return Start.Go;
        try { using (var p = Process.GetProcessById(updater)) if (updater > 0) p.WaitForExit(20000); } catch (ArgumentException) { } catch (InvalidOperationException) { }
        var place = new Iron.Installation(Iron.Product.Load(), dir);
        if (place.Busy()) return Start.Wait;
        if (place.Pending) return Start.Recover;
        ThreadPool.QueueUserWorkItem(delegate { try { place.Clean(); } catch (Exception) { } });
        return Start.Go;
    }

    public static void Recover(string dir) {
        var p = Iron.Product.Load();
        Process.Start(new ProcessStartInfo(Path.Combine(dir, p.Updater), "--recover --wait " + Process.GetCurrentProcess().Id + " --lang " + Lang.Effective("")) { UseShellExecute = false, WorkingDirectory = dir }).Dispose();
    }
}

// Caches are derived files. The checked boot file is compared with its SHA-256 before each use, and IronGS checks its shader
// files against its own shaders and the driver; what is left is a change of format, and then only that cache goes away.
public static class Caches {
    public const string ShaderFormat = "1";  // raise it when an engine cannot read the shader files of the one before

    public static bool Check(string root, string format = ShaderFormat) {
        string mark = Path.Combine(root, "cache", "shaders.format"), shaders = Path.Combine(root, "shaders");
        var was = File.Exists(mark) ? File.ReadAllText(mark).Trim() : "1";
        bool stale = was != format && Directory.Exists(shaders);
        if (stale) Directory.Delete(shaders, true);
        if (was != format || !File.Exists(mark)) File.WriteAllText(mark, format);
        return stale;
    }
}

[DataContract] public class ManifestFile {
    [DataMember(Name = "size")] public long Size;
    [DataMember(Name = "sha256")] public string Sha256;
}

[DataContract] public class PackageManifest {
    [DataMember(Name = "version")] public string Version;
    [DataMember(Name = "files")] public Dictionary<string, ManifestFile> Files;

    // The files of the package that are missing, changed or outside its folder; null without a manifest (a source build).
    // The engine is checked against the launcher's own catalog: it may have been made on this computer.
    public static List<string> Problems(string dir) {
        var path = Path.Combine(dir, "manifest.json");
        if (!File.Exists(path)) return null;
        var m = Json.Read<PackageManifest>(path);
        var bad = new List<string>();
        if (m.Version != Product.Version) bad.Add("version " + m.Version);
        var root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
        foreach (var kv in m.Files ?? new Dictionary<string, ManifestFile>()) {
            var f = Path.GetFullPath(Path.Combine(dir, kv.Key.Replace('/', '\\')));
            if (!f.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(f) || new FileInfo(f).Length != kv.Value.Size ||
                Disc.Sha256(f, null, CancellationToken.None) != kv.Value.Sha256) bad.Add(kv.Key);
        }
        if (m.Files == null || m.Files.Count == 0) bad.Add("no files");
        var catalog = EngineCatalog.Embedded();
        if (catalog.Count > 0)
            try { using (EngineCatalog.Verify(Path.Combine(dir, "engine"), catalog)) { } } catch (EngineIntegrityException e) { bad.Add("engine/" + e.File); }
        return bad;
    }
}
}
