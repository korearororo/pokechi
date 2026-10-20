"""Source availability for all 139 appearances/834 cases; never art approval.

--fetch collects exact listed animations from the pinned artist repository.
Unlisted forms/genders stay missing; legacy approximate recolors stay separate.
"""
import argparse
import concurrent.futures
import csv
import hashlib
import json
from collections import Counter
from pathlib import Path

from PIL import Image, ImageOps, ImageSequence
from AuditSpriteSheets import inspect
from CollectGen5Forms import fetch
from PlanGen9Scope import build

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites'
META = ROOT / 'metadata'
DEFAULT = {'oinkologne-male','maushold-family-of-four','squawkabilly-green-plumage',
 'palafin-zero','tatsugiri-curly','dudunsparce-two-segment','gimmighoul-chest',
 'koraidon-apex-build','miraidon-ultimate-mode','poltchageist-counterfeit','sinistcha-unremarkable'}
ALIASES = {'tauros-paldea-combat-breed':'Paldea','tauros-paldea-blaze-breed':'Paldea_Blaze',
 'tauros-paldea-aqua-breed':'Paldea_Aqua','wooper-paldea':'Paldea',
 'maushold-family-of-three':'Three','squawkabilly-blue-plumage':'Blue',
 'squawkabilly-yellow-plumage':'Yellow','squawkabilly-white-plumage':'White',
 'dudunsparce-three-segment':'Three','koraidon-limited-build':'Limited',
 'miraidon-low-power-mode':'Low_Power','ogerpon-wellspring-mask':'Wellspring',
 'ogerpon-hearthflame-mask':'Hearthflame','ogerpon-cornerstone-mask':'Cornerstone'}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def rows(path):
    with path.open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))


def normalized(value):
    return ''.join(character for character in value.casefold() if character.isalnum())


def get_node(tracker, path):
    try:
        parts = path.split('/'); node = tracker[parts[0]]
        for part in parts[1:]:
            node = node['subgroups'][part]
        return node
    except KeyError:
        return None


def resolve(appearance, color, species, tracker):
    number, identifier = appearance['number'], appearance['source_identifier']
    base = str(number).zfill(4)
    if identifier == 'oinkologne-female':
        return base + '/0000/' + ('0001' if color == 'shiny' else '0000') + '/0002'
    if identifier != species[number]['identifier'] and identifier not in DEFAULT:
        wanted = ALIASES.get(identifier, identifier[len(species[number]['identifier'])+1:])
        if identifier.startswith('alcremie-vanilla-cream-'):
            wanted = identifier[len('alcremie-vanilla-cream-'):]
        options = [(code, node) for code, node in tracker[base]['subgroups'].items()
                   if normalized(node['name']) == normalized(wanted)]
        if not options:
            return ''
        if len(options) != 1:
            raise ValueError(('Ambiguous source', identifier, wanted))
        base += '/' + options[0][0]
    return base if color == 'normal' else base + ('/0000/0001' if '/' not in base else '/0001')


def make_plan(scope, tracker):
    species = {int(row['id']): row for row in rows(META / 'pokemon_species.csv')}
    folders = {}; entries = []
    for appearance in scope:
        for color in ('normal', 'shiny'):
            path = resolve(appearance, color, species, tracker)
            node = get_node(tracker, path) if path else None
            number = appearance['number']; key = appearance['app_key']
            default = str(number).zfill(4) + ('/0000/0001' if color == 'shiny' else '')
            if path and path not in folders:
                folders[path] = ((Path('pmd/gen9') / str(number).zfill(4) / color).as_posix()
                                 if number >= 906 and path == default else (Path('forms/gen9') / key / color).as_posix())
            entries.append(dict(appKey=key, number=number, color=color, region=appearance['region'],
                                sourceIdentifier=appearance['source_identifier'], sourcePath=path,
                                sourceFolder=folders.get(path, (Path('forms/gen9') / key / color).as_posix()),
                                formListed=node is not None, sourceListed={animation: node is not None and animation in node.get('sprite_files', {})
                                                                          for animation in ('Idle', 'Walk')},
                                credits=node.get('sprite_credit', {}) if node else {},
                                reason='' if node else 'Exact form subgroup is not cataloged in pinned tracker'))
    return entries


def download(entries, revision):
    jobs = {}
    for entry in entries:
        if not any(entry['sourceListed'].values()):
            continue
        for name in ('AnimData.xml', 'Idle-Anim.png', 'Walk-Anim.png', 'credits.txt'):
            if name.startswith(('Idle-', 'Walk-')) and not entry['sourceListed'][name.split('-')[0]]:
                continue
            file = ROOT / entry['sourceFolder'] / name
            jobs[file.as_posix()] = (f'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/{revision}/sprite/{entry["sourcePath"]}/{name}', file)
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        return list(pool.map(fetch, jobs.values()))


