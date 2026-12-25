#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Build the source archive of a release from the Git objects of a revision (never from the working folder), with the IronGS
sources of the submodule commit it names: that repository is not public, so the archive is where they are published.

  python tools/make_source.py --version 0.3.0 --rev v0.3.0 [--out build/package]

It refuses game files, code translated from the game, executables and keys. Personal paths in documents become %USERPROFILE%
(listed in SOURCE_MANIFEST.json, which has the SHA-256 of every file). The same revision gives the same bytes."""
import argparse, hashlib, json, os, re, subprocess, sys, zipfile
import t4lib as L

FORBIDDEN = re.compile(r'\.(iso|bin|elf|irx|ps2|mc2|cue|img|state|exe|dll|obj|lib|pdb|zip|7z|key|pem)$|^(generated|cache|build|deps)/|SCES_508\.78|SYSTEM\.CNF', re.I)
# IronGS: its research benches and internal reports are not part of the engine's sources.
IRONGS_OUT = re.compile(r'^(bench/|INFORME_)')
DOCS = {'.md', '.log', '.txt', '.json', '.html'}
README = """# Tekken 4 Native Recomp v%(v)s - source archive

The sources of Tekken 4 Native Recomp and of the IronGS revision its engine is built with. Start with `docs/BUILDING.md`.

| Item | Revision |
|---|---|
| Tekken 4 Native Recomp (`%(rev)s`) | `%(commit)s` |
| IronGS (`irongs/`) | `%(irongs)s` |

The IronGS repository is not public: this archive is the published source of that commit (Apache-2.0, `irongs/LICENSE` and
`irongs/NOTICE`). Only its research benches (`bench/`) and internal reports are left out; the engine does not use them.

Third-party dependencies are not here: `tools/fetch_deps.py` downloads them at the commits and SHA-256 pinned in `deps.lock.json`.

**Not included:** the disc image, any file of the game, code translated from it (`generated/`), executables and keys. The engine is built
only together with your own disc image.

Personal paths in documents are replaced with `%%USERPROFILE%%` (list in `SOURCE_MANIFEST.json`, with the SHA-256 of every file).
"""


def git(repo, *a):
    return subprocess.run(['git', '-C', repo, *a], capture_output=True, check=True).stdout


def tree(repo, commit):
    """path -> bytes of every file; the submodule commits apart."""
    files, subs, want = {}, {}, []
    for e in git(repo, 'ls-tree', '-r', '-z', commit).decode('utf-8').split('\0'):
        if e:
            meta, path = e.split('\t', 1)
            kind, oid = meta.split()[1:]
            if kind == 'commit':
                subs[path] = oid
            else:
                want.append((path, oid))
    raw = subprocess.run(['git', '-C', repo, 'cat-file', '--batch'], input=''.join(o + '\n' for _, o in want).encode(), capture_output=True, check=True).stdout
    at = 0
    for path, _ in want:
        end = raw.index(b'\n', at)
        n = int(raw[at:end].split()[2])
        files[path] = raw[end + 1:end + 1 + n]
        at = end + 2 + n
    return files, subs


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--version', required=True)
    ap.add_argument('--rev', required=True)
    ap.add_argument('--out', default=L.path('build', 'package'))
    a = ap.parse_args()
    L.start('make_source')
    root = L.path('.')
    commit = git(root, 'rev-parse', a.rev + '^{commit}').decode().strip()
    files, subs = tree(root, commit)
    if set(subs) != {'irongs'}:
        L.fail('submodules: %s' % sorted(subs))
    for path, data in tree(L.path('irongs'), subs['irongs'])[0].items():
        if not IRONGS_OUT.search(path):
            files['irongs/' + path] = data
    user = re.escape(os.path.basename(os.path.expanduser('~')))
    personal = re.compile(r'[A-Za-z]:(\\\\|\\|/)Users(\\\\|\\|/)' + user + r'\b|/c/Users/' + user + r'\b', re.I)
    changed = []
    for path in sorted(files):
        if FORBIDDEN.search(path):
            L.fail('it cannot be in the source archive: ' + path)
        text = files[path].decode('utf-8', errors='replace')
        if ('PRIVATE KEY-----' in text or 'ironsign-key' in text) and not path.endswith(('.cs', '.py')):
            L.fail('a key in ' + path)
        if personal.search(text):
            if os.path.splitext(path)[1].lower() not in DOCS:
                L.fail('a personal path in ' + path)
            files[path] = personal.sub(lambda m: '%USERPROFILE%', files[path].decode('utf-8')).encode('utf-8')
            changed.append(path)
    files['SOURCE_ARCHIVE.md'] = (README % {'v': a.version, 'rev': a.rev, 'commit': commit, 'irongs': subs['irongs']}).encode('utf-8')
    manifest = {'name': 'Tekken4NativeRecomp-v%s-source' % a.version, 'version': a.version, 'revision': a.rev, 'commit': commit,
                'irongs': subs['irongs'], 'personal_paths_replaced': changed,
                'files': {p: {'size': len(b), 'sha256': hashlib.sha256(b).hexdigest()} for p, b in sorted(files.items())}}
    files['SOURCE_MANIFEST.json'] = json.dumps(manifest, indent=1, ensure_ascii=False).encode('utf-8')
    when = [int(x) for x in git(root, 'log', '-1', '--format=%cd', '--date=format:%Y %m %d %H %M %S', commit).split()]
    os.makedirs(a.out, exist_ok=True)
    out = os.path.join(a.out, manifest['name'] + '.zip')
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for path in sorted(files):
            info = zipfile.ZipInfo(path, tuple(when))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            z.writestr(info, files[path])
    digest = L.sha256_file(out)
    with open(out + '.sha256', 'w', encoding='ascii', newline='\n') as f:
        f.write('%s  %s\n' % (digest, os.path.basename(out)))
    L.log('source archive: %s, %d files, sha256 %s, commit %s, IronGS %s, %d documents with a path replaced' % (out, len(files), digest, commit, subs['irongs'], len(changed)))
    return 0


if __name__ == '__main__':
    sys.exit(main())
