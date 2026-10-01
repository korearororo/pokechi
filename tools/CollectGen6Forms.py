"""Collect pinned Gen6 source sheets and credits; missing art remains missing."""
import concurrent.futures
import json
from CollectGen5Forms import ROOT, fetch
from AuditSpriteSheets import inspect


def main():
    plan = json.loads((ROOT / 'gen6-form-plan.json').read_text(encoding='utf-8'))
    commit = plan['source']['commit']
    jobs, variants = [], []
    for entry in plan['entries']:
        if entry['alreadyInApp']:
            continue
        for color, source in entry['variants'].items():
            number = str(entry['number']).zfill(4)
            original = number if color == 'normal' else number + '/0000/0001'
            folder = ROOT / 'pmd' / 'gen6' / number / color if source['sourcePath'] == original else ROOT / 'forms' / 'gen6' / entry['identifier'] / color
            for name in ('AnimData.xml', 'Idle-Anim.png', 'Walk-Anim.png', 'credits.txt'):
                if not source['idleListed'] and not source['walkListed']:
                    continue
                if name == 'Idle-Anim.png' and not source['idleListed']:
                    continue
                if name == 'Walk-Anim.png' and not source['walkListed']:
                    continue
                jobs.append(('https://raw.githubusercontent.com/PMDCollab/SpriteCollab/' + commit + '/sprite/' + source['sourcePath'] + '/' + name, folder / name))
            variants.append({'identifier': entry['identifier'], 'number': entry['number'], 'variant': color,
                             'sourcePath': source['sourcePath'], 'folder': folder.relative_to(ROOT).as_posix(),
                             'credits': source['credits']})
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        files = list(pool.map(fetch, jobs))
    for variant in variants:
        variant['animations'] = {name: inspect(ROOT / variant['folder'], name) for name in ('Idle', 'Walk')}
    errors = [file for file in files if file['status'] == 'error']
    complete = sum(all(v['animations'][a]['status'] == 'structurally-valid'
                       for v in variants if v['identifier'] == e['identifier'] for a in ('Idle', 'Walk'))
                   for e in plan['entries'] if not e['alreadyInApp'])
    payload = {'sourceCommit': commit, 'files': files, 'variants': variants, 'structurallyCompleteAppearances': complete,
               'note': 'Raw source collection and structural checks only; not visual approval, export, or app integration.'}
    (ROOT / 'gen6-collected-forms.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    states = [a['status'] for v in variants for a in v['animations'].values()]
    print({state: states.count(state) for state in sorted(set(states))})
    print('Complete source sets:', complete, '/', plan['newAppearances'], '; network errors:', len(errors))
    if errors:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
