"""Verify Gen7 app registration and emit the dot handoff matrix without UI.

Structure, metadata, hash and GIF checks here do not replace visual review.
"""

import argparse
import csv
import hashlib
import json
from collections import Counter, defaultdict
from pathlib import Path

from PIL import Image, ImageSequence

from PromoteGen6Assets import TYPE_NAMES
from PromoteGen7Assets import app_types


PROJECT = Path(__file__).resolve().parents[1]
RESEARCH = PROJECT / 'research/gen5-9-sprites'
ASSETS = PROJECT / 'assets'
KINDS = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')


def rows(path):
    with path.open(encoding='utf-8', newline='') as stream:
        return list(csv.DictReader(stream))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def verify_evolution_paths(scope, data, paths):
    path_groups = [tuple(value for value in (row['base'], row['stage1'], row['stage2']) if value)
                   for row in paths]
    assert len(path_groups) == len(set(path_groups))
    assert all(len(path) == len(set(path)) for path in path_groups), 'Cycle in Gen7 path'
    registered = {row['key'] for row in data}
    assert registered <= {key for path in path_groups for key in path}
    assert {'pikachu', 'exeggcute', 'cubone'} <= {key for path in path_groups for key in path}
    actual_edges = {(left, right) for path in path_groups for left, right in zip(path, path[1:])}
    expected_edges = {(row['evolution_from'], row['app_key']) for row in scope
                      if row['evolution_from']}
    expected_edges.update((row['app_key'], next_key) for row in scope
                          for next_key in row['evolution_to'].split('|') if next_key)
    assert actual_edges == expected_edges, 'Gen7 evolution edges differ from approved scope'
    positions = defaultdict(set)
    for path in path_groups:
        for index, key in enumerate(path):
            positions[key].add(index)
    assert all(len(positions[row['app_key']]) == 1 for row in scope), \
        'Gen7 form appears at multiple evolution stages'
    assert all((0 in positions[row['app_key']]) ==
               (row['selection_rule'] in ('egg', 'independent-form')) for row in scope), \
        'Gen7 egg/evolution selection order differs from approved scope'
    return actual_edges


