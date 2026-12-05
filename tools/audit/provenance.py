#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Provenance audit for IronGS (Operación Puño de Acero F2.1).

Subcommands
  lineage   L1 (gt4-staticrecomp native/hw_gs) vs L2 (coregs) file-by-file comparison
  headers   licence / copyright / keyword audit of every file of a tree
  similar   token-based clone detection (winnowing) of a candidate tree against a reference tree

The 'similar' report never contains reference source text: only file names, line ranges,
token counts and hashes. Every run appends to a log file (--log) and writes JSON (--out).
"""
import argparse, hashlib, json, os, re, sys, time, datetime, collections

SRC_EXT = {'.c', '.cc', '.cpp', '.cxx', '.h', '.hh', '.hpp', '.hxx', '.inc', '.inl',
           '.glsl', '.comp', '.frag', '.vert', '.geom', '.tesc', '.tese', '.hlsl', '.fx', '.metal', '.wgsl'}
TEXT_EXT = SRC_EXT | {'.txt', '.md', '.cmake', '.py', '.ps1', '.sh', '.yml', '.yaml', '.json', '.toml', ''}

LOG = None
def log(msg):
    line = '%s %s' % (datetime.datetime.now().isoformat(timespec='seconds'), msg)
    print(line)
    if LOG:
        with open(LOG, 'a', encoding='utf-8') as f:
            f.write(line + '\n')

def walk(root, exts=None):
    for dp, dn, fn in os.walk(root):
        dn[:] = [d for d in dn if d != '.git']
        for n in sorted(fn):
            p = os.path.join(dp, n)
            if exts is None or os.path.splitext(n)[1].lower() in exts:
                yield os.path.relpath(p, root).replace('\\', '/'), p

def read_text(p):
    with open(p, 'rb') as f:
        b = f.read()
    return b, b.decode('utf-8', 'replace')

def sha256(b):
    return hashlib.sha256(b).hexdigest()

def norm_eol(b):
    return b.replace(b'\r\n', b'\n')

# ---------------------------------------------------------------- lineage
def map_l1_to_l2(rel):
    """native/hw_gs/<x> in L1 corresponds to src/<x> in L2 (shaders src/shaders)."""
    return 'src/' + rel

def cmd_lineage(a):
    l1 = dict(walk(a.l1))
    l2 = dict(walk(a.l2))
    res = {'identical': [], 'eol_only': [], 'modified': [], 'only_l1': [], 'only_l2': []}
    l2_by_name = collections.defaultdict(list)
    for r in l2:
        l2_by_name[os.path.basename(r)].append(r)
    matched_l2 = set()
    for r1, p1 in sorted(l1.items()):
        cand = map_l1_to_l2(r1)
        if cand not in l2:
            alts = l2_by_name.get(os.path.basename(r1), [])
            cand = alts[0] if len(alts) == 1 else None
        if cand is None:
            res['only_l1'].append(r1)
            continue
        matched_l2.add(cand)
        b1, _ = read_text(p1)
        b2, _ = read_text(l2[cand])
        if b1 == b2:
            res['identical'].append([r1, cand])
        elif norm_eol(b1) == norm_eol(b2):
            res['eol_only'].append([r1, cand])
        else:
            s1 = norm_eol(b1).decode('utf-8', 'replace').splitlines()
            s2 = norm_eol(b2).decode('utf-8', 'replace').splitlines()
            import difflib
            sm = difflib.SequenceMatcher(None, s1, s2, autojunk=False)
            same = sum(bl.size for bl in sm.get_matching_blocks())
            res['modified'].append({'l1': r1, 'l2': cand, 'l1_lines': len(s1), 'l2_lines': len(s2),
                                    'common_lines': same, 'ratio': round(sm.ratio(), 4)})
    res['only_l2'] = sorted(set(l2) - matched_l2)
    summary = {k: len(v) for k, v in res.items()}
    log('lineage summary %s' % json.dumps(summary))
    json.dump({'summary': summary, 'detail': res}, open(a.out, 'w', encoding='utf-8'), indent=1)

# ---------------------------------------------------------------- headers / keywords
KEYWORDS = [r'PCSX2', r'GSdx', r'\bGSRenderer', r'GSTextureCache', r'\bGSState\b', r'\bGSDevice', r'\bGSLocalMemory',
            r'\btfx\b', r'\bps_blend\b', r'EmulateAlphaTest', r'EmulateTextureSampler', r'paraLLEl', r'parallel-gs',
            r'\bGranite\b', r'Dolphin', r'Q-GSDX', r'gt4-gs', r'gt4recomp-gs', r'ARMSX2', r'pcsx2/', r'\bGPL', r'LGPL',
            r'GNU General Public', r'derived from', r'ported from', r'based on', r'adapted from', r'copied from',
            r'taken from', r'Copyright', r'SPDX-License-Identifier', r'All rights reserved', r'FidelityFX', r'\bAMD\b',
            r'Sony', r'\bSCE\b', r'Polyphony', r'Namco']

def cmd_headers(a):
    rows = []
    kw_hits = collections.defaultdict(list)
    rx = [(k, re.compile(k, re.I if k.islower() else 0)) for k in KEYWORDS]
    for rel, p in walk(a.root):
        b, t = read_text(p)
        ext = os.path.splitext(rel)[1].lower()
        binary = b'\0' in b[:8192] and ext not in TEXT_EXT
        head = '\n'.join(t.splitlines()[:12])
        spdx = re.findall(r'SPDX-License-Identifier:\s*([^\s*]+)', t)
        copy = re.findall(r'Copyright[^\n]{0,100}', head)
        rows.append({'file': rel, 'bytes': len(b), 'sha256': sha256(b), 'binary': binary,
                     'spdx': sorted(set(spdx)), 'copyright_head': copy[:2],
                     'mit_head': bool(re.search(r'MIT License', head)),
                     'apache_head': bool(re.search(r'Apache', head))})
        if binary:
            continue
        for i, line in enumerate(t.splitlines(), 1):
            for k, r in rx:
                if r.search(line):
                    kw_hits[k].append({'file': rel, 'line': i, 'text': line.strip()[:160]})
    lic = collections.Counter()
    for r in rows:
        if r['binary']:
            lic['binary'] += 1
        elif r['spdx']:
            lic['spdx:' + '+'.join(r['spdx'])] += 1
        elif r['mit_head']:
            lic['MIT header (no SPDX)'] += 1
        elif r['apache_head']:
            lic['Apache header (no SPDX)'] += 1
        else:
            lic['no licence header'] += 1
    summary = {'files': len(rows), 'licence_headers': dict(lic),
               'keyword_counts': {k: len(v) for k, v in kw_hits.items()}}
    log('headers %s summary %s' % (a.root, json.dumps(summary)))
    json.dump({'summary': summary, 'files': rows, 'keywords': kw_hits}, open(a.out, 'w', encoding='utf-8'), indent=1)

# ---------------------------------------------------------------- similarity
KW = set('''alignas alignof auto bool break case catch char class const constexpr continue default delete do double else enum
explicit extern false float for friend goto if inline int long mutable namespace new noexcept nullptr operator private
protected public return short signed sizeof static static_assert static_cast reinterpret_cast const_cast dynamic_cast struct
switch template this throw true try typedef typename union unsigned using virtual void volatile while uint int8_t int16_t
int32_t int64_t uint8_t uint16_t uint32_t uint64_t size_t layout in out inout uniform buffer readonly writeonly coherent
shared vec2 vec3 vec4 ivec2 ivec3 ivec4 uvec2 uvec3 uvec4 mat2 mat3 mat4 sampler2D texture texelFetch imageLoad imageStore
discard precision highp mediump lowp float2 float3 float4 uint2 uint3 uint4 int2 int3 int4 cbuffer Texture2D SamplerState
define include ifdef ifndef endif elif pragma undef'''.split())

TOK = re.compile(r'''(?P<comment>//[^\n]*|/\*.*?\*/)|(?P<str>"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])*')|(?P<num>0[xX][0-9a-fA-F]+[uUlL]*|\d+\.?\d*(?:[eE][+-]?\d+)?[fFuUlL]*)|(?P<id>[A-Za-z_]\w*)|(?P<op>::|->|<<=|>>=|<<|>>|[<>!=+\-*/%&|^]=|&&|\|\||\+\+|--|[{}()\[\];,.?:~!<>=+\-*/%&|^#])|(?P<ws>\s+)''', re.S)

def tokenize(text):
    toks, lines, comments = [], [], []
    line = 1
    for m in TOK.finditer(text):
        kind = m.lastgroup
        v = m.group()
        if kind == 'comment':
            comments.append((line, v))
        elif kind != 'ws':
            toks.append((kind, v))
            lines.append(line)
        line += v.count('\n')
    return toks, lines, comments

def norm(toks, mode):
    out = []
    for kind, v in toks:
        if kind == 'id':
            out.append(v if (mode == 'raw' or v in KW) else 'I')
        elif kind == 'num':
            out.append(v.lower() if mode == 'raw' else 'N')
        elif kind == 'str':
            out.append('S')
        else:
            out.append(v)
    return out

def kgram_hashes(seq, k):
    hs = []
    for i in range(len(seq) - k + 1):
        hs.append(hash('\x1f'.join(seq[i:i + k])) & 0xFFFFFFFFFFFF)
    return hs

def winnow(hs, w):
    fp = {}
    for i in range(len(hs) - w + 1):
        win = hs[i:i + w]
        m = min(win)
        j = i + (w - 1 - win[::-1].index(m))
        fp[j] = m
    return fp  # pos -> hash

def load_tree(root, exts=SRC_EXT):
    files = {}
    for rel, p in walk(root, exts):
        _, t = read_text(p)
        toks, lines, comments = tokenize(t)
        files[rel] = {'toks': toks, 'lines': lines, 'comments': comments}
    return files

WORD = re.compile(r'[a-z0-9_]+')
def comment_shingles(comments, n):
    out = {}
    for line, c in comments:
        ws = WORD.findall(c.lower())
        for i in range(len(ws) - n + 1):
            out.setdefault(' '.join(ws[i:i + n]), line)
    return out

def cmd_similar(a):
    t0 = time.time()
    cand = load_tree(a.candidate)
    ref = load_tree(a.reference)
    ref_tok = sum(len(f['toks']) for f in ref.values())
    cand_tok = sum(len(f['toks']) for f in cand.values())
    log('similar: candidate %s (%d files, %d tokens) vs reference %s (%d files, %d tokens) mode=%s k=%d w=%d min=%d' % (
        a.candidate, len(cand), cand_tok, a.reference, len(ref), ref_tok, a.mode, a.k, a.w, a.min_tokens))
    seqs_r = {r: norm(f['toks'], a.mode) for r, f in ref.items()}
    index = collections.defaultdict(list)
    for r, s in seqs_r.items():
        for pos, h in winnow(kgram_hashes(s, a.k), a.w).items():
            index[h].append((r, pos))
    frags = []
    per_file = {}
    for c, f in cand.items():
        s = norm(f['toks'], a.mode)
        covered = bytearray(len(s))
        hs = kgram_hashes(s, a.k)
        for i, h in enumerate(hs):
            if covered[i] or h not in index:
                continue
            best = None
            for (r, j) in index[h][:50]:
                sr = seqs_r[r]
                if sr[j:j + a.k] != s[i:i + a.k]:
                    continue
                # extend backwards and forwards
                b = 0
                while i - b - 1 >= 0 and j - b - 1 >= 0 and s[i - b - 1] == sr[j - b - 1]:
                    b += 1
                e = a.k
                while i + e < len(s) and j + e < len(sr) and s[i + e] == sr[j + e]:
                    e += 1
                L = b + e
                if best is None or L > best[0]:
                    best = (L, r, i - b, j - b)
            if best and best[0] >= a.min_tokens:
                L, r, ci, rj = best
                for x in range(ci, ci + L):
                    covered[x] = 1
                cl = f['lines']
                rl = ref[r]['lines']
                frags.append({'candidate': c, 'c_lines': [cl[ci], cl[ci + L - 1]], 'reference': r,
                              'r_lines': [rl[rj], rl[rj + L - 1]], 'tokens': L,
                              'distinct_tokens': len(set(s[ci:ci + L])),
                              'sha256_norm': hashlib.sha256('\x1f'.join(s[ci:ci + L]).encode()).hexdigest()[:16]})
        if s:
            per_file[c] = {'tokens': len(s), 'covered': sum(covered), 'pct': round(100.0 * sum(covered) / len(s), 2)}
    # comment / prose overlap (expression signal), raw words
    ref_sh = {}
    for r, f in ref.items():
        for sh, line in comment_shingles(f['comments'], a.comment_n).items():
            ref_sh.setdefault(sh, (r, line))
    com = []
    for c, f in cand.items():
        seen = set()
        for sh, line in comment_shingles(f['comments'], a.comment_n).items():
            if sh in ref_sh and (c, line) not in seen:
                seen.add((c, line))
                com.append({'candidate': c, 'c_line': line, 'reference': ref_sh[sh][0], 'r_line': ref_sh[sh][1],
                            'candidate_words': ' '.join(sh.split()[:6]) + ' ...'})
    frags.sort(key=lambda x: -x['tokens'])
    total_cov = sum(v['covered'] for v in per_file.values())
    summary = {'mode': a.mode, 'k': a.k, 'w': a.w, 'min_tokens': a.min_tokens, 'candidate_files': len(cand),
               'candidate_tokens': cand_tok, 'reference_files': len(ref), 'reference_tokens': ref_tok,
               'fragments': len(frags), 'covered_tokens': total_cov,
               'covered_pct': round(100.0 * total_cov / max(1, cand_tok), 3),
               'max_fragment_tokens': frags[0]['tokens'] if frags else 0,
               'comment_shingle_hits': len(com), 'seconds': round(time.time() - t0, 1)}
    log('similar summary %s' % json.dumps(summary))
    top = sorted(per_file.items(), key=lambda kv: -kv[1]['pct'])[:25]
    json.dump({'summary': summary, 'fragments': frags, 'comment_hits': com,
               'top_files': [dict(file=k, **v) for k, v in top]}, open(a.out, 'w', encoding='utf-8'), indent=1)

def main():
    global LOG
    ap = argparse.ArgumentParser()
    ap.add_argument('--log', required=True)
    sub = ap.add_subparsers(dest='cmd', required=True)
    p = sub.add_parser('lineage'); p.add_argument('l1'); p.add_argument('l2'); p.add_argument('--out', required=True)
    p = sub.add_parser('headers'); p.add_argument('root'); p.add_argument('--out', required=True)
    p = sub.add_parser('similar'); p.add_argument('candidate'); p.add_argument('reference'); p.add_argument('--out', required=True)
    p.add_argument('--mode', choices=['norm', 'raw'], default='norm')
    p.add_argument('--k', type=int, default=20); p.add_argument('--w', type=int, default=8)
    p.add_argument('--min-tokens', type=int, default=60); p.add_argument('--comment-n', type=int, default=8)
    a = ap.parse_args()
    LOG = a.log
    os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
    log('provenance.py %s args=%s' % (a.cmd, vars(a)))
    {'lineage': cmd_lineage, 'headers': cmd_headers, 'similar': cmd_similar}[a.cmd](a)

if __name__ == '__main__':
    sys.setrecursionlimit(10000)
    os.environ.setdefault('PYTHONHASHSEED', '0')
    main()
