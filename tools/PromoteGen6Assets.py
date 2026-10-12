"""Promote pinned, existing Gen6 research GIFs to the local app tree.

The source inventory and reference hashes remain in research/. This does not
declare the artwork visually approved or suitable for redistribution.
"""

import csv
import hashlib
import json
import shutil
from collections import defaultdict
from pathlib import Path

from CorrectGen6PumpkabooHighlight import correct_bytes


ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research/gen5-9-sprites'
ASSETS = ROOT / 'assets'
TARGET = ASSETS / 'pokemon/gen6'
KINDS = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')
TYPE_NAMES = {
    1: 'normal', 2: 'fighting', 3: 'flying', 4: 'poison', 5: 'ground',
    6: 'rock', 7: 'bug', 8: 'ghost', 9: 'steel', 10: 'fire', 11: 'water',
    12: 'grass', 13: 'electric', 14: 'psychic', 15: 'ice', 16: 'dragon',
    17: 'dark', 18: 'fairy',
}


def rows(name):
    with (RESEARCH / 'metadata' / name).open(encoding='utf-8', newline='') as stream:
        return list(csv.DictReader(stream))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def copy_checked(source, destination, expected, derived=None):
    if not source.is_file() or digest(source) != expected:
        raise ValueError('Missing or modified source: ' + str(source))
    output_hash = hashlib.sha256(derived).hexdigest() if derived is not None else expected
    if destination.exists():
        if digest(destination) != output_hash:
            raise ValueError('Refusing to overwrite existing app asset: ' + str(destination))
        return output_hash
    destination.parent.mkdir(parents=True, exist_ok=True)
    if derived is None:
        shutil.copy2(source, destination)
    else:
        destination.write_bytes(derived)
    return output_hash


def write_checked(destination, text):
    encoded = text.encode('utf-8')
    if destination.exists():
        if destination.read_bytes() != encoded:
            raise ValueError('Refusing to overwrite catalog data: ' + str(destination))
        return
    destination.write_bytes(encoded)


def write_provenance(destination, records):
    encoded = (json.dumps(records, ensure_ascii=False, indent=2) + '\n').encode('utf-8')
    if destination.exists() and destination.read_bytes() != encoded:
        before = json.loads(destination.read_text(encoding='utf-8'))
        assert len(before) == len(records)
        for old, new in zip(before, records):
            if (new['form'], new['kind']) in (('pumpkaboo-small', 'shiny_idle'),
                                              ('pumpkaboo-small', 'shiny_walk')):
                assert old['sha256'] == new['sourceSha256']
                assert old['sourceKind'] == 'prepared'
                assert old['source'] == new['source'] and old['target'] == new['target']
            else:
                assert old == new
    destination.write_bytes(encoded)


