"""Fetch pinned form sheets into research, preserving existing base sources.

Missing source entries stay missing. Network errors are distinct from 404s.
"""
import concurrent.futures
import hashlib
import json
import time
import urllib.error
import urllib.request
from pathlib import Path
from AuditSpriteSheets import inspect

ROOT = Path(__file__).resolve().parents[1] / 'research' / 'gen5-9-sprites'

def fetch(job):
    url, file = job
    if not file.exists():
        for attempt in range(3):
            try:
                with urllib.request.urlopen(url, timeout=30) as response:
                    data = response.read()
                file.parent.mkdir(parents=True, exist_ok=True)
                file.write_bytes(data)
                break
            except urllib.error.HTTPError as error:
                if error.code == 404:
                    return {'url': url, 'file': file.relative_to(ROOT).as_posix(), 'status': 'missing'}
                if attempt == 2:
                    return {'url': url, 'file': file.relative_to(ROOT).as_posix(), 'status': 'error', 'error': str(error)}
            except (OSError, TimeoutError) as error:
                if attempt == 2:
                    return {'url': url, 'file': file.relative_to(ROOT).as_posix(), 'status': 'error', 'error': str(error)}
            time.sleep(attempt + 1)
    return {'url': url, 'file': file.relative_to(ROOT).as_posix(), 'status': 'present',
            'sha256': hashlib.sha256(file.read_bytes()).hexdigest()}

def main():
    plan = json.loads((ROOT / 'gen5-form-plan.json').read_text(encoding='utf-8'))
    sha = plan['source']['commit']
    jobs, variants = [], []
    for entry in plan['entries']:
        for variant, source in entry['variants'].items():
            number = str(entry['number']).zfill(4)
            base_path = number if variant == 'normal' else number + '/0000/0001'
            folder = ROOT / 'pmd' / 'gen5' / number / variant if source['sourcePath'] == base_path else ROOT / 'forms' / 'gen5' / entry['identifier'] / variant
            for name in ('AnimData.xml', 'Idle-Anim.png', 'Walk-Anim.png', 'credits.txt'):
                if not source['idleListed'] and not source['walkListed']:
                    continue
                if name == 'Idle-Anim.png' and not source['idleListed']:
                    continue
                if name == 'Walk-Anim.png' and not source['walkListed']:
                    continue
                jobs.append(('https://raw.githubusercontent.com/PMDCollab/SpriteCollab/' + sha + '/sprite/' + source['sourcePath'] + '/' + name, folder / name))
            variants.append({'identifier': entry['identifier'], 'number': entry['number'], 'variant': variant,
                             'sourcePath': source['sourcePath'], 'folder': folder.relative_to(ROOT).as_posix(),
                             'credits': source['credits']})
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        files = list(pool.map(fetch, jobs))
    for variant in variants:
        folder = ROOT / variant['folder']
        variant['animations'] = {name: inspect(folder, name) for name in ('Idle', 'Walk')}
    errors = [f for f in files if f['status'] == 'error']
    payload = {'sourceCommit': sha, 'files': files, 'variants': variants,
               'note': 'Source files and structural validation only. Visual review and production export remain separate.'}
    (ROOT / 'gen5-collected-forms.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    states = [a['status'] for v in variants for a in v['animations'].values()]
    print({s: states.count(s) for s in sorted(set(states))})
    print('Downloaded/preserved', len(files), 'source files;', len(errors), 'network errors')
    if errors:
        raise SystemExit(1)

if __name__ == '__main__':
    main()
