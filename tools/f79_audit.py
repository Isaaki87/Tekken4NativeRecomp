#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""F7.9: audit of the Ally X kit results (kits/ally/medir.ps1 -> results_<label>.zip), per profile and route.

For the fight frames only (same guest frames in every run) it prints, averaged over the rounds and per round:
fps, frame/work percentiles (P50/P95/P99/P99.9/max), the emulation thread's exclusive times per frame (VU1 micro,
VU0 micro, IOP, SPU2 and the remainder = EE + VIF + DMA + GIF hand-off, which the kit does not split further), the GS
thread time, GPU time, lag, and the telemetry (effective CPU clock, per-core performance, GPU 3D, temperature,
battery discharge). Nothing is invented: a value the kit did not record is printed as '-'. The simulation check is
kit_report.py's (frames and EE cycles against the Vulkan references).

  f79_audit.py [--json OUT] [--csv OUT] ZIP [ZIP ...]"""
import argparse, csv, io, json, os, statistics, sys, zipfile
import t4lib as L
from kit_report import ROUTES, route_of, pct

SUB = ('vu1_micro_ms', 'vu0_micro_ms', 'iop_ms', 'spu2_ms')


def fnum(v):
    try:
        return float(v)
    except (TypeError, ValueError):
        return None


def telemetry(rows, t0, t1):
    """Means over the samples inside [t0, t1] s of the run (None if absent). rows: (t, counter, instance, value)."""
    acc = {}
    for t, c, inst, v in rows:
        if t is None or v is None or not (t0 <= t <= t1):
            continue
        c = c.lower()
        key = None
        if c.endswith('processor information(_total)\\% processor performance'):
            key = 'cpu_perf_pct'
        elif c.endswith('processor information(_total)\\processor frequency'):
            key = 'cpu_nominal_mhz'
        elif c.endswith('processor information(_total)\\% processor utility'):
            key = 'cpu_utility_pct'
        elif c.endswith('processor information(*)\\% processor performance') and inst and '_total' not in inst.lower():
            acc.setdefault('_core', {}).setdefault(t, []).append(v)
            continue
        elif 'gpu engine' in c and inst and 'engtype_3d' in inst.lower():
            acc.setdefault('_gpu', {}).setdefault(t, []).append(v)
            continue
        elif 'thermal zone' in c:
            acc.setdefault('_temp', {}).setdefault(t, []).append(v)
            continue
        if key:
            acc.setdefault(key, []).append(v)
    out = {k: round(statistics.mean(v), 1) for k, v in acc.items() if not k.startswith('_') and v}
    if '_core' in acc:  # busiest logical processor per sample, then mean: the emulation thread's core
        out['core_perf_max_pct'] = round(statistics.mean(max(v) for v in acc['_core'].values()), 1)
    if '_gpu' in acc:  # sum of 3D engine utilisation per sample
        out['gpu3d_pct'] = round(statistics.mean(min(100.0, sum(v)) for v in acc['_gpu'].values()), 1)
    if '_temp' in acc:  # thermal zones report tenths of kelvin
        out['temp_c_max'] = round(max(max(v) for v in acc['_temp'].values()) / 10 - 273.15, 1)
    if 'cpu_perf_pct' in out and 'cpu_nominal_mhz' in out:
        out['cpu_eff_mhz'] = round(out['cpu_perf_pct'] / 100 * out['cpu_nominal_mhz'])
    if 'core_perf_max_pct' in out and 'cpu_nominal_mhz' in out:
        out['core_max_eff_mhz'] = round(out['core_perf_max_pct'] / 100 * out['cpu_nominal_mhz'])
    return out


def run(zf, base, route):
    g = lambda n: zf.read(base + n).decode('utf-8-sig', 'replace')
    lo, hi = ROUTES[route][1]
    rows = [r for r in csv.DictReader(io.StringIO(g('frametimes.csv'))) if lo < int(r['frame']) <= hi]
    ns = json.loads(g('native_stats.json'))
    r = {'frames': len(rows)}
    frame = [fnum(x['frame_ms']) for x in rows]
    work = [fnum(x['work_ms']) for x in rows]
    r['fps'] = round(1000 * len(frame) / sum(frame), 2)
    for name, v in (('frame', frame), ('work', work)):
        r[name] = {p: pct(v, q) for p, q in (('p50', .5), ('p95', .95), ('p99', .99), ('p999', .999))}
        r[name]['max'] = round(max(v), 2)
    mean = lambda k: round(statistics.mean(fnum(x[k]) or 0 for x in rows), 2) if rows and k in rows[0] else None
    for k in SUB + ('gs_ms', 'gpu_ms', 'lag_ms', 'gs_wait_ms'):
        r[k] = mean(k)
    r['work_ms_mean'] = round(statistics.mean(work), 2)
    r['rest_ms'] = round(r['work_ms_mean'] - sum(r[k] or 0 for k in SUB), 2)  # EE + VIF + DMA + GIF hand-off
    r['over_16_67'] = sum(1 for w in work if w > 1000 / 60)
    r['audio_underruns'] = ns.get('audio_underruns')
    r['pace_drift_ms'] = ns.get('pace_drift_ms')
    # telemetry window: the fight is the last (hi-lo)/total of the run's wall time
    tel = []
    try:
        for t in csv.DictReader(io.StringIO(g('telemetry.csv'))):
            tel.append((fnum(t['t_s']), t['counter'], t['instance'], fnum(t['value'])))
    except KeyError:
        pass
    wall = fnum(ns.get('wall_s')) or 0
    frames = ns.get('frames') or hi
    t0 = wall * lo / frames if wall else 0
    r['telemetry'] = telemetry(tel, t0, wall + 5) if tel else {}
    try:
        tj = json.loads(g('telemetry.json'))
        bat = [b for b in tj.get('battery', []) if b.get('t_s', 0) >= t0]
        if bat and any(b.get('discharging') for b in bat):
            r['telemetry']['battery_discharge_w'] = round(statistics.mean(b['discharge_mw'] for b in bat) / 1000, 2)
        r['telemetry']['online'] = any(b.get('online') for b in tj.get('battery', []))
    except (KeyError, ValueError):
        pass
    return r


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--json', metavar='OUT.json', help='write the rows as JSON to OUT.json (a new file, never a .zip)')
    ap.add_argument('--csv', metavar='OUT.csv', help='write the rows as CSV to OUT.csv (a new file, never a .zip)')
    ap.add_argument('zips', nargs='+')
    a = ap.parse_args()
    # F7 close: an output path must never be an input or a ZIP (`--json results.zip` once overwrote a result ZIP)
    for out in (a.json, a.csv):
        if out and (out.lower().endswith('.zip') or any(os.path.abspath(out) == os.path.abspath(z) for z in a.zips)):
            sys.exit('refusing to write %s: an output must not be a ZIP or an input' % out)
    out = {}
    for z in a.zips:
        zf = zipfile.ZipFile(z)
        names = zf.namelist()
        label = names[0].split('/')[0]
        sysj = json.loads(zf.read(label + '/system.json').decode('utf-8-sig'))
        prof = out.setdefault(label, {'system': sysj.get('medido', {}), 'runs': {}})
        for d in sorted({n.rsplit('/', 2)[1] for n in names if n.count('/') == 2}):
            route, rnd = route_of(d)
            if route and label + '/' + d + '/frametimes.csv' in names:
                prof['runs'][d] = dict(route=route, round=rnd, **run(zf, label + '/' + d + '/', route))
    rows = []
    for label, p in out.items():
        m = p['system']
        print('== %s | scheme %s | battery %s %s%% | %s' % (label, m.get('power_scheme'), m.get('on_battery'),
                                                       m.get('battery_pct'), m.get('displays')))
        for route in ROUTES:
            rs = [r for r in p['runs'].values() if r['route'] == route]
            if not rs:
                continue
            avg = lambda f: round(statistics.mean(f(r) for r in rs if f(r) is not None), 2) if any(f(r) is not None for r in rs) else None
            t = lambda k: (lambda r: r['telemetry'].get(k))
            row = dict(profile=label, route=route, rounds=len(rs), fps=avg(lambda r: r['fps']),
                       fps_rounds=[r['fps'] for r in sorted(rs, key=lambda r: r['round'])],
                       work_p50=avg(lambda r: r['work']['p50']), work_p95=avg(lambda r: r['work']['p95']),
                       work_p99=avg(lambda r: r['work']['p99']), work_p999=avg(lambda r: r['work']['p999']),
                       work_max=max(r['work']['max'] for r in rs), work_mean=avg(lambda r: r['work_ms_mean']),
                       vu1=avg(lambda r: r['vu1_micro_ms']), vu0=avg(lambda r: r['vu0_micro_ms']),
                       iop=avg(lambda r: r['iop_ms']), spu2=avg(lambda r: r['spu2_ms']), rest=avg(lambda r: r['rest_ms']),
                       gs=avg(lambda r: r['gs_ms']), gpu=avg(lambda r: r['gpu_ms']), lag=avg(lambda r: r['lag_ms']),
                       over=avg(lambda r: r['over_16_67']), underruns=sum(r['audio_underruns'] or 0 for r in rs),
                       cpu_mhz=avg(t('cpu_eff_mhz')), core_mhz=avg(t('core_max_eff_mhz')),
                       core_perf=avg(t('core_perf_max_pct')), util=avg(t('cpu_utility_pct')),
                       gpu3d=avg(t('gpu3d_pct')), temp=avg(t('temp_c_max')), bat_w=avg(t('battery_discharge_w')))
            rows.append(row)
            print('  %-11s n=%d fps %6.2f %s | work mean %.2f P50/P95/P99/P99.9/max %s/%s/%s/%s/%s | >16.67 %s'
                  % (route, row['rounds'], row['fps'], row['fps_rounds'], row['work_mean'], row['work_p50'],
                     row['work_p95'], row['work_p99'], row['work_p999'], row['work_max'], row['over']))
            print('              emu: VU1 %s VU0 %s IOP %s SPU2 %s rest(EE+VIF+DMA) %s | GS thr %s GPU %s lag %s | '
                  'cpu %s MHz core-max %s MHz (%s %%) util %s gpu3d %s T %s C bat %s W | underruns %s'
                  % (row['vu1'], row['vu0'], row['iop'], row['spu2'], row['rest'], row['gs'], row['gpu'], row['lag'],
                     row['cpu_mhz'], row['core_mhz'], row['core_perf'], row['util'], row['gpu3d'], row['temp'],
                     row['bat_w'], row['underruns']))
    if a.json:
        with open(a.json, 'w', encoding='utf-8', newline='\n') as f:
            json.dump(out, f, indent=1)
    if a.csv:
        with open(a.csv, 'w', encoding='utf-8', newline='') as f:
            w = csv.DictWriter(f, fieldnames=list(rows[0]))
            w.writeheader()
            w.writerows(rows)


if __name__ == '__main__':
    main()
