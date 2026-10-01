"""Promote four manually inspected motion repairs to research prepared inputs.

The prior accepted version is copied to native-review-v1 before replacement.
Nothing is copied into the app's assets/ or the installer.
"""
import argparse
import hashlib
import json
import shutil
from pathlib import Path

RESEARCH = Path(__file__).resolve().parents[1] / 'research' / 'gen5-9-sprites'
SOURCES = {
    'simisear': 'native-draft-side',
    'amoonguss': 'native-draft-side',
    'shelmet': 'native-draft',
    'tornadus-therian': 'native-draft',
}
STATES = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--confirm-reviewed', action='store_true', required=True)
    args = parser.parse_args()
    assert args.confirm_reviewed
    for identifier, draft_name in SOURCES.items():
        folder = RESEARCH / 'authored' / 'gen5' / identifier
        source = folder / draft_name
        approved = folder / 'native-review'
        backup = folder / 'native-review-v1'
        if not backup.exists():
            shutil.copytree(approved, backup)
        old = json.loads((backup / 'acceptance.json').read_text(encoding='utf-8'))
        for state in STATES:
            digest = hashlib.sha256((backup / (state + '.gif')).read_bytes()).hexdigest()
            assert digest == old['files'][state]['sha256'], f'{identifier}: old review changed'
        manifest = json.loads((source / 'manifest.json').read_text(encoding='utf-8'))
        files = {}
        for state in STATES:
            gif = source / (state + '.gif')
            digest = hashlib.sha256(gif.read_bytes()).hexdigest()
            assert digest == manifest['outputs'][state]['sha256'], f'{identifier}: draft changed'
            shutil.copyfile(gif, approved / gif.name)
            files[state] = {
                'path': f'authored/gen5/{identifier}/native-review/{gif.name}',
                'sha256': digest,
            }
        manifest['approved'] = True
        manifest['approvalScope'] = 'research prepared only; no app integration or redistribution approval'
        manifest['previousReviewFolder'] = f'authored/gen5/{identifier}/native-review-v1'
        (approved / 'manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
        acceptance = {
            'identifier': identifier,
            'status': 'accepted-for-generation-integration',
            'reviewer': 'Codex',
            'reviewedAt': '2026-10-01',
            'files': files,
            'checks': [
                'all 16 normal/shiny idle/walk frames inspected inline at 50px and enlarged pixel scale',
                'headless 50px alpha, bounds, timing, loop and distinct motion checks passed',
                'prior accepted sprites preserved under native-review-v1',
            ],
            'scope': 'Research prepared input only. App playback, final art and redistribution review remain separate.',
        }
        (approved / 'acceptance.json').write_text(json.dumps(acceptance, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
        print(identifier)


if __name__ == '__main__':
    main()
