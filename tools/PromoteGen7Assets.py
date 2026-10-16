"""Copy pinned Gen7 assets and separately traced review corrections into the app.

This records provenance, but does not claim full visual review or public
redistribution permission. Existing 1-6 generation files are untouched.
"""

import csv
import hashlib
import json
import shutil
from collections import defaultdict
from pathlib import Path

from PromoteGen6Assets import TYPE_NAMES, copy_checked, write_checked


PROJECT = Path(__file__).resolve().parents[1]
RESEARCH = PROJECT / 'research/gen5-9-sprites'
ASSETS = PROJECT / 'assets'
TARGET = ASSETS / 'pokemon/gen7'
CORRECTIONS = RESEARCH / 'review-corrections-gen7/manifest.json'


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def install_correction(source, target, new_hash, old_hash, prior_hash=None):
    if not source.is_file() or digest(source) != new_hash:
        raise ValueError('Missing or changed review correction: ' + str(source))
    if target.exists():
        current = digest(target)
        if current == new_hash:
            return
        if current != old_hash and current != prior_hash:
            raise ValueError('Refusing to replace unknown app sprite: ' + str(target))
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, target)
    assert digest(target) == new_hash


def app_types(key, form, pokemon_types):
    """Silvally's Memory type belongs to its form, not base pokemon 773."""
    if key.startswith('silvally_'):
        form_type = form['form_identifier']
        assert form['identifier'] == key.replace('_', '-')
        assert form_type in TYPE_NAMES.values()
        assert pokemon_types == {1: 'normal'}
        return form_type, ''
    return pokemon_types[1], pokemon_types.get(2, '')


def read_csv(path):
    with path.open(encoding='utf-8', newline='') as stream:
        return list(csv.DictReader(stream))


def ancestors(key, by_key):
    result = []
    seen = set()
    while key:
        if key in seen:
            raise ValueError('Cyclic Gen7 evolution: ' + key)
        seen.add(key)
        result.append(key)
        row = by_key.get(key)
        key = row['evolution_from'] if row else ''
    result.reverse()
    assert 1 <= len(result) <= 3
    return result