def main():
    plan = json.loads((RESEARCH / 'gen6-form-plan.json').read_text(encoding='utf-8'))
    prepared = json.loads((RESEARCH / 'gen6-prepared-manifest.json').read_text(encoding='utf-8'))
    prepared_by_id = {row['identifier']: row for row in prepared['entries']}
    entries = [row for row in plan['entries'] if 650 <= row['number'] <= 721
               and row['identifier'] not in ('gourgeist-small', 'gourgeist-large', 'gourgeist-super')]
    assert len(entries) == 119 and len({row['number'] for row in entries}) == 72
    species = {int(row['id']): row for row in rows('pokemon_species.csv')}
    names = {(int(row['pokemon_species_id']), int(row['local_language_id'])): row['name']
             for row in rows('pokemon_species_names.csv')}
    forms = {int(row['id']): row for row in rows('pokemon_forms.csv')}
    form_names = {(int(row['pokemon_form_id']), int(row['local_language_id'])): row['form_name']
                  for row in rows('pokemon_form_names.csv')}
    pokemon = {int(row['id']): row for row in rows('pokemon.csv')}
    type_rows = defaultdict(dict)
    for row in rows('pokemon_types.csv'):
        type_rows[int(row['pokemon_id'])][int(row['slot'])] = TYPE_NAMES[int(row['type_id'])]
    by_number = defaultdict(list)
    for entry in entries:
        by_number[entry['number']].append(entry)

    data_lines = ['key,number,name,type1,type2,rarity,sprite']
    provenance = []
    for entry in entries:
        key = entry['identifier']
        number = entry['number']
        form_id = entry['pokemonFormId']
        form = forms[form_id]
        pokemon_id = int(form['pokemon_id'])
        assert int(pokemon[pokemon_id]['species_id']) == number
        ko = names[(number, 3)]
        suffix = form_names.get((form_id, 3), '')
        if suffix and len(by_number[number]) > 1:
            ko += ' (' + suffix + ')'
        rarity = ('mythical' if species[number]['is_mythical'] == '1' else
                  'legendary' if species[number]['is_legendary'] == '1' else 'normal')
        type1 = type_rows[pokemon_id][1]
        type2 = type_rows[pokemon_id].get(2, '')
        assert ',' not in ko and ',' not in suffix
        data_lines.append(','.join((key.replace('-', '_'), str(number), ko,
                                    type1, type2, rarity, key)))
        source_kind = 'prepared'
        source_record = prepared_by_id[key]
        for kind in KINDS:
            if key == 'furfrou-diamond' and kind.startswith('shiny_'):
                source_kind = 'v4-diamond-proposal-selected'
                source = (RESEARCH / 'supplement-gen6-v4-20261012' /
                          'unselected-proposals' / key / (kind + '.gif'))
                expected = digest(source)
            elif source_record['status'] == 'exported-for-review':
                source_info = source_record['outputs'][kind]
                source = RESEARCH / source_info['file']
                expected = source_info['sha256']
            else:
                source_kind = 'v4-follower-correction'
                source = (RESEARCH / 'supplement-gen6-v4-20261012' /
                          'corrected-candidate-set' / key / (kind + '.gif'))
                expected = digest(source)
            destination = TARGET / key / (kind + '.gif')
            derived = None
            if key == 'pumpkaboo-small' and kind in ('shiny_idle', 'shiny_walk'):
                derived, _ = correct_bytes(source.read_bytes())
                source_kind = 'small-shiny-hair-palette-correction'
            output_hash = copy_checked(source, destination, expected, derived)
            provenance.append({'form': key, 'kind': kind, 'source': source.relative_to(ROOT).as_posix(),
                               'target': destination.relative_to(ROOT).as_posix(), 'sha256': output_hash,
                               **({'sourceSha256': expected} if derived is not None else {}),
                               'sourceKind': source_kind})
        if key == 'furfrou-debutante':
            # The native left-facing source is independent of the right-facing walk.
            manifest = json.loads((RESEARCH / 'supplement-gen6-v4-20261012/manifest.json').read_text(encoding='utf-8'))
            left = [record for record in manifest['forms'] if record['identifier'] == key][0]['files']
            for color in ('normal', 'shiny'):
                source = RESEARCH / 'supplement-gen6-v4-20261012/corrected-candidate-set' / key / (color + '_walk_left.gif')
                if source.exists():
                    destination = TARGET / key / (color + '_walk_left.gif')
                    copy_checked(source, destination, digest(source))
                    provenance.append({'form': key, 'kind': color + '_walk_left',
                                       'source': source.relative_to(ROOT).as_posix(),
                                       'target': destination.relative_to(ROOT).as_posix(), 'sha256': digest(source),
                                       'sourceKind': 'native-left'})

    # One evolution path per registered appearance. Preserve colour/pattern
    # within matching families; otherwise use the registered base stage.
    path_lines = ['base,stage1,stage2']
    seen_paths = set()
    for entry in entries:
        if entry['identifier'] == 'sylveon':
            # Eevee predates Gen6; its new branch must remain an evolution.
            padded = 'eevee,sylveon,'
            if padded not in seen_paths:
                seen_paths.add(padded)
                path_lines.append(padded)
            continue
        ancestry = []
        number = entry['number']
        if entry['identifier'] == 'floette-eternal':
            # AZ's Eternal Flower Floette is not the red flower evolution.
            ancestry = [number]
        else:
            while number and number in species and int(species[number]['generation_id']) == 6:
                ancestry.append(number)
                parent = species[number]['evolves_from_species_id']
                number = int(parent) if parent else 0
        ancestry.reverse()
        suffix = entry['identifier'].split('-', 1)[1] if '-' in entry['identifier'] else ''
        keys = []
        for stage in ancestry:
            variants = by_number[stage]
            selected = next((row for row in variants if suffix and row['identifier'].endswith('-' + suffix)), variants[0])
            keys.append(selected['identifier'].replace('-', '_'))
        assert 1 <= len(keys) <= 3
        padded = ','.join(keys + [''] * (3 - len(keys)))
        if padded not in seen_paths:
            seen_paths.add(padded)
            path_lines.append(padded)
    # Ensure forms sharing a species all appear in at least one path.
    path_keys = {key for line in path_lines[1:] for key in line.split(',') if key}
    for entry in entries:
        key = entry['identifier'].replace('-', '_')
        if key not in path_keys:
            path_lines.append(key + ',,')
            path_keys.add(key)
    assert len(data_lines) == 120 and len(provenance) == 478
    write_checked(ASSETS / 'pokemon-gen6-data.csv', '\n'.join(data_lines) + '\n')
    write_checked(ASSETS / 'pokemon-gen6-paths.csv', '\n'.join(path_lines) + '\n')
    write_provenance(TARGET / 'provenance.json', provenance)
    print('Promoted 119 Gen6 forms / 72 species /', len(provenance), 'GIFs')


if __name__ == '__main__':
    main()
