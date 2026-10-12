"""V4 evidence-based appearance corrections; never invent poses or blanket recolor.

Background-only. Originals, earlier candidates, app and Git index stay untouched.
"""
import argparse
from collections import Counter
import colorsys
import math
from html.parser import HTMLParser
import json
from pathlib import Path
import urllib.error
import urllib.parse
import urllib.request
import zipfile

from PIL import Image, ImageOps, ImageSequence
from SupplementGen6Gaps import ROOT, REPO, OUT as V1, TARGETS, palette, colorize, tile
from ImproveGen6SourceCandidates import OUT as V2, sha, put_json, record_output, verify_timeline
from ResolveGen6ReviewFindings import OUT as V3
from ResolveGen6ReviewFindings import snapshot as snapshot_pre_v3

OUT = ROOT / 'supplement-gen6-v4-20261012'
COMMIT = '0dc105d5b12416932f29b594078282ab4be045f5'
BASE = 'https://raw.githubusercontent.com/PokeAPI/sprites/' + COMMIT + '/sprites/pokemon/'
ZIP = REPO / 'diagnostics/gen6-appearance-v4-handoff-20261012.zip'
HAT = [(19, 11), (15, 13), (15, 14), (16, 15), (17, 15)]
AMBIGUOUS_FEET = [(18, 25), (19, 26)]


class Images(HTMLParser):
    def __init__(self):
        super().__init__()
        self.images = []

    def handle_starttag(self, tag, attrs):
        if tag == 'img':
            self.images.append(dict(attrs))


def fetch(url, relative, records, context):
    path = OUT / relative
    if not path.exists():
        request = urllib.request.Request(url, headers={'User-Agent': 'Pokechi-Game-Appearance-Reference'})
        try:
            with urllib.request.urlopen(request, timeout=30) as response:
                data = response.read()
        except urllib.error.HTTPError as error:
            records.append({'url': url, 'status': 'unavailable', 'httpStatus': error.code,
                            'context': context, 'noBypassAttempted': True})
            return None
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
    records.append({'url': url, 'file': path.relative_to(REPO).as_posix(),
                    'status': 'present', 'sha256': sha(path.read_bytes()), 'context': context})
    return path


def collect():
    previous = OUT / 'source-records.json'
    if previous.exists():
        for record in json.loads(previous.read_text(encoding='utf-8')):
            if record['status'] == 'present':
                assert sha((REPO / record['file']).read_bytes()) == record['sha256']
    records = []
    for identifier, number, _ in TARGETS:
        key = str(number) if number in (668, 683) else '676-' + identifier.removeprefix('furfrou-')
        for family, prefix in (('xy', 'versions/generation-vi/x-y/'), ('home', 'other/home/')):
            for color in ('normal', 'shiny'):
                part = 'shiny/' if color == 'shiny' else ''
                path = fetch(BASE + prefix + part + key + '.png',
                             'references/' + family + '/' + identifier + '/' + color + '.png', records,
                             'Game image mirror, not an official download or independent of Showdown; never official-artwork/shiny')
                if path:
                    with Image.open(path) as image:
                        image.load()
                        assert image.format == 'PNG' and image.convert('RGBA').getbbox()
    for page in ('25', '29', '33'):
        url = 'https://www.pokemon.co.jp/ex/xy/pokemon/new/' + page + '.html'
        path = fetch(url, 'official-xy/' + page + '.html', records, 'Official X/Y species page')
        if not path:
            continue
        parser = Images()
        parser.feed(path.read_bytes().decode('utf-8', errors='replace'))
        for index, image in enumerate(parser.images):
            alt = image.get('alt', '')
            if not any(word in alt for word in ('ゲーム画面', 'カエンジシ', 'フレフワン', 'トリミアン')):
                continue
            src = urllib.parse.urljoin(url, image.get('src', ''))
            if urllib.parse.urlparse(src).hostname != 'www.pokemon.co.jp':
                continue
            extension = Path(urllib.parse.urlparse(src).path).suffix.lower()
            if extension not in ('.jpg', '.jpeg', '.png', '.gif'):
                continue
            fetch(src, 'official-xy/' + page + '/image-' + str(index) + extension, records,
                  'Official page inline image: ' + alt)
    put_json(OUT / 'source-records.json', records)
    return records


