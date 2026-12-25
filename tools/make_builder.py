#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Makes the builder/ folder of the public package: IronBuilder and what it needs to finish the engine from the user's own disc.

Input: a finished t4native.exe with its linker map (tools/build_runtime.py), the locked translation (generated/) and the
pinned clang. The code translated from the game is taken out of the engine (tools/hollow.py), compiled again with the headers
of builder/include, and the recipe tells where each piece goes. The result carries nothing of the game: the audit at the end
looks for every 16-byte run of the game's executable that is not trivial and of every compiled object.

  python tools/make_builder.py [--engine EXE] [--out build/ironbuilder] [--jobs 4] [--lab]

Writes OUT/builder (for make_package.py --builder) and OUT/update-recipe.json (for make_update.py --recipe).
--lab: IronBuilder of the tests, which can be told a false amount of free space. make_package.py refuses it."""
import argparse, bisect, concurrent.futures, hashlib, json, os, shutil, subprocess, sys
import hollow as H
import t4lib as L
from build_updater import csc
from vu_aot import image_from_elf

CLANG_SHA256 = 'cfc98ffdc58255a57fbe916f2fe29d363f01a255b83908ee226feeb94a189a9a'  # clang.exe of the official LLVM 23.1.4 for Windows
# The compiler looks for Visual Studio and takes its version: fixed here, so every computer gives the same code.
FLAGS = ['--no-default-config', '--driver-mode=g++', '--target=x86_64-pc-windows-msvc19.44.35229', '-nostdinc', '-Iinclude',
         '-O3', '-DNDEBUG', '-std=gnu++20', '-D_DLL', '-D_MT', '-w', '-mno-incremental-linker-compatible']  # the last: no date in the objects


def groups():
    g = {'ee-sse2': ['-Iee', '-Dregister_generated_code=t4_register_ee_sse2'],
         'vu-sse2': ['-Dregister_generated_vu=t4_register_vu1_aot']}
    for isa, m in (('sse41', '-msse4.1'), ('avx2', '-mavx2')):
        both = ['-ffp-contract=off', m, '-Dgen=gen_' + isa, '-DPS2_ISA_NAMESPACE=isa_' + isa]
        g['ee-' + isa] = ['-Iee', '-Dregister_generated_code=t4_register_ee_' + isa] + both
        g['vu-' + isa] = ['-Dregister_generated_vu=t4_register_vu1_' + isa] + both
    return g


def sha(b):
    return hashlib.sha256(b).hexdigest()


def put(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copyfile(src, dst)


def translators(out):
    """eerecomp and vurecomp with the C++ runtime inside: they start on a computer that does not have it."""
    b = os.path.join(out, 'tools')
    llvm = 'C:/Program Files/LLVM/bin/'
    L.run(['cmake', '-S', L.path('deps', 'ps2-web-recomp'), '-B', b, '-G', 'Ninja', '-DCMAKE_BUILD_TYPE=Release', '-DCMAKE_CXX_COMPILER=' + llvm + 'clang++.exe',
           '-DCMAKE_RC_COMPILER=' + llvm + 'llvm-rc.exe', '-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded', '-DCMAKE_POLICY_DEFAULT_CMP0091=NEW', '-DCMAKE_EXE_LINKER_FLAGS=-Xlinker /Brepro'])
    L.run(['cmake', '--build', b, '--parallel', '4', '--target', 'eerecomp', '--target', 'vurecomp'])
    return [os.path.join(b, t + '.exe') for t in ('eerecomp', 'vurecomp')]


def game_runs(blob, step):
    """The 16-byte runs of the game's executable that mean something (more than 5 different bytes)."""
    return {blob[i:i + 16] for i in range(0, len(blob) - 15, step) if len(set(blob[i:i + 16])) > 5}


