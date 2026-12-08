#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Translate the extracted Tekken 4 boot executable to C++ with the pinned eerecomp.

Configuration: games/tekken4/recomp.json. Output: generated/tekken4 (ignored by Git: it is the game's
code in another language and is never versioned or published). The hash of the generated tree is
compared with games/tekken4/generated.lock.json (hashes only).

  --check-determinism  translate a second time into build/gen-check and compare the trees
  --update-lock        write the observed hashes into the lock (first run, or after an intended change)"""
import argparse, json, os, shutil, sys
import t4lib as L
from fetch_deps import host_platform


def translate(tool, cfg, out):
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(out)
    cmd = [tool, L.path(cfg['elf']), '--entries', L.path(cfg['entries']), '--out', out, '--stats']
    if cfg.get('probes'):  # F11: guest addresses where the generated code calls the runtime's probe (host handler)
        cmd += ['--probes', L.path(cfg['probes'])]
    rc, text = L.run(cmd, capture=True)
    for line in text.splitlines()[-6:]:
        L.log('eerecomp: ' + line)
    return L.tree_hash(out)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--config', default='games/tekken4/recomp.json')
    ap.add_argument('--tool', default=None, help='eerecomp binary (default build/recomp/eerecomp)')
    ap.add_argument('--check-determinism', action='store_true')
    ap.add_argument('--update-lock', action='store_true')
    a = ap.parse_args()
    L.start('gen_recomp')
    cfg = L.load_json(a.config)
    lock = L.load_json('games/tekken4/iso.lock.json')['boot_elf']
    elf = L.path(cfg['elf'])
    if not os.path.isfile(elf) or L.sha256_file(elf) != lock['sha256']:
        L.fail('extracted ELF missing or wrong: run tools/disc.py extract-elf --iso <image>')
    tool = a.tool or L.path('build', 'recomp', 'eerecomp' + ('.exe' if os.name == 'nt' else ''))
    if not os.path.isfile(tool):
        L.fail('eerecomp not built: run tools/build_recomp.py')
    dep = next(x for x in L.load_json('deps.lock.json')['git'] if x['name'] == 'ps2-web-recomp')
    L.log('translator ps2-web-recomp %s, tool sha256 %s' % (L.git_rev(L.path(dep['dest'])), L.sha256_file(tool)))
    out = L.path(cfg['out'])
    h, nfiles = translate(tool, cfg, out)
    size = L.dir_size(out)
    L.log('generated %s: %d files, %d bytes, tree sha256 %s' % (cfg['out'], nfiles, size, h))
    if a.check_determinism:
        chk = L.path('build', 'gen-check')
        h2, _ = translate(tool, cfg, chk)
        shutil.rmtree(chk)
        L.log('second translation tree sha256 %s -> %s' % (h2, 'IDENTICAL' if h2 == h else 'DIFFERENT'))
        if h2 != h:
            L.fail('translation is not deterministic')
    exp_path = L.path(cfg['expected'])
    entry = {'tree_sha256': h, 'files': nfiles, 'bytes': size,
             'elf_sha256': lock['sha256'], 'ps2_web_recomp': dep['commit'],
             'entries_sha256': L.sha256_file(L.path(cfg['entries'])), 'platform_of_record': host_platform()}
    if cfg.get('probes'):
        entry['probes_sha256'] = L.sha256_file(L.path(cfg['probes']))
    if a.update_lock:
        with open(exp_path, 'w', encoding='utf-8', newline='\n') as f:
            json.dump(dict({'_comment': 'Hashes of the generated C++ (never versioned). Regeneration must reproduce tree_sha256.'}, **entry), f, indent=2)
            f.write('\n')
        L.log('lock written: %s' % exp_path)
    elif os.path.isfile(exp_path):
        exp = L.load_json(cfg['expected'])
        same = exp['tree_sha256'] == h
        L.log('expected tree sha256 %s -> %s' % (exp['tree_sha256'], 'MATCH' if same else 'MISMATCH'))
        if not same:
            L.fail('generated tree differs from the lock')
    L.log('gen_recomp OK')


if __name__ == '__main__':
    sys.exit(main())