def details(folder, animation, result):
    if result['status'] != 'structurally-valid':
        return {}
    with Image.open(folder / (animation + '-Anim.png')) as image:
        sheet = image.convert('RGBA')
    alpha = sheet.getchannel('A').histogram()
    colors = sorted({pixel[:3] for count, pixel in sheet.getcolors(sheet.width*sheet.height) if pixel[3]})
    relation = ''
    if animation == 'Walk' and result['directions'] == 8:
        width, height = result['frameSize']
        relation = 'exact-mirror'
        for frame in range(result['frames']):
            right = sheet.crop((frame*width, 2*height, (frame+1)*width, 3*height))
            left = sheet.crop((frame*width, 6*height, (frame+1)*width, 7*height))
            if left.tobytes() != ImageOps.mirror(right).tobytes():
                relation = 'native-left-differs-from-mirror'; break
    return dict(sheet_size='x'.join(map(str, sheet.size)), palette_colors=len(colors),
                palette_sha256=hashlib.sha256(bytes(channel for color in colors for channel in color)).hexdigest(),
                alpha_status='binary-transparent' if alpha[0] and alpha[255] and not sum(alpha[1:255]) else 'needs-review',
                left_relation=relation)


def audit(entries, revision):
    matrix = []; cache = {}
    for entry in entries:
        folder = ROOT / entry['sourceFolder']
        for animation in ('Idle', 'Walk'):
            key = (folder.as_posix(), animation)
            if key not in cache:
                result = (inspect(folder, animation) if entry['sourceListed'][animation]
                          else {'status': 'source-unlisted' if entry['formListed'] else 'form-source-unlisted'})
                cache[key] = dict(result, **details(folder, animation, result))
            result = cache[key]
            for direction in (('front',) if animation == 'Idle' else ('right', 'left')):
                index = 0 if direction == 'front' or result.get('directions') == 1 else 2 if direction == 'right' else 6
                poses = result.get('distinctPosesPerDirection', [])
                candidate = ROOT / 'completed-17/gen9' / str(entry['number']).zfill(4) / entry['color'] / (animation+'-Anim.png')
                reference = ROOT / 'battle/gen9' / str(entry['number']).zfill(4) / (entry['color']+'.gif')
                # A base species battle picture is not a reference for an unverified alternate form.
                is_default = entry['sourcePath'] == str(entry['number']).zfill(4) + ('/0000/0001' if entry['color'] == 'shiny' else '')
                file = folder / (animation+'-Anim.png')
                matrix.append(dict(app_key=entry['appKey'], number=entry['number'], region=entry['region'],
                    color=entry['color'], motion=animation.lower(), direction=direction, status=result['status'],
                    availability='missing-source' if result['status']!='structurally-valid' else 'needs-review' if result.get('alpha_status')!='binary-transparent' or (animation=='Walk' and len(poses)>index and poses[index]<=1) else 'available-source',
                    source_revision=revision, source_path=entry['sourcePath'],
                    source_url=f'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/{revision}/sprite/{entry["sourcePath"]}/{animation}-Anim.png' if entry['sourcePath'] else '',
                    local_file=file.relative_to(ROOT).as_posix(), sha256=result.get('sha256', ''),
                    xml_sha256=sha(folder/'AnimData.xml') if (folder/'AnimData.xml').exists() else '',
                    credits_sha256=sha(folder/'credits.txt') if (folder/'credits.txt').exists() else '',
                    frame_size='x'.join(map(str, result.get('frameSize', []))), sheet_size=result.get('sheet_size', ''),
                    frames=result.get('frames', ''), directions=result.get('directions', ''),
                    durations_ticks_60hz='|'.join(map(str, result.get('durations', []))),
                    total_duration_ms=round(sum(result['durations'])*1000/60) if result.get('durations') else '',
                    distinct_poses=poses[index] if len(poses)>index else '',
                    alpha_status=result.get('alpha_status', 'unverified'),
                    palette_colors=result.get('palette_colors', ''), palette_sha256=result.get('palette_sha256', ''),
                    source_row=index if poses else '', left_source_relation=result.get('left_relation', '') if direction=='left' else '',
                    direction_policy='native-eight-direction-source' if result.get('directions')==8 else 'front-only-source-needs-review' if poses else 'unverified',
                    legacy_candidate=candidate.relative_to(ROOT).as_posix() if candidate.exists() and is_default else '',
                    legacy_sha256=sha(candidate) if candidate.exists() and is_default else '',
                    legacy_status='unverified-approximate-palette' if candidate.exists() and is_default else '',
                    battle_reference=reference.relative_to(ROOT).as_posix() if reference.exists() and is_default else '',
                    battle_sha256=sha(reference) if reference.exists() and is_default else '',
                    visual_review='pending', motion_review='static-walk-needs-review' if animation=='Walk' and len(poses)>index and poses[index]<=1 else 'pending',
                    error=result.get('error', entry['reason'])))
    return matrix