def save_review_matrix(destination, matrix):
    prior = rows(destination) if destination.exists() else []
    review_fields = ('visualReview', 'reviewer', 'reviewedAt', 'reviewNote')
    reviewed = bool(prior) and any(row['visualReview'] != 'pending-dot-cloud-pc' or
                                   any(row[field] for field in review_fields[1:]) for row in prior)
    if reviewed:
        assert len(prior) == len(matrix), 'Reviewed matrix shape changed'
        for before, current in zip(prior, matrix):
            assert all(before[field] == str(value) for field, value in current.items()
                       if field not in review_fields), 'Reviewed matrix source changed; reconcile manually'
    else:
        with destination.open('w', encoding='utf-8', newline='') as stream:
            writer = csv.DictWriter(stream, fieldnames=list(matrix[0]), lineterminator='\n')
            writer.writeheader()
            writer.writerows(matrix)
    return reviewed


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--built-root', type=Path, help='also audit a built personal app folder')
    args = parser.parse_args()
    scope = [row for row in rows(RESEARCH / 'gen7-scope.csv') if row['decision'] == 'include']
    data = rows(ASSETS / 'pokemon-gen7-data.csv')
    paths = rows(ASSETS / 'pokemon-gen7-paths.csv')
    manifest = json.loads((RESEARCH / 'gen7-prepared-manifest.json').read_text(encoding='utf-8'))
    provenance = json.loads((ASSETS / 'pokemon/gen7/provenance.json').read_text(encoding='utf-8'))
    prepared = {row['appKey']: row for row in manifest['entries']}
    correction_manifest = json.loads((RESEARCH / 'review-corrections-gen7/manifest.json').read_text(encoding='utf-8'))
    corrections = {(row['key'], row['kind']): row for row in correction_manifest['records']}
    records = {(row['form'], row['kind']): row for row in provenance}
    references = json.loads((RESEARCH / 'gen7-reference-manifest.json').read_text(encoding='utf-8'))
    by_reference = {(row['appKey'], row['color']): row for row in references['results']}
    assert len(scope) == len(data) == len(prepared) == 157
    assert len(provenance) == len(records) == 789
    assert len(corrections) == len(correction_manifest['records']) == 36
    assert len(by_reference) == 314
    assert len({int(row['number']) for row in scope}) == 108
    assert len(paths) == 117
    species = {int(row['id']): row for row in rows(RESEARCH / 'metadata/pokemon_species.csv')}
    forms = {int(row['id']): row for row in rows(RESEARCH / 'metadata/pokemon_forms.csv')}
    pokemon = {int(row['id']): row for row in rows(RESEARCH / 'metadata/pokemon.csv')}
    type_source = defaultdict(dict)
    for row in rows(RESEARCH / 'metadata/pokemon_types.csv'):
        type_source[int(row['pokemon_id'])][int(row['slot'])] = TYPE_NAMES[int(row['type_id'])]
    verify_evolution_paths(scope, data, paths)
    theme = ASSETS / 'generation-themes/gen7-sun-moon.png'
    theme_hash = digest(theme)
    matrix = []
    counts = Counter()
    for expected, item in zip(scope, data):
        key, number = expected['app_key'], int(expected['number'])
        assert item['key'] == item['sprite'] == key and int(item['number']) == number
        form_id = int(expected['pokemon_form_id'])
        pokemon_id = int(forms[form_id]['pokemon_id'])
        assert int(pokemon[pokemon_id]['species_id']) == number
        name = expected['korean_species_name'] + (' (' + expected['korean_form_name'] + ')'
                                                    if expected['korean_form_name'] else '')
        rarity = ('mythical' if species[number]['is_mythical'] == '1' else
                  'legendary' if species[number]['is_legendary'] == '1' else 'normal')
        assert item['name'] == name and item['rarity'] == rarity
        assert (item['type1'], item['type2']) == app_types(key, forms[form_id], type_source[pokemon_id])
        assert item['name'] and all(word not in item['name'] for word in ('None', 'null'))
        assert (key, 'normal_idle') in records and (key, 'shiny_walk') in records
        outputs = dict(prepared[key]['outputs'])
        for (form, kind), correction in corrections.items():
            if form == key:
                base_kind = ('normal_' + kind[6:]) if ((key.startswith('minior_') and key != 'minior_meteor') or key == 'marshadow') and kind.startswith('shiny_') else kind
                base = prepared[key]['outputs'][base_kind]
                assert correction['source'] == base['file'] and correction['sourceSha256'] == base['sha256']
                outputs[kind] = {'file': correction['file'], 'sha256': correction['sha256'],
                                 'durationMs': correction['durationMs']}
        for kind, output in outputs.items():
            record = records[(key, kind)]
            asset = PROJECT / record['target']
            source = PROJECT / record['source']
            assert asset.is_file() and source.is_file()
            assert record['source'] == output['file'] and digest(source) == digest(asset) == record['sha256'] == output['sha256']
            with Image.open(asset) as gif:
                assert gif.format == 'GIF' and gif.info.get('loop') == 0
                assert 1 <= gif.width <= 256 and 1 <= gif.height <= 256
                decoded = [(frame.convert('RGBA').copy(), frame.info['duration'])
                           for frame in ImageSequence.Iterator(gif)]
            assert decoded and sum(duration for _, duration in decoded) == output['durationMs']
            assert all(duration > 0 and frame.getbbox() is not None for frame, duration in decoded)
            counts[kind] += 1
        for color in ('normal', 'shiny'):
            reference = by_reference[(key, color)]
            reference_path = RESEARCH / reference['file']
            assert reference['status'] == 'available' and digest(reference_path) == reference['sha256']
            for motion, direction in (('idle', 'front'), ('walk', 'right'), ('walk', 'left')):
                kind = color + '_' + motion
                if direction == 'left' and kind + '_left' in outputs:
                    kind += '_left'
                    policy = 'native-left'
                else:
                    policy = 'front-fixed' if motion == 'idle' else 'source-right' if direction == 'right' else 'horizontal-mirror'
                record = records[(key, kind)]
                matrix.append({'number': number, 'key': key, 'name': name,
                               'type1': item['type1'], 'type2': item['type2'], 'rarity': rarity,
                               'color': color, 'motion': motion, 'direction': direction,
                               'directionMethod': policy,
                               'asset': record['target'], 'sha256': record['sha256'],
                               'source': record['source'],
                               'referenceImage': reference_path.relative_to(PROJECT).as_posix(),
                               'referenceSha256': reference['sha256'],
                               'referenceSourceUrl': reference['url'],
                               'theme': theme.relative_to(PROJECT).as_posix(), 'themeSha256': theme_hash,
                               'totemSizeReview': 'totem' in key,
                               'visualReview': 'pending-dot-cloud-pc',
                               'reviewer': '', 'reviewedAt': '', 'reviewNote': ''})
    assert len(matrix) == 942 and all(counts[kind] == 157 for kind in KINDS)
    assert counts['normal_walk_left'] + counts['shiny_walk_left'] == 161
    assert Counter(row['directionMethod'] for row in matrix)['native-left'] == 161
    if args.built_root:
        built = args.built_root.resolve()
        assert (built / 'Pokechi.exe').is_file()
        for name in ('pokemon-gen7-data.csv', 'pokemon-gen7-paths.csv'):
            assert digest(built / 'assets' / name) == digest(ASSETS / name)
        assert digest(built / 'assets/generation-themes/gen7-sun-moon.png') == theme_hash
        for record in provenance:
            relative = Path(record['target']).relative_to('assets')
            assert digest(built / 'assets' / relative) == record['sha256']
    destination = RESEARCH / 'gen7-app-review-matrix.csv'
    reviewed = save_review_matrix(destination, matrix)
    print('Verified app:', len(scope), 'forms,', len(provenance), 'GIFs,',
          len(matrix), 'review cases;' + (' built tree checked;' if args.built_root else ''),
          'review entries preserved' if reviewed else 'screen review pending')


if __name__ == '__main__':
    main()
