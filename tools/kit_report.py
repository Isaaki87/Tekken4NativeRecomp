#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""F7.7: read the results of the physical test kit (kits/ally/medir.ps1): one or more results_<label>.zip or
results/<label> folders. Checks the simulation (frames and EE cycles exactly as in the Vulkan references) and
prints the fight timings, pacing and audio of every run.

  kit_report.py PATH [PATH ...]"""
import csv, io, json, os, re, sys, zipfile
import t4lib as L

ROUTES = {'480p_libre': ('mode_480p', (1900, 2400), 1000 / 60), '480p_ritmo': ('mode_480p', (1900, 2400), 1000 / 60),
          'pal50_ritmo': ('combat', (1700, 2400), 20.0)}


def pct(v, p):
    v = sorted(v)
    return round(v[min(len(v) - 1, int(p * (len(v) - 1) + 0.5))], 2) if v else None


def runs(path):
    """(label, run name, {file: text}) for every run under path."""
    if zipfile.is_zipfile(path):
        zf = zipfile.ZipFile(path)
        groups = {}
        for n in zf.namelist():
            parts = n.replace('\\', '/').split('/')
            if len(parts) >= 3 and parts[-2] in ROUTES:
                groups.setdefault((parts[-3], parts[-2]), {})[parts[-1]] = zf.read(n).decode('utf-8', 'replace')
            elif parts[-1] == 'system.json':
                groups.setdefault((parts[-2], None), {})['system.json'] = zf.read(n).decode('utf-8-sig', 'replace')
        return groups
    groups = {}
    label = os.path.basename(os.path.normpath(path))
    for name in os.listdir(path):
        d = os.path.join(path, name)
        if name == 'system.json':
            groups[(label, None)] = {'system.json': open(d, encoding='utf-8-sig').read()}
        elif os.path.isdir(d) and name in ROUTES:
            groups[(label, name)] = {f: open(os.path.join(d, f), encoding='utf-8', errors='replace').read() for f in os.listdir(d)}
    return groups


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    bad = 0
    for path in sys.argv[1:]:
        for (label, name), files in sorted(runs(path).items(), key=lambda kv: (kv[0][0], kv[0][1] or '')):
            if name is None:
                s = json.loads(files['system.json'])
                print('== %s: %s | %s | %s GB | battery %s (%s %%) | %s' % (label, s.get('cpu'), '; '.join(s.get('gpu') or []), s.get('ram_gb'),
                      s.get('on_battery'), s.get('battery_pct'), s.get('power_scheme')))
                continue
            ref_name, (lo, hi), period = ROUTES[name]
            ref = L.load_json('games/tekken4/vulkan/%s.lock.json' % ref_name)
            log = files.get('stdout.log', '') + files.get('stderr.log', '')
            m = re.search(r'stopped after (\d+) frames, (\d+) cycles', log)
            frames, cycles = (int(m.group(1)), int(m.group(2))) if m else (None, None)
            sim = 'MATCH' if (frames, cycles) == (ref['frames'], ref['ee_cycles']) else 'MISMATCH (%s frames, %s cycles)' % (frames, cycles)
            if sim != 'MATCH':
                bad += 1
            ns = json.loads(files['native_stats.json']) if 'native_stats.json' in files else {}
            rows = [r for r in csv.DictReader(io.StringIO(files.get('frametimes.csv', ''))) if lo <= int(r['frame']) <= hi]
            ft = [float(r['frame_ms']) for r in rows]
            wk = [float(r['work_ms']) for r in rows]
            fps = round(1000 * len(ft) / sum(ft), 2) if ft else None
            print('   %-12s sim %s | fight %s fps, work P50/P95/P99 %s/%s/%s ms, > budget %d of %d, late intervals %d | GS %s ms | '
                  'pace late %s, drift %s ms | audio underruns %s, drops %s, ratio %s | %s' %
                  (name, sim, fps, pct(wk, .5), pct(wk, .95), pct(wk, .99), sum(1 for w in wk if w > period), len(wk),
                   sum(1 for f in ft if f > period + 1), round(sum(float(r['gs_ms']) for r in rows) / len(rows), 2) if rows else None,
                   ns.get('pace_frames_late'), ns.get('pace_drift_ms'), ns.get('audio_underruns'), ns.get('audio_frames_dropped'),
                   ns.get('audio_ratio_mean'), files.get('exit.txt', '').strip()))
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main())
