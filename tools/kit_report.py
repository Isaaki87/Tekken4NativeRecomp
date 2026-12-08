#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""F7.7/F7.7B: read the results of the physical test kit (kits/ally/medir.ps1): one or more results_<label>.zip or
results/<label> folders. Checks the simulation (frames and EE cycles exactly as in the Vulkan references) and prints,
for the fight only (the same guest frames in every run), the frame and work percentiles, pacing, the waits of the two
threads (they run concurrently: never added up), audio, and the telemetry the machine reported. The label is what the
user typed; everything else is measured.

  kit_report.py [--json OUT] PATH [PATH ...]"""
import csv, io, json, os, re, sys, zipfile
import t4lib as L

# route: (reference lock, fight frames, guest period ms)
ROUTES = {'480p_max': ('mode_480p', (1900, 2400), 1000 / 60), '480p_libre': ('mode_480p', (1900, 2400), 1000 / 60),
          '480p_ritmo': ('mode_480p', (1900, 2400), 1000 / 60), '480p_hilo': ('mode_480p', (1900, 2400), 1000 / 60),
          'pal50_ritmo': ('combat', (1700, 2400), 20.0),
          # F7.9: the same routes run by the kit's reference build (t4native_base.exe) in the same session
          '480p_max_base': ('mode_480p', (1900, 2400), 1000 / 60), '480p_ritmo_base': ('mode_480p', (1900, 2400), 1000 / 60)}
# F9.1 (medir.ps1 -Pulso): one switch per run on the 480p route at 60 Hz, and the sampled run
ROUTES.update({n: ('mode_480p', (1900, 2400), 1000 / 60) for n in ('480p_juego', '480p_mudo', '480p_sindrc', '480p_vsync', '480p_perfil')})
# F9.2 (medir.ps1 -Tridente): the same engine with VU1 on its own thread (T4_VU_THREAD=1)
ROUTES.update({n: ('mode_480p', (1900, 2400), 1000 / 60) for n in ('480p_juego_vu', '480p_max_vu')})
# F9.3 (medir.ps1 -Compas): Tridente with the GS wake-on-events, high-resolution pacer and late input read
ROUTES['480p_juego_compas'] = ('mode_480p', (1900, 2400), 1000 / 60)
# F10 (medir.ps1 -Nucleo): the final Compás + IronGS's palette decode memo
ROUTES['480p_juego_nucleo'] = ('mode_480p', (1900, 2400), 1000 / 60)
# F11 (medir.ps1 -Panoramico): the four video modes; 16:9 runs draw a wider 3D view, so their EE cycle count is not the
# reference's by design (game logic equivalence is certified in the lab: docs/DECISIONES_TECNICAS.md D-F11-3)
ROUTES.update({'60_43': ('mode_480p', (1900, 2400), 1000 / 60), '60_169': ('mode_480p', (1900, 2400), 1000 / 60),
               '50_43': ('combat', (1700, 2400), 20.0), '50_169': ('combat', (1700, 2400), 20.0)})
WIDE_ROUTES = {'60_169', '50_169'}
BS = chr(92)


def route_of(name):
    """'480p_ritmo_r2' -> ('480p_ritmo', 2); '480p_ritmo' -> ('480p_ritmo', 1); None if not a run."""
    m = re.match(r'^(.*?)(?:_r(\d+))?$', name)
    return (m.group(1), int(m.group(2) or 1)) if m and m.group(1) in ROUTES else (None, None)


def pct(v, p):
    v = sorted(v)
    return round(v[min(len(v) - 1, int(p * (len(v) - 1) + 0.5))], 2) if v else None


def runs(path):
    """{(label, run dir or None): {file: text}} for every run under path (a zip or a folder)."""
    groups = {}
    if zipfile.is_zipfile(path):
        zf = zipfile.ZipFile(path)
        for n in zf.namelist():
            parts = n.replace(BS, '/').split('/')
            if len(parts) >= 3 and route_of(parts[-2])[0]:
                groups.setdefault((parts[-3], parts[-2]), {})[parts[-1]] = zf.read(n).decode('utf-8-sig', 'replace')
            elif parts[-1] == 'system.json':
                groups.setdefault((parts[-2], None), {})['system.json'] = zf.read(n).decode('utf-8-sig', 'replace')
        return groups
    label = os.path.basename(os.path.normpath(path))
    for name in os.listdir(path):
        d = os.path.join(path, name)
        if name == 'system.json':
            groups[(label, None)] = {'system.json': open(d, encoding='utf-8-sig').read()}
        elif os.path.isdir(d) and route_of(name)[0]:
            groups[(label, name)] = {f: open(os.path.join(d, f), encoding='utf-8-sig', errors='replace').read() for f in os.listdir(d)}
    return groups


def telemetry(text, t_range=None):
    """Means of the telemetry samples (the whole run: the sampler does not know guest frames)."""
    acc = {}
    for r in csv.DictReader(io.StringIO(text or '')):
        c, inst, v = r['counter'], r['instance'], float(r['value'])
        if c.endswith('Processor Information(*)\\% Processor Performance'):
            acc.setdefault('cpu_core_perf_max_pct', {}).setdefault(r['t_s'], []).append(v)
            continue
        key = {'\\Processor Information(_Total)\\% Processor Performance': 'cpu_perf_pct',
               '\\Processor Information(_Total)\\Processor Frequency': 'cpu_nominal_mhz',
               '\\Processor Information(_Total)\\% Processor Utility': 'cpu_utility_pct',
               '\\Process(*)\\% Processor Time': 'process_cpu_pct',
               '\\GPU Engine(*)\\Utilization Percentage': 'gpu_3d_pct',
               '\\GPU Adapter Memory(*)\\Shared Usage': 'gpu_shared_mb',
               '\\GPU Adapter Memory(*)\\Dedicated Usage': 'gpu_dedicated_mb',
               '\\Thermal Zone Information(*)\\High Precision Temperature': 'temp_c_max',
               '\\Power Meter(*)\\Power': 'power_meter_mw', '\\Energy Meter(*)\\Power': 'energy_meter_mw'}.get(c)
        if key is None:
            continue
        if key == 'gpu_3d_pct' and 'engtype_3D' not in inst:
            continue
        if key in ('gpu_shared_mb', 'gpu_dedicated_mb'):
            v /= 1 << 20
        if key == 'temp_c_max':
            v = v / 10 - 273.15  # tenths of a kelvin
        acc.setdefault(key, {}).setdefault(r['t_s'], []).append(v)
    out = {}
    for key, by_t in acc.items():
        per_t = [max(v) if key in ('cpu_core_perf_max_pct', 'temp_c_max', 'gpu_shared_mb', 'gpu_dedicated_mb') else sum(v)
                 for v in by_t.values()]
        out[key] = round(sum(per_t) / len(per_t), 1)
    if 'cpu_perf_pct' in out and 'cpu_nominal_mhz' in out:
        out['cpu_effective_mhz'] = round(out['cpu_nominal_mhz'] * out['cpu_perf_pct'] / 100)  # Windows' own estimate
    return out


def analyse(name, files):
    route, rnd = route_of(name)
    ref_name, (lo, hi), period = ROUTES[route]
    ref = L.load_json('games/tekken4/vulkan/%s.lock.json' % ref_name)
    log = files.get('stdout.log', '') + files.get('stderr.log', '')
    m = re.search(r'stopped after (\d+) frames, (\d+) cycles', log)
    frames, cycles = (int(m.group(1)), int(m.group(2))) if m else (None, None)
    sim = 'MATCH' if (frames, cycles) == (ref['frames'], ref['ee_cycles']) else 'MISMATCH (%s frames, %s cycles)' % (frames, cycles)
    if route in WIDE_ROUTES:
        sim = 'n/a 16:9 (%s frames, %s cycles; logic certified in the lab)' % (frames, cycles)
    ns = json.loads(files['native_stats.json']) if 'native_stats.json' in files else {}
    rows = [r for r in csv.DictReader(io.StringIO(files.get('frametimes.csv', ''))) if lo <= int(r['frame']) <= hi]
    col = lambda k: [float(r[k]) for r in rows if r.get(k) not in (None, '')]
    ft, wk = col('frame_ms'), col('work_ms')
    res = {'route': route, 'round': rnd, 'sim': sim, 'fight_frames': len(ft), 'exit': files.get('exit.txt', '').strip(),
           'display': files.get('display.txt', '').strip() or None,  # F11
           'fps': round(1000 * len(ft) / sum(ft), 2) if ft else None,
           'frame_ms': {p: pct(ft, q) for p, q in (('p50', .5), ('p95', .95), ('p99', .99), ('p999', .999), ('max', 1))},
           'work_ms': {p: pct(wk, q) for p, q in (('p50', .5), ('p95', .95), ('p99', .99), ('p999', .999), ('max', 1))},
           'over_budget': sum(1 for w in wk if w > period), 'late_intervals': sum(1 for f in ft if f > period + 1),
           'pace_late': ns.get('pace_frames_late'), 'pace_drift_ms': ns.get('pace_drift_ms'),
           'audio': {k: ns.get(k) for k in ('audio_underruns', 'audio_frames_dropped', 'audio_ratio_mean', 'audio_ratio_min', 'audio_ratio_max')},
           'present_path': ns.get('irongs_present_path'), 'presents_not_shown': ns.get('irongs_presents_not_shown'),
           'present_thread': ns.get('irongs_present_thread'),
           # whole run, ms per frame: the GS thread's presentation waits by call, the presentation thread's wait for the display
           'gs_waits_ms_per_frame': {k: round(ns[n] / frames, 3) for k, n in (
               ('fence', 'irongs_gs_fence_wait_ms_total'), ('acquire', 'irongs_gs_acquire_wait_ms_total'),
               ('submit', 'irongs_gs_submit_ms_total'), ('present', 'irongs_gs_queue_present_ms_total'),
               ('presenter_display', 'irongs_presenter_display_wait_ms_total'), ('lag', 'gs_lag_wait_ms_total'))
               if n in ns and frames}}
    mean = lambda v: round(sum(v) / len(v), 2) if v else None
    # Per fight frame (F7.7B columns; older kits lack them): the emulation thread's wait for the GS thread (lag), the GS
    # thread's own time (gs) and, inside it, its waits in the presentation (gs_wait); the GPU's busy time (gpu).
    res['per_frame_ms'] = {'lag': mean(col('lag_ms')), 'gs': mean(col('gs_ms')), 'gs_wait': mean(col('gs_wait_ms')), 'gpu': mean(col('gpu_ms'))}
    res['telemetry'] = telemetry(files.get('telemetry.csv'))
    tj = json.loads(files['telemetry.json']) if 'telemetry.json' in files else {}
    bat = [b.get('discharge_mw') for b in tj.get('battery') or [] if b.get('discharging') and b.get('discharge_mw')]
    if bat:
        res['telemetry']['battery_discharge_w'] = round(sum(bat) / len(bat) / 1000, 1)  # the whole machine, on battery only
    res['telemetry_missing'] = tj.get('counters_missing')
    return res


def main():
    args = sys.argv[1:]
    out_json = None
    if args[:1] == ['--json']:
        out_json, args = args[1], args[2:]
    if not args:
        print(__doc__)
        return 2
    bad, report = 0, {}
    for path in args:
        for (label, name), files in sorted(runs(path).items(), key=lambda kv: (kv[0][0], kv[0][1] or '')):
            entry = report.setdefault(label, {'runs': {}})
            if name is None:
                s = json.loads(files['system.json'])
                entry['system'] = s
                m = s.get('medido', s)  # F7.7 kits: flat
                print('== %s (label typed by the user) | measured: %s | %s | %s GB | battery %s (%s %%) | scheme %s | %s | display %s' % (
                      label, m.get('cpu'), '; '.join(m.get('gpu') or []), m.get('ram_gb'), m.get('on_battery'), m.get('battery_pct'),
                      m.get('power_scheme'), '; '.join(m.get('displays') or []), s.get('pantalla', 'window (F7.7 kit)')))
                continue
            r = analyse(name, files)
            entry['runs'][name] = r
            if r['sim'] != 'MATCH':
                bad += 1
            f, w, pf, t = r['frame_ms'], r['work_ms'], r['per_frame_ms'], r['telemetry']
            print('   %-15s sim %s | fight %s fps | frame P50/P95/P99/P99.9/max %s/%s/%s/%s/%s | work P50/P99/P99.9/max %s/%s/%s/%s | '
                  '> budget %d/%d, late %d | lag %s gs %s gs_wait %s gpu %s ms/frame | pace late %s | audio underruns %s ratio %s | '
                  'cpu %s MHz (eff.) util %s%% proc %s%% gpu3d %s%% temp %s C bat %s W | %s' %
                  (name, r['sim'], r['fps'], f['p50'], f['p95'], f['p99'], f['p999'], f['max'], w['p50'], w['p99'], w['p999'], w['max'],
                   r['over_budget'], r['fight_frames'], r['late_intervals'], pf['lag'], pf['gs'], pf['gs_wait'], pf['gpu'], r['pace_late'],
                   r['audio']['audio_underruns'], r['audio']['audio_ratio_mean'], t.get('cpu_effective_mhz'), t.get('cpu_utility_pct'),
                   t.get('process_cpu_pct'), t.get('gpu_3d_pct'), t.get('temp_c_max'), t.get('battery_discharge_w'), r['exit']))
            print('   %-15s whole run, ms/frame: %s | present thread %s, presentations not shown %s' %
                  ('', r['gs_waits_ms_per_frame'], r['present_thread'], r['presents_not_shown']))
    if out_json:
        with open(out_json, 'w', encoding='utf-8', newline='\n') as fh:
            json.dump(report, fh, indent=1)
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main())
