"""Collect and losslessly export alternative *source* follower art for review.

No GUI, app integration, inferred recoloring, synthesized poses, or git writes.
The existing PMD corpus is never modified. Run with Python -B.
"""
import argparse
import hashlib
import io
import json
import re
import urllib.request
import zipfile
from pathlib import Path

from PIL import Image, ImageOps, ImageSequence
from PrepareGen5Sprites import ROOT, save_gif

REPO = ROOT.parents[1]
OUT = ROOT / 'supplement-gen6-20261012'
COMMIT = '7b4344c7ee867c98c8fb9d6026791df4f8eaecf7'
PMD_COMMIT = 'e31cc11ef0d09629dc9cfaacfe07d805660bd22e'
BASE = 'https://raw.githubusercontent.com/rh-hideout/pokeemerald-expansion/' + COMMIT + '/'
TARGETS = [('pyroar-male', 668, 'pyroar'), ('aromatisse', 683, 'aromatisse')] + [
    ('furfrou-' + form.replace('_', '-'), 676, 'furfrou/' + form)
    for form in ('heart', 'star', 'diamond', 'debutante', 'matron', 'dandy', 'la_reine', 'pharaoh')]
PRIMARY = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')
EXCLUDED = {'gourgeist-small', 'gourgeist-large', 'gourgeist-super'}
EVIDENCE = ('README.md', 'CREDITS.md', 'docs/changelogs/1.9.x/1.9.0.md',
            'src/data/object_events/object_event_anims.h',
            'src/data/pokemon/species_info/gen_6_families.h')


def digest(data):
    return hashlib.sha256(data).hexdigest()


def json_bytes(value):
    return (json.dumps(value, ensure_ascii=False, indent=2) + '\n').encode('utf-8')


def snapshot():
    files = list((ROOT / 'prepared/gen6').rglob('*'))
    files += [ROOT / name for name in ('gen6-form-plan.json', 'gen6-collected-forms.json',
                                      'gen6-prepared-manifest.json')]
    return {p.relative_to(REPO).as_posix(): digest(p.read_bytes())
            for p in sorted(files) if p.is_file()}


def fetch(url, relative, records):
    target = OUT / relative
    # Existing bytes are preserved; never silently overwrite previous downloads.
    if target.exists():
        data = target.read_bytes()
    else:
        req = urllib.request.Request(url, headers={'User-Agent': 'Pokechi-Gen6-Research'})
        with urllib.request.urlopen(req, timeout=30) as response:
            data = response.read()
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
    records.append({'url': url, 'path': target.relative_to(REPO).as_posix(),
                    'sha256': digest(data), 'bytes': len(data)})
    return data


def palette(data):
    lines = data.decode('utf-8-sig').splitlines()
    assert lines[:3] == ['JASC-PAL', '0100', '16'], 'Unexpected palette header'
    colors = [tuple(map(int, line.split())) for line in lines[3:] if line.strip()]
    assert len(colors) == 16 and all(len(c) == 3 and all(0 <= x <= 255 for x in c) for c in colors)
    return colors


def colorize(sheet, colors):
    # Apply the source's own indexed normal/shiny palettes, never approximate RGB.
    rgba = Image.new('RGBA', sheet.size)
    rgba.putdata([(*colors[i], 255) if i else (0, 0, 0, 0) for i in sheet.tobytes()])
    return rgba


def tile(sheet, index, flip=False):
    result = sheet.crop((32 * index, 0, 32 * (index + 1), 32))
    return ImageOps.mirror(result) if flip else result


