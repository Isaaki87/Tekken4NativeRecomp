#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""F7: report of a T4_SAMPLE histogram (native/sampler.cpp) against the linker map of t4native.

  sample_report.py SAMPLES [--map build/runtime/t4native.map] [--top 40] [--json OUT]

Each sample of t4native.exe is assigned to the nearest public symbol at or below its address (static
functions have no map entry and fall into the previous public one) and to its object file, grouped
into areas: the translated game (ps2game), the VU1 AOT programs (t4vu1), each runtime source file,
IronGS (coregs), SDL and the C/C++ libraries. Samples in other modules (driver, system) are grouped
by module. Prints shares; --json writes the tables. Names are shortened from the MSVC decoration."""
import argparse, bisect, collections, json, re, sys
import t4lib as L

LINE = re.compile(r'^\s*[0-9a-fA-F]{4}:[0-9a-fA-F]{8}\s+(\S+)\s+([0-9a-fA-F]{16})\s+(.*)$')


def area(obj):
    lib, _, o = obj.partition(':')
    if not o:
        return lib or '?'
    if lib == 'ps2game':
        return 'game EE code (ps2game)'
    if lib == 't4vu1':
        return 'VU1 AOT (t4vu1)'
    if lib == 'ps2runtime':
        return 'runtime ' + o.replace('.cpp.obj', '')
    if lib.startswith('coregs') or lib.startswith('irongs'):
        return 'IronGS (%s)' % lib
    if 'SDL' in lib:
        return 'SDL3'
    if o.endswith('.cpp.obj'):
        return 'host ' + o.replace('.cpp.obj', '')
    return lib


QUAL = re.compile(r'\?\??(?:\$)?([A-Za-z_][\w]*)((?:@[A-Za-z_][\w]*)*)@@')


def short(name):
    """Readable form of an MSVC decorated name: ns::function, enough to tell functions apart (no tool needed).
    Lambdas and template instances show the function that holds them."""
    if not name.startswith('?'):
        return name
    inner = name.rfind('??', 1)
    tag = ''
    if name.startswith('??R<lambda') or name.startswith('??$') or name.startswith('?__invoke@<lambda'):
        tag = 'lambda in ' if 'lambda' in name[:20] else 'template '
    m = QUAL.search(name, inner if inner > 0 and tag == 'lambda in ' else 0)
    if not m:
        return name
    parts = [m.group(1)] + [x for x in m.group(2).split('@') if x]
    return tag + '::'.join(reversed(parts))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('samples')
    ap.add_argument('--map', default=L.path('build', 'runtime', 't4native.map'))
    ap.add_argument('--top', type=int, default=40)
    ap.add_argument('--json', default=None)
    a = ap.parse_args()
    syms = []
    base = 0x140000000
    for line in open(a.map, encoding='utf-8', errors='replace'):
        if 'Preferred load address is' in line:
            base = int(line.split()[-1], 16)
        m = LINE.match(line)
        if m and int(m.group(2), 16):
            syms.append((int(m.group(2), 16) - base, m.group(1), m.group(3).strip()))
    syms.sort()
    addrs = [s[0] for s in syms]
    by_sym, by_area, total, header = collections.Counter(), collections.Counter(), 0, ''
    callers = collections.Counter()
    for line in open(a.samples, encoding='utf-8'):
        if line.startswith('#'):
            header = line.strip()
            continue
        mod, rva, n = line.split()
        if mod == '@caller':
            chain = []
            for r in rva.split(','):
                i = bisect.bisect_right(addrs, int(r, 16)) - 1
                chain.append(short(syms[i][1]) if i >= 0 else '?')
            callers[' <- '.join(chain)] += int(n)
            continue
        rva, n = int(rva, 16), int(n)
        total += n
        if mod.lower() != 't4native.exe':
            by_area['module ' + mod] += n
            continue
        i = bisect.bisect_right(addrs, rva) - 1
        if i < 0:
            by_area['?'] += n
            continue
        _, name, obj = syms[i]
        by_sym[(name, obj)] += n
        by_area[area(obj)] += n
    print(header)
    print('%d samples' % total)
    print('\nBy area:')
    for k, n in by_area.most_common():
        print('  %6.2f %%  %7d  %s' % (100.0 * n / total, n, k))
    top = by_sym.most_common(a.top)
    print('\nTop functions:')
    for (name, obj), n in top:
        print('  %6.2f %%  %7d  %-30s %s' % (100.0 * n / total, n, area(obj)[:30], short(name)[:150]))
    if callers:
        print('\nCallers in t4native of the samples outside it (waits, driver, C library):')
        for chain, n in callers.most_common(25):
            print('  %6.2f %%  %7d  %s' % (100.0 * n / total, n, chain[:220]))
    if a.json:
        with open(a.json, 'w', encoding='utf-8', newline='\n') as f:
            json.dump({'header': header, 'total': total, 'areas': by_area.most_common(),
                       'functions': [[short(k[0]), area(k[1]), n] for k, n in top]}, f, indent=1)


if __name__ == '__main__':
    sys.exit(main())
