#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Fetch the pinned dependencies of deps.lock.json into deps/ and verify them.

git entries: shallow fetch of the exact commit; rev-parse must equal the pin (the git object hash
covers every file). archive entries: download, SHA-256 must equal the pin, then extract.
An entry already present and verified is not downloaded again. There is no silent fallback."""
import re, argparse, os, platform, shutil, subprocess, sys, tarfile, urllib.request, zipfile
import t4lib as L


def host_platform():
    m = platform.machine().lower()
    arch = 'aarch64' if m in ('arm64', 'aarch64') else 'x86_64'
    return '%s-%s' % ('windows' if os.name == 'nt' else 'linux', arch)


def fetch_git(e):
    dest = L.path(e['dest'])
    if os.path.isdir(os.path.join(dest, '.git')) and L.git_rev(dest) == e['commit']:
        L.log('%s: present at %s (verified)' % (e['name'], e['commit']))
        apply_patches(e)
        return
    if os.path.exists(dest):
        L.fail('%s: %s exists but is not the pinned commit; remove it deliberately (tools/clean.py --deps)' % (e['name'], dest))
    os.makedirs(dest)
    L.run(['git', 'init', '-q', dest])
    L.run(['git', '-C', dest, 'remote', 'add', 'origin', e['url']])
    L.run(['git', '-C', dest, 'fetch', '-q', '--depth', '1', 'origin', e['commit']])
    L.run(['git', '-C', dest, 'checkout', '-q', '--detach', 'FETCH_HEAD'])
    got = L.git_rev(dest)
    if got != e['commit']:
        L.fail('%s: fetched %s, pin is %s' % (e['name'], got, e['commit']))
    L.log('%s: fetched and verified %s' % (e['name'], got))
    apply_patches(e)


def apply_patches(e):
    """Apply the project's own patches listed in the lock (each pinned by SHA-256), in order, on top of the
    pinned commit. Idempotent: the expected tree (the pin plus the whole series, built in a temporary index)
    is compared with the checkout; a checkout that already matches is verified, a clean one gets the series,
    and any other change in the dependency tree is an error: the build must be the pin plus exactly these
    patches. Patches may stack on the same file (0007 on 0006)."""
    dest = L.path(e['dest'])
    pats = e.get('patches', [])
    for p in pats:
        if L.sha256_file(L.path(p['file'])) != p['sha256']:
            L.fail('%s: patch %s does not match its SHA-256 pin' % (e['name'], p['file']))
    if not pats:
        return
    _, gd = L.run(['git', '-C', dest, 'rev-parse', '--absolute-git-dir'], capture=True)
    index = os.path.join(gd.strip(), 't4-expected.index')
    env = dict(os.environ, GIT_INDEX_FILE=index)
    try:
        subprocess.run(['git', '-C', dest, 'read-tree', 'HEAD'], env=env, check=True)
        for p in pats:
            r = subprocess.run(['git', '-C', dest, 'apply', '--cached', L.path(p['file'])], env=env, capture_output=True, text=True)
            if r.returncode:
                L.fail('%s: patch %s does not apply on the series: %s' % (e['name'], p['file'], r.stderr.strip()))
        same = subprocess.run(['git', '-C', dest, 'diff', '--quiet'], env=env).returncode == 0
    finally:
        if os.path.exists(index):
            os.remove(index)
    if same:
        L.log('%s: %d patches already applied (verified against the expected tree)' % (e['name'], len(pats)))
        return
    _, st = L.run(['git', '-C', dest, 'status', '--porcelain', '--untracked-files=no'], capture=True)
    if st.strip():
        L.fail('%s: the checkout is neither the pin nor the pin plus the pinned patches: %s'
               % (e['name'], [l[3:] for l in st.splitlines()]))
    for p in pats:
        L.run(['git', '-C', dest, 'apply', L.path(p['file'])])
        L.log('%s: patch %s applied' % (e['name'], p['file']))


def fetch_archive(e):
    dest = L.path(e['dest'])
    tool = os.path.join(dest, e['tool'])
    stamp = os.path.join(dest, '.sha256')
    if os.path.isfile(tool) and os.path.isfile(stamp) and open(stamp).read().strip() == e['sha256']:
        L.log('%s %s %s: present (verified stamp)' % (e['name'], e['version'], e['platform']))
        return
    if os.path.exists(dest):
        L.fail('%s: %s exists without a matching stamp; remove it deliberately' % (e['name'], dest))
    os.makedirs(L.path('deps', '_downloads'), exist_ok=True)
    arc = L.path('deps', '_downloads', os.path.basename(e['url']))
    if not os.path.isfile(arc):
        L.log('download %s' % e['url'])
        with urllib.request.urlopen(e['url']) as r, open(arc + '.part', 'wb') as f:
            shutil.copyfileobj(r, f)
        os.replace(arc + '.part', arc)
    got = L.sha256_file(arc)
    if got != e['sha256']:
        os.remove(arc)
        L.fail('%s: SHA-256 %s does not match the pin %s (archive removed)' % (e['url'], got, e['sha256']))
    L.log('%s: SHA-256 verified %s' % (os.path.basename(arc), got))
    tmp = dest + '.tmp'
    shutil.rmtree(tmp, ignore_errors=True)
    if arc.endswith('.zip'):
        with zipfile.ZipFile(arc) as z:
            z.extractall(tmp)
    else:
        with tarfile.open(arc) as t:
            t.extractall(tmp)
    # releases wrap their content in one top directory: flatten it
    entries = os.listdir(tmp)
    src = os.path.join(tmp, entries[0]) if len(entries) == 1 and os.path.isdir(os.path.join(tmp, entries[0])) else tmp
    shutil.move(src, dest)
    shutil.rmtree(tmp, ignore_errors=True)
    if not os.path.isfile(tool):
        L.fail('%s: expected tool %s missing after extraction' % (e['name'], tool))
    with open(stamp, 'w') as f:
        f.write(e['sha256'] + '\n')
    os.remove(arc)
    L.log('%s %s %s: extracted to %s' % (e['name'], e['version'], e['platform'], e['dest']))


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--platform', default=host_platform(), help='archive platform to fetch (default: host)')
    a = ap.parse_args()
    L.start('fetch_deps')
    lock = L.load_json('deps.lock.json')
    for e in lock['git']:
        fetch_git(e)
    for e in lock['archives']:
        if e['platform'] == a.platform:
            fetch_archive(e)
    L.log('deps size %.1f MiB' % (L.dir_size(L.path('deps')) / 2**20))
    L.log('fetch_deps OK')


if __name__ == '__main__':
    sys.exit(main())