def main():
    scope = [row for row in read_csv(RESEARCH / 'gen7-scope.csv') if row['decision'] == 'include']
    prepared = json.loads((RESEARCH / 'gen7-prepared-manifest.json').read_text(encoding='utf-8'))
    source = {row['appKey']: row for row in prepared['entries']}
    assert len(scope) == len(source) == 157
    correction_manifest = json.loads(CORRECTIONS.read_text(encoding='utf-8'))
    corrections = {(row['key'], row['kind']): row for row in correction_manifest['records']}
    assert len(corrections) == len(correction_manifest['records']) == 36
    provenance_path = TARGET / 'provenance.json'
    previous = json.loads(provenance_path.read_text(encoding='utf-8'))
    previous_by_key = {(row['form'], row['kind']): row for row in previous}
    assert len(previous_by_key) == len(previous)
    species = {int(row['id']): row for row in read_csv(RESEARCH / 'metadata/pokemon_species.csv')}
    forms = {int(row['id']): row for row in read_csv(RESEARCH / 'metadata/pokemon_forms.csv')}
    pokemon = {int(row['id']): row for row in read_csv(RESEARCH / 'metadata/pokemon.csv')}
    types = defaultdict(dict)
    for row in read_csv(RESEARCH / 'metadata/pokemon_types.csv'):
        types[int(row['pokemon_id'])][int(row['slot'])] = TYPE_NAMES[int(row['type_id'])]
    data_lines = ['key,number,name,type1,type2,rarity,sprite']
    provenance = []
    for row in scope:
        key, number = row['app_key'], int(row['number'])
        form_id = int(row['pokemon_form_id'])
        pokemon_id = int(forms[form_id]['pokemon_id'])
        assert int(pokemon[pokemon_id]['species_id']) == number
        name = row['korean_species_name']
        if row['korean_form_name']:
            name += ' (' + row['korean_form_name'] + ')'
        assert name and ',' not in name
        rarity = ('mythical' if species[number]['is_mythical'] == '1' else
                  'legendary' if species[number]['is_legendary'] == '1' else 'normal')
        # Ultra Beasts follow the pinned species flags: they are not silently
        # reclassified into the rare draw group or legendary visual material.
        type1, type2 = app_types(key, forms[form_id], types[pokemon_id])
        data_lines.append(','.join((key, str(number), name, type1, type2, rarity, key)))
        outputs = source[key]['outputs']
        for kind in sorted(set(outputs) | {name for form, name in corrections if form == key}):
            output = outputs.get(kind)
            correction = corrections.get((key, kind))
            target = TARGET / key / (kind + '.gif')
            if correction:
                base_kind = ('normal_' + kind[6:]) if ((key.startswith('minior_') and key != 'minior_meteor') or key == 'marshadow') and kind.startswith('shiny_') else kind
                base = source[key]['outputs'][base_kind]
                assert correction['source'] == base['file'] and correction['sourceSha256'] == base['sha256']
                prior = previous_by_key.get((key, kind))
                prior_hash = prior['sha256'] if key == 'marshadow' and prior and prior.get('sourceKind') == 'review-correction' and \
                    prior.get('baseSource') == base['file'] and prior.get('baseSha256') == base['sha256'] else None
                install_correction(PROJECT / correction['file'], target, correction['sha256'],
                                   output['sha256'] if output else '', prior_hash)
                provenance.append({'form': key, 'kind': kind, 'source': correction['file'],
                                   'target': target.relative_to(PROJECT).as_posix(),
                                   'sha256': correction['sha256'], 'sourceKind': 'review-correction',
                                   'baseSource': base['file'], 'baseSha256': base['sha256']})
            else:
                source_file = PROJECT / output['file']
                current_hash = copy_checked(source_file, target, output['sha256'])
                provenance.append({'form': key, 'kind': kind, 'source': output['file'],
                                   'target': target.relative_to(PROJECT).as_posix(),
                                   'sha256': current_hash, 'sourceKind': 'pinned-prepared'})
    keys = {row['app_key'] for row in scope}
    by_key = {row['app_key']: row for row in scope}
    paths = set()
    for row in scope:
        children = row['evolution_to'].split('|') if row['evolution_to'] else []
        if children:
            for child in children:
                assert child in by_key and by_key[child]['evolution_from'] == row['app_key']
        else:
            paths.add(tuple(ancestors(row['app_key'], by_key)))
    assert {key for path in paths for key in path if key in keys} == keys
    path_lines = ['base,stage1,stage2']
    path_lines.extend(','.join(list(path) + [''] * (3 - len(path))) for path in sorted(paths))
    assert len(data_lines) == 158 and len(provenance) == 789
    write_checked(ASSETS / 'pokemon-gen7-data.csv', '\n'.join(data_lines) + '\n')
    write_checked(ASSETS / 'pokemon-gen7-paths.csv', '\n'.join(path_lines) + '\n')
    if previous != provenance:
        expected_old = []
        for appearance in scope:
            key = appearance['app_key']
            for kind, output in source[key]['outputs'].items():
                expected_old.append({'form': key, 'kind': kind, 'source': output['file'],
                                     'target': (TARGET / key / (kind + '.gif')).relative_to(PROJECT).as_posix(),
                                     'sha256': output['sha256'], 'sourceKind': 'pinned-prepared'})
        if previous != expected_old:
            assert len(previous) == len(provenance)
            for old, new in zip(previous, provenance):
                if old == new:
                    continue
                if (new['form'], new['kind']) not in {
                        ('marshadow', 'normal_idle'), ('marshadow', 'normal_walk'),
                        ('marshadow', 'shiny_idle'), ('marshadow', 'shiny_walk')} or \
                        {field: value for field, value in old.items() if field != 'sha256'} != \
                        {field: value for field, value in new.items() if field != 'sha256'}:
                    raise ValueError('Refusing to replace unknown Gen7 provenance')
        with provenance_path.open('w', encoding='utf-8', newline='\n') as stream:
            stream.write(json.dumps(provenance, ensure_ascii=False, indent=2) + '\n')
    print('Promoted', len(scope), 'Gen7 forms /', len({int(row['number']) for row in scope}),
          'National Dex species /', len(provenance), 'GIFs /', len(paths), 'evolution paths')


if __name__ == '__main__':
    main()
