"""Archive generated visual QA only; never upload real profile/account backups."""
import hashlib
import json
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DIAG = ROOT / 'diagnostics'
OUT = ROOT / 'research/handoff-20261022'


def main():
    files = []
    for folder in DIAG.iterdir():
        # These are source-generated isolated test render folders, not captures
        # of the user's desktop. Do not recurse into any *-install* backup.
        if folder.is_dir() and (folder.name.startswith(('legend-arceus-', 'extra-battle-forms-')) or folder.name == 'arceus-legend-preview'):
            files.extend(p for p in folder.rglob('*') if p.is_file() and p.suffix.lower() in ('.png', '.gif', '.csv', '.md'))
        elif folder.is_file() and folder.suffix.lower() in ('.png', '.gif', '.csv') and folder.name.startswith(('extra-battle-playback-', 'legendary-', 'gen1-legendary-')):
            files.append(folder)
    records = []
    for source in sorted(set(files)):
        relative = source.relative_to(DIAG)
        target = OUT / 'evidence' / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        data = source.read_bytes(); sha = hashlib.sha256(data).hexdigest()
        if target.exists():
            assert hashlib.sha256(target.read_bytes()).hexdigest() == sha, 'Refusing evidence overwrite'
        else:
            shutil.copyfile(source, target)
        records.append(dict(original='diagnostics/' + relative.as_posix(), archived=target.relative_to(ROOT).as_posix(), bytes=len(data), sha256=sha))
    payload = dict(records=records, count=len(records), policy='All PNG/GIF/CSV/Markdown in the explicitly named source-generated test folders and named root previews; no quality-based filtering.',
                   excluded='Real profile/account/installer backups, save files, test credentials, binaries, ZIPs, caches, unrelated historical diagnostic folders. Product assets and research sources are staged independently in full.')
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / 'evidence-manifest.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'Archived {len(records)} generated QA files ({sum(r["bytes"] for r in records)} bytes), hash checked. No profile/account data copied.')


if __name__ == '__main__':
    main()
