"""Inventory Gen7 source art before any new pixel work or app integration.

--fetch downloads listed files from the pinned SpriteCollab commit, reusing
existing local sheets. Missing source animations remain explicitly missing.
The CSV covers normal/shiny, idle, walk-right and walk-left for every scoped
appearance; structural validity is not visual or motion approval.
"""

import argparse
import concurrent.futures
import csv
import hashlib
import json
from collections import Counter
from pathlib import Path

from PIL import Image, ImageOps

from AuditSpriteSheets import inspect
from CollectGen5Forms import fetch


PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research' / 'gen5-9-sprites'
SOURCE = json.loads((ROOT / 'metadata/sprite-tracker-source.json').read_text(encoding='utf-8'))
TRACKER_FILE = ROOT / 'metadata/sprite-tracker.json'
DEFAULT_FORMS = {'oricorio-baile', 'lycanroc-midday', 'wishiwashi-solo',
                 'silvally-normal', 'minior-red-meteor', 'mimikyu-disguised'}
ALIASES = {'zygarde-10': '10', 'necrozma-dusk': 'Dusk_Mane',
           'necrozma-dawn': 'Dawn_Wings', 'oricorio-pau': 'Pa_U'}


def read_csv(path):
    with path.open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))


def normalized(value):
    return ''.join(character for character in value.casefold() if character.isalnum())


def subgroup(tracker, number, wanted):
    options = [(code, node) for code, node in tracker[str(number).zfill(4)]['subgroups'].items()
               if normalized(node['name']) == normalized(wanted)]
    if len(options) != 1:
        raise ValueError(f'Form source ambiguous: #{number} {wanted}: {[(c, n["name"]) for c, n in options]}')
    return options[0][0]


def source_base(entry, species, tracker):
    number, identifier = int(entry['number']), entry['source_identifier']
    base = str(number).zfill(4)
    species_id = species[number]['identifier']
    if identifier == species_id or identifier in DEFAULT_FORMS:
        return base
    if 'totem' in identifier:
        return base + '/' + subgroup(tracker, number, 'Alola') if number in (20, 105) else base
    wanted = ALIASES.get(identifier, identifier[len(species_id) + 1:].replace('-', '_'))
    return base + '/' + subgroup(tracker, number, wanted)


def source_node(tracker, path):
    parts = path.split('/')
    node = tracker[parts[0]]
    for part in parts[1:]:
        node = node['subgroups'][part]
    return node


def collect_plan(tracker, scope):
    species = {int(row['id']): row for row in read_csv(ROOT / 'metadata/pokemon_species.csv')}
    folder_by_source = {}
    entries = []
    for entry in scope:
        number, key = int(entry['number']), entry['app_key']
        base = source_base(entry, species, tracker)
        for color in ('normal', 'shiny'):
            source_path = base if color == 'normal' else base + ('/0000/0001' if '/' not in base else '/0001')
            node = source_node(tracker, source_path)
            local = folder_by_source.get(source_path)
            if local is None:
                default_source = str(number).zfill(4) if color == 'normal' else str(number).zfill(4) + '/0000/0001'
                local = (Path('pmd/gen7') / str(number).zfill(4) / color if number >= 722 and source_path == default_source
                         else Path('forms/gen7') / key / color)
                folder_by_source[source_path] = local
            entries.append({'appKey': key, 'number': number, 'color': color, 'sourcePath': source_path,
                            'sourceFolder': local.as_posix(), 'sourceListed': {
                                'Idle': 'Idle' in node.get('sprite_files', {}),
                                'Walk': 'Walk' in node.get('sprite_files', {})},
                            'credits': node.get('sprite_credit', {}),
                            'totemScaleReview': 'totem' in entry['source_identifier']})
    return entries


def download(entries):
    jobs = {}
    commit = SOURCE['commit']
    for variant in entries:
        if not any(variant['sourceListed'].values()):
            continue
        for filename in ('AnimData.xml', 'Idle-Anim.png', 'Walk-Anim.png', 'credits.txt'):
            if filename == 'Idle-Anim.png' and not variant['sourceListed']['Idle']:
                continue
            if filename == 'Walk-Anim.png' and not variant['sourceListed']['Walk']:
                continue
            target = ROOT / variant['sourceFolder'] / filename
            url = f'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/{commit}/sprite/{variant["sourcePath"]}/{filename}'
            jobs[target.as_posix()] = (url, target)
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        files = list(pool.map(fetch, jobs.values()))
    return Counter(item['status'] for item in files)