def histogram(path):
    with Image.open(path) as image:
        raw = image.convert('RGBA').tobytes()
    return Counter(tuple(raw[i:i + 3]) for i in range(0, len(raw), 4) if raw[i + 3] >= 240)


def hsv(rgb):
    return colorsys.rgb_to_hsv(*(x / 255 for x in rgb))


def weighted_median(values):
    values = sorted(values)
    total = sum(n for _, n in values)
    assert total
    count = 0
    for value, n in values:
        count += n
        if count * 2 >= total:
            return value


def accent_stats(identifier, family, colors, hue_bounds):
    combined = Counter()
    for color in colors:
        combined.update(histogram(OUT / 'references' / family / identifier / (color + '.png')))
    selected = {rgb: n for rgb, n in combined.items()
                if hue_bounds[0] <= hsv(rgb)[0] * 360 <= hue_bounds[1]
                and .18 <= hsv(rgb)[1] <= .85 and .5 <= hsv(rgb)[2] <= .99}
    assert selected, 'No reference accent pixels'
    return combined, {'hueMedianDegrees': weighted_median([(hsv(c)[0] * 360, n) for c, n in selected.items()]),
                      'saturationMedian': weighted_median([(hsv(c)[1], n) for c, n in selected.items()]),
                      'pixels': sum(selected.values()), 'source': family, 'colors': list(colors)}


