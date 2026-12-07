#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Recover the whole project from GitHub in a clean temporary directory and prove it rebuilds.

  recovery_test.py --iso PATH [--url URL] [--expect-rev SHA] [--workdir DIR] [--keep] [--quick-tests]

Steps: clone with submodules -> check revisions (main and IronGS) -> bootstrap -> fetch_deps (pinned,
verified) -> disc verify + extract-elf from the image BY PATH (never copied) -> build and test IronGS
-> build the recompiler -> regenerate and compare with games/tekken4/generated.lock.json and the VU1 AOT
programs with games/tekken4/vu1_aot.lock.json (F7) -> link ps2run
and t4native (runtime + IronGS + SDL3, one tree) and replay games/tekken4/diag.lock.json, the F4 combat
references (software GS) and the F5 IronGS references (Vulkan, headless) from the ELF entry -> repository
audit, launcher build and self-test with the image (F8) -> look for
absolute paths of this machine in the clone -> measure disk -> delete the directory (unless --keep).
Exit 0 only if every step passed. The log of the run is logs/recovery_test-<ts>.log of THIS checkout."""
import argparse, datetime, os, re, shutil, stat, subprocess, sys, tempfile
import t4lib as L


# F5: IronGS (Vulkan) references replayed with t4native (headless) on a machine with a Vulkan device.
VULKAN_LOCKS = ('games/tekken4/vulkan/diag.lock.json', 'games/tekken4/vulkan/combat.lock.json')
COMBAT_LOCKS = ('games/tekken4/combat.lock.json', 'games/tekken4/combat_paul.lock.json', 'games/tekken4/practice.lock.json',
                # F6: the 60 Hz video modes chosen in the game's selector (PAL50 is the combat route above)
                'games/tekken4/mode_480p.lock.json', 'games/tekken4/mode_pal60.lock.json')


def rm_tree(p):
    def onerror(func, path, _):
        os.chmod(path, stat.S_IWRITE)
        func(path)
    shutil.rmtree(p, onerror=onerror)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--iso', required=True)
    ap.add_argument('--url', default=None, help='default: origin of this checkout')
    ap.add_argument('--expect-rev', default=None, help='default: HEAD of this checkout')
    ap.add_argument('--workdir', default=None, help='default: a new directory under the system temp')
    ap.add_argument('--keep', action='store_true')
    ap.add_argument('--quick-tests', action='store_true', help='IronGS: CPU tests only (no GPU fixtures)')
    ap.add_argument('--no-combat', action='store_true', help='skip the F4 combat references (games/tekken4/combat*.lock.json)')
    ap.add_argument('--no-vulkan', action='store_true', help='skip the IronGS (Vulkan) references (no Vulkan device)')
    a = ap.parse_args()
    L.start('recovery_test')
    url = a.url or subprocess.run(['git', '-C', L.ROOT, 'remote', 'get-url', 'origin'], capture_output=True, text=True).stdout.strip()
    rev = a.expect_rev or L.git_rev(L.ROOT)
    irongs_rev = L.git_rev(L.path('irongs'))
    if not url:
        L.fail('no URL and this checkout has no origin')
    work = a.workdir or os.path.join(tempfile.gettempdir(), 't4-recovery-' + datetime.datetime.now().strftime('%Y%m%d-%H%M%S'))
    if os.path.exists(work):
        L.fail('work directory already exists: %s' % work)
    clone = os.path.join(work, 'Tekken4NativeRecomp')
    L.log('url %s, expected revision %s, IronGS %s, work %s' % (url, rev, irongs_rev, work))
    os.makedirs(work)
    ok = False
    try:
        L.run(['git', 'clone', '--recurse-submodules', url, clone])
        got = L.git_rev(clone)
        got_irongs = L.git_rev(os.path.join(clone, 'irongs'))
        L.log('clone HEAD %s (%s), IronGS %s (%s)' % (got, 'OK' if got == rev else 'MISMATCH', got_irongs,
                                                     'OK' if got_irongs == irongs_rev else 'MISMATCH'))
        if got != rev or got_irongs != irongs_rev:
            L.fail('the clone is not at the expected revisions (push first?)')
        py = sys.executable
        T = lambda *p: os.path.join(clone, 'tools', *p)
        L.run([py, T('bootstrap.py')], cwd=clone)
        L.run([py, T('fetch_deps.py')], cwd=clone)
        # F4: fetch_deps must have applied every pinned runtime patch by itself (no manual step).
        # F7.9: checked as a series (the pin plus every patch in order, built in a temporary index, must equal the
        # checkout), not patch by patch: later patches may touch the context of earlier ones (0012 on 0003), so a
        # single earlier patch no longer reverses on its own.
        import json
        for dep in json.load(open(os.path.join(clone, 'deps.lock.json'), encoding='utf-8'))['git']:
            pats = dep.get('patches', [])
            if not pats:
                continue
            dest = os.path.join(clone, dep['dest'])
            for p in pats:
                if L.sha256_file(os.path.join(clone, p['file'])) != p['sha256']:
                    L.fail('patch %s does not match its pin in the clone' % p['file'])
            _, gd = L.run(['git', '-C', dest, 'rev-parse', '--absolute-git-dir'], capture=True)
            env = dict(os.environ, GIT_INDEX_FILE=os.path.join(gd.strip(), 't4-recovery.index'))
            try:
                subprocess.run(['git', '-C', dest, 'read-tree', 'HEAD'], env=env, check=True)
                for p in pats:
                    if subprocess.run(['git', '-C', dest, 'apply', '--cached', os.path.join(clone, p['file'])], env=env).returncode:
                        L.fail('patch %s does not apply on the series' % p['file'])
                same = subprocess.run(['git', '-C', dest, 'diff', '--quiet'], env=env).returncode == 0
            finally:
                if os.path.exists(env['GIT_INDEX_FILE']):
                    os.remove(env['GIT_INDEX_FILE'])
            L.log('%s: %d patches %s' % (dep['name'], len(pats), 'APPLIED (checkout == pin + series, verified)' if same else 'NOT APPLIED'))
            if not same:
                L.fail('fetch_deps did not apply the patch series of %s' % dep['name'])
        L.run([py, T('disc.py'), 'verify', '--iso', a.iso], cwd=clone)
        L.run([py, T('disc.py'), 'extract-elf', '--iso', a.iso, '--quick'], cwd=clone)
        bargs = [py, T('build_irongs.py')]
        if a.quick_tests:
            bargs += ['--ctest-args=-E ^(wb_|pixel_gpu)']
        L.run(bargs, cwd=clone)
        L.run([py, T('build_recomp.py')], cwd=clone)
        L.run([py, T('gen_recomp.py'), '--check-determinism'], cwd=clone)
        # F7: the VU1 AOT programs, regenerated from the ISO's ELF and compared with games/tekken4/vu1_aot.lock.json;
        # build_runtime links them and the references below run with them (the default)
        L.run([py, T('vu_aot.py')], cwd=clone)
        # F3: link the native diagnostic executable and replay the reference run from the ELF entry.
        L.run([py, T('build_runtime.py')], cwd=clone)
        L.run([py, T('run_diag.py'), '--iso', a.iso, '--label', 'recovery', '--expect', 'games/tekken4/diag.lock.json'], cwd=clone)
        # F4: replay the combat references from the ELF entry with their input scripts, in parallel.
        jobs = [] if a.no_combat else [(lock, False) for lock in COMBAT_LOCKS]
        jobs += [] if a.no_vulkan else [(lock, True) for lock in VULKAN_LOCKS]
        if jobs:
            procs = []
            for lock, vk in jobs:
                info = L.load_json(lock)
                cmd = [py, T('run_diag.py'), '--iso', a.iso, '--label', ('recovery_vk_' if vk else 'recovery_') + os.path.basename(lock).split('.')[0],
                       '--frames', str(info['frames']), '--frame-every', str(info['frame_every']), '--timeout', '3500']
                cmd += ['--script', info['script']] if info.get('script') else []
                cmd += ['--gs', 'irongs', '--expect-vk', lock] if vk else ['--expect', lock]
                L.log('start: %s' % ' '.join(cmd[1:]))
                procs.append((lock, subprocess.Popen(cmd, cwd=clone, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                                     text=True, encoding='utf-8', errors='replace')))
            failed = []
            for lock, p in procs:
                out = p.communicate()[0]
                verdict = next((l for l in out.splitlines() if 'compared with' in l or 'IronGS reference' in l), 'no comparison')
                L.log('%s: exit %d, %s' % (lock, p.returncode, verdict.split(' ', 1)[-1]))
                if p.returncode != 0:
                    failed.append(lock)
            if failed:
                L.fail('combat references differ: %s' % failed)
        # F8: repository hygiene, and the launcher builds and passes its self-test with the user's image
        # (structure, full SHA-256, preparation, recovery, ini) in a data folder inside the clone.
        L.run([py, T('repo_audit.py')], cwd=clone)
        L.run([py, T('build_launcher.py'), '--self-test', a.iso], cwd=clone)
        # Regenerables: the SPIR-V the clone compiled must equal this checkout's (when it has a build).
        def spv_hash(root):
            d = os.path.join(root, 'build', 'irongs', 'src', 'shaders')
            if not os.path.isdir(d):
                return None
            import hashlib
            h = hashlib.sha256()
            names = sorted(n for n in os.listdir(d) if n.endswith('.spv'))
            for n in names:
                h.update(n.encode() + b'\x00' + L.sha256_file(os.path.join(d, n)).encode())
            return h.hexdigest(), len(names)
        mine, theirs = spv_hash(L.ROOT), spv_hash(clone)
        L.log('IronGS SPIR-V clone %s, this checkout %s -> %s' % (theirs, mine, 'n/a' if not mine else
                                                                ('IDENTICAL' if mine == theirs else 'DIFFERENT')))
        if mine and mine != theirs:
            L.fail('the clone compiled different SPIR-V')
        # The clone must not need anything of this machine outside itself.
        pat = re.compile(re.escape(os.path.abspath(L.ROOT)).replace(r'\\', r'[\\/]'), re.I)
        hits = []
        for sub in ('tools', 'games', 'irongs', 'native', 'patches', 'deps.lock.json', 'toolchain.lock.json'):
            base = os.path.join(clone, sub)
            for dp, dn, fn in (os.walk(base) if os.path.isdir(base) else [(clone, [], [sub])]):
                dn[:] = [d for d in dn if d != '.git']
                for n in fn:
                    p = os.path.join(dp, n)
                    try:
                        if pat.search(open(p, encoding='utf-8', errors='ignore').read()):
                            hits.append(os.path.relpath(p, clone))
                    except OSError:
                        pass
        L.log('references to the original checkout path in versioned files: %d %s' % (len(hits), hits[:10]))
        if hits:
            L.fail('the clone refers to this machine\'s checkout')
        for d in ('deps', 'build', 'generated', 'cache', 'irongs', '.git'):
            L.log('disk %-10s %12d bytes' % (d, L.dir_size(os.path.join(clone, d))))
        L.log('disk total      %12d bytes' % L.dir_size(work))
        ok = True
    finally:
        if a.keep:
            L.log('kept %s' % work)
        else:
            rm_tree(work)
            L.log('removed %s (exists afterwards: %s)' % (work, os.path.exists(work)))
    L.log('recovery_test %s' % ('OK' if ok else 'FAILED'))


if __name__ == '__main__':
    sys.exit(main())