def audit(entries):
    checked = {}
    matrix = []
    updated_file = ROOT / 'gen7-updated-source-manifest.json'
    updated = ({(item['appKey'], item['color']): item
                for item in json.loads(updated_file.read_text(encoding='utf-8'))['entries']}
               if updated_file.exists() else {})
    reference_file = ROOT / 'gen7-reference-manifest.json'
    references = ({(item['appKey'], item['color']): item
                   for item in json.loads(reference_file.read_text(encoding='utf-8'))['results']}
                  if reference_file.exists() else {})

    def left_relation(folder, result):
        if not result.get('status', '').startswith('structurally-valid') or result.get('directions') != 8:
            return 'unknown'
        width, height = result['frameSize']
        with Image.open(folder / 'Walk-Anim.png') as image:
            sheet = image.convert('RGBA')
        for frame in range(result['frames']):
            right = sheet.crop((frame * width, 2 * height, (frame + 1) * width, 3 * height))
            left = sheet.crop((frame * width, 6 * height, (frame + 1) * width, 7 * height))
            if left.tobytes() != ImageOps.mirror(right).tobytes():
                return 'native-left-differs-from-mirror'
        return 'exact-mirror'

    def transparency(folder, animation, result):
        if not result.get('status', '').startswith('structurally-valid'):
            return 'unverified'
        with Image.open(folder / (animation + '-Anim.png')) as image:
            alpha = image.convert('RGBA').getchannel('A').histogram()
        if alpha[0] == 0 or sum(alpha[1:255]) != 0 or alpha[255] == 0:
            return 'needs-review'
        return 'binary-transparent'

    for variant in entries:
        folder = ROOT / variant['sourceFolder']
        for animation in ('Idle', 'Walk'):
            source_folder = folder
            source_revision = SOURCE['commit']
            override = updated.get((variant['appKey'], variant['color']))
            if not variant['sourceListed'][animation] and override and animation in override['newlyListed']:
                source_folder = ROOT / override['folder']
                source_revision = '392fc81d5190ceca40c08ef4c754f226458b5f59'
            elif (not variant['sourceListed'][animation] and variant['number'] == 733 and animation == 'Walk'):
                source_folder = ROOT / 'completed-17/gen7/0733' / variant['color']
                source_revision = 'local-completed-17-derived'
            cache_key = (source_folder.as_posix(), animation)
            if cache_key not in checked:
                result = inspect(source_folder, animation) if source_folder != folder or variant['sourceListed'][animation] else {'status': 'source-unlisted'}
                if result['status'] == 'structurally-valid' and source_revision != SOURCE['commit']:
                    result['status'] = ('structurally-valid-derived-local' if source_revision.startswith('local-')
                                        else 'structurally-valid-updated-source')
                result['leftRelation'] = left_relation(source_folder, result) if animation == 'Walk' else ''
                result['alphaStatus'] = transparency(source_folder, animation, result)
                checked[cache_key] = result
            result = checked[cache_key]
            reference = references.get((variant['appKey'], variant['color']), {})
            for direction in (('front',) if animation == 'Idle' else ('right', 'left')):
                status = result['status']
                if status == 'missing' and (variant['sourceListed'][animation] or source_folder != folder):
                    status = 'not-collected'
                matrix.append({'app_key': variant['appKey'], 'number': variant['number'],
                               'color': variant['color'], 'motion': animation.lower(), 'direction': direction,
                               'status': status, 'source_path': variant['sourcePath'], 'source_revision': source_revision,
                               'local_file': (source_folder.relative_to(ROOT) / (animation + '-Anim.png')).as_posix(),
                               'sha256': result.get('sha256', ''), 'frame_size': 'x'.join(map(str, result.get('frameSize', []))),
                               'frames': result.get('frames', ''), 'directions': result.get('directions', ''),
                               'durations': '|'.join(map(str, result.get('durations', []))),
                               'alpha_status': result.get('alphaStatus', ''),
                               'reference_file': reference.get('file', ''), 'reference_sha256': reference.get('sha256', ''),
                               'left_policy': ('native-source-row6-available' if direction == 'left' and result.get('directions') == 8
                                               else 'direction-not-verified' if direction == 'left' else ''),
                               'left_source_relation': result.get('leftRelation', '') if direction == 'left' else '',
                               'totem_scale_review': variant['totemScaleReview'],
                               'visual_review': 'pending', 'error': result.get('error', '')})
    return matrix


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--fetch', action='store_true', help='download listed source files that are not already present')
    args = parser.parse_args()
    if hashlib.sha256(TRACKER_FILE.read_bytes()).hexdigest() != SOURCE['sha256']:
        raise ValueError('Pinned SpriteCollab tracker changed')
    tracker = json.loads(TRACKER_FILE.read_text(encoding='utf-8'))
    scope = [row for row in read_csv(ROOT / 'gen7-scope.csv') if row['decision'] == 'include']
    entries = collect_plan(tracker, scope)
    fetched = download(entries) if args.fetch else Counter()
    matrix = audit(entries)
    output = ROOT / 'gen7-asset-audit.csv'
    with output.open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(matrix[0]), lineterminator='\n')
        writer.writeheader()
        writer.writerows(matrix)
    gap_rows = [row for row in matrix if not row['status'].startswith('structurally-valid')]
    with (ROOT / 'gen7-asset-gaps.csv').open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(matrix[0]), lineterminator='\n')
        writer.writeheader()
        writer.writerows(gap_rows)
    (ROOT / 'gen7-source-plan.json').write_text(json.dumps({'source': SOURCE, 'entries': entries}, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Forms:', len(scope), 'variants:', len(entries), 'audit cases:', len(matrix),
          'states:', dict(Counter(item['status'] for item in matrix)), 'downloads:', dict(fetched))
    if fetched.get('error'):
        raise SystemExit('Some source requests failed; review and retry safely')


if __name__ == '__main__':
    main()
