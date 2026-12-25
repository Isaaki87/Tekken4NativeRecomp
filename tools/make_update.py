#!/usr/bin/env python3
# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Write and sign update.json for a package made by make_package.py --public. The release then has three files that the updater
uses: the ZIP, update.json and update.json.sig. Nothing is published here.

  python tools/make_update.py --zip FILE --key KEYFILE --notes notes.json [--recipe recipe.json] [--min-from 0.3.0] [--out DIR]

--key     the maintainer's key file (IronSign keygen); IronSign asks for its passphrase
--notes   {"en": "...", "es": "...", ...}: what the player reads
--recipe  how the engine is made on the user's computer (update-recipe.json of make_builder.py):
          {"program": "builder/...exe", "arguments": ["--disc", "{disc}", ...], "space": bytes,
           "files": [{"path": "engine/t4native.exe", "size": n, "sha256": "..."}]}
It refuses what the updater would refuse: private packages, the engine or other game contents inside, a manifest that does not
match, an updater without this key or of the tests."""
import argparse, hashlib, json, os, subprocess, sys, zipfile
import t4lib as L


def sha(b):
    return hashlib.sha256(b).hexdigest()


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument('--zip', required=True)
    ap.add_argument('--key', required=True)
    ap.add_argument('--notes', required=True)
    ap.add_argument('--recipe')
    ap.add_argument('--min-from')
    ap.add_argument('--out')
    ap.add_argument('--product', default=L.path('ironupdater', 'product.json'))
    ap.add_argument('--ironsign', default=L.path('build', 'ironupdater', 'IronSign.exe'))
    ap.add_argument('--lab', action='store_true', help='packages of the tests')
    a = ap.parse_args()
    L.start('make_update')
    product = json.load(open(a.product, encoding='utf-8'))
    recipe = json.load(open(a.recipe, encoding='utf-8')) if a.recipe else None
    notes = json.load(open(a.notes, encoding='utf-8'))
    if not notes.get('en') or any(k not in ('en', 'es', 'fr', 'de', 'it') for k in notes):
        L.fail('the notes need at least "en"')
    never = {x.lower() for x in product['never']} | {f['path'].lower() for f in (recipe or {}).get('files', [])}
    if product['never'] and not recipe:
        L.fail('%s is never in a package: --recipe has to say how it is made' % ', '.join(product['never']))
    with zipfile.ZipFile(a.zip) as z:
        tops = [n for n in z.namelist() if n.endswith('manifest.json') and n.count('/') <= 1]
        if len(tops) != 1:
            L.fail('no manifest.json in the package')
        raw, pre = z.read(tops[0]), tops[0][:-len('manifest.json')]
        man = json.loads(raw)
        if man.get('private'):
            L.fail('a private package is not an update')
        inside = {}
        for i in z.infolist():
            rel = i.filename[len(pre):]
            if not i.filename.startswith(pre):
                L.fail('outside the package folder: ' + i.filename)
            if rel == '' or rel.endswith('/') or rel == 'manifest.json':
                continue
            if rel.lower() in never or rel.split('/')[0].lower() in product['protected'] or any(rel.lower().endswith(x) for x in product['forbidden']):
                L.fail('it cannot be in a public package: ' + rel)
            inside[rel] = z.read(i)
        if set(inside) != set(man['files']) or any(len(b) != man['files'][n]['size'] or sha(b) != man['files'][n]['sha256'] for n, b in inside.items()):
            L.fail('manifest.json does not match the package')
    version = man['version']
    name = product['package'].replace('{version}', version)
    if os.path.basename(a.zip) != name:
        L.fail('the package has to be called ' + name)
    r = subprocess.run([a.ironsign, 'public', a.key], stdout=subprocess.PIPE, text=True)  # it asks for the passphrase on the console
    if r.returncode:
        L.fail('IronSign')
    public = r.stdout.strip()
    updater = inside[product['updater']]
    if public.encode() not in updater or public not in product['keys']:
        L.fail('the updater of the package does not know this key')
    if not a.lab and any('IRONUPDATER_TEST'.encode('utf-16-le') in inside[x] for x in (product['updater'], product['launcher'])):
        L.fail('the package has programs of the tests')
    if recipe and recipe['program'] not in inside:
        L.fail('the package has no ' + recipe['program'])
    data = open(a.zip, 'rb').read()
    u = {'format': 1, 'product': product['id'], 'version': version, 'preview': '-' in version, 'min_from': a.min_from or '', 'package': name,
         'size': len(data), 'sha256': sha(data), 'manifest': sha(raw), 'build': recipe, 'notes': notes}
    out = a.out or os.path.dirname(os.path.abspath(a.zip))
    os.makedirs(out, exist_ok=True)
    path = os.path.join(out, 'update.json')
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(u, f, indent=1, ensure_ascii=False)
    if subprocess.run([a.ironsign, 'sign', a.key, path]).returncode or subprocess.run([a.ironsign, 'verify', public, path]).returncode:
        L.fail('IronSign')
    L.log('update.json %s for %s, package %s' % (sha(open(path, 'rb').read()), version, u['sha256']))
    return 0


if __name__ == '__main__':
    sys.exit(main())