def write_csv(path, entries):
    with path.open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(entries[0]), lineterminator='\n')
        writer.writeheader(); writer.writerows(entries)


def reference_inventory():
    revision = json.loads((ROOT/'manifest.json').read_text(encoding='utf-8'))['source']['pokeapi']
    entries = []
    for file in sorted((ROOT/'battle/gen9').glob('*/*.gif')):
        number, color = int(file.parent.name), file.stem
        with Image.open(file) as gif:
            durations = [frame.info.get('duration', 0) for frame in ImageSequence.Iterator(gif)]
            size = list(gif.size); loop = gif.info.get('loop')
        url = f'https://raw.githubusercontent.com/PokeAPI/sprites/{revision}/sprites/pokemon/other/showdown/'
        url += ('shiny/' if color=='shiny' else '') + str(number)+'.gif'
        entries.append(dict(number=number, color=color, file=file.relative_to(ROOT).as_posix(), sourceUrl=url,
                            sha256=sha(file), size=size, frames=len(durations), durationsMs=durations, loop=loop,
                            role='Base-form battle reference only; not walking art or an alternate-form reference'))
    return dict(sourceCommit=revision, entries=entries)


def main():
    parser = argparse.ArgumentParser(); parser.add_argument('--fetch', action='store_true'); args = parser.parse_args()
    _, planned, _ = build(); scope = [entry for entry in planned if entry['decision']=='include']
    source = json.loads((META/'sprite-tracker-source.json').read_text(encoding='utf-8'))
    assert sha(META/'sprite-tracker.json') == source['sha256']
    tracker = json.loads((META/'sprite-tracker.json').read_text(encoding='utf-8'))
    plan = make_plan(scope, tracker); files = download(plan, source['commit']) if args.fetch else []
    matrix = audit(plan, source['commit']); gaps = [row for row in matrix if row['availability']!='available-source']
    assert len(matrix)==834 and len({(r['app_key'],r['color'],r['motion'],r['direction']) for r in matrix})==834
    write_csv(ROOT/'gen9-asset-audit.csv', matrix)
    write_csv(ROOT/'gen9-asset-gaps.csv', gaps)
    payload = dict(source=source, scopeSha256=sha(ROOT/'gen9-scope.csv'), entries=plan)
    (ROOT/'gen9-source-plan.json').write_text(json.dumps(payload,ensure_ascii=False,indent=2)+'\n',encoding='utf-8',newline='\n')
    (ROOT/'gen9-reference-inventory.json').write_text(json.dumps(reference_inventory(),ensure_ascii=False,indent=2)+'\n',encoding='utf-8',newline='\n')
    old = ROOT/'gen9-source-files.json'
    if args.fetch:
        old.write_text(json.dumps(dict(source=source,files=files),ensure_ascii=False,indent=2)+'\n',encoding='utf-8',newline='\n')
    legacy = ROOT/'completed-17/gen9'
    extra = dict(legacyDescription='Existing approximate recolors, not accepted production art',
                 legacyFiles=[dict(file=p.relative_to(ROOT).as_posix(),sha256=sha(p)) for p in sorted(legacy.rglob('*')) if p.is_file()],
                 authoredGen9Exists=(ROOT/'authored/gen9').exists(), preparedGen9Exists=(ROOT/'prepared/gen9').exists())
    summary = dict(forms=len(scope), variants=len(plan), cases=len(matrix), statuses=dict(Counter(row['status'] for row in matrix)),
                   availability=dict(Counter(row['availability'] for row in matrix)),
                   gapCases=len(gaps), alphaStatuses=dict(Counter(row['alpha_status'] for row in matrix if row['status']=='structurally-valid')),
                   motionReview=dict(Counter(row['motion_review'] for row in matrix)),
                   visualReview='pending for all cases', downloads=dict(Counter(row['status'] for row in files)),
                   additionalCandidates=extra, matrixSha256=sha(ROOT/'gen9-asset-audit.csv'))
    (ROOT/'gen9-asset-summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(json.dumps({k:summary[k] for k in ('forms','variants','cases','statuses','availability','gapCases','downloads')},ensure_ascii=False))
    if summary['downloads'].get('error'):
        raise SystemExit('Source request errors; preserve successes and retry only failed requests')


if __name__ == '__main__':
    main()
