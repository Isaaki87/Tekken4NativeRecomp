# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Tekken 4 Native Recomp contributors
"""Shared helpers for the Tekken 4 Native Recomp tools: paths, logging, locks, hashing, subprocess.

Every tool calls start(name) first: it opens logs/<name>-<timestamp>.log and records the command
line, the platform and the repository revision. Nothing here touches protected game data."""
import datetime, hashlib, json, os, platform, shutil, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOGS = os.path.join(ROOT, 'logs')
_log = None


def path(*p):
    return os.path.join(ROOT, *p)


def start(name):
    """Open the log file for this tool run and record the context."""
    global _log
    os.makedirs(LOGS, exist_ok=True)
    stamp = datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
    try:  # runs started in the same second (parallel certification) get their own file, never a shared one
        _log = open(os.path.join(LOGS, '%s-%s.log' % (name, stamp)), 'x', encoding='utf-8')
    except FileExistsError:
        _log = open(os.path.join(LOGS, '%s-%s-%d.log' % (name, stamp, os.getpid())), 'x', encoding='utf-8')
    log('tool %s start: %s' % (name, ' '.join(sys.argv)))
    log('root %s | python %s | %s %s' % (ROOT, platform.python_version(), platform.system(), platform.machine()))
    rev = git_rev(ROOT)
    log('repository revision %s' % rev)
    return _log.name


def echo(text):
    """Print to the console; characters its encoding cannot show (a cp1252 console or redirected output, e.g. the
    'ñ' of a test path) are replaced instead of raising. The log file is always UTF-8."""
    enc = getattr(sys.stdout, 'encoding', None) or 'utf-8'
    print(text.encode(enc, errors='replace').decode(enc, errors='replace'), flush=True)


def log(msg):
    line = '%s %s' % (datetime.datetime.now().isoformat(timespec='seconds'), msg)
    echo(line)
    if _log:
        _log.write(line + '\n')
        _log.flush()


def fail(msg, code=1):
    log('ERROR ' + msg)
    sys.exit(code)


def load_json(rel):
    with open(path(rel), encoding='utf-8') as f:
        return json.load(f)


def sha256_file(p, chunk=1 << 22):
    h = hashlib.sha256()
    with open(p, 'rb') as f:
        while True:
            b = f.read(chunk)
            if not b:
                break
            h.update(b)
    return h.hexdigest()


def run(cmd, cwd=None, env=None, check=True, capture=False):
    """Run a command; its output goes to the console and the log."""
    log('run: %s%s' % (' '.join('"%s"' % c if ' ' in str(c) else str(c) for c in cmd), ' (cwd %s)' % cwd if cwd else ''))
    p = subprocess.Popen([str(c) for c in cmd], cwd=cwd, env=env, stdout=subprocess.PIPE,
                         stderr=subprocess.STDOUT, text=True, encoding='utf-8', errors='replace')
    out = []
    for line in p.stdout:
        line = line.rstrip('\n')
        out.append(line)
        if _log:
            _log.write('    | ' + line + '\n')
        if not capture:
            echo('    | ' + line)
    rc = p.wait()
    if _log:
        _log.flush()
    if check and rc != 0:
        fail('command failed with exit code %d' % rc, rc)
    return rc, '\n'.join(out)


def git_rev(d):
    try:
        r = subprocess.run(['git', '-C', d, 'rev-parse', 'HEAD'], capture_output=True, text=True)
        return r.stdout.strip() or 'none'
    except OSError:
        return 'git-missing'


def tree_hash(d, exclude=()):
    """Deterministic SHA-256 over relative paths and contents of every file under d."""
    h = hashlib.sha256()
    files = []
    for dp, dn, fn in os.walk(d):
        dn[:] = sorted(x for x in dn if x not in exclude)
        for n in fn:
            files.append(os.path.relpath(os.path.join(dp, n), d).replace('\\', '/'))
    for rel in sorted(files):
        h.update(rel.encode() + b'\0')
        h.update(sha256_file(os.path.join(d, rel)).encode() + b'\n')
    return h.hexdigest(), len(files)


def dir_size(d):
    total = 0
    for dp, dn, fn in os.walk(d):
        for n in fn:
            try:
                total += os.path.getsize(os.path.join(dp, n))
            except OSError:
                pass
    return total


def which(name):
    return shutil.which(name)
