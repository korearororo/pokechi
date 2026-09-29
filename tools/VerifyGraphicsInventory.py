"""Inventory every project graphic and detect missing/untracked/changed files."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[1]
INVENTORY = ROOT / 'research/graphics-inventory.json'
EXTENSIONS = {'.png', '.gif', '.jpg', '.jpeg', '.webp', '.bmp', '.ico', '.svg'}

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--write', action='store_true')
    parser.add_argument('--require-tracked', action='store_true')
    args = parser.parse_args()
    paths = sorted(p for base in ['assets', 'research'] for p in (ROOT / base).rglob('*')
                   if p.is_file() and p.suffix.lower() in EXTENSIONS)
    records = [{'path': p.relative_to(ROOT).as_posix(), 'bytes': p.stat().st_size,
                'sha256': hashlib.sha256(p.read_bytes()).hexdigest()} for p in paths]
    payload = {'scope': 'All graphics under assets/ and research/, including authored originals, drafts, references and review sheets.',
               'files': len(records), 'bytes': sum(e['bytes'] for e in records), 'entries': records}
    if args.write:
        INVENTORY.write_text(json.dumps(payload, indent=2) + '\n', encoding='utf-8')
    else:
        expected = json.loads(INVENTORY.read_text(encoding='utf-8'))
        assert expected == payload, 'Graphics inventory changed: inspect missing/added/modified files before updating it'
    if args.require_tracked:
        tracked = set(subprocess.check_output(['git', 'ls-files', '-z'], cwd=ROOT).decode('utf-8').split('\0'))
        missing = [e['path'] for e in records if e['path'] not in tracked]
        assert not missing, 'Untracked graphics: ' + repr(missing)
    print('Verified graphics:', len(records), 'files,', payload['bytes'], 'bytes')

if __name__ == '__main__':
    main()
