// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// F7.7B: low-impact telemetry for the physical test kit (compiled by medir.ps1 with Add-Type). Windows performance
// counters through PDH with their English names (PdhAddEnglishCounter), so they work on any Windows language. A counter
// the machine does not have is reported as unavailable, never guessed. One Sample() is one PdhCollectQueryData (a few
// microseconds of the sampler's own CPU); values are written as they come: counter, instance, value.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

public sealed class T4Telemetry : IDisposable {
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQueryW(string src, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bytes, out uint count, IntPtr items);
    [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr query);
    const uint PDH_FMT_DOUBLE = 0x200, PDH_FMT_NOCAP100 = 0x8000;
    const int PDH_MORE_DATA = unchecked((int)0x800007D2);

    readonly IntPtr query;
    readonly List<KeyValuePair<string, IntPtr>> counters = new List<KeyValuePair<string, IntPtr>>();
    readonly List<string> missing = new List<string>();
    readonly List<string> filters = new List<string>();  // per counter: only instances containing it ("path|text"), or null
    readonly StreamWriter csv;
    readonly DateTime start = DateTime.UtcNow;

    public T4Telemetry(string csvPath, string[] paths) {
        if (PdhOpenQueryW(null, IntPtr.Zero, out query) != 0) throw new Exception("PdhOpenQuery failed");
        foreach (string entry in paths) {
            int bar = entry.IndexOf('|');
            string p = bar < 0 ? entry : entry.Substring(0, bar);
            IntPtr c;
            if (PdhAddEnglishCounterW(query, p, IntPtr.Zero, out c) == 0) {
                counters.Add(new KeyValuePair<string, IntPtr>(p, c));
                filters.Add(bar < 0 ? null : entry.Substring(bar + 1));
            } else missing.Add(p);
        }
        csv = new StreamWriter(csvPath, false, new UTF8Encoding(false));
        csv.WriteLine("t_s,counter,instance,value");
        PdhCollectQueryData(query);  // the first collection is the base of the rate counters
    }

    public string[] Available { get { var r = new List<string>(); foreach (var kv in counters) r.Add(kv.Key); return r.ToArray(); } }
    public string[] Missing { get { return missing.ToArray(); } }

    public void Sample() {
        if (PdhCollectQueryData(query) != 0) return;
        string t = (DateTime.UtcNow - start).TotalSeconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        for (int k = 0; k < counters.Count; ++k) {
            var kv = counters[k];
            string filter = filters[k];
            uint bytes = 0, count;
            if (PdhGetFormattedCounterArrayW(kv.Value, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref bytes, out count, IntPtr.Zero) != PDH_MORE_DATA) continue;
            IntPtr buf = Marshal.AllocHGlobal((int)bytes);
            try {
                if (PdhGetFormattedCounterArrayW(kv.Value, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref bytes, out count, buf) != 0) continue;
                // PDH_FMT_COUNTERVALUE_ITEM_W: name pointer, then PDH_FMT_COUNTERVALUE (status, 8-byte aligned union)
                int size = 24;
                for (int i = 0; i < count; ++i) {
                    IntPtr item = IntPtr.Add(buf, i * size);
                    string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)) ?? "";
                    if (Marshal.ReadInt32(item, 8) != 0) continue;  // status: no valid data for this instance
                    if (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    double v = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16));
                    csv.WriteLine(t + "," + kv.Key.Replace(',', ';') + "," + name.Replace(',', ';') + "," +
                                  v.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                }
            } finally {
                Marshal.FreeHGlobal(buf);
            }
        }
    }

    public void Dispose() {
        csv.Dispose();
        PdhCloseQuery(query);
    }
}