def derive_palette(identifier, indices, colors, bounds, main_index):
    originals = palette((V1 / 'sources' / identifier / ('overworld_' + colors[0] + '.pal')).read_bytes())
    candidates, xy = accent_stats(identifier, 'xy', colors, bounds)
    _, home = accent_stats(identifier, 'home', colors, bounds)
    assert abs(xy['hueMedianDegrees'] - home['hueMedianDegrees']) < 20
    hue = xy['hueMedianDegrees'] / 360
    base_s = xy['saturationMedian']
    old_main_s = hsv(originals[main_index])[1]
    mappings = {}
    for index in indices:
        _, old_s, old_v = hsv(originals[index])
        wanted_s = min(.85, base_s * old_s / old_main_s)
        possible = [rgb for rgb in candidates
                    if bounds[0] <= hsv(rgb)[0] * 360 <= bounds[1]
                    and .12 <= hsv(rgb)[1] <= .85 and abs(hsv(rgb)[2] - old_v) <= .12]
        assert possible
        # Select an ACTUAL XY source pixel near the intended hue/saturation.
        # Keep original brightness ranking; no screenshot RGB is declared canonical.
        def score(rgb):
            h, s, v = hsv(rgb)
            return ((h - hue) / .05) ** 2 + ((s - wanted_s) / .20) ** 2 + ((v - old_v) / .06) ** 2
        target = min(possible, key=lambda c: (score(c), -candidates[c], c))
        mappings[index] = target
    order = sorted(indices, key=lambda i: hsv(originals[i])[2])
    assert all(hsv(mappings[a])[2] < hsv(mappings[b])[2] for a, b in zip(order, order[1:]))
    evidence = {'xy': xy, 'home': home,
                'method': 'Exact XY pixel selections constrained by two-family hue agreement and existing index brightness order; RGB is a review calibration, not a universal game color.',
                'mapping': {str(i): {'before': list(originals[i]), 'after': list(c),
                                     'xyOccurrences': candidates[c]} for i, c in mappings.items()},
                'shadeOrderPreserved': order, 'silhouetteOrPoseChanges': False}
    for index, rgb in mappings.items():
        locations = []
        for color in colors:
            path = OUT / 'references/xy' / identifier / (color + '.png')
            with Image.open(path) as image:
                image = image.convert('RGBA')
                raw = image.tobytes()
                points = [[i // 4 % image.width, i // 4 // image.width]
                          for i in range(0, len(raw), 4) if tuple(raw[i:i + 3]) == rgb and raw[i + 3] >= 240]
                if points:
                    locations.append({'file': path.relative_to(REPO).as_posix(), 'pixels': points})
        assert locations
        evidence['mapping'][str(index)]['exactSourcePixelLocations'] = locations
    return mappings, evidence


def source_sheet(identifier):
    with Image.open(V1 / 'sources' / identifier / 'overworld.png') as image:
        return image.copy()


def debutante_frames():
    sheet = source_sheet('furfrou-debutante')
    shiny = palette((V1 / 'sources/furfrou-debutante/overworld_shiny.pal').read_bytes())
    normal = palette((V1 / 'sources/furfrou-debutante/overworld_normal.pal').read_bytes())
    frames, changes = [], []
    for pose, (left, right) in enumerate(((4, 6), (5, 7))):
        reference = ImageOps.mirror(sheet.crop((left * 32, 0, (left + 1) * 32, 32))).tobytes()
        original = sheet.crop((right * 32, 0, (right + 1) * 32, 32))
        before = original.tobytes()
        strict = {i for i, (a, b) in enumerate(zip(reference, before)) if a == 3 and b == 11}
        hat = {y * 32 + x for x, y in HAT}
        assert all(before[i] == 11 and i not in strict for i in hat)
        approved = strict | hat
        if pose == 0:
            assert all(before[y * 32 + x] == 11 and y * 32 + x not in approved for x, y in AMBIGUOUS_FEET)
        after = bytearray(before)
        for i in approved:
            after[i] = 3
        indexed = Image.frombytes('P', (32, 32), bytes(after))
        rgba = colorize(indexed, shiny)
        old_rgba = colorize(original, shiny)
        assert rgba.getchannel('A').tobytes() == old_rgba.getchannel('A').tobytes()
        assert colorize(indexed, normal).tobytes() == colorize(original, normal).tobytes()
        # Original white face/skin (index 10) and eye highlight (index 11) outside mask stay untouched.
        assert all(after[i] == b for i, b in enumerate(before) if i not in approved)
        changes.append({'sourcePose': right, 'strictPixels': len(strict), 'additionalApprovedHatPixels': [list(p) for p in HAT],
                        'changedPixels': len(approved), 'coordinates': [[i % 32, i // 32] for i in sorted(approved)],
                        'uncertainFootPixelsPreserved': [list(p) for p in AMBIGUOUS_FEET] if pose == 0 else [],
                        'whiteFaceAndSkinPixelsPreserved': sum(b == 10 for b in before),
                        'sourceIndexMapping': {'from': 11, 'to': 3},
                        'eyeHighlightPreserved': sum(b == 11 and after[i] == 11 and reference[i] == 11 for i, b in enumerate(before))})
        assert changes[-1]['eyeHighlightPreserved'] == 1
        frames.append(rgba)
    return [frames[0], frames[1], frames[1], frames[0]], changes


def palette_frames(identifier, color, motion, mapping):
    sheet = source_sheet(identifier)
    old = palette((V1 / 'sources' / identifier / ('overworld_' + color + '.pal')).read_bytes())
    new = list(old)
    for index, rgb in mapping.items():
        new[index] = rgb
    indices = (0,) if motion == 'idle' else (4, 5, 5, 4)
    output, changed_counts = [], []
    for index in indices:
        indexed = sheet.crop((index * 32, 0, (index + 1) * 32, 32))
        if motion == 'walk':
            indexed = ImageOps.mirror(indexed)
        original = colorize(indexed, old)
        corrected = colorize(indexed, new)
        a, b, source = original.tobytes(), corrected.tobytes(), indexed.tobytes()
        changed = [i for i in range(1024) if a[i * 4:i * 4 + 4] != b[i * 4:i * 4 + 4]]
        assert set(changed) == {i for i, n in enumerate(source) if n in mapping}
        assert original.getchannel('A').tobytes() == corrected.getchannel('A').tobytes()
        output.append(corrected)
        changed_counts.append({'sourcePose': index, 'changedPixels': len(changed),
                               'perIndex': {str(i): source.count(i) for i in mapping}})
    return output, changed_counts


def baseline_files():
    paths = {p for p in (V1 / 'candidates').rglob('*.gif')}
    paths.update(p for side in ('48', '64') for p in (V2 / ('model-idle-' + side)).rglob('*.gif'))
    paths.update(p for p in (V2 / 'palette-review').rglob('*.gif'))
    paths.update(p for p in (V1 / 'sources').rglob('*') if p.is_file())
    paths.update(p for p in (V2 / 'sources').rglob('*') if p.is_file())
    paths.update(p for p in (V2 / 'references').rglob('*') if p.is_file())
    for name in ('manifest.json',):
        paths.update(folder / name for folder in (V1, V2, V3))
    paths.update(REPO / 'tools' / name for name in ('PrepareGen5Sprites.py', 'SupplementGen6Gaps.py',
                                                 'ImproveGen6SourceCandidates.py', 'ResolveGen6ReviewFindings.py'))
    return {p.relative_to(REPO).as_posix(): sha(p.read_bytes()) for p in sorted(paths)}


def verify_only():
    m = json.loads((OUT / 'manifest.json').read_text(encoding='utf-8'))
    for records in (json.loads((OUT / 'checksums.json').read_text(encoding='utf-8')),
                    json.loads((OUT / 'preserved-baseline-sha256.json').read_text(encoding='utf-8'))):
        for name, expected in records.items():
            assert sha((REPO / name).read_bytes()) == expected, name
    frames, evidence = debutante_frames()
    assert evidence == m['debutante']['pixelChanges']
    verify_timeline(REPO / m['debutante']['output']['file'], frames, [100] * 4)
    matron, proof = derive_palette('furfrou-matron', (3, 7, 6), ('normal', 'shiny'), (320, 345), 3)
    assert proof == m['matron']['paletteEvidence']
    for color in ('normal', 'shiny'):
        for motion in ('idle', 'walk'):
            frames, changes = palette_frames('furfrou-matron', color, motion, matron)
            key = color + '_' + motion
            assert changes == m['matron']['pixelChanges'][key]
            verify_timeline(REPO / m['matron']['outputs'][key]['file'], frames, [1000] if motion == 'idle' else [100] * 4)
    diamond, proof = derive_palette('furfrou-diamond', (4, 7, 2), ('shiny',), (20, 45), 4)
    assert proof == m['diamondProposal']['paletteEvidence']
    for motion in ('idle', 'walk'):
        frames, _ = palette_frames('furfrou-diamond', 'shiny', motion, diamond)
        verify_timeline(REPO / m['diamondProposal']['outputs'][motion]['file'], frames,
                        [1000] if motion == 'idle' else [100] * 4)
    selected = [p for p in (OUT / 'corrected-candidate-set').rglob('*.gif')]
    assert len(selected) == 42
    actual_changes = [p.relative_to(OUT / 'corrected-candidate-set').as_posix() for p in selected
                      if sha(p.read_bytes()) != sha((V1 / 'candidates' / p.relative_to(OUT / 'corrected-candidate-set')).read_bytes())]
    assert sorted(actual_changes) == sorted(m['actualChangedSelectedFiles']) and len(actual_changes) == 5
    print('PASS: 5 actually changed selected GIFs + 2 separate diamond proposals; all pixel changes restricted to recorded masks/indices')
    print('PASS: alpha/silhouette, native left, non-target colors, eye highlights, ambiguous feet, source timing preserved')
    print('NOT COMPLETE: final dot appearance review, ambiguous anatomy/side references, compatible model walking sources, redistribution rights')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--collect-only', action='store_true')
    parser.add_argument('--verify-only', action='store_true')
    parser.add_argument('--zip', action='store_true')
    args = parser.parse_args()
    if args.verify_only:
        verify_only()
        return
    before_full = snapshot_pre_v3()
    before_full.update({p.relative_to(REPO).as_posix(): sha(p.read_bytes()) for p in V3.rglob('*') if p.is_file()})
    before_full['tools/ResolveGen6ReviewFindings.py'] = sha((REPO / 'tools/ResolveGen6ReviewFindings.py').read_bytes())
    prior_zip_hashes = {str(p.relative_to(REPO)).replace('\\', '/'): sha(p.read_bytes()) for p in (
        REPO / 'diagnostics/gen6-gap-handoff-20261012.zip',
        REPO / 'diagnostics/gen6-gap-v2-handoff-20261012.zip',
        REPO / 'diagnostics/gen6-gap-v3-handoff-20261012.zip')}
    before = baseline_files()
    records = collect()
    print('Game-reference collection:', Counter(r['status'] for r in records))
    if args.collect_only:
        return
    for identifier, source_key in (('furfrou-la-reine', 'ola_reine'), ('furfrou-pharaoh', 'opharaoh')):
        for color, suffix in (('normal', ''), ('shiny', '-s')):
            path = fetch('https://raw.githubusercontent.com/smogon/sprites/8d8d474e677e5a524f6564f2f208111d70cc3a4a/src/models/sfurfrou-' + source_key + '-b' + suffix + '.gif',
                         'references/model-back/' + identifier + '/' + color + '.gif', records,
                         'Published back model reference; not an independent left-side or walking animation')
            if path:
                with Image.open(path) as image:
                    assert image.format == 'GIF' and image.n_frames > 1
    put_json(OUT / 'source-records.json', records)
    reference_integrity = []
    for record in records:
        if record['status'] != 'present':
            continue
        path = REPO / record['file']
        if path.suffix.lower() not in ('.png', '.gif', '.jpg', '.jpeg'):
            continue
        with Image.open(path) as image:
            frames = getattr(image, 'n_frames', 1)
            for index in range(frames):
                image.seek(index)
                image.load()
            reference_integrity.append({'file': record['file'], 'format': image.format,
                                        'size': list(image.size), 'framesDecoded': frames})
    changed_files = []
    for identifier, _, _ in TARGETS:
        for source in (V1 / 'candidates' / identifier).glob('*.gif'):
            target = OUT / 'corrected-candidate-set' / identifier / source.name
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(source.read_bytes())
    frames, changes = debutante_frames()
    target = OUT / 'corrected-candidate-set/furfrou-debutante/shiny_walk.gif'
    debutante = record_output(frames, [100] * 4, target)
    changed_files.append('furfrou-debutante/shiny_walk.gif')
    matron, matron_proof = derive_palette('furfrou-matron', (3, 7, 6), ('normal', 'shiny'), (320, 345), 3)
    matron_outputs, matron_changes = {}, {}
    for color in ('normal', 'shiny'):
        for motion in ('idle', 'walk'):
            key = color + '_' + motion
            frames, evidence = palette_frames('furfrou-matron', color, motion, matron)
            path = OUT / 'corrected-candidate-set/furfrou-matron' / (key + '.gif')
            matron_outputs[key] = record_output(frames, [1000] if motion == 'idle' else [100] * 4, path)
            matron_changes[key] = evidence
            changed_files.append('furfrou-matron/' + key + '.gif')
    diamond, diamond_proof = derive_palette('furfrou-diamond', (4, 7, 2), ('shiny',), (20, 45), 4)
    diamond_outputs = {}
    for motion in ('idle', 'walk'):
        frames, _ = palette_frames('furfrou-diamond', 'shiny', motion, diamond)
        path = OUT / 'unselected-proposals/furfrou-diamond' / ('shiny_' + motion + '.gif')
        diamond_outputs[motion] = record_output(frames, [1000] if motion == 'idle' else [100] * 4, path)
    assessments = {
        'pyroar-male': ('unchanged-no-supported-appearance-error', 'Dot game comparison found no supported eye/body/part reversal. Preserve colors and mane; independent opposite-side proof remains incomplete.'),
        'aromatisse': ('unchanged-no-supported-appearance-error', 'Dot game comparison found no supported eye/body/part reversal. No hue-only correction.'),
        'furfrou-heart': ('unchanged-protected-exposed-parts', 'White ears/muzzle are exposed parts, not erroneous chest fur; preserve.'),
        'furfrou-star': ('unchanged-protected-exposed-parts', 'White ears/muzzle are exposed parts, not erroneous chest fur; preserve.'),
        'furfrou-diamond': ('medium-confidence-shiny-proposal-only', 'Both XY and HOME shiny accents support peach. Normal references differ by game/artwork; normal and V2 unchanged. Shiny proposal remains separate, not selected.'),
        'furfrou-debutante': ('supported-fur-hat-correction-partial', 'Strict source correspondence + approved five hat pixels corrected; first-pose two foot/cuff boundary pixels preserved pending anatomy proof.'),
        'furfrou-matron': ('supported-accent-hue-correction', 'Normal/shiny idle/walk decoration indices 3/7/6 changed purple->pink using game-reference hue agreement; body fur, alpha, silhouette unchanged. Exact RGB is a review calibration.'),
        'furfrou-dandy': ('unchanged-protected-exposed-parts', 'White waist skin is valid; preserve.'),
        'furfrou-la-reine': ('original-detail-and-side-evidence-insufficient', 'Curled striped ear details cannot be reconstructed safely from low-resolution follower pixels. Back reference provided; no invented lines.'),
        'furfrou-pharaoh': ('original-detail-and-side-evidence-insufficient', 'Asymmetric oval ear details/opposite-side anatomical agreement remain unconfirmed. Back reference provided; do not invent or declare mirroring accurate.')}
    forms = []
    for identifier, number, _ in TARGETS:
        files = {p.stem: {'file': p.relative_to(REPO).as_posix(), 'sha256': sha(p.read_bytes())}
                 for p in (OUT / 'corrected-candidate-set' / identifier).glob('*.gif')}
        forms.append({'identifier': identifier, 'number': number, 'status': assessments[identifier][0],
                      'appearanceAssessment': assessments[identifier][1], 'files': files,
                      'leftSideEvidence': 'independent native follower frames' if identifier == 'furfrou-debutante' else 'mirrored source only; anatomy not independently proven',
                      'styleCompatibility': 'Follower set only. V2 battle idle cannot be mixed as a matching walk set.',
                      'visualRecheck': 'pending-on-dot', 'productionReady': False})
    manifest = {'version': 'v4-appearance-corrections', 'appIntegrated': False, 'productionReady': False,
                'appearanceEvidence': {'type': 'Delegated dot game-image appearance audit plus local source index/palette comparison',
                                       'localGUIOpened': False, 'notClaimed': 'No fresh human-like full appearance verdict from checksum/direction tests.',
                                       'referenceCommit': COMMIT, 'sourcesIndependent': False,
                                       'warning': 'PokeAPI is a game-image mirror, not official distribution. XY and Showdown captures may overlap. No official-artwork/shiny fan recolors used.'},
                'sourceRecords': records, 'forms': forms, 'actualChangedSelectedFiles': changed_files,
                'referenceIntegrity': reference_integrity,
                'debutante': {'output': debutante, 'pixelChanges': changes,
                              'normalAndNativeLeftUnchanged': True, 'blanketRGBReplacement': False,
                              'remaining': 'First pose (18,25),(19,26) foot/cuff identity unresolved; unchanged. No all-anatomy-complete claim.'},
                'matron': {'outputs': matron_outputs, 'pixelChanges': matron_changes, 'paletteEvidence': matron_proof,
                           'bodyColorsAndGeometryChanged': False, 'requiresDotPaletteCalibrationReview': True},
                'diamondProposal': {'outputs': diamond_outputs, 'paletteEvidence': diamond_proof,
                                    'selected': False, 'normalAndV2Unchanged': True,
                                    'confidence': 'medium; rendered-reference hue/saturation corroboration, exact palette remains a review choice'},
                'counts': {'beforeUniqueCandidateFiles': 84, 'beforeDecodedFrames': 1782,
                           'selectedFollowerFiles': 42, 'selectedFilesActuallyChanged': 5,
                           'additionalUnselectedDiamondFiles': 2, 'newPosesOrMotionFrames': 0},
                'notChanged': ['All V1/V2/V3 originals and previous ZIPs preserved.',
                               'No changes to normal Diamond or any V2 model image.',
                               'La Reine/Pharaoh native timing differences remain upstream.',
                               'Other exposed white skin/ears/muzzles and Matron pink chest decoration are not darkened.',
                               'No new walk, ear lines, silhouette, interpolation, per-frame scale or mixed-style matching.'],
                'remaining': ['Dot full appearance recheck of 5 corrections + 2 optional proposals.',
                              'Debutante foot/cuff boundaries and exact palette calibration review.',
                              'Independent opposite-side evidence for nine mirrored followers; La Reine/Pharaoh fine ear details.',
                              'Compatible higher-detail idle/walk source sets, not synthetic walking.',
                              'Redistribution rights still unapproved.'],
                'fullPriorCorpusPreservedFiles': len(before_full),
                'priorZIPsPreservedNotBundled': prior_zip_hashes,
                'offlineVerify': 'python -B tools/CorrectGen6Appearance.py --verify-only',
                'onDot': ['Unpack isolated; compare corrected-candidate-set with V1 originals.',
                          'Check Debutante hat/eye/muzzle/feet in both native directions; uncertain feet intentionally unchanged.',
                          'Check Matron pink accent shade steps on both colors and motions; body/shape must match original.',
                          'Diamond shiny peach proposals are separate and not automatically selected.',
                          'Do not call loading/direction/checksum success full appearance approval.']}
    for name, expected in before_full.items():
        assert sha((REPO / name).read_bytes()) == expected
    for name, expected in prior_zip_hashes.items():
        assert sha((REPO / name).read_bytes()) == expected
    put_json(OUT / 'manifest.json', manifest)
    put_json(OUT / 'preserved-baseline-sha256.json', before)
    # Full preservation evidence is optional offline: full repository is not duplicated in the handoff.
    put_json(OUT / 'full-local-prior-preservation.json', before_full)
    checks = {p.relative_to(REPO).as_posix(): sha(p.read_bytes()) for p in OUT.rglob('*')
              if p.is_file() and p.name != 'checksums.json'}
    checks['tools/CorrectGen6Appearance.py'] = sha(Path(__file__).read_bytes())
    put_json(OUT / 'checksums.json', checks)
    verify_only()
    if args.zip:
        members = {REPO / name for name in before}
        members.update(p for p in OUT.rglob('*') if p.is_file())
        members.add(Path(__file__).resolve())
        members.update(p for p in (ROOT / 'licenses').iterdir() if p.is_file())
        for path in ('README.md', 'CREDITS.md', 'docs/changelogs/1.9.x/1.9.0.md'):
            members.add(V1 / 'source-evidence' / path)
        members.add(V2 / 'source-evidence/smogon-README.md')
        with zipfile.ZipFile(ZIP, 'w', zipfile.ZIP_DEFLATED) as archive:
            for path in sorted(members):
                archive.write(path, path.relative_to(REPO).as_posix())
        with zipfile.ZipFile(ZIP) as archive:
            assert archive.testzip() is None
            for mapping in (checks, before):
                for name, expected in mapping.items():
                    assert sha(archive.read(name)) == expected
        print('ZIP:', ZIP, 'bytes:', ZIP.stat().st_size, 'sha256:', sha(ZIP.read_bytes()))


if __name__ == '__main__':
    main()
