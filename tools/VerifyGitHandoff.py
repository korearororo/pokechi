"""Check staged completeness and byte-preserved research before a handoff commit."""
import hashlib
import json
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RAW = ('research/arceus-legend-form/', 'research/battle-form-audit-20261022/',
       'research/extra-battle-forms-20261022/', 'research/handoff-20261022/',
       'assets/pokemon/battle-forms/', 'assets/pokemon/special/',
       'assets/pokemon-battle-forms.csv', 'assets/pokemon-special-forms.csv')


def git(*args):
    return subprocess.check_output(['git', *args], cwd=ROOT)


def main():
    entries = []
    for entry in git('ls-files', '-s', '-z').split(b'\0'):
        if not entry:
            continue
        header, path = entry.split(b'\t', 1)
        mode, sha, stage = header.decode().split()
        entries.append((path.decode('utf-8'), sha))
    selected = [(path, sha) for path, sha in entries if path.startswith(RAW)]
    batch = subprocess.Popen(['git', 'cat-file', '--batch'], cwd=ROOT, stdin=subprocess.PIPE, stdout=subprocess.PIPE)
    try:
        for path, sha in selected:
            batch.stdin.write((sha + '\n').encode()); batch.stdin.flush()
            header = batch.stdout.readline().decode().split(); size = int(header[2])
            stored = batch.stdout.read(size); assert batch.stdout.read(1) == b'\n'
            original = (ROOT / path).read_bytes()
            assert stored == original, 'Staged source bytes changed: ' + path
            assert size < 100 * 1024 * 1024, 'GitHub oversized blob: ' + path
    finally:
        batch.stdin.close(); batch.wait()
    pending = git('ls-files', '--others', '--exclude-standard', '-z').split(b'\0')
    assert not any(pending), 'Untracked files omitted from index'
    assert not git('diff', '--name-only'), 'Unstaged tracked changes'
    changed = git('diff', '--cached', '--name-only', '-z').split(b'\0')
    paths = [p.decode('utf-8') for p in changed if p]
    assert not any(p.startswith(('diagnostics/', 'dist/')) or '/before-install/' in p or '/backups/' in p or p.endswith(('.exe', '.zip', '.dpapi', '.pyc')) for p in paths), 'Private/local output staged'
    pattern = re.compile(rb'(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,}|sk-proj-[A-Za-z0-9_-]{30,}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)')
    for path in paths:
        if (ROOT / path).suffix.lower() in ('.cs', '.py', '.ps1', '.json', '.md', '.txt', '.csv', '.toml', '.yaml', '.yml'):
            # Check only; never print matching secret values.
            assert not pattern.search((ROOT / path).read_bytes()), 'Credential-shaped text requires review: ' + path
    manifest = json.loads((ROOT / 'research/handoff-20261022/evidence-manifest.json').read_text(encoding='utf-8'))
    for record in manifest['records']:
        assert hashlib.sha256((ROOT / record['archived']).read_bytes()).hexdigest() == record['sha256']
    print(f'PASS handoff: {len(paths)} staged paths; {len(selected)} raw source/asset/evidence blobs identical to local bytes; {len(manifest["records"])} archived QA hashes; no unstaged/untracked files or credential-shaped text.')


if __name__ == '__main__':
    main()
