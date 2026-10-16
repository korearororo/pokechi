"""Capture only Gen7 animations newly available after the pinned base tracker.

Keeps the historical source sheets intact and records the exact newer revision.
"""

import concurrent.futures
import hashlib
import json
import urllib.request
from pathlib import Path

from AuditSpriteSheets import inspect
from CollectGen5Forms import fetch


ROOT = Path(__file__).resolve().parents[1] / 'research/gen5-9-sprites'
REVISION = '392fc81d5190ceca40c08ef4c754f226458b5f59'
TRACKER_URL = f'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/{REVISION}/tracker.json'


def node_at(tracker, path):
    parts = path.split('/')
    node = tracker[parts[0]]
    for part in parts[1:]:
        node = node['subgroups'][part]
    return node


def main():
    with urllib.request.urlopen(TRACKER_URL, timeout=60) as response:
        raw = response.read()
    tracker = json.loads(raw)
    base = json.loads((ROOT / 'gen7-source-plan.json').read_text(encoding='utf-8'))
    selected = []
    jobs = {}
    for entry in base['entries']:
        if all(entry['sourceListed'].values()):
            continue
        node = node_at(tracker, entry['sourcePath'])
        newly_listed = [motion for motion in ('Idle', 'Walk')
                        if not entry['sourceListed'][motion] and motion in node.get('sprite_files', {})]
        if not newly_listed:
            continue
        folder = ROOT / 'forms/gen7-updated' / entry['appKey'] / entry['color']
        for name in ('AnimData.xml', 'Idle-Anim.png', 'Walk-Anim.png', 'credits.txt'):
            if name.endswith('-Anim.png') and name.split('-')[0] not in node['sprite_files']:
                continue
            url = f'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/{REVISION}/sprite/{entry["sourcePath"]}/{name}'
            jobs[str(folder / name)] = (url, folder / name)
        selected.append({'appKey': entry['appKey'], 'color': entry['color'], 'sourcePath': entry['sourcePath'],
                         'folder': folder.relative_to(ROOT).as_posix(), 'newlyListed': newly_listed})
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        files = list(pool.map(fetch, jobs.values()))
    for entry in selected:
        folder = ROOT / entry['folder']
        entry['audit'] = {motion: inspect(folder, motion) for motion in ('Idle', 'Walk')}
    output = {'sourceCommit': REVISION, 'trackerUrl': TRACKER_URL,
              'trackerSha256': hashlib.sha256(raw).hexdigest(), 'files': files, 'entries': selected}
    (ROOT / 'gen7-updated-source-manifest.json').write_text(json.dumps(output, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Updated variants:', len(selected), 'fetched:', len(files),
          'valid motions:', sum(x['audit'][a]['status'] == 'structurally-valid'
                                for x in selected for a in x['newlyListed']))
    if any(item['status'] == 'error' for item in files):
        raise SystemExit('Network errors while obtaining updated sources')


if __name__ == '__main__':
    main()
