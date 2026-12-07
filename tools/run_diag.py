#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Controlled diagnostic run of build/runtime/ps2run from the ELF entry point.

  run_diag.py --iso PATH [--frames N] [--label NAME] [--syscalls] [--interp-range LO,HI]
              [--frame-every N] [--keep-frames] [--vu-record] [--timeout S]

Writes build/diag/<label>/summary.json (ignored by Git): guest frames and EE cycles, cycles per
frame and the implied refresh rate, syscall histogram, GS/DMA/VIF/GIF counters, every fault class
the runtime reports (unhandled syscalls, unmapped accesses, unknown IOP instructions, unimplemented
IPU commands, missing code), translation misses, and the SHA-256 of each dumped frame. Frame
images are game output: they stay in build/ and are deleted unless --keep-frames.
The full console output goes to logs/run_diag-<ts>.log. The ISO is read in place."""
import argparse, collections, hashlib, json, os, re, shutil, subprocess, sys, time
import t4lib as L

EE_HZ = 294912000
FAULTS = {
    'unhandled_syscall': re.compile(r'unhandled syscall'),
    'unmapped_access': re.compile(r'^\[mem\] .* at unmapped'),
    'iop_unknown_instruction': re.compile(r'^\[iop\] unknown instruction'),
    'ipu_unimplemented': re.compile(r'^\[ipu\] command .* not implemented'),
    'vu1_cmsar1_unimplemented': re.compile(r'CMSAR1 \(not implemented\)'),
    'missing_code': re.compile(r'missing code'),
    'iop_fault': re.compile(r'^\[iop\] fault|bad HLE id'),
    'vif_unknown_command': re.compile(r'^\[vif\d\] unknown command'),  # F4: garbage reaching VIF (ch9 TTE bug)
    'ipu_bad_code': re.compile(r'^\[ipu\] bad code in command'),  # F4: IPU VLC/termination error (ECD); IDEC fixed by patch 0002
}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--iso', required=True)
    ap.add_argument('--frames', type=int, default=600)
    ap.add_argument('--label', default='run')
    ap.add_argument('--syscalls', action='store_true', help='trace every EE syscall')
    ap.add_argument('--interp-range', default=None, help='hex lo,hi: run EE code there in the interpreter')
    ap.add_argument('--frame-every', type=int, default=100)
    ap.add_argument('--keep-frames', action='store_true')
    ap.add_argument('--vu-record', action='store_true', help='record VU microprograms (PS2_VU_RECORD)')
    ap.add_argument('--timeout', type=int, default=1800)
    ap.add_argument('--expect', default=None, help='lock JSON to compare with (frames, cycles, frame hashes, no faults)')
    ap.add_argument('--write-lock', default=None, help='write this run as the reference lock')
    # F4: deterministic input and snapshots (passed through to ps2run unchanged).
    ap.add_argument('--press', action='append', default=[], help='frame:button[+button][:frames] (repeatable)')
    ap.add_argument('--axis', action='append', default=[], help='ps2run --axis spec (repeatable)')
    ap.add_argument('--script', default=None, help='input script: one "--press SPEC" / "--axis SPEC" per line, # comments')
    ap.add_argument('--save-state', default=None, help='frame:file (file relative to build/diag/<label>)')
    ap.add_argument('--load-state', default=None, help='snapshot file; frames, presses and save-state count on from it')
    ap.add_argument('--png', action='store_true', help='also write PNG copies of the dumped frames (for inspection)')
    ap.add_argument('--trace', action='append', default=[], help='extra ps2run trace flag, e.g. --trace=--trace-threads')
    # F5: GS backend. software = build/runtime/ps2run (F3/F4 references); irongs/both = build/runtime/t4native
    # (headless unless --window). With irongs the frame hashes are IronGS pictures (Vulkan references).
    ap.add_argument('--gs', choices=('software', 'irongs', 'both'), default='software')
    ap.add_argument('--window', action='store_true', help='t4native: open the window (default headless)')
    ap.add_argument('--expect-sim', default=None, help='lock JSON to compare everything but the frame hashes with '
                    '(an IronGS run against a software reference: same frames, EE cycles, faults, misses)')
    ap.add_argument('--write-vk-lock', default=None, help='IronGS reference: simulation (exact) + 32x32 frame thumbnails')
    ap.add_argument('--expect-vk', default=None, help='IronGS reference to compare with: simulation exactly, thumbnails '
                    'within the VK_* limits (IronGS pictures are not bit-repeatable, docs/DECISIONES_TECNICAS.md D-F5-5)')
    a = ap.parse_args()
    L.start('run_diag')
    exe = L.path('build', 'runtime', ('ps2run' if a.gs == 'software' else 't4native') + ('.exe' if os.name == 'nt' else ''))
    if a.gs != 'software' and os.environ.get('T4_DIAG_ENGINE'):
        exe = os.path.abspath(os.environ['T4_DIAG_ENGINE'])  # F8: A/B against another engine build (e.g. a kit's)
        L.log('engine override: %s' % exe)
    elf = L.path(L.load_json('games/tekken4/iso.lock.json')['boot_elf']['extract_to'])
    for p in (exe, elf, a.iso):
        if not os.path.isfile(p):
            L.fail('missing %s' % p)
    out = L.path('build', 'diag', a.label)
    if os.path.isdir(out):
        shutil.rmtree(out)
    frames = os.path.join(out, 'frames')
    os.makedirs(frames)
    cmd = [exe, elf, '--disc', a.iso, '--frames', str(a.frames), '--misses', os.path.join(out, 'misses.txt'),
           '--memcard', os.path.join(out, 'card.ps2'), '--frame-every', str(a.frame_every)]
    if a.gs != 'irongs':  # the software GS's own dumps (with irongs the software rasteriser is off)
        cmd += ['--frames-dir', frames]
    irongs_frames = frames if a.gs == 'irongs' else os.path.join(out, 'frames_irongs')
    if a.gs != 'software':
        cmd.append('--window')
        if a.gs == 'both':
            os.makedirs(irongs_frames)
    if a.syscalls:
        cmd.append('--trace-syscalls')
    presses, axes = list(a.press), list(a.axis)
    if a.script:
        for line in open(L.path(a.script), encoding='utf-8'):
            line = line.split('#', 1)[0].split()
            if len(line) == 2 and line[0] in ('--press', '--axis'):
                (presses if line[0] == '--press' else axes).append(line[1])
            elif line:
                L.fail('bad script line: %s' % line)
    for p in presses:
        cmd += ['--press', p]
    for p in axes:
        cmd += ['--axis', p]
    if a.save_state:
        fr, fn = a.save_state.split(':', 1)
        cmd += ['--save-state', '%s:%s' % (fr, os.path.join(out, fn))]
    if a.load_state:
        cmd += ['--load-state', a.load_state if os.path.isabs(a.load_state) else L.path(a.load_state)]
    cmd += a.trace
    env = dict(os.environ)
    if a.gs != 'software':
        env.update(T4_GS=a.gs, T4_FRAMES_DIR=irongs_frames, T4_STATS=os.path.join(out, 'native_stats.json'),
                   T4_FRAMETIMES=os.path.join(out, 'frametimes.csv'))
        env['T4_HEADLESS'] = '0' if a.window else '1'
        # F6.5/F6.1: a reference run never reads the user's t4native.ini nor answers the video-mode selector itself.
        env['T4_CONFIG'] = 'none'
        env['T4_VIDEO_MODE'] = 'selector'
        # F7.8: the game has audio on by default; a reference or measurement run stays silent unless asked (T4_AUDIO=1)
        env.setdefault('T4_AUDIO', '0')
        # F7.7B: a controller left connected would take over the pad after the script's last press (the Ally X runs
        # diverged that way); reference and measurement runs read only the script unless asked (T4_INPUT=1)
        env.setdefault('T4_INPUT', '0')
    if a.interp_range:
        env['PS2_INTERP_RANGE'] = a.interp_range
    if a.vu_record:
        env['PS2_VU_RECORD'] = os.path.join(out, 'vu')
        os.makedirs(env['PS2_VU_RECORD'])
    L.log('label %s, frames %d, interp-range %s, vu-record %s' % (a.label, a.frames, a.interp_range, a.vu_record))
    t0 = time.time()
    try:
        rc, text = L.run(cmd, env=env, check=False, capture=True) if a.timeout <= 0 else \
            run_timeout(cmd, env, a.timeout)
    except subprocess.TimeoutExpired:
        L.fail('timeout after %d s' % a.timeout)
    wall = time.time() - t0
    lines = text.splitlines()
    s = collections.OrderedDict(label=a.label, exit_code=rc, wall_seconds=round(wall, 2))
    m = next((re.search(r'stopped after (\d+) frames, (\d+) cycles: (.*)', l) for l in lines if 'stopped after' in l), None)
    if m:
        f, cyc = int(m.group(1)), int(m.group(2))
        s.update(frames=f, ee_cycles=cyc, stop_reason=m.group(3), cycles_per_frame=cyc / f if f else None,
                 implied_refresh_hz=round(EE_HZ * f / cyc, 4) if cyc else None,
                 guest_fps_wall=round(f / wall, 2) if wall else None)
    halted = [l for l in lines if l.startswith('[ee] halted')]
    s['halted'] = halted
    s['faults'] = {k: sum(1 for l in lines if r.search(l)) for k, r in FAULTS.items()}
    s['fault_examples'] = {k: [l for l in lines if r.search(l)][:5] for k, r in FAULTS.items() if s['faults'][k]}
    sc = collections.Counter(re.match(r'\[sys\] (\w+\(0x[0-9A-F]+\))', l).group(1) for l in lines if re.match(r'\[sys\] \w+\(0x', l))
    s['syscalls'] = dict(sc.most_common())
    for key in ('[gs] ', '[dma] starts', '[gif] path', '[vif0]', '[vif1]', '[ipu] commands', '[gs] SetGsCrt',
                '[iop] module', '[sif] IOP reboot'):
        s.setdefault('counters', {})[key.strip()] = [l for l in lines if l.startswith(key)]
    s['ee_threads_at_stop'] = [l for l in lines if l.startswith('[thread]')]
    s['iop_threads_at_stop'] = [l for l in lines if l.startswith('[iop] thread')]
    misses = os.path.join(out, 'misses.txt')
    s['translation_misses'] = open(misses).read().split() if os.path.isfile(misses) else []
    hashes = {}
    for n in sorted(os.listdir(frames)):
        hashes[n] = L.sha256_file(os.path.join(frames, n))
    s['frame_sha256'] = hashes
    if a.gs == 'both':
        s['irongs_frame_sha256'] = {n: L.sha256_file(os.path.join(irongs_frames, n)) for n in sorted(os.listdir(irongs_frames))}
    s['gs_backend'] = a.gs
    if a.gs == 'irongs':
        s['frame_thumbs'] = {n: thumb(os.path.join(frames, n)) for n in sorted(os.listdir(frames)) if n.endswith('.ppm')}
    ns = os.path.join(out, 'native_stats.json')
    if os.path.isfile(ns):
        s['native'] = json.load(open(ns, encoding='utf-8'))
    s['inputs'] = {'press': presses, 'axis': axes, 'load_state': a.load_state, 'save_state': a.save_state}
    if a.png:
        from PIL import Image
        for n in sorted(os.listdir(frames)):
            if n.endswith('.ppm'):
                Image.open(os.path.join(frames, n)).save(os.path.join(frames, n[:-4] + '.png'))
    if a.vu_record:
        vu = env['PS2_VU_RECORD']
        s['vu_recorded'] = {n: L.sha256_file(os.path.join(vu, n)) for n in sorted(os.listdir(vu))}
    if not a.keep_frames:
        shutil.rmtree(frames)
        if a.gs == 'both':
            shutil.rmtree(irongs_frames)
    with open(os.path.join(out, 'summary.json'), 'w', encoding='utf-8', newline='\n') as fo:
        json.dump(s, fo, indent=2)
    L.log('summary: %s' % json.dumps({k: s.get(k) for k in ('exit_code', 'frames', 'ee_cycles', 'implied_refresh_hz',
                                                           'guest_fps_wall', 'stop_reason', 'faults')}))
    L.log('frames hashed: %d; translation misses: %d; summary %s' % (len(hashes), len(s['translation_misses']),
                                                                     os.path.join(out, 'summary.json')))
    ref = {'frames': s.get('frames'), 'ee_cycles': s.get('ee_cycles'), 'frame_every': a.frame_every,
           'frame_sha256': s['frame_sha256'], 'faults': s['faults'], 'translation_misses': len(s['translation_misses'])}
    if a.write_lock:
        with open(L.path(a.write_lock), 'w', encoding='utf-8', newline='\n') as fo:
            meta = {'_comment': 'Reference diagnostic run (tools/run_diag.py): hashes and counters only, no game output.'}
            if a.script:  # replayed by recovery_test.py from the ELF entry
                meta['script'] = os.path.relpath(L.path(a.script), L.ROOT).replace(os.sep, '/')
            json.dump(dict(meta, **ref), fo, indent=2)
            fo.write('\n')
        L.log('reference lock written: %s' % a.write_lock)
    if a.write_vk_lock:
        with open(L.path(a.write_vk_lock), 'w', encoding='utf-8', newline='\n') as fo:
            meta = {'_comment': 'IronGS (Vulkan) reference (tools/run_diag.py --gs irongs): simulation counters exact, '
                    'per frame a 4x4 grid of RGB means (hex, 48 bytes: statistics, not an image) compared within '
                    'a tolerance. No game output.',
                    'gs': 'irongs', 'device': s.get('native', {}).get('irongs_device')}
            if a.script:
                meta['script'] = os.path.relpath(L.path(a.script), L.ROOT).replace(os.sep, '/')
            json.dump(dict(meta, **{k: v for k, v in ref.items() if k != 'frame_sha256'}, frame_grid4={n: grid4(t) for n, t in s['frame_thumbs'].items()}), fo, indent=2)
            fo.write('\n')
        L.log('IronGS reference lock written: %s' % a.write_vk_lock)
    if a.expect_vk:
        exp = L.load_json(a.expect_vk)
        diffs = [k for k in ref if k != 'frame_sha256' and
                 (dict({c: 0 for c in FAULTS}, **exp.get(k, {})) if k == 'faults' else exp.get(k)) != ref[k]]
        worst, bad = {}, {}
        for n, t in exp['frame_grid4'].items():
            got = s['frame_thumbs'].get(n)
            if got is None:
                bad[n] = 'missing'
                continue
            worst[n] = max(abs(x - y) for x, y in zip(bytes.fromhex(t), bytes.fromhex(grid4(got))))
            if worst[n] > VK_GRID_MAX:
                bad[n] = worst[n]
        L.log('IronGS reference %s: simulation %s; 4x4 colour grid: largest difference %d (limit %d), %d of %d frames outside' %
              (a.expect_vk, 'MATCH' if not diffs else 'MISMATCH in %s' % diffs, max(worst.values() or [0]), VK_GRID_MAX,
               len(bad), len(exp['frame_grid4'])))
        if diffs or bad:
            L.fail('the IronGS run differs from its reference: %s %s' % (diffs, bad))
    for path, keys in ((a.expect_sim, [k for k in ref if k != 'frame_sha256']),):
        if not path:
            continue
        exp = L.load_json(path)
        diffs = [k for k in keys if (dict({c: 0 for c in FAULTS}, **exp.get(k, {})) if k == 'faults' else exp.get(k)) != ref[k]]
        L.log('simulation compared with %s (frame hashes not compared): %s' % (path, 'MATCH' if not diffs else 'MISMATCH in %s' % diffs))
        if diffs:
            L.fail('the simulation differs from the reference')
    if a.expect:
        exp = L.load_json(a.expect)
        # A fault class added after a lock was written counts as 0 in that lock (the lock certified zero faults).
        diffs = [k for k in ref if (dict({c: 0 for c in FAULTS}, **exp.get(k, {})) if k == 'faults' else exp.get(k)) != ref[k]]
        L.log('compared with %s: %s' % (a.expect, 'MATCH' if not diffs else 'MISMATCH in %s' % diffs))
        if diffs:
            L.fail('diagnostic run differs from the reference')
    if rc != 0 or any(s['faults'].values()) or s['translation_misses']:
        L.fail('run reported exit code %d, faults or misses' % rc)
    L.log('run_diag done')


# IronGS references: per frame a 4x4 grid of RGB means (160x128-pixel cells at 640x512). IronGS fight pictures
# vary in a few hundred pixels between runs (D-F5-5), which moves a cell by about 1; a missing model, a wrong
# colour or a black area moves it far more. The versioned lock holds only these 48 bytes of statistics.
VK_GRID_MAX = 12


def grid4(thumb_hex):
    """4x4 means of a 32x32 thumbnail (hex in, hex out)."""
    t = bytes.fromhex(thumb_hex)
    out = bytearray()
    for gy in range(4):
        for gx in range(4):
            for c in range(3):
                v = [t[((gy * 8 + y) * 32 + gx * 8 + x) * 3 + c] for y in range(8) for x in range(8)]
                out.append((sum(v) + 32) // 64)
    return bytes(out).hex()


def thumb(path):
    """32x32 mean RGB of a frame, hex: a fingerprint that tolerates small renderer variations."""
    from PIL import Image
    return Image.open(path).convert('RGB').resize((32, 32), Image.BOX).tobytes().hex()


def run_timeout(cmd, env, timeout):
    """L.run with a wall-clock limit (the guest may block forever)."""
    L.log('run: %s (timeout %d s)' % (' '.join('"%s"' % c if ' ' in c else c for c in cmd), timeout))
    p = subprocess.run(cmd, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                       encoding='utf-8', errors='replace', timeout=timeout)
    if L._log:
        for line in p.stdout.splitlines():
            L._log.write('    | ' + line + '\n')
        L._log.flush()
    return p.returncode, p.stdout


if __name__ == '__main__':
    sys.exit(main())
