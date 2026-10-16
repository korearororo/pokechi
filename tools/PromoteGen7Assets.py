"""Copy pinned Gen7 review assets into the personal app without image edits.

This records provenance, but does not claim full visual review or public
redistribution permission. Existing 1-6 generation files are untouched.
"""

import csv
import hashlib
import json
from collections import defaultdict
from pathlib import Path

from PromoteGen6Assets import TYPE_NAMES, copy_checked, write_checked


PROJECT = Path(__file__).resolve().parents[1]
RESEARCH = PROJECT / 'research/gen5-9-sprites'
ASSETS = PROJECT / 'assets'
TARGET = ASSETS / 'pokemon/gen7'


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
        for kind, output in source[key]['outputs'].items():
            source_file = PROJECT / output['file']
            target = TARGET / key / (kind + '.gif')
            digest = copy_checked(source_file, target, output['sha256'])
            provenance.append({'form': key, 'kind': kind, 'source': output['file'],
                               'target': target.relative_to(PROJECT).as_posix(),
                               'sha256': digest, 'sourceKind': 'pinned-prepared'})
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
    assert len(data_lines) == 158 and len(provenance) == 782
    write_checked(ASSETS / 'pokemon-gen7-data.csv', '\n'.join(data_lines) + '\n')
    write_checked(ASSETS / 'pokemon-gen7-paths.csv', '\n'.join(path_lines) + '\n')
    write_checked(TARGET / 'provenance.json', json.dumps(provenance, ensure_ascii=False, indent=2) + '\n')
    print('Promoted', len(scope), 'Gen7 forms /', len({int(row['number']) for row in scope}),
          'National Dex species /', len(provenance), 'GIFs /', len(paths), 'evolution paths')


if __name__ == '__main__':
    main()