def generic(b, i):
    """A counting table: values that grow by a fixed step."""
    r = b[i:i + 16]
    for size in (1, 2, 4):
        v = [int.from_bytes(r[k:k + size], 'little') for k in range(0, 16 - size + 1, size)]
        if len({y - x for x, y in zip(v, v[1:])}) == 1:
            return True
    return False


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--engine', default=L.path('build', 'runtime', 't4native.exe'))
    ap.add_argument('--out', default=L.path('build', 'ironbuilder'))
    ap.add_argument('--clang', default='C:/Program Files/LLVM/bin/clang.exe')
    ap.add_argument('--jobs', type=int, default=4)
    ap.add_argument('--lab', action='store_true')
    a = ap.parse_args()
    a.out, a.engine = os.path.abspath(a.out), os.path.abspath(a.engine)
    L.start('make_builder')
    if L.sha256_file(a.clang) != CLANG_SHA256:
        L.fail('clang.exe is not the pinned one')
    gen = {'ee': L.path('generated', 'tekken4'), 'vu': L.path('generated', 'vu1')}
    for d, lock in (('ee', 'generated.lock.json'), ('vu', 'vu1_aot.lock.json')):
        if L.tree_hash(gen[d])[0] != L.load_json('games/tekken4/' + lock)['tree_sha256']:
            L.fail('generated/%s is not the locked translation' % d)
    root = os.path.join(a.out, 'builder')
    if os.path.isdir(root):
        shutil.rmtree(root)
    # ---- the files of the folder
    for t in translators(a.out):
        put(t, os.path.join(root, 'bin', os.path.basename(t)))
    put(a.clang, os.path.join(root, 'bin', 'clang.exe'))
    for n in os.listdir(L.path('builder', 'include')):
        put(L.path('builder', 'include', n), os.path.join(root, 'include', n))
    ps2 = L.path('deps', 'ps2-web-recomp', 'runtime', 'include', 'ps2')
    for n in ('cpu', 'fpu', 'generated', 'memory', 'mmi', 'vu', 'vu_ops'):
        put(os.path.join(ps2, n + '.hpp'), os.path.join(root, 'include', 'ps2', n + '.hpp'))
    put(L.path('games', 'tekken4', 'probes.txt'), os.path.join(root, 'probes.txt'))
    for n in sorted(os.listdir(L.path('builder', 'licenses'))):
        put(L.path('builder', 'licenses', n), os.path.join(root, 'licenses', n))
    put(L.path('deps', 'ps2-web-recomp', 'LICENSE'), os.path.join(root, 'licenses', 'ps2-web-recomp-LICENSE-MIT.txt'))
    # ---- the objects, from the same relative names IronBuilder uses
    work = os.path.join(a.out, 'work')
    if os.path.isdir(work):
        shutil.rmtree(work)
    shutil.copytree(os.path.join(root, 'include'), os.path.join(work, 'include'))
    for d in gen:
        shutil.copytree(gen[d], os.path.join(work, d))
    G, units = groups(), []
    for g in G:
        for n in sorted(os.listdir(gen[g[:2]])):
            if n.endswith('.cpp'):
                units.append((g + '/' + n[:-4], g[:2] + '/' + n, g))
    context = sha(b''.join(open(os.path.join(dp, f), 'rb').read() for dp, _, fs in sorted(os.walk(os.path.join(work, 'include'))) for f in sorted(fs))
                  + json.dumps([FLAGS, G, CLANG_SHA256]).encode() + open(os.path.join(work, 'ee', 'units.hpp'), 'rb').read())
    keep = os.path.join(a.out, 'objects')
    os.makedirs(keep, exist_ok=True)

    def one(u):
        name, src, g = u
        key = sha((context + name + L.sha256_file(os.path.join(work, src))).encode())
        p = os.path.join(keep, key + '.obj')
        if not os.path.isfile(p):
            subprocess.run([os.path.join(root, 'bin', 'clang.exe')] + FLAGS + G[g] + ['-c', src, '-o', p + '.tmp'], cwd=work, check=True, creationflags=0x4000)
            os.replace(p + '.tmp', p)
        return name, open(p, 'rb').read()
    with concurrent.futures.ThreadPoolExecutor(a.jobs) as pool:
        objects = dict(pool.map(one, sorted(units, key=lambda u: u[0])))
    L.log('%d objects, %d bytes' % (len(objects), sum(map(len, objects.values()))))
    # ---- the engine with holes
    whole = open(a.engine, 'rb').read()
    part, placed, rep = H.hollow(whole, os.path.splitext(a.engine)[0] + '.map', objects)
    if not rep['identical'] or rep['left']:
        L.fail('the engine cannot be put together again: %s, left %s' % (rep['identical'], rep['left'][:5]))
    with open(os.path.join(root, 'engine.part'), 'wb') as f:
        f.write(part)
    L.log('engine %s: %d pieces, %d bytes taken out' % (sha(whole), rep['pieces'], rep['bytes']))
    # ---- audit: nothing of the game stays
    elf = open(L.path(L.load_json('games/tekken4/iso.lock.json')['boot_elf']['extract_to']), 'rb').read()
    vu_image, _ = image_from_elf()
    # What the official compiler has too (alphabets, counting tables, powers of ten, "0123456789abcdef") belongs to no game.
    common = open(a.clang, 'rb').read()
    game = game_runs(elf, 4) | game_runs(vu_image, 4)
    for i in range(len(common) - 15):
        game.discard(common[i:i + 16])
    code = set()  # whole translated functions, as compiled: a long run of any of them
    for b in objects.values():
        for name, data, _, _ in H.Obj(b).sec:
            if name == '.text' and data and len(data) >= 1024:
                code |= {data[i:i + 64] for i in range(0, len(data) - 63, 64)}
    # engine.part: the holes have to be empty, and whatever is left in common has to belong, by the link map, to an object that is
    # not a translated one (SDL, the VU interpreter, the C++ library...). The other files: no run of 48 bytes or more.
    exe = H.Exe(whole)
    owners = sorted((o[0], o[-1]) for o in H.read_map(os.path.splitext(a.engine)[0] + '.map', exe)[1])
    starts = [o[0] for o in owners]
    translated = {os.path.basename(s) + '.obj' for _, s, _ in units}

    def owner(i):
        rva = next((i - rp + va for _, va, size, rp in exe.sec if rp <= i < rp + size), None)
        return owners[bisect.bisect_right(starts, rva) - 1][1] if rva is not None and rva >= starts[0] else 'headers'
    part = open(os.path.join(root, 'engine.part'), 'rb').read()
    found, explained = {}, {}
    full = sum(1 for ps, _ in placed.values() for _, _, n, rva in ps
               for at in [next(rva - va + rp for _, va, size, rp in exe.sec if va <= rva < va + size)] if any(part[at:at + n]))
    if full:
        found['holes with something in them'] = full
    for dp, _, fs in os.walk(root):
        for f in fs:
            p = os.path.join(dp, f)
            b, rel = open(p, 'rb').read(), os.path.relpath(p, root)
            hits = [i for i in range(len(b) - 15) if b[i:i + 16] in game and not generic(b, i)]
            if f == 'engine.part':
                hits += [i for i in range(len(b) - 63) if b[i:i + 64] in code and any(b[i:i + 64])]
                for i in hits:
                    o = owner(i)
                    into = found if o.split(':')[-1] in translated or o == 'headers' else explained
                    into[rel + ', ' + o] = into.get(rel + ', ' + o, 0) + 1
                continue
            run = 0
            for i in hits:
                n = 16
                while n < 48 and i + n <= len(b) and b[i:i + n] in elf:
                    n += 1
                run = max(run, n)
            if run:
                (found if run >= 48 else explained)[rel + ', longest run'] = run
    with open(os.path.join(a.out, 'audit.json'), 'w') as f:
        json.dump({'clean': not found, 'found': found, 'explained': explained, 'patterns': len(game), 'code': len(code)}, f, indent=1)
    L.log('contents of the game in the folder: %s; coincidences: %s' % (found or 'none', explained or 'none'))
    # ---- recipe
    lock = L.load_json('games/tekken4/iso.lock.json')['boot_elf']
    vu = L.load_json('games/tekken4/vu1_aot.lock.json')
    files = {}
    for dp, _, fs in os.walk(root):
        for f in fs:
            p = os.path.join(dp, f)
            files[os.path.relpath(p, root).replace(os.sep, '/')] = L.sha256_file(p)
    recipe = {
        'engine': 'engine/t4native.exe', 'engineSize': len(whole), 'engineSha256': sha(whole),
        'elf': lock['name'], 'elfSize': lock['size'], 'elfSha256': lock['sha256'], 'vuImageSha256': vu['image_sha256'],
        'vuEntries': ['%s_%s' % (e['key'], e['entry']) for e in vu['entries']],
        'files': dict(sorted(files.items())),
        'sources': {d + '/' + n: L.sha256_file(os.path.join(gen[d], n)) for d in sorted(gen) for n in sorted(os.listdir(gen[d]))},
        'flags': FLAGS, 'groups': G, 'sections': [v for s in exe.sec for v in s[1:]],
        'units': [{'n': n, 's': s, 'g': g, 'h': sha(objects[n]), 'z': len(objects[n]), 'c': os.path.getsize(os.path.join(work, s)) // 256 + 40,
                   'p': [v for p in placed[n][0] for v in p], 'x': [v for kv in placed[n][1].items() for v in kv]} for n, s, g in units]}
    with open(os.path.join(root, 'recipe.json'), 'w', encoding='ascii', newline='\n') as f:
        json.dump(recipe, f, separators=(',', ':'))
    csc('exe', os.path.join(root, 'IronBuilder.exe'), [L.path('builder', 'IronBuilder.cs')], defines=['IRONBUILDER_TEST'] if a.lab else [], icon=L.path('launcher', 't4.ico'), wpf=False)
    with open(os.path.join(a.out, 'update-recipe.json'), 'w', encoding='ascii', newline='\n') as f:
        json.dump({'program': 'builder/IronBuilder.exe', 'arguments': ['--disc', '{disc}', '--out', '{out}', '--cache', '{cache}'], 'space': 128 << 20,
                   'files': [{'path': recipe['engine'], 'size': len(whole), 'sha256': sha(whole)}]}, f, indent=1)
    with open(os.path.join(a.out, 'builder-build.json'), 'w', encoding='ascii', newline='\n') as f:
        json.dump({'ironbuilder': L.sha256_file(os.path.join(root, 'IronBuilder.exe')), 'engine': sha(whole), 'lab': a.lab}, f, indent=1)
    shutil.rmtree(work)
    L.log('builder: %d bytes, recipe %d bytes' % (L.dir_size(root), os.path.getsize(os.path.join(root, 'recipe.json'))))
    return 0


if __name__ == '__main__':
    sys.exit(main())