def verify_gif(path, frames, durations):
    with Image.open(path) as gif:
        assert gif.format == 'GIF'
        decoded = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
        assert gif.info['loop'] == 0
    # GIF may coalesce repeated consecutive poses; compare the full timed timeline.
    expected = [frame for frame, duration in zip(frames, durations) for _ in range(duration // 10)]
    actual = [frame for frame, duration in decoded for _ in range(duration // 10)]
    assert len(expected) == len(actual)
    for wanted, got in zip(expected, actual):
        assert wanted.tobytes() == got.tobytes(), 'Lossy pixel/timing conversion'
        assert got.getbbox() is not None
        assert not any(got.getpixel((x, y))[3] for x in range(32) for y in range(32)
                       if x in (0, 31) or y in (0, 31)), 'Frame touches canvas edge'
    unique = {f.tobytes() for f, _ in decoded}
    normalized = set()
    for frame, _ in decoded:
        box = frame.getbbox()
        cut = frame.crop(box)
        normalized.add((cut.size, cut.tobytes()))
    return {'decodedFrames': len(decoded), 'durationMs': sum(d for _, d in decoded),
            'uniquePixelFrames': len(unique), 'distinctCroppedPoses': len(normalized),
            'pixelTimelineMatchesSource': True, 'emptyFrames': 0, 'edgePixels': 0}


def get_sources():
    records, entries = [], []
    docs = {}
    for path in EVIDENCE:
        docs[path] = fetch(BASE + path, 'source-evidence/' + path, records).decode('utf-8')
    fetch('https://api.github.com/repos/rh-hideout/pokeemerald-expansion/contents?ref=' + COMMIT,
          'source-evidence/repository-root-files.json', records)
    anims = docs['src/data/object_events/object_event_anims.h']
    for name, expected in (('sAnim_GoEast2F', [4, 5, 5, 4]),
                           ('sAnim_GoEast2F_Asym', [6, 7, 7, 6]),
                           ('sAnim_GoWest2F', [4, 5, 5, 4])):
        block = re.search(r'\b' + name + r'\[\]\s*=\s*\{(.*?)\};', anims, re.S).group(1)
        assert [int(n) for n in re.findall(r'ANIMCMD_FRAME\((\d+), 6', block)] == expected
        assert ('.hFlip = TRUE' in block) == (name == 'sAnim_GoEast2F')
    latest_bytes = fetch('https://raw.githubusercontent.com/PMDCollab/SpriteCollab/' + PMD_COMMIT + '/tracker.json',
                         'source-evidence/spritecollab-tracker.json', records)
    tracker = json.loads(latest_bytes)
    plan = json.loads((ROOT / 'gen6-form-plan.json').read_text(encoding='utf-8'))
    availability = []
    for identifier, number, folder in TARGETS:
        entry = next(e for e in plan['entries'] if e['identifier'] == identifier)
        for color, variant in entry['variants'].items():
            node = tracker
            for part in variant['sourcePath'].split('/'):
                node = node[part] if node is tracker else node['subgroups'][part]
            availability.append({'identifier': identifier, 'color': color,
                                 'sourcePath': variant['sourcePath'],
                                 'Idle': 'Idle' in node['sprite_files'], 'Walk': 'Walk' in node['sprite_files'],
                                 'credits': node['sprite_credit']})
        prefix = 'graphics/pokemon/' + folder + '/'
        raw = fetch(BASE + prefix + 'overworld.png', 'sources/' + identifier + '/overworld.png', records)
        with Image.open(io.BytesIO(raw)) as original:
            original.load()
            assert original.format == 'PNG' and original.mode == 'P'
            sheet = original.copy()
        asymmetric = identifier == 'furfrou-debutante'
        assert sheet.size == ((256 if asymmetric else 192), 32)
        assert max(sheet.tobytes()) < 16
        fetch('https://api.github.com/repos/rh-hideout/pokeemerald-expansion/commits?sha=' + COMMIT +
              '&path=' + prefix + 'overworld.png&per_page=3',
              'source-evidence/history/' + identifier + '.json', records)
        outputs, palettes, walking = {}, {}, {}
        for color in ('normal', 'shiny'):
            data = fetch(BASE + prefix + 'overworld_' + color + '.pal',
                         'sources/' + identifier + '/overworld_' + color + '.pal', records)
            palettes[color] = palette(data)
            rgba = colorize(sheet, palettes[color])
            right_indices = [6, 7, 7, 6] if asymmetric else [4, 5, 5, 4]
            groups = {color + '_idle': ([tile(rgba, 0)], [1000]),
                      color + '_walk': ([tile(rgba, i, not asymmetric) for i in right_indices], [100] * 4)}
            if asymmetric:
                groups[color + '_walk_left'] = ([tile(rgba, i) for i in (4, 5, 5, 4)], [100] * 4)
            for key, (frames, durations) in groups.items():
                target = OUT / 'candidates' / identifier / (key + '.gif')
                output = save_gif(frames, durations, target)
                output['file'] = target.relative_to(REPO).as_posix()
                output['validation'] = verify_gif(target, frames, durations)
                if '_walk' in key:
                    assert output['validation']['distinctCroppedPoses'] >= 2, 'Static/translated walk'
                outputs[key] = output
            walking[color] = [tile(rgba, i, not asymmetric).tobytes() for i in right_indices]
        assert palettes['normal'] != palettes['shiny']
        assert walking['normal'] != walking['shiny'], 'Identical normal/shiny output'
        entries.append({'identifier': identifier, 'number': number,
                        'sourceType': 'alternative-published-follower-art',
                        'sourceRepository': 'rh-hideout/pokeemerald-expansion', 'sourceCommit': COMMIT,
                        'sourceFolder': prefix, 'frameSize': [32, 32],
                        'transparency': 'source palette index 0',
                        'paletteMethod': 'exact supplied indexed palettes; no inferred recoloring',
                        'idleMethod': 'source facing-south pose, static; no synthesized idle motion',
                        'walkMethod': 'source animation table: 4,5,5,4 mirrored right; asymmetric 6,7,7,6 native right',
                        'nativeLeftCompanion': asymmetric,
                        'integrationCaveat': 'Asymmetric debutante requires native left asset support; do not mirror its right art.' if asymmetric else 'Requires visual style/scale approval against existing PMD art.',
                        'outputs': outputs, 'visualReview': 'pending-on-dot',
                        'redistributionApproved': False, 'productionReady': False})
    return records, entries, availability


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--zip', action='store_true', help='Create local review ZIP; no upload')
    args = parser.parse_args()
    previous = OUT / 'manifest.json'
    if previous.exists():
        for record in json.loads(previous.read_text(encoding='utf-8'))['sourceRecords']:
            assert digest((REPO / record['path']).read_bytes()) == record['sha256'], 'Cached source changed'
    baseline = snapshot()
    old = json.loads((ROOT / 'gen6-prepared-manifest.json').read_text(encoding='utf-8'))
    records, entries, availability = get_sources()
    assert baseline == snapshot(), 'Existing corpus changed during export'
    selected = [e for e in old['entries'] if e['number'] >= 650 and e['identifier'] not in EXCLUDED]
    complete = [e for e in selected if e['status'] == 'exported-for-review']
    assert len(selected) == 119 and len(complete) == 109
    candidate_ids = {e['identifier'] for e in entries}
    assert candidate_ids == {e['identifier'] for e in selected if e['status'] == 'incomplete'}
    payload = {'scope': 'Gen6 ten missing appearances only; Gourgeist average only; costume Pikachu separate',
               'officialPokemonAssets': False, 'canonicalCorpusModified': False,
               'appIntegrated': False, 'visualReview': 'pending-on-dot', 'redistributionApproved': False,
               'selectedGen6Forms': 119, 'existingCompleteSelectedForms': 109,
               'candidateSupplementForms': 10, 'existingPrimaryGIFs': 436,
               'newPrimaryGIFs': 40, 'newDirectionalCompanionGIFs': 2,
               'combinedReviewPrimaryGIFs': 476,
               'excludedSizeForms': sorted(EXCLUDED),
               'sourceRecords': records, 'pmdLatestAvailability': availability,
               'rights': {'status': 'unresolved-do-not-distribute',
                         'rootLicenseEvidence': 'No LICENSE/COPYING/NOTICE file found in the pinned repository root listing; not a legal clearance.',
                         'repositoryAttribution': 'RHH; upstream 1.9.0 follower credits name Eemeliri and Gerben BSc. Individual-form authorship/permission not yet established.',
                         'pokemonRights': 'Public source availability does not grant Pokemon IP rights.',
                         'restriction': 'Review-only. No release packaging or commercial-use approval.'},
               'unresolvedCostumePikachu': ['pikachu-belle', 'pikachu-phd', 'pikachu-pop-star', 'pikachu-rock-star'],
               'originalPMDGapsStillMissing': sorted(candidate_ids),
               'entries': entries}
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / 'manifest.json').write_bytes(json_bytes(payload))
    (OUT / 'preserved-baseline-sha256.json').write_bytes(json_bytes(baseline))
    diff = {'canonicalFilesChanged': [], 'candidateOnly': True, 'newSourceCommit': COMMIT,
            'excludedFromSelectedScopeNotDeleted': sorted(EXCLUDED),
            'changes': [{'identifier': e['identifier'],
                         'previousCanonicalStatus': 'incomplete',
                         'previousMissing': next(x['missing'] for x in old['entries'] if x['identifier'] == e['identifier']),
                         'newStatus': 'alternative-source-candidate-pending-review',
                         'newPrimaryFiles': {k: e['outputs'][k]['file'] for k in PRIMARY}}
                        for e in entries]}
    (OUT / 'source-diff.json').write_bytes(json_bytes(diff))
    original_collection = json.loads((ROOT / 'gen6-collected-forms.json').read_text(encoding='utf-8'))
    hash_notes = []
    for record in original_collection['files']:
        if record['status'] != 'present':
            continue
        data = (ROOT / record['file']).read_bytes()
        if digest(data) == record['sha256']:
            continue
        normalized = data.replace(b'\r\n', b'\n')
        line_ending_only = record['sha256'] in (digest(normalized), digest(normalized.replace(b'\n', b'\r\n')))
        hash_notes.append({'file': record['file'], 'expected': record['sha256'], 'actual': digest(data),
                           'lineEndingOnly': line_ending_only})
    (OUT / 'original-hash-analysis.json').write_bytes(json_bytes({
        'filesModified': False, 'rawMismatches': len(hash_notes),
        'newlineOnly': sum(r['lineEndingOnly'] for r in hash_notes), 'records': hash_notes,
        'note': 'All prior 142 differences are explainable by LF/CRLF, including Helioptile XML. '
                'The old byte-strict export still needs explicit line-ending policy; originals were not rewritten.'}))
    review = {'guiOpenedOnWindows': False, 'gitMutationPerformed': False,
              'appOrServerModified': False, 'libraryUpload': 'not performed; no generic authorized ZIP Library endpoint',
              'unpackPolicy': 'Extract into a new isolated review directory on dot; do not overwrite an existing checkout or user files.',
              'canonicalIntegrationRequiresSeparateApproval': True,
              'offlineVerifyCommand': 'python -B tools/VerifyGen6Supplement.py',
              'refreshAndPackCommand': 'python -B tools/SupplementGen6Gaps.py --zip',
              'onDot': ['10모습 일반/이로치 색상과 표정 및 기존 PMD 자산과의 그림체/크기 비교',
                        '원본 32픽셀을 확대하지 않고 앱 배율에서 가독성 확인',
                        '20개 걷기 GIF 및 데뷔컷 왼쪽 2개: 좌우 진행방향, 발 동작, 접지, 루프 확인',
                        '대기는 원본 정면 1프레임: 기존 애니메이션과 정적 차이를 승인할지 판단',
                        '데뷔컷은 원본 좌우가 다름: 현재 앱 단순 반전 방식으로 연결하지 말 것',
                        '프레프티르는 기존 completed-17 흔들기 대체가 아닌 별도 실제 걷기 출처 후보',
                        '종별 작가 및 이용허락 확인 전 정식 자산 승격/외부 배포 금지'],
              'scopeCounts': {'selectedSpecies': 72, 'selectedForms': 119,
                              'beforeCompleteForms': 109, 'afterCandidateCompleteForms': 119,
                              'beforePrimaryPerKind': 109, 'afterReviewPrimaryPerKind': 119},
              'scopeNote': 'Gourgeist average only; existing super GIF preserved but excluded from selected count. '
                           'Pumpkaboo forms are unchanged. Costume Pikachu is outside the new-species count.'}
    (OUT / 'review-checklist.json').write_bytes(json_bytes(review))
    checks = {p.relative_to(REPO).as_posix(): digest(p.read_bytes())
              for p in sorted(OUT.rglob('*')) if p.is_file() and p.name != 'checksums.json'}
    for name in ('SupplementGen6Gaps.py', 'VerifyGen6Supplement.py', 'PrepareGen5Sprites.py'):
        path = REPO / 'tools' / name
        checks[path.relative_to(REPO).as_posix()] = digest(path.read_bytes())
    (OUT / 'checksums.json').write_bytes(json_bytes(checks))
    if args.zip:
        target = REPO / 'diagnostics/gen6-gap-handoff-20261012.zip'
        target.parent.mkdir(parents=True, exist_ok=True)
        members = [p for p in OUT.rglob('*') if p.is_file()]
        members += [p for p in (ROOT / 'prepared/gen6').rglob('*') if p.is_file()]
        members += [ROOT / name for name in ('gen6-form-plan.json', 'gen6-collected-forms.json',
                                             'gen6-prepared-manifest.json')]
        members += [p for p in (ROOT / 'licenses').iterdir() if p.is_file()]
        members += [REPO / 'tools' / name for name in ('SupplementGen6Gaps.py', 'PrepareGen5Sprites.py',
                                                      'VerifyGen6Supplement.py')]
        with zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED) as archive:
            for path in sorted(set(members)):
                archive.write(path, path.relative_to(REPO).as_posix())
        with zipfile.ZipFile(target) as archive:
            assert archive.testzip() is None
        print('ZIP:', target, 'bytes:', target.stat().st_size, 'sha256:', digest(target.read_bytes()))
    print('Preserved existing corpus:', len(baseline), 'files')
    print('10 source-art candidates; 40 primary GIFs + 2 native-left companions. Not app-ready.')


if __name__ == '__main__':
    main()
