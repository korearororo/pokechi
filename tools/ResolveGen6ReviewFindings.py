"""V3: enforce source-consistent review presets, never mix model idle/follower walk.

No GUI, app integration, invented art, frame interpolation, or Git writes.
Preserves all previous versions; --verify-only is read-only/offline.
"""
import argparse
import json
import shutil
import urllib.request
import zipfile
from pathlib import Path

from PIL import Image, ImageOps, ImageSequence
from SupplementGen6Gaps import REPO, ROOT, OUT as V1, TARGETS, colorize, palette, tile
from ImproveGen6SourceCandidates import OUT as V2, sha, verify_timeline, put_json

OUT = ROOT / 'supplement-gen6-v3-20261012'
ZIP = REPO / 'diagnostics/gen6-gap-v3-handoff-20261012.zip'
PMD = '83a4d94ed193a58a0617271bc135f7c75fd25cc6'
RHH_PRE_ASYM = '06332649ce16a3e6d5abf956540dabe7629bd718'
PRIMARY = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')
DOT_HEIGHTS = {'pyroar-male': 28.13, 'aromatisse': 35.94,
               'furfrou-heart': 35.94, 'furfrou-star': 35.94, 'furfrou-diamond': 34.38,
               'furfrou-debutante': 34.38, 'furfrou-matron': 37.50, 'furfrou-dandy': 35.94,
               'furfrou-la-reine': 34.38, 'furfrou-pharaoh': 35.94}
DETAILS = {'pyroar-male': '얼굴/갈기', 'aromatisse': '얼굴/깃털', 'furfrou-heart': '머리선',
           'furfrou-star': '꼬리 끝', 'furfrou-diamond': '장식', 'furfrou-debutante': '모자/얼굴',
           'furfrou-matron': '모자', 'furfrou-dandy': '챙/눈', 'furfrou-la-reine': '파란 장식',
           'furfrou-pharaoh': '줄무늬'}


def read_json(path):
    return json.loads(path.read_text(encoding='utf-8'))


def snapshot():
    names = set(read_json(V1 / 'preserved-baseline-sha256.json'))
    for folder in (V1, V2):
        names.update(p.relative_to(REPO).as_posix() for p in folder.rglob('*') if p.is_file())
    names.update('tools/' + name for name in ('SupplementGen6Gaps.py', 'VerifyGen6Supplement.py',
                                            'ImproveGen6SourceCandidates.py', 'PrepareGen5Sprites.py'))
    return {n: sha((REPO / n).read_bytes()) for n in sorted(names)}


def download(url, relative, records):
    path = OUT / relative
    if not path.exists():
        request = urllib.request.Request(url, headers={'User-Agent': 'Pokechi-Gen6-Review-Findings'})
        with urllib.request.urlopen(request, timeout=30) as response:
            data = response.read()
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
    records.append({'url': url, 'file': path.relative_to(REPO).as_posix(), 'sha256': sha(path.read_bytes())})
    return path


def copy_same(source, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(source, target)
    assert sha(source.read_bytes()) == sha(target.read_bytes())
    return target.relative_to(REPO).as_posix()


def gif_stats(path):
    with Image.open(path) as image:
        size = image.size
        frames = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(image)]
    boxes = [f.getbbox() for f, _ in frames]
    assert all(boxes)
    heights = [(b[3] - b[1]) * 50 / size[1] for b in boxes]
    feet = [b[3] * 50 / size[1] for b in boxes]
    return {'canvas': list(size), 'frames': len(frames), 'durationsMs': [d for _, d in frames],
            'loopMs': sum(d for _, d in frames), 'bodyHeightAt50px': [min(heights), max(heights)],
            'footRangeAt50px': [min(feet), max(feet)],
            'croppedPoses': len({(f.crop(b).size, sha(f.crop(b).tobytes())) for (f, _), b in zip(frames, boxes)})}


def validate_preset(preset):
    assert preset['sourceFamily'] == 'RHH-follower-32-native'
    assert preset['layout'] == {'crop': [0, 0, 32, 32], 'scale': 1, 'footReferenceY': 32,
                                'perFrameAlignment': False, 'perMotionScale': False}
    required = {color + '_' + motion for color in ('normal', 'shiny') for motion in ('idle', 'walk')}
    assert required <= set(preset['files'])
    for key, relative in preset['files'].items():
        path = REPO / relative
        assert path.is_relative_to(OUT / 'coherent-follower' / preset['identifier']), 'Mixed source family'
        assert path.name == key + '.gif'
        with Image.open(path) as image:
            assert image.size == (32, 32), 'Mixed canvas/layout'


