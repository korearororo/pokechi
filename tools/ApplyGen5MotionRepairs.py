"""Promote inspected local gait/scale repairs while preserving previous art.

This updates only Amoonguss and Karrablast. It does not grant redistribution
rights and refuses to overwrite any file that differs from the approved hash.
"""
import argparse
import hashlib
import json
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research/gen5-9-sprites'
APP = ROOT / 'assets/pokemon/gen5'
MANIFEST = RESEARCH / 'gen5-prepared-manifest.json'
STATES = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')
DRAFTS = {'amoonguss': 'native-draft-side-v2', 'karrablast': 'native-draft-scale-v2'}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def write_json(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--apply-reviewed', action='store_true', required=True)
    args = parser.parse_args()
    assert args.apply_reviewed
    manifest = json.loads(MANIFEST.read_text(encoding='utf-8'))
    entries = {entry['identifier']: entry for entry in manifest['entries']}
    plans = []
    for name, draft_name in DRAFTS.items():
        folder = RESEARCH / 'authored/gen5' / name
        approved = folder / 'native-review'
        draft = folder / draft_name
        backup = folder / 'native-review-pre-motion-20261001'
        if backup.exists():
            raise FileExistsError('Refusing to replace existing backup: ' + str(backup))
        old = json.loads((approved / 'acceptance.json').read_text(encoding='utf-8'))
        candidate = json.loads((draft / 'manifest.json').read_text(encoding='utf-8'))
        entry = entries[name]
        if old['identifier'] != name or candidate['identifier'] != name:
            raise ValueError('Identifier mismatch: ' + name)
        for state in STATES:
            expected = old['files'][state]['sha256']
            if digest(approved / (state + '.gif')) != expected:
                raise ValueError('Approved asset changed: ' + name + '/' + state)
            if digest(RESEARCH / entry['outputs'][state]['file']) != expected:
                raise ValueError('Prepared asset changed: ' + name + '/' + state)
            if digest(APP / name / (state + '.gif')) != expected:
                raise ValueError('App asset changed: ' + name + '/' + state)
            if digest(draft / (state + '.gif')) != candidate['outputs'][state]['sha256']:
                raise ValueError('Draft hash mismatch: ' + name + '/' + state)
        plans.append((name, approved, draft, backup, candidate, entry))
    for name, approved, draft, backup, candidate, entry in plans:
        shutil.copytree(approved, backup)
        files = {}
        for state in STATES:
            source = draft / (state + '.gif')
            shutil.copy2(source, approved / source.name)
            shutil.copy2(source, RESEARCH / entry['outputs'][state]['file'])
            shutil.copy2(source, APP / name / source.name)
            data = dict(candidate['outputs'][state])
            data['file'] = 'prepared/gen5/' + name + '/' + source.name
            entry['outputs'][state] = data
            files[state] = {
                'path': 'authored/gen5/' + name + '/native-review/' + source.name,
                'sha256': digest(source),
            }
        acceptance = {
            'identifier': name,
            'status': 'accepted-for-generation-integration',
            'reviewer': 'Codex',
            'reviewedAt': '2026-10-01',
            'files': files,
            'checks': [
                'all normal/shiny idle/walk frames inspected at app size and enlarged size',
                '50px transparency, margins, distinct poses, GIF timing and hashes verified',
                'previous accepted art preserved under native-review-pre-motion-20261001',
            ],
            'scope': 'Local app motion repair only; redistribution rights remain unverified.',
        }
        write_json(approved / 'acceptance.json', acceptance)
        candidate['approved'] = True
        candidate['approvalScope'] = 'local app only; no redistribution-rights approval'
        write_json(approved / 'manifest.json', candidate)
        entry['visualReview'] = 'reviewed-local-motion-repair-2026-10-01'
        print('Applied:', name)
    write_json(MANIFEST, manifest)


if __name__ == '__main__':
    main()
