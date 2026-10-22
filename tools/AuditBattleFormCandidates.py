"""Read-only product audit; collect exact source references into a new research folder."""
import argparse
import concurrent.futures
import csv
import hashlib
import json
import re
import urllib.error
import urllib.request
from collections import Counter
from pathlib import Path

from PIL import Image
from AuditSpriteSheets import inspect

ROOT = Path(__file__).resolve().parents[1]
META = ROOT / 'research/gen5-9-sprites/metadata'
TARGETS = {'zacian-crowned': (888, 'Crowned_Sword'),
           'zamazenta-crowned': (889, 'Crowned_Shield'),
           'eternatus-eternamax': (890, 'Eternamax')}


def rows(path):
    with path.open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def request(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'Pokechi-Source-Audit'}), timeout=45).read()


def normalized(value):
    return ''.join(c for c in value.casefold() if c.isalnum())


def save_csv(path, records):
    if not records:
        return
    with path.open('w', encoding='utf-8-sig', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(records[0]))
        writer.writeheader()
        writer.writerows(records)


def collect(job):
    url, destination = job
    try:
        data = request(url)
        destination.parent.mkdir(parents=True, exist_ok=True)
        destination.write_bytes(data)
        return dict(url=url, file=destination.as_posix(), status='downloaded', bytes=len(data), sha256=digest(destination))
    except urllib.error.HTTPError as error:
        return dict(url=url, file=destination.as_posix(), status='http-' + str(error.code))
    except Exception as error:
        return dict(url=url, file=destination.as_posix(), status='request-failed', error=str(error))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--output', required=True)
    args = parser.parse_args()
    output = ROOT / args.output
    output.mkdir(parents=True, exist_ok=False)
    # Pin the actual tracker commit returned by upstream; no moving URLs in evidence.
    commit_url = 'https://api.github.com/repos/PMDCollab/SpriteCollab/commits?path=tracker.json&per_page=1'
    commits = json.loads(request(commit_url))
    revision = commits[0]['sha']
    tracker_url = f'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/{revision}/tracker.json'
    tracker_path = output / 'tracker.json'
    tracker_path.write_bytes(request(tracker_url))
    tracker = json.loads(tracker_path.read_text(encoding='utf-8'))
    source = dict(commit=revision, url=tracker_url, sha256=digest(tracker_path), commitLookup=commit_url)
    records, jobs = [], []
    for identifier, (number, name) in TARGETS.items():
        base = f'{number:04}'
        matches = [(key, node) for key, node in tracker[base]['subgroups'].items() if normalized(node['name']) == normalized(name)]
        if len(matches) != 1:
            raise ValueError(('Missing or ambiguous exact form', identifier))
        code, normal = matches[0]
        for color in ('normal', 'shiny'):
            path = f'{base}/{code}' + ('/0001' if color == 'shiny' else '')
            node = normal if color == 'normal' else normal.get('subgroups', {}).get('0001', {})
            folder = output / 'sources' / identifier / color
            record = dict(identifier=identifier, number=number, color=color, sourcePath=path,
                          sourceListed={a: a in node.get('sprite_files', {}) for a in ('Idle', 'Walk')},
                          credit=node.get('sprite_credit', {}), folder=folder.relative_to(ROOT).as_posix())
            records.append(record)
            # Even absent tracker entries are checked at their exact source paths.
            for filename in ('AnimData.xml', 'Idle-Anim.png', 'Walk-Anim.png', 'credits.txt'):
                jobs.append((f'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/{revision}/sprite/{path}/{filename}', folder / filename))
            jobs.append((f'https://play.pokemonshowdown.com/sprites/{"ani-shiny" if color == "shiny" else "ani"}/{identifier}.gif',
                         output / 'battle-references' / identifier / (color + '.gif')))
    with concurrent.futures.ThreadPoolExecutor(max_workers=6) as pool:
        files = list(pool.map(collect, jobs))
    cases = []
    for record in records:
        for animation in ('Idle', 'Walk'):
            detail = inspect(ROOT / record['folder'], animation)
            record[animation] = detail
            for direction, index in ((('front', 0),) if animation == 'Idle' else (('right', 2), ('left', 6))):
                directions = detail.get('directions', 0)
                pose_index = 0 if directions == 1 else index
                poses = detail.get('distinctPosesPerDirection', [])
                cases.append(dict(identifier=record['identifier'], color=record['color'], motion=animation.lower(),
                                  direction=direction, status=detail['status'], frames=detail.get('frames', ''),
                                  directions=directions, distinct_poses=poses[pose_index] if len(poses) > pose_index else '',
                                  source_path=record['sourcePath'], folder=record['folder'], sha256=detail.get('sha256', ''),
                                  note='source structure only; no art or app approval'))
        battle = output / 'battle-references' / record['identifier'] / (record['color'] + '.gif')
        if battle.exists():
            with Image.open(battle) as image:
                record['battleReference'] = dict(file=battle.relative_to(ROOT).as_posix(), sha256=digest(battle),
                                               size=list(image.size), frames=getattr(image, 'n_frames', 1),
                                               status='battle-animation-only-not-directional-walk')
    # Compare all pinned form metadata with actual registered app keys, not just Gen8.
    pokemon = {r['id']: r for r in rows(META / 'pokemon.csv')}
    names = {r['pokemon_species_id']: r['name'] for r in rows(META / 'pokemon_species_names.csv') if r['local_language_id'] == '3'}
    form_names = {r['pokemon_form_id']: r['form_name'] for r in rows(META / 'pokemon_form_names.csv') if r['local_language_id'] == '3'}
    versions = {r['id']: r for r in rows(META / 'version_groups.csv')}
    registered = set(re.findall(r'^    ([A-Za-z0-9_]+):\s*\{', (ROOT / 'assets/pokemon-data.js').read_text(encoding='utf-8'), re.M))
    input_files = [ROOT / 'assets/pokemon-data.js', META / 'pokemon_forms.csv', META / 'pokemon.csv', META / 'pokemon_form_names.csv', META / 'pokemon_species_names.csv', META / 'version_groups.csv']
    for generation in range(5, 10):
        path = ROOT / f'assets/pokemon-gen{generation}-data.csv'
        registered.update(r['key'] for r in rows(path)); input_files.append(path)
    for name in ('pokemon-battle-forms.csv', 'pokemon-special-forms.csv'):
        path = ROOT / 'assets' / name
        if path.exists():
            registered.update(r['key'] for r in rows(path)); input_files.append(path)
    registered_normalized = {normalized(k) for k in registered}
    inventory = []
    for form in rows(META / 'pokemon_forms.csv'):
        identifier = form['identifier']
        battle = form['is_battle_only'] == '1' or form['is_mega'] == '1' or identifier.endswith(('-primal', '-eternamax'))
        if not battle or normalized(identifier) in registered_normalized:
            continue
        number = pokemon[form['pokemon_id']]['species_id']
        category = 'mega' if form['is_mega'] == '1' else 'primal' if identifier.endswith('-primal') else 'gigantamax' if '-gmax' in identifier else 'requested-three' if identifier in TARGETS else 'other-transformation'
        inventory.append(dict(number=int(number), identifier=identifier, korean_name=names.get(number, ''),
                              korean_form=form_names.get(form['id'], ''), category=category,
                              introduced_generation=versions[form['introduced_in_version_group_id']]['generation_id'],
                              app_registered=False, metadata_form_id=form['id']))
    payload = dict(scope='3 requested forms source availability plus pinned-metadata missing battle forms; product/save unchanged',
                   source=source, inputs={p.relative_to(ROOT).as_posix(): digest(p) for p in input_files},
                   cases=cases, variants=records, downloads=files, missing_form_inventory=inventory,
                   counts=dict(cases=dict(Counter(r['status'] for r in cases)), missing_by_category=dict(Counter(r['category'] for r in inventory))))
    (output / 'audit.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    save_csv(output / 'requested-18-cases.csv', cases)
    save_csv(output / 'missing-battle-forms.csv', inventory)
    print(json.dumps(dict(output=output.as_posix(), source=source, counts=payload['counts']), ensure_ascii=False, indent=2))
    for record in records:
        print(record['identifier'], record['color'], {a: record[a]['status'] for a in ('Idle', 'Walk')}, record.get('battleReference', {}))


if __name__ == '__main__':
    main()
