"""Headless Gen6 registration, asset and review-matrix audit.

Static checks here establish exact bytes and declared UI behavior. A separate
visual review is required for perceived anatomy, motion and layout.
"""

import csv
import hashlib
import json
import shutil
import sys
from collections import Counter, defaultdict
from pathlib import Path

from PIL import Image

from CorrectGen6PumpkabooHighlight import correct_bytes


ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / 'assets'
RESEARCH = ROOT / 'research/gen5-9-sprites'
KINDS = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')
PALETTES = {
    716: ('3A587B', 'D8CA90'), 717: ('252C37', 'B43F4C'),
    718: ('4C8567', '272D34'), 719: ('E6D5E2', '90D3DB'),
    720: ('C29783', '6F4FA0'), 721: ('B75F3D', '3997B3'),
}


def read_csv(path):
    with path.open(encoding='utf-8', newline='') as stream:
        return list(csv.DictReader(stream))


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    rows = read_csv(ASSETS / 'pokemon-gen6-data.csv')
    assert len(rows) == 119
    assert {int(row['number']) for row in rows} == set(range(650, 722))
    assert len({row['key'] for row in rows}) == 119
    assert len({row['name'] for row in rows}) == 119
    assert {row['sprite'] for row in rows if row['number'] == '711'} == {'gourgeist-average'}
    names = {(int(row['pokemon_species_id']), int(row['local_language_id'])): row['name']
             for row in read_csv(RESEARCH / 'metadata/pokemon_species_names.csv')}
    rarity_source = {int(row['id']): row for row in read_csv(RESEARCH / 'metadata/pokemon_species.csv')}
    reference_types = defaultdict(dict)
    for row in read_csv(RESEARCH / 'metadata/pokemon_types.csv'):
        reference_types[int(row['pokemon_id'])][int(row['slot'])] = int(row['type_id'])
    pokemon = {int(row['id']): int(row['species_id']) for row in read_csv(RESEARCH / 'metadata/pokemon.csv')}
    forms = {int(row['id']): row for row in read_csv(RESEARCH / 'metadata/pokemon_forms.csv')}
    plan = {row['identifier']: row for row in json.loads((RESEARCH / 'gen6-form-plan.json').read_text(encoding='utf-8'))['entries']}
    source_records = json.loads((ASSETS / 'pokemon/gen6/provenance.json').read_text(encoding='utf-8'))
    sources = {(row['form'], row['kind']): row for row in source_records}
    assert len(sources) == 478
    assert (ASSETS / 'generation-themes/gen6-xy.png').is_file()
    theme_hash = sha(ASSETS / 'generation-themes/gen6-xy.png')
    paths = read_csv(ASSETS / 'pokemon-gen6-paths.csv')
    path_keys = {key for path in paths for key in path.values() if key}
    assert path_keys == {row['key'] for row in rows} | {'eevee'}
    assert any(path['base'] == 'eevee' and path['stage1'] == 'sylveon' for path in paths)
    assert next(path for path in paths if path['base'] == 'floette_eternal')['stage1'] == ''
    matrix = []
    asset_count = Counter()
    for row in rows:
        number, form = int(row['number']), row['sprite']
        assert row['key'] == form.replace('-', '_')
        assert row['name'].startswith(names[(number, 3)])
        assert (row['rarity'] == 'legendary') == (rarity_source[number]['is_legendary'] == '1')
        assert (row['rarity'] == 'mythical') == (rarity_source[number]['is_mythical'] == '1')
        pokemon_id = int(forms[plan[form]['pokemonFormId']]['pokemon_id'])
        assert pokemon[pokemon_id] == number
        # The catalog CSV uses the established English type identifiers.
        expected_slots = set(reference_types[pokemon_id])
        assert expected_slots == ({1, 2} if row['type2'] else {1})
        if row['rarity'] != 'normal':
            assert number in PALETTES
        else:
            assert number not in PALETTES
        for kind in KINDS:
            source_record = sources[(form, kind)]
            asset = ROOT / source_record['target']
            source = ROOT / source_record['source']
            assert asset.is_file() and source.is_file()
            assert sha(asset) == source_record['sha256']
            if source_record['sourceKind'] == 'small-shiny-hair-palette-correction':
                assert sha(source) == source_record['sourceSha256']
                assert correct_bytes(source.read_bytes())[0] == asset.read_bytes()
            else:
                assert sha(source) == sha(asset)
            with Image.open(asset) as image:
                assert image.format == 'GIF' and 1 <= image.width <= 256 and 1 <= image.height <= 256
                frames = image.n_frames
                durations = []
                for index in range(frames):
                    image.seek(index)
                    assert image.convert('RGBA').getchannel('A').getbbox() is not None
                    durations.append(image.info.get('duration', 0))
                assert all(duration > 0 for duration in durations)
                if kind.endswith('walk'):
                    assert frames >= 2
            asset_count[kind] += 1
            for direction in ('right', 'left'):
                native = form == 'furfrou-debutante' and kind.endswith('walk') and direction == 'left'
                target = (ASSETS / 'pokemon/gen6' / form /
                          (kind + ('_left' if native else '') + '.gif'))
                assert target.is_file()
                if native:
                    left_record = sources[(form, kind + '_left')]
                    assert sha(target) == left_record['sha256']
                else:
                    assert sha(target) == source_record['sha256']
                matrix.append({
                    'number': number, 'form': form, 'key': row['key'], 'name': row['name'],
                    'types': [value for value in (row['type1'], row['type2']) if value],
                    'rarity': row['rarity'], 'color': kind.split('_')[0],
                    'motion': kind.split('_')[1], 'direction': direction,
                    'directionMethod': 'front-fixed' if kind.endswith('idle') else
                                       'native-left' if native else 'source-right' if direction == 'right' else 'horizontal-mirror',
                    'actualFacing': 'front' if kind.endswith('idle') else direction,
                    'sameOutputAsRight': kind.endswith('idle'),
                    'asset': target.relative_to(ROOT).as_posix(), 'sha256': sha(target),
                    'source': left_record['source'] if native else source_record['source'],
                    'sourceKind': left_record['sourceKind'] if native else source_record['sourceKind'],
                    'frames': frames, 'durationMs': sum(durations),
                    'cardTheme': 'assets/generation-themes/gen6-xy.png', 'cardThemeSha256': theme_hash,
                    'framePalette': PALETTES.get(number),
                    'frameMaterial': 'faceted' if number in (716, 717, 718) else 'jewel' if number in (719, 720, 721) else 'none',
                    'visualReview': 'pending-dot-screen-review',
                })
    assert len(matrix) == 952 and all(asset_count[k] == 119 for k in KINDS)
    assert sum(row['direction'] == 'left' and row['motion'] == 'idle' and
               row['directionMethod'] == 'front-fixed' and row['sameOutputAsRight']
               for row in matrix) == 238
    if sys.argv[1:] == ['--package']:
        target = ROOT / 'temp/gen6-app-review-20261012'
        assert not target.exists(), 'Refusing to overwrite review handoff'
        target.mkdir(parents=True)
        for filename in ('Pokechi.cs', 'PokemonCatalog.cs', 'tools/PromoteGen6Assets.py',
                         'tools/VerifyGen6Integration.py', 'tests/Gen6CatalogTests.cs',
                         'assets/pokemon-gen6-data.csv',
                         'assets/pokemon-gen6-paths.csv', 'assets/generation-themes/gen6-xy.png',
                         'research/gen5-9-sprites/gen6-form-plan.json',
                         'research/gen5-9-sprites/gen6-prepared-manifest.json',
                         'research/gen5-9-sprites/metadata/pokemon_species_names.csv',
                         'research/gen5-9-sprites/metadata/pokemon_species.csv',
                         'research/gen5-9-sprites/metadata/pokemon_types.csv',
                         'research/gen5-9-sprites/metadata/pokemon.csv',
                         'research/gen5-9-sprites/metadata/pokemon_forms.csv',
                         'research/gen5-9-sprites/licenses/SpriteCollab-LICENSE.md',
                         'research/gen5-9-sprites/licenses/SpriteCollab-credit_names.txt',
                         'research/gen5-9-sprites/supplement-gen6-v4-20261012/manifest.json',
                         'research/gen5-9-sprites/supplement-gen6-v4-20261012/source-records.json',
                         'research/design-archive/legendary-material-palette.html'):
            destination = target / filename
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(ROOT / filename, destination)
        shutil.copytree(ASSETS / 'pokemon/gen6', target / 'assets/pokemon/gen6')
        shutil.copytree(RESEARCH / 'supplement-gen6-v4-20261012/references',
                        target / 'research/gen5-9-sprites/supplement-gen6-v4-20261012/references')
        for source_record in source_records:
            filename = source_record['source']
            destination = target / filename
            if not destination.exists():
                destination.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(ROOT / filename, destination)
        (target / 'REVIEW_MATRIX.json').write_text(json.dumps(matrix, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
        print('Packaged:', target, 'matrix cases:', len(matrix))
    elif sys.argv[1:] == ['--refresh-matrix']:
        target = ROOT / 'temp/gen6-app-review-20261012/REVIEW_MATRIX.json'
        assert target.is_file(), 'Review handoff does not exist'
        target.write_text(json.dumps(matrix, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    elif sys.argv[1:]:
        raise SystemExit('Only --package, --refresh-matrix or no argument supported')
    print('PASS: 72 species / 119 forms / 478 GIFs / 952 color-motion-direction cases')
    print('NOT COMPLETE: GUI/card rendering and artwork appearance review')


if __name__ == '__main__':
    main()