def transition_checks(preset):
    validate_preset(preset)
    identifier = preset['identifier']
    source = V1 / 'sources' / identifier
    with Image.open(source / 'overworld.png') as image:
        sheet = image.copy()
    checks = []
    for color in ('normal', 'shiny'):
        rgba = colorize(sheet, palette((source / ('overworld_' + color + '.pal')).read_bytes()))
        idle = [tile(rgba, 0)]
        verify_timeline(REPO / preset['files'][color + '_idle'], idle, [1000])
        asymmetric = identifier == 'furfrou-debutante'
        right = [tile(rgba, i, not asymmetric) for i in ((6, 7, 7, 6) if asymmetric else (4, 5, 5, 4))]
        verify_timeline(REPO / preset['files'][color + '_walk'], right, [100] * 4)
        left = [tile(rgba, i) for i in (4, 5, 5, 4)]
        if asymmetric:
            verify_timeline(REPO / preset['files'][color + '_walk_left'], left, [100] * 4)
        else:
            assert all(ImageOps.mirror(r).tobytes() == l.tobytes() for r, l in zip(right, left))
        for direction in ('left', 'right'):
            checks.append({'color': color, 'transition': 'idle->walk->idle', 'direction': direction,
                           'sourceFamilyConsistent': True, 'fixedLayout': True,
                           'motionFramesMatchSource': True, 'nativeLeftRequired': asymmetric,
                           'paletteApprovalPending': identifier == 'furfrou-debutante' and color == 'shiny'})
    return checks


