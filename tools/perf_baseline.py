#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""F5.7: first performance baseline of t4native (no optimisation), one run, nothing else running.

  perf_baseline.py --iso PATH [--label perf] [--gs irongs] [--window] [--paced]
                   [--script games/tekken4/inputs/arcade_kazuya_stage1.txt] [--frames 2400]

Runs tools/run_diag.py (uncapped unless --paced) and meanwhile samples, every 0.5 s, the process CPU
time and memory of t4native (Win32 API through ctypes; on other systems those columns stay empty) and
the GPU (nvidia-smi, when present). Splits the per-frame times (frametimes.csv) into the phases of the
Arcade route and writes build/diag/<label>/perf.json. Phase ranges are guest frames of the PAL50
Arcade script (F4): selector 0-150, notice 150-300, intro video 400-800, menus 850-1280,
loading and VS 1300-1650, fight 1700-2400."""
import argparse, csv, json, os, subprocess, sys, threading, time
import t4lib as L

PHASES = {'selector': (1, 150), 'notice': (151, 300), 'intro_video': (400, 800), 'menus': (850, 1280),
          'load_vs': (1300, 1650), 'fight': (1700, 2400)}
# F7: the progressive (480p, 60 Hz) route of games/tekken4/inputs/mode_480p.txt (VU1 starts at ~1600, fight from ~1900)
ROUTES = {'pal50': ('games/tekken4/inputs/arcade_kazuya_stage1.txt', 'games/tekken4/combat.lock.json', PHASES),
          '480p': ('games/tekken4/inputs/mode_480p.txt', 'games/tekken4/mode_480p.lock.json',
                   {'menus': (1000, 1500), 'load_vs': (1600, 1850), 'fight': (1900, 2400)})}


def pct(v, p):
    if not v:
        return None
    v = sorted(v)
    return round(v[min(len(v) - 1, int(p * (len(v) - 1) + 0.5))], 3)


class WinProc:
    """CPU times and memory of a process by PID (Windows only)."""
    def __init__(self, pid):
        import ctypes
        from ctypes import wintypes
        self.k = ctypes.windll.kernel32
        self.ct, self.wt = ctypes, wintypes
        self.h = self.k.OpenProcess(0x1000 | 0x0010, False, pid)  # QUERY_LIMITED_INFORMATION | VM_READ

    def sample(self):
        ct, wt = self.ct, self.wt
        c, e, k, u = (wt.FILETIME() for _ in range(4))
        if not self.k.GetProcessTimes(self.h, ct.byref(c), ct.byref(e), ct.byref(k), ct.byref(u)):
            return None
        f = lambda t: ((t.dwHighDateTime << 32) | t.dwLowDateTime) / 1e7

        class PMC(ct.Structure):
            _fields_ = [('cb', wt.DWORD), ('PageFaultCount', wt.DWORD), ('PeakWorkingSetSize', ct.c_size_t),
                        ('WorkingSetSize', ct.c_size_t), ('QuotaPeakPagedPoolUsage', ct.c_size_t),
                        ('QuotaPagedPoolUsage', ct.c_size_t), ('QuotaPeakNonPagedPoolUsage', ct.c_size_t),
                        ('QuotaNonPagedPoolUsage', ct.c_size_t), ('PagefileUsage', ct.c_size_t),
                        ('PeakPagefileUsage', ct.c_size_t)]
        m = PMC()
        m.cb = ct.sizeof(PMC)
        ct.windll.psapi.GetProcessMemoryInfo(self.h, ct.byref(m), m.cb)
        return f(k) + f(u), m.WorkingSetSize, m.PeakWorkingSetSize, m.PagefileUsage


def find_pid(name):
    out = subprocess.run(['tasklist', '/FI', 'IMAGENAME eq %s' % name, '/FO', 'CSV', '/NH'], capture_output=True, text=True).stdout
    rows = [r.split('","') for r in out.strip().splitlines() if r.startswith('"')]
    return int(rows[0][1]) if rows else None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--iso', required=True)
    ap.add_argument('--label', default='perf')
    ap.add_argument('--gs', default='irongs', choices=('irongs', 'both', 'software'))
    ap.add_argument('--window', action='store_true')
    ap.add_argument('--fullscreen', action='store_true', help='F7.7B: borderless fullscreen window (implies --window)')
    ap.add_argument('--paced', action='store_true')
    ap.add_argument('--route', default='pal50', choices=sorted(ROUTES), help='script, reference and phase ranges')
    ap.add_argument('--script', default=None)
    ap.add_argument('--frames', type=int, default=2400)
    ap.add_argument('--expect-sim', default=None)
    a = ap.parse_args()
    global PHASES
    script, lock, PHASES = ROUTES[a.route]
    a.script = a.script or script
    a.expect_sim = a.expect_sim or lock
    L.start('perf_baseline')
    if find_pid('t4native.exe') or find_pid('ps2run.exe'):
        L.fail('another t4native/ps2run is running: a baseline needs the machine to itself')
    env = dict(os.environ, T4_PACE='1' if a.paced else '0')
    cmd = [sys.executable, L.path('tools', 'run_diag.py'), '--iso', a.iso, '--label', a.label, '--gs', a.gs, '--script', a.script,
           '--frames', str(a.frames), '--frame-every', '100']
    if a.window or a.fullscreen:
        cmd.append('--window')
    if a.fullscreen:
        cmd.append('--trace=--fullscreen')
    if a.expect_sim and a.gs != 'software':
        cmd += ['--expect-sim', a.expect_sim]
    samples, stop = [], threading.Event()

    def sampler():
        proc, t0 = None, time.time()
        while not stop.is_set():
            if proc is None:
                pid = find_pid('t4native.exe' if a.gs != 'software' else 'ps2run.exe')
                if pid and os.name == 'nt':
                    proc = WinProc(pid)
            row = {'t': round(time.time() - t0, 2)}
            if proc:
                s = proc.sample()
                if s:
                    row.update(cpu_s=s[0], ws=s[1], peak_ws=s[2], private=s[3])
            try:
                g = subprocess.run(['nvidia-smi', '--query-gpu=utilization.gpu,memory.used', '--format=csv,noheader,nounits'],
                                   capture_output=True, text=True, timeout=5).stdout.split(',')
                row.update(gpu_util=float(g[0]), gpu_mem_mib=float(g[1]))
            except (OSError, ValueError, IndexError, subprocess.TimeoutExpired):
                pass
            samples.append(row)
            stop.wait(0.5)

    th = threading.Thread(target=sampler, daemon=True)
    th.start()
    rc, _ = L.run(cmd, env=env, check=False, capture=True)
    stop.set()
    th.join()
    out = L.path('build', 'diag', a.label)
    rows = list(csv.DictReader(open(os.path.join(out, 'frametimes.csv'), encoding='utf-8')))
    phases = {}
    for name, (lo, hi) in PHASES.items():
        sel = [r for r in rows if lo <= int(r['frame']) <= hi]
        if not sel:
            continue
        ft = [float(r['frame_ms']) for r in sel]
        gs = [float(r['gs_ms']) for r in sel]
        vu = [int(r['vu1_interpreted_calls']) for r in sel]
        phases[name] = {'frames': len(sel), 'fps': round(1000 * len(ft) / sum(ft), 2), 'frame_ms_p50': pct(ft, .5),
                        'frame_ms_p95': pct(ft, .95), 'frame_ms_p99': pct(ft, .99), 'frame_ms_max': max(ft),
                        'gs_cpu_ms_mean': round(sum(gs) / len(gs), 3), 'rest_cpu_ms_mean': round((sum(ft) - sum(gs)) / len(ft), 3),
                        'vu1_interpreted_calls_per_frame': round(sum(vu) / len(vu), 1)}
        # F7: per-subsystem means (F6.6 columns) and AOT calls, when the host writes them
        mean = lambda col: round(sum(float(r[col]) for r in sel) / len(sel), 3) if sel[0].get(col) not in (None, '') else None
        for col in ('work_ms', 'iop_ms', 'spu2_ms', 'vu0_micro_ms', 'vu1_micro_ms', 'vu1_compiled_calls'):
            phases[name][col + '_mean'] = mean(col)
        # F7.6 stability: work (emulation up to the pacer's wait, the GS thread's lag included) against the budgets,
        # frame intervals against the guest period (late: > period + 1 ms; early: < period - 1 ms, a burst), latency
        if sel[0].get('work_ms') not in (None, ''):
            wk = [float(r['work_ms']) for r in sel]
            period = 20.0 if a.route == 'pal50' else 1000 / 60
            phases[name].update(work_ms_p50=pct(wk, .5), work_ms_p95=pct(wk, .95), work_ms_p99=pct(wk, .99), work_ms_p999=pct(wk, .999),
                                work_ms_max=max(wk), frame_ms_p999=pct(ft, .999),
                                work_over_ms={'%g' % b: sum(1 for w in wk if w > b) for b in (1000 / 60, 12, 8, 6)},
                                intervals_late=sum(1 for f in ft if f > period + 1), intervals_early=sum(1 for f in ft if f < period - 1))
        if sel[0].get('latency_ms') not in (None, ''):
            lat = [float(r['latency_ms']) for r in sel if float(r['latency_ms']) > 0]
            if lat:
                phases[name].update(latency_ms_p50=pct(lat, .5), latency_ms_p99=pct(lat, .99), latency_ms_max=max(lat))
    busy = [s for s in samples if 'cpu_s' in s]
    res = {'run_diag_exit': rc, 'phases': phases, 'samples': len(samples)}
    if len(busy) > 1:
        dt, dc = busy[-1]['t'] - busy[0]['t'], busy[-1]['cpu_s'] - busy[0]['cpu_s']
        res.update(process_cpu_cores_mean=round(dc / dt, 3) if dt else None,
                   process_cpu_pct_of_machine=round(100 * dc / dt / os.cpu_count(), 2) if dt else None,
                   working_set_peak_mib=round(max(s['peak_ws'] for s in busy) / 2**20, 1),
                   private_peak_mib=round(max(s['private'] for s in busy) / 2**20, 1))
    gpu = [s['gpu_util'] for s in samples if 'gpu_util' in s]
    if gpu:
        res.update(gpu_util_mean_pct=round(sum(gpu) / len(gpu), 1), gpu_util_max_pct=max(gpu),
                   gpu_mem_max_mib=max(s['gpu_mem_mib'] for s in samples if 'gpu_mem_mib' in s))
    ns = os.path.join(out, 'native_stats.json')
    if os.path.isfile(ns):
        res['native'] = json.load(open(ns, encoding='utf-8'))
    with open(os.path.join(out, 'perf.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(res, f, indent=2)
    L.log('perf: %s' % json.dumps({k: v for k, v in res.items() if k != 'native'}))
    if rc != 0:
        L.fail('run_diag failed (exit %d)' % rc)


if __name__ == '__main__':
    sys.exit(main())
