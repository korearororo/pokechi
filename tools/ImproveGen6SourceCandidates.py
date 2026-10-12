"""V2 source-based Gen6 comparisons. Never invent art, motion, or colors.

No GUI, external code execution, app changes, Git writes, or uploads.
Existing V1/canonical files stay byte-identical. --verify-only is offline/read-only.
"""
import argparse
from collections import Counter
import hashlib
import io
import json
import shutil
import urllib.request
import zipfile

from PIL import Image, ImageOps, ImageSequence
from PrepareGen5Sprites import ROOT, save_gif
from SupplementGen6Gaps import REPO, OUT as V1, TARGETS, colorize, palette, tile

OUT = ROOT / 'supplement-gen6-v2-20261012'
COMMIT = '8d8d474e677e5a524f6564f2f208111d70cc3a4a'
BASE = 'https://raw.githubusercontent.com/smogon/sprites/' + COMMIT + '/'
ZIP = REPO / 'diagnostics/gen6-gap-v2-handoff-20261012.zip'


def sha(data):
    return hashlib.sha256(data).hexdigest()


def put_json(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes((json.dumps(value, ensure_ascii=False, indent=2) + '\n').encode('utf-8'))


def get(url, relative, records):
    path = OUT / relative
    if path.exists():
        data = path.read_bytes()
    else:
        request = urllib.request.Request(url, headers={'User-Agent': 'Pokechi-Gen6-Source-Review'})
        with urllib.request.urlopen(request, timeout=30) as response:
            data = response.read()
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
    records.append({'url': url, 'file': path.relative_to(REPO).as_posix(),
                    'bytes': len(data), 'sha256': sha(data)})
    return data


def preserve_snapshot():
    baseline = json.loads((V1 / 'preserved-baseline-sha256.json').read_text(encoding='utf-8'))
    paths = {REPO / name for name in baseline}
    paths.update(p for p in V1.rglob('*') if p.is_file())
    paths.update(REPO / 'tools' / name for name in ('SupplementGen6Gaps.py', 'VerifyGen6Supplement.py'))
    paths.add(REPO / 'diagnostics/gen6-gap-handoff-20261012.zip')
    return {p.relative_to(REPO).as_posix(): sha(p.read_bytes()) for p in sorted(paths)}


def load_animation(data):
    with Image.open(io.BytesIO(data)) as image:
        assert image.format == 'GIF'
        original_size = image.size
        decoded = [(f.convert('RGBA').copy(), f.info.get('duration', 0)) for f in ImageSequence.Iterator(image)]
    assert decoded and all(d > 0 and d % 10 == 0 for _, d in decoded)
    assert all(f.getbbox() for f, _ in decoded)
    return [f for f, _ in decoded], [d for _, d in decoded], original_size


def layout_pair(animations, side):
    # One crop/scale across BOTH colors and ALL frames; never recenter each pose.
    width = max(size[0] for _, _, size in animations.values())
    height = max(size[1] for _, _, size in animations.values())
    padded, union = {}, None
    source_colors = {}
    for color, (frames, durations, _) in animations.items():
        padded[color] = []
        source_colors[color] = set()
        for frame in frames:
            raw = frame.tobytes()
            source_colors[color].update(tuple(raw[i:i + 4]) for i in range(0, len(raw), 4) if raw[i + 3])
            canvas = Image.new('RGBA', (width, height))
            canvas.paste(frame, ((width - frame.width) // 2, (height - frame.height) // 2))
            box = canvas.getbbox()
            union = box if union is None else (min(union[0], box[0]), min(union[1], box[1]),
                                                max(union[2], box[2]), max(union[3], box[3]))
            padded[color].append(canvas)
    scale = min((side - 4) / (union[2] - union[0]), (side - 4) / (union[3] - union[1]))
    # These sources are larger than the target. No invented upscaled details.
    assert scale <= 1
    size = (max(1, round((union[2] - union[0]) * scale)), max(1, round((union[3] - union[1]) * scale)))
    offset = ((side - size[0]) // 2, side - size[1] - 2)
    outputs = {}
    for color, frames in padded.items():
        outputs[color] = []
        for frame in frames:
            small = frame.crop(union).resize(size, Image.Resampling.NEAREST)
            canvas = Image.new('RGBA', (side, side))
            canvas.paste(small, offset)
            # Normalize hidden transparent RGB only. Visible colors are unchanged.
            raw = canvas.tobytes()
            canvas.putdata([tuple(raw[i:i + 4]) if raw[i + 3] else (0, 0, 0, 0)
                            for i in range(0, len(raw), 4)])
            raw = canvas.tobytes()
            visible = {tuple(raw[i:i + 4]) for i in range(0, len(raw), 4) if raw[i + 3]}
            assert visible <= source_colors[color], 'New colors were introduced'
            outputs[color].append(canvas)
    return outputs, {'sharedSourceCanvas': [width, height], 'sharedCrop': list(union),
                     'scaledCropSize': list(size), 'pasteOffset': list(offset),
                     'outputCanvas': [side, side], 'resampling': 'NEAREST',
                     'newVisibleColors': 0, 'temporalInterpolation': False, 'frameSelection': 'all source frames'}


def verify_timeline(path, frames, durations):
    with Image.open(path) as image:
        assert image.format == 'GIF' and image.info['loop'] == 0
        decoded = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(image)]
    wanted = [sha(f.tobytes()) for f, d in zip(frames, durations) for _ in range(d // 10)]
    actual = [sha(f.tobytes()) for f, d in decoded for _ in range(d // 10)]
    assert wanted == actual, 'Decoded pixel/timing timeline differs'
    edge = 0
    colors, poses = set(), set()
    for frame, _ in decoded:
        box = frame.getbbox()
        assert box is not None
        edge += box[0] == 0 or box[1] == 0 or box[2] == frame.width or box[3] == frame.height
        raw = frame.tobytes()
        colors.update(tuple(raw[i:i + 4]) for i in range(0, len(raw), 4) if raw[i + 3])
        cropped = frame.crop(box)
        poses.add((cropped.size, sha(cropped.tobytes())))
    assert edge == 0
    return {'sourceFrameCount': len(frames), 'decodedFrameCount': len(decoded),
            'durationMs': sum(d for _, d in decoded), 'visibleColors': len(colors),
            'distinctCroppedPoses': len(poses), 'edgeTouchFrames': 0,
            'exactPixelTimeline': True, 'newMotionFrames': 0}


def record_output(frames, durations, path):
    result = save_gif(frames, durations, path)
    result['file'] = path.relative_to(REPO).as_posix()
    result['validation'] = verify_timeline(path, frames, durations)
    return result


def debutante_candidates(export=True):
    folder = V1 / 'sources/furfrou-debutante'
    with Image.open(folder / 'overworld.png') as image:
        sheet = image.copy()
    normal = palette((folder / 'overworld_normal.pal').read_bytes())
    shiny = palette((folder / 'overworld_shiny.pal').read_bytes())
    assert normal[3] == normal[11] == (237, 241, 227)
    assert shiny[3] == (119, 118, 115) and shiny[11] == (255, 255, 255)
    evidence, frames = [], {'strict-correspondence': [], 'tentative-fur-class': []}
    for left, right in ((4, 6), (5, 7)):
        reference = ImageOps.mirror(sheet.crop((left * 32, 0, (left + 1) * 32, 32)))
        native = sheet.crop((right * 32, 0, (right + 1) * 32, 32))
        a, b = reference.tobytes(), native.tobytes()
        strict = [i for i, (x, y) in enumerate(zip(a, b)) if x == 3 and y == 11]
        # Eye highlight remains original index 11. Broader class repair is tentative.
        broad = [i for i, (x, y) in enumerate(zip(a, b)) if y == 11 and x != 11]
        eye = [i for i, (x, y) in enumerate(zip(a, b)) if x == y == 11]
        assert len(eye) == 1
        evidence.append({'sourceLeftFrame': left, 'sourceRightFrame': right,
                         'sameNormalRGBIndex3To11': len(strict),
                         'tentativeFurClassPixels': len(broad), 'preservedEyeHighlights': len(eye),
                         'strictCoordinates': [[i % 32, i // 32] for i in strict],
                         'tentativeCoordinates': [[i % 32, i // 32] for i in broad],
                         'indexDifferences': [{'left': x, 'right': y, 'count': n}
                                              for (x, y), n in Counter(zip(a, b)).items() if x != y]})
        for name, positions in (('strict-correspondence', strict), ('tentative-fur-class', broad)):
            indices = bytearray(b)
            for i in positions:
                indices[i] = 3
            changed = Image.frombytes('P', (32, 32), bytes(indices))
            rgba = colorize(changed, shiny)
            original_rgba = colorize(native, shiny)
            assert rgba.getchannel('A').tobytes() == original_rgba.getchannel('A').tobytes()
            assert colorize(changed, normal).tobytes() == colorize(native, normal).tobytes()
            frames[name].append(rgba)
    outputs = {}
    for name, pair in frames.items():
        sequence = [pair[0], pair[1], pair[1], pair[0]]
        target = OUT / 'palette-review/furfrou-debutante' / (name + '-shiny-walk-right.gif')
        if export:
            outputs[name] = record_output(sequence, [100] * 4, target)
        else:
            outputs[name] = {'file': target.relative_to(REPO).as_posix(),
                             'sha256': sha(target.read_bytes()),
                             'validation': verify_timeline(target, sequence, [100] * 4)}
    return {'assessment': 'Likely upstream palette-index collision in newly added asymmetric frames; not a confirmed official design decision.',
            'officialDesignDetermination': 'Not conclusive without dot visual comparison of supplied front/back model references. Both repairs remain separate review candidates.',
            'sourceUnchanged': True, 'normalAppearanceUnchanged': True, 'silhouetteUnchanged': True,
            'leftAndFrontUnchanged': True, 'eyeHighlightPreserved': True,
            'newColorsInvented': False, 'paletteIndexMapping': {'from': 11, 'to': 3},
            'evidence': evidence, 'outputs': outputs, 'productionReady': False,
            'caveat': 'Strict candidate changes only exact mirrored source correspondences. Broader candidate has additional uncertain pixels; separate dot approval required.'}


def source_name(identifier):
    if identifier == 'pyroar-male':
        return 'spyroar'
    if identifier == 'aromatisse':
        return 'saromatisse'
    return 'sfurfrou-o' + identifier.removeprefix('furfrou-').replace('-', '_')


def verify_only():
    manifest = json.loads((OUT / 'manifest.json').read_text(encoding='utf-8'))
    checks = json.loads((OUT / 'checksums.json').read_text(encoding='utf-8'))
    baseline = json.loads((OUT / 'preserved-baseline-sha256.json').read_text(encoding='utf-8'))
    for records in (checks, baseline):
        for relative, expected in records.items():
            assert sha((REPO / relative).read_bytes()) == expected, relative
    assert len(manifest['entries']) == 10
    count = 0
    for entry in manifest['entries']:
        animations = {color: load_animation((REPO / entry['sourceFiles'][color]).read_bytes())
                      for color in ('normal', 'shiny')}
        for side in (48, 64):
            expected, layout = layout_pair(animations, side)
            assert layout == entry['layouts'][str(side)]
            for color in ('normal', 'shiny'):
                output = entry['outputs'][str(side)][color]
                result = verify_timeline(REPO / output['file'], expected[color], animations[color][1])
                assert result == output['validation']
                count += 1
    assert count == 40
    # Palette candidates are re-derived in memory; the verifier never writes.
    repair = debutante_candidates(export=False)
    assert repair['evidence'] == manifest['debutantePaletteReview']['evidence']
    for name, output in repair['outputs'].items():
        for key in ('file', 'sha256', 'validation'):
            assert output[key] == manifest['debutantePaletteReview']['outputs'][name][key]
    assert manifest['appIntegrated'] is False and manifest['productionReady'] is False
    print('PASS: 40 source-animation derivatives; exact nearest-neighbor pixels, source-only colors/timing, no empty/clipped frames')
    print('PASS:', len(checks), 'checksums;', len(baseline), 'prior files unchanged')
    print('NOT VERIFIED: dot visual acceptance, official-design certainty of tentative repair, real walking upgrades, rights clearance')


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
        for record in json.loads(previous.read_text(encoding='utf-8'))['sourceRecords']:
            assert sha((REPO / record['file']).read_bytes()) == record['sha256']
    preserved = preserve_snapshot()
    records = []
    get(BASE + 'README.md', 'source-evidence/smogon-README.md', records)
    get('https://api.github.com/repos/rh-hideout/pokeemerald-expansion/pulls/9792',
        'source-evidence/asymmetric-source-pr-9792.json', records)
    entries = []
    for identifier, number, _ in TARGETS:
        base = source_name(identifier)
        animations, paths = {}, {}
        for color, suffix in (('normal', ''), ('shiny', '-s')):
            relative = 'sources/' + identifier + '/' + color + '-front-source.gif'
            data = get(BASE + 'src/models/' + base + suffix + '.gif', relative, records)
            animations[color] = load_animation(data)
            paths[color] = (OUT / relative).relative_to(REPO).as_posix()
        layouts, outputs = {}, {}
        for side in (48, 64):
            normalized, layout = layout_pair(animations, side)
            layouts[str(side)], outputs[str(side)] = layout, {}
            for color in ('normal', 'shiny'):
                target = OUT / ('model-idle-' + str(side)) / identifier / (color + '_idle.gif')
                outputs[str(side)][color] = record_output(normalized[color], animations[color][1], target)
        entries.append({'identifier': identifier, 'number': number, 'sourceFiles': paths,
                        'sourceSizes': {c: list(a[2]) for c, a in animations.items()},
                        'layouts': layouts, 'outputs': outputs, 'sourceMotion': 'front battle idle',
                        'notWalking': True, 'visualReview': 'pending-on-dot', 'productionReady': False})
    # Independent reverse view for color/design comparison, NOT invented left art.
    for color, suffix in (('normal', ''), ('shiny', '-s')):
        get(BASE + 'src/models/sfurfrou-odebutante-b' + suffix + '.gif',
            'references/furfrou-debutante/' + color + '-back-source.gif', records)
    for identifier, _, _ in TARGETS:
        for source in (V1 / 'candidates' / identifier).glob('*.gif'):
            target = OUT / 'follower-v1-preserved' / identifier / source.name
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(source, target)
            assert sha(target.read_bytes()) == sha(source.read_bytes())
    repair = debutante_candidates()
    assert preserved == preserve_snapshot(), 'Prior corpus changed'
    manifest = {'version': 'v2-source-comparison', 'sourceCommit': COMMIT,
                'sourceRecords': records, 'entries': entries, 'debutantePaletteReview': repair,
                'originalBasedOnly': True, 'newArtOrMotionInvented': False,
                'appIntegrated': False, 'productionReady': False,
                'counts': {'formsBefore': 10, 'formsAfter': 10,
                           'preservedFollowerIdle': 20, 'preservedFollowerWalk': 22,
                           'newAnimatedIdle48': 20, 'newAnimatedIdle64': 20,
                           'newTrueWalkingAnimations': 0, 'paletteReviewVariants': 2},
                'rights': 'Smogon README assigns sprites to Nintendo/Game Freak/The Pokemon Company; source access is not redistribution approval. RHH individual permissions unresolved.',
                'remaining': ['No additional genuine PMD-style walk source found for these ten forms.',
                              'Battle idle derivatives are alternatives, not a coherent PMD idle/walk set.',
                              '48 vs 64 visual choice and perceived flatness/fidelity require dot review.',
                              'Strict palette candidate leaves uncertain white pixels; broad candidate is not confirmed official correction.',
                              'New walk motions require approved game/source walk frames, not interpolated or shaken idle.',
                              'Costume Pikachu, Mega forms, Gourgeist size forms and other generations not expanded.'],
                'onDot': ['Extract into a new isolated directory; do not overwrite an existing checkout.',
                          'Compare follower-v1-preserved with model-idle-48 and model-idle-64 for all ten forms/colors.',
                          'Compare debutante palette-review candidates with both front/back references; never mirror asymmetric native right for left.',
                          'No app integration or distribution until separate approval.']}
    put_json(OUT / 'manifest.json', manifest)
    put_json(OUT / 'preserved-baseline-sha256.json', preserved)
    files = {p.relative_to(REPO).as_posix(): sha(p.read_bytes()) for p in OUT.rglob('*')
             if p.is_file() and p.name != 'checksums.json'}
    for name in ('ImproveGen6SourceCandidates.py', 'PrepareGen5Sprites.py', 'SupplementGen6Gaps.py'):
        path = REPO / 'tools' / name
        files[path.relative_to(REPO).as_posix()] = sha(path.read_bytes())
    put_json(OUT / 'checksums.json', files)
    verify_only()
    if args.zip:
        paths = [p for p in OUT.rglob('*') if p.is_file()]
        paths += [p for p in V1.rglob('*') if p.is_file()]
        paths += [REPO / name for name in json.loads((V1 / 'preserved-baseline-sha256.json').read_text(encoding='utf-8'))]
        paths += [p for p in (ROOT / 'licenses').iterdir() if p.is_file()]
        paths += [REPO / 'tools' / name for name in ('ImproveGen6SourceCandidates.py', 'PrepareGen5Sprites.py',
                                                   'SupplementGen6Gaps.py', 'VerifyGen6Supplement.py')]
        paths.append(REPO / 'diagnostics/gen6-gap-handoff-20261012.zip')
        with zipfile.ZipFile(ZIP, 'w', zipfile.ZIP_DEFLATED) as archive:
            for path in sorted(set(paths)):
                archive.write(path, path.relative_to(REPO).as_posix())
        with zipfile.ZipFile(ZIP) as archive:
            assert archive.testzip() is None
            for name, expected in files.items():
                assert sha(archive.read(name)) == expected
            for name, expected in preserved.items():
                assert sha(archive.read(name)) == expected
        print('ZIP:', ZIP, 'bytes:', ZIP.stat().st_size, 'sha256:', sha(ZIP.read_bytes()))


if __name__ == '__main__':
    main()