def verify_only():
    manifest = read_json(OUT / 'manifest.json')
    checks = read_json(OUT / 'checksums.json')
    preserved = read_json(OUT / 'preserved-baseline-sha256.json')
    for records in (checks, preserved):
        for name, expected in records.items():
            assert sha((REPO / name).read_bytes()) == expected, name
    assert len(manifest['presets']) == 10
    transitions, negative_tests = 0, 0
    for preset in manifest['presets']:
        observed = transition_checks(preset)
        assert observed == preset['transitionChecks']
        transitions += len(observed)
        mixed = dict(preset, files=dict(preset['files']))
        mixed['files']['normal_idle'] = preset['referenceOnly']['64']['normal']
        try:
            validate_preset(mixed)
        except AssertionError:
            negative_tests += 1
        else:
            raise AssertionError('Mixed model idle/follower walk was accepted')
    assert transitions == 40 and negative_tests == 10
    assert manifest['baselineAudit']['gifFiles'] == 84
    assert manifest['baselineAudit']['decodedFrames'] == 1782
    print('PASS: 10 coherent presets; 40 normal/shiny left/right idle transitions; 10 mixed-source rejection tests')
    print('PASS:', len(checks), 'checksums;', len(preserved), 'previous files unchanged')
    print('NOT RESOLVED: 10 higher-detail same-view walk sources; Debutante definitive shiny palette; rights approval')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--verify-only', action='store_true')
    parser.add_argument('--zip', action='store_true')
    args = parser.parse_args()
    if args.verify_only:
        verify_only()
        return
    previous = OUT / 'manifest.json'
    if previous.exists():
        for record in read_json(previous)['sourceRecords']:
            assert sha((REPO / record['file']).read_bytes()) == record['sha256']
    before = snapshot()
    artifact_hashes = {p.relative_to(REPO).as_posix(): sha(p.read_bytes()) for p in (
        REPO / 'diagnostics/gen6-gap-handoff-20261012.zip',
        REPO / 'diagnostics/gen6-gap-v2-handoff-20261012.zip')}
    records = []
    latest = download('https://raw.githubusercontent.com/PMDCollab/SpriteCollab/' + PMD + '/tracker.json',
                      'source-evidence/latest-pmd-tracker.json', records)
    tracker = read_json(latest)
    scope = read_json(ROOT / 'gen6-form-plan.json')
    availability = []
    for identifier, _, _ in TARGETS:
        original = next(e for e in scope['entries'] if e['identifier'] == identifier)
        for color, variant in original['variants'].items():
            node = tracker
            for part in variant['sourcePath'].split('/'):
                node = node[part] if node is tracker else node['subgroups'][part]
            availability.append({'identifier': identifier, 'color': color, 'path': variant['sourcePath'],
                                 'Idle': 'Idle' in node['sprite_files'], 'Walk': 'Walk' in node['sprite_files']})
    assert not any(v['Idle'] and v['Walk'] for v in availability), 'New complete originals available: review before fallback'
    parent = 'https://raw.githubusercontent.com/rh-hideout/pokeemerald-expansion/' + RHH_PRE_ASYM + '/graphics/pokemon/furfrou/debutante/'
    for name in ('overworld.png', 'overworld_normal.pal', 'overworld_shiny.pal'):
        download(parent + name, 'source-evidence/debutante-before-asym/' + name, records)
    with Image.open(OUT / 'source-evidence/debutante-before-asym/overworld.png') as image:
        old_sheet = image.copy()
    with Image.open(V1 / 'sources/furfrou-debutante/overworld.png') as image:
        new_sheet = image.copy()
    same_first_six = old_sheet.size == (192, 32) and old_sheet.tobytes() == new_sheet.crop((0, 0, 192, 32)).tobytes()
    assert same_first_six
    same_palettes = all(palette((OUT / 'source-evidence/debutante-before-asym' / ('overworld_' + c + '.pal')).read_bytes()) ==
                        palette((V1 / 'sources/furfrou-debutante' / ('overworld_' + c + '.pal')).read_bytes())
                        for c in ('normal', 'shiny'))
    assert same_palettes
    v2 = read_json(V2 / 'manifest.json')
    presets = []
    baseline_files = []
    for identifier, number, _ in TARGETS:
        files = {p.stem: copy_same(p, OUT / 'coherent-follower' / identifier / p.name)
                 for p in (V1 / 'candidates' / identifier).glob('*.gif')}
        references = {}
        for side in ('48', '64'):
            references[side] = {}
            for color in ('normal', 'shiny'):
                source = V2 / ('model-idle-' + side) / identifier / (color + '_idle.gif')
                references[side][color] = copy_same(source, OUT / 'idle-reference-only' / side / identifier / source.name)
                baseline_files.append(source)
        baseline_files += list((V1 / 'candidates' / identifier).glob('*.gif'))
        detail = {key: gif_stats(REPO / relative) for key, relative in files.items()}
        assert abs(detail['normal_walk']['bodyHeightAt50px'][1] - DOT_HEIGHTS[identifier]) < .01
        original = next(e for e in v2['entries'] if e['identifier'] == identifier)
        timings = {color: original['outputs']['64'][color]['validation']['durationMs'] for color in ('normal', 'shiny')}
        preset = {'identifier': identifier, 'number': number, 'sourceFamily': 'RHH-follower-32-native',
                  'status': 'palette-approval-hold' if identifier == 'furfrou-debutante' else 'higher-detail-source-insufficient',
                  'selectionFixStatus': 'mixed-source-selection-resolved-by-coherent-preset',
                  'sameViewHigherDetailSource': 'not-found', 'productionReady': False,
                  'layout': {'crop': [0, 0, 32, 32], 'scale': 1, 'footReferenceY': 32,
                             'perFrameAlignment': False, 'perMotionScale': False},
                  'files': files, 'referenceOnly': references, 'referenceCannotReplacePresetIdle': True,
                  'referenceDefaultForDetailComparison': '64', 'detailCheckpoint': DETAILS[identifier],
                  'sourceFamilyGaitAndViewChanges': 'Native follower source front/side pose differences preserved, not artificially scaled away.',
                  'sourceModelTimingMs': timings, 'timingMismatchIsUpstream': timings['normal'] != timings['shiny'],
                  'stats': detail}
        preset['transitionChecks'] = transition_checks(preset)
        presets.append(preset)
    for p in (V2 / 'palette-review/furfrou-debutante').glob('*.gif'):
        copy_same(p, OUT / 'palette-proposals-not-selected/furfrou-debutante' / p.name)
        baseline_files.append(p)
    audit = [{'file': p.relative_to(REPO).as_posix(), **gif_stats(p)} for p in baseline_files]
    assert len(audit) == 84 and sum(a['frames'] for a in audit) == 1782
    manifest = {'version': 'v3-source-consistent-review-presets', 'appIntegrated': False, 'productionReady': False,
                'sourceRecords': records, 'latestPMDCommit': PMD, 'availability': availability,
                'presets': presets,
                'baselineAudit': {'gifFiles': len(audit), 'decodedFrames': sum(a['frames'] for a in audit), 'files': audit},
                'debutante': {'previousAsymmetricParent': RHH_PRE_ASYM, 'firstSixIndexedFramesUnchanged': same_first_six,
                              'normalAndShinyPalettesUnchanged': same_palettes,
                              'supportedDiagnosis': 'Only added native right frames introduced duplicate-normal-RGB index 11 for fur that existing frames map with index 3.',
                              'strictCorrection': '69/71 exact pixel correspondences; safe correspondence evidence, incomplete visual correction.',
                              'broadCorrection': '76 pixels each right pose excluding eye highlight; better dot visual consistency, official intended mapping unconfirmed.',
                              'selectedRepair': None, 'noGlobalRGBReplacement': True,
                              'nativeLeftAlphaEyeAndTimingPreserved': True,
                              'needsApproval': 'Do not promote broad repair without original-author/official-view confirmation or explicit acceptance.'},
                'nameUIReview': {'windowsGen6Registered': False,
                                 'Pokechi.cs:1312': 'Pet title deliberately uses NoWrap/EllipsisCharacter within 104px; long names have reduced font.',
                                 'Pokechi.cs:2369': 'Dex names deliberately use NoWrap/EllipsisCharacter within Width-102.',
                                 'conclusion': 'Similar trimming policy exists, but dot English-name truncation is not evidence these unregistered Gen6 forms fail in Windows. No UI modified.'},
                'sourcePropertiesNotBugs': ['V1 walks decode as 3 frames 100/200/100ms with two poses, not a missing-frame bug.',
                                           'La Reine 37/40 frames and Pharaoh 37/35 are source differences; no interpolation or frame deletion.',
                                           'V2 fixed crop/scale is preserved; moving bbox centers are natural poses, not recentering evidence.',
                                           '48px source detail loss is resampling; prefer 64 or native references for inspection, never invented sharpening/recoloring.'],
                'unresolved': ['Ten richer same-view idle/walk source sets remain unavailable in checked PMD sources.',
                               'Static follower idle and two-pose gait are inherent source limits.',
                               'Debutante shiny native-right definitive color remains pending.',
                               'Redistribution permission and new dot review remain pending.'],
                'beforeAfter': {'forms': [10, 10], 'coherentIdle': [20, 20], 'coherentWalk': [22, 22],
                                'referenceIdle': [40, 40], 'paletteProposals': [2, 2], 'newMotionFrames': 0},
                'preservedLocalArtifacts': artifact_hashes,
                'diagnosticZipBundling': {'v1': 'Included for previous verifier compatibility.',
                                         'v2': 'ZIP not included to avoid nested duplication; all source/version files are bundled.'},
                'offlineVerifyCommand': 'python -B tools/ResolveGen6ReviewFindings.py --verify-only',
                'onDot': ['Unpack in an isolated directory; do not overwrite existing work.',
                          'Use coherent-follower only for idle/walk switching. Model idle references are a separate comparison, not fallback idle.',
                          'Recheck ten source-consistent presets; Debutante shiny palette remains on hold.',
                          'Compare both palette proposals against original-index evidence; neither is automatically selected.',
                          'No app integration, release, or copyright permission is implied.']}
    assert before == snapshot()
    for path, expected in artifact_hashes.items():
        assert sha((REPO / path).read_bytes()) == expected
    put_json(OUT / 'manifest.json', manifest)
    put_json(OUT / 'preserved-baseline-sha256.json', before)
    checks = {p.relative_to(REPO).as_posix(): sha(p.read_bytes()) for p in OUT.rglob('*')
              if p.is_file() and p.name != 'checksums.json'}
    checks['tools/ResolveGen6ReviewFindings.py'] = sha(Path(__file__).read_bytes())
    put_json(OUT / 'checksums.json', checks)
    verify_only()
    if args.zip:
        members = {REPO / n for n in before}
        members.update(p for p in OUT.rglob('*') if p.is_file())
        members.add(Path(__file__).resolve())
        members.add(REPO / 'diagnostics/gen6-gap-handoff-20261012.zip')
        members.update(p for p in (ROOT / 'licenses').iterdir() if p.is_file())
        with zipfile.ZipFile(ZIP, 'w', zipfile.ZIP_DEFLATED) as archive:
            for path in sorted(members):
                archive.write(path, path.relative_to(REPO).as_posix())
        with zipfile.ZipFile(ZIP) as archive:
            assert archive.testzip() is None
            for mapping in (checks, before):
                for name, expected in mapping.items():
                    assert sha(archive.read(name)) == expected
            v1_zip = 'diagnostics/gen6-gap-handoff-20261012.zip'
            assert sha(archive.read(v1_zip)) == artifact_hashes[v1_zip]
        print('ZIP:', ZIP, 'bytes:', ZIP.stat().st_size, 'sha256:', sha(ZIP.read_bytes()))


if __name__ == '__main__':
    main()
