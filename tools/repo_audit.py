#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Repository hygiene (CI and before every publication), on the files git tracks:

  - no game data or derived data: disc images, executables, ELF, IRX, memory cards, states, captures,
    translated code (generated/), DATA*.BIN, the boot ELF name;
  - no secrets: tokens, keys, private keys;
  - our own sources carry an SPDX licence line;
  - every pinned patch matches its SHA-256 in deps.lock.json.

  python tools/repo_audit.py   (exit 1 when something is found)"""
import hashlib, os, re, subprocess, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
FORBIDDEN_EXT = {'.iso', '.bin', '.elf', '.irx', '.ps2', '.mc2', '.state', '.ppm', '.png', '.jpg', '.bmp', '.raw', '.cue',
                 '.img', '.exe', '.dll', '.lib', '.obj', '.zip', '.7z'}
FORBIDDEN_RE = re.compile(r'(^|/)(generated/|cache/|build/|deps/)|(^|/)DATA\d*\.BIN$|SCES_508\.78|SYSTEM\.CNF', re.I)
SECRETS = [re.compile(p) for p in (r'ghp_[A-Za-z0-9]{30,}', r'github_pat_[A-Za-z0-9_]{40,}', r'gho_[A-Za-z0-9]{30,}',
                                    r'AKIA[0-9A-Z]{16}', r'-----BEGIN [A-Z ]*PRIVATE KEY-----', r'xox[abposr]-[A-Za-z0-9-]{10,}',
                                    r'sk-[A-Za-z0-9]{32,}', r'AIza[0-9A-Za-z_\-]{35}')]
SPDX_DIRS = ('tools/', 'launcher/', 'native/', 'kits/')
SPDX_EXT = {'.py', '.cs', '.cpp', '.hpp', '.rc', '.ps1', '.manifest'}


def main():
    files = subprocess.run(['git', '-C', ROOT, 'ls-files', '-z'], capture_output=True, check=True).stdout.decode('utf-8').split('\0')
    files = [f for f in files if f and os.path.isfile(os.path.join(ROOT, f))]  # the submodule entry is not a file
    problems = []
    for f in files:
        ext = os.path.splitext(f)[1].lower()
        if ext in FORBIDDEN_EXT or FORBIDDEN_RE.search(f):
            problems.append('game data or build output tracked: ' + f)
        data = open(os.path.join(ROOT, f), 'rb').read()
        if len(data) > 5 * 1024 * 1024:
            problems.append('file over 5 MiB tracked: %s (%d bytes)' % (f, len(data)))
        text = data.decode('utf-8', errors='replace')
        for r in SECRETS:
            if r.search(text):
                problems.append('possible secret (%s) in %s' % (r.pattern[:20], f))
        if f.startswith(SPDX_DIRS) and ext in SPDX_EXT and 'SPDX-License-Identifier' not in text[:600]:
            problems.append('no SPDX licence line: ' + f)
    import json
    lock = json.load(open(os.path.join(ROOT, 'deps.lock.json'), encoding='utf-8'))
    patches = 0
    for e in lock.get('git', []):
        for p in e.get('patches', []):
            path = os.path.join(ROOT, p['file'])
            if not os.path.isfile(path):
                problems.append('pinned patch missing: ' + p['file'])
            elif hashlib.sha256(open(path, 'rb').read()).hexdigest() != p['sha256']:
                problems.append('pinned patch hash differs: ' + p['file'])
            patches += 1
    for p in problems:
        print('FAIL ' + p)
    print('%d tracked files, %d pinned patches: %s' % (len(files), patches, 'OK' if not problems else '%d problems' % len(problems)))
    return 1 if problems else 0


if __name__ == '__main__':
    sys.exit(main())
