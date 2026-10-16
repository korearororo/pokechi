"""Fill only confirmed Gen7 motion gaps from existing indexed follower art.

No generative image model or invented silhouette is used. Source PNG indices,
source normal/shiny palettes and source animation frames remain byte-traceable.
The outputs are research review candidates, not app assets until promoted.
"""

import concurrent.futures
import csv
import hashlib
import json
import urllib.request
from collections import defaultdict
from pathlib import Path

from PIL import Image, ImageOps, ImageSequence

from PrepareGen5Sprites import save_gif
from SupplementGen6Gaps import colorize, palette, tile


PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites'
OUT = ROOT / 'supplement-gen7-20261016'
COMMIT = '7b4344c7ee867c98c8fb9d6026791df4f8eaecf7'
BASE = f'https://raw.githubusercontent.com/rh-hideout/pokeemerald-expansion/{COMMIT}/'
CAPS = {'original', 'hoenn', 'sinnoh', 'unova', 'kalos', 'alola', 'partner'}
PADDING = 1


def sha(data):
    return hashlib.sha256(data).hexdigest()


def download(path):
    target = OUT / 'sources' / path
    url = BASE + path
    if target.exists():
        data = target.read_bytes()
    else:
        with urllib.request.urlopen(url, timeout=30) as response:
            data = response.read()
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
    return {'url': url, 'file': target.relative_to(PROJECT).as_posix(),
            'sha256': sha(data), 'bytes': len(data)}


def source_paths(key, color):
    if key == 'gumshoos_totem':
        folder = 'gumshoos'
    elif key.startswith('pikachu_') and key.endswith('_cap'):
        cap = key[len('pikachu_'):-len('_cap')]
        if cap not in CAPS:
            raise ValueError('Unknown cap: ' + key)
        folder = 'pikachu/' + cap
    elif key.startswith('minior_'):
        hue = key[len('minior_'):]
        folder = 'minior/core'
        if color == 'normal':
            return (f'graphics/pokemon/{folder}/overworld.png',
                    f'graphics/pokemon/{folder}/{hue}/overworld_normal.pal')
        return (f'graphics/pokemon/{folder}/overworld.png',
                f'graphics/pokemon/{folder}/overworld_shiny.pal')
    elif key == 'necrozma_dawn':
        folder = 'necrozma/dawn_wings'
    elif key == 'necrozma_dusk':
        folder = 'necrozma/dusk_mane'
    elif key in {'oranguru', 'shiinotic', 'trumbeak', 'gumshoos'}:
        folder = key
    else:
        raise ValueError('No original follower art mapping: ' + key)
    return (f'graphics/pokemon/{folder}/overworld.png',
            f'graphics/pokemon/{folder}/overworld_{color}.pal')


def pad(frame):
    output = Image.new('RGBA', (frame.width + 2 * PADDING, frame.height + 2 * PADDING))
    output.paste(frame, (PADDING, PADDING))
    return output


def verify_candidate(path, frames, durations):
    with Image.open(path) as gif:
        assert gif.format == 'GIF' and gif.info['loop'] == 0
        decoded = [(frame.convert('RGBA').copy(), frame.info['duration'])
                   for frame in ImageSequence.Iterator(gif)]
    expected = [frame for frame, duration in zip(frames, durations)
                for _ in range(duration // 10)]
    actual = [frame for frame, duration in decoded
              for _ in range(duration // 10)]
    assert len(expected) == len(actual), 'Animation duration differs from source'
    for wanted, got in zip(expected, actual):
        assert wanted.size == got.size and wanted.tobytes() == got.tobytes(), 'Lossy pixel/timing conversion'
        assert got.getbbox() is not None, 'Empty frame'
        width, height = got.size
        assert not any(got.getpixel((x, y))[3] for x in range(width) for y in range(height)
                       if x in (0, width - 1) or y in (0, height - 1)), 'Frame touches canvas edge'
    poses = set()
    for frame, _ in decoded:
        cut = frame.crop(frame.getbbox())
        poses.add((cut.size, cut.tobytes()))
    return {'decodedFrames': len(decoded), 'durationMs': sum(duration for _, duration in decoded),
            'distinctCroppedPoses': len(poses), 'pixelTimelineMatchesSource': True,
            'emptyFrames': 0, 'edgePixels': 0}


def main():
    with (ROOT / 'gen7-asset-gaps.csv').open(encoding='utf-8', newline='') as stream:
        gaps = list(csv.DictReader(stream))
    required = defaultdict(set)
    for gap in gaps:
        required[(gap['app_key'], gap['color'])].add(gap['motion'])
    source_names = {'README.md', 'CREDITS.md', 'src/data/object_events/object_event_anims.h'}
    for (key, color) in required:
        source_names.update(source_paths(key, color))
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        records = list(pool.map(download, sorted(source_names)))
    records_by_path = {item['url'][len(BASE):]: item for item in records}
    entries = []
    for (key, color), motions in sorted(required.items()):
        image_path, palette_path = source_paths(key, color)
        original = OUT / 'sources' / image_path
        with Image.open(original) as image:
            image.load()
            if image.format != 'PNG' or image.mode != 'P' or image.size not in ((192, 32), (256, 32)):
                raise ValueError('Unexpected indexed follower sheet: ' + str(original))
            if max(image.tobytes()) >= 16:
                raise ValueError('Follower sheet exceeds supplied 16-color palette: ' + str(original))
            pixels = colorize(image, palette((OUT / 'sources' / palette_path).read_bytes()))
        if pixels.getbbox() is None:
            raise ValueError('Empty art: ' + key)
        reference = ROOT / 'references/gen7' / key / (color + '.png')
        if not reference.is_file():
            raise ValueError('Missing downloaded form/color reference: ' + str(reference))
        outputs = {}
        groups = {'idle': ([pad(tile(pixels, 0))], [1000]),
                  'walk': ([pad(tile(pixels, i, image.size[0] == 192)) for i in
                            ((4, 5, 5, 4) if image.size[0] == 192 else (6, 7, 7, 6))], [100] * 4)}
        if image.size[0] == 256:
            groups['walk_left'] = ([pad(tile(pixels, i)) for i in (4, 5, 5, 4)], [100] * 4)
        for motion in sorted(motions):
            frames, durations = groups[motion]
            target = OUT / 'candidates' / key / f'{color}_{motion}.gif'
            result = save_gif(frames, durations, target)
            result['file'] = target.relative_to(PROJECT).as_posix()
            result['validation'] = verify_candidate(target, frames, durations)
            if motion == 'walk' and result['validation']['distinctCroppedPoses'] < 2:
                if not key.startswith('minior_'):
                    raise ValueError('Static source walk: ' + key)
                # The published core sheet has two identical side tiles. The
                # floating sprite translates with the app, without invented art.
                result['validation']['sourceHoverTilesIdentical'] = True
            outputs[motion] = result
        if 'walk_left' in groups and 'walk' in motions:
            frames, durations = groups['walk_left']
            target = OUT / 'candidates' / key / f'{color}_walk_left.gif'
            result = save_gif(frames, durations, target)
            result['file'] = target.relative_to(PROJECT).as_posix()
            result['validation'] = verify_candidate(target, frames, durations)
            outputs['walk_left'] = result
        elif 'walk' in motions:
            left = [ImageOps.mirror(frame) for frame in groups['walk'][0]]
            source_left = [pad(tile(pixels, i)) for i in (4, 5, 5, 4)]
            if any(a.tobytes() != b.tobytes() for a, b in zip(left, source_left)):
                raise ValueError('Follower left differs from mirrored right: ' + key)
        entries.append({'appKey': key, 'color': color, 'sourceSheet': records_by_path[image_path],
                        'sourcePalette': records_by_path[palette_path],
                        'reference': {'file': reference.relative_to(PROJECT).as_posix(),
                                      'sha256': sha(reference.read_bytes())},
                        'canvas': list(image.size), 'outputTile': [32 + 2 * PADDING] * 2,
                        'transparentPadding': PADDING, 'totemScaleNeeded': key == 'gumshoos_totem',
                        'outputs': outputs, 'visualReview': 'pending-on-dot'})
    manifest = {'sourceRepository': 'rh-hideout/pokeemerald-expansion', 'sourceCommit': COMMIT,
                'note': 'Existing indexed follower frames and palettes only; no novel pixels or AI image generation.',
                'sourceRecords': records, 'entries': entries,
                'gapCases': len(gaps), 'gapAnimations': sum(len(item['outputs']) for item in entries),
                'appIntegrated': False, 'visualReview': 'pending-on-dot'}
    (OUT / 'manifest.json').write_bytes((json.dumps(manifest, ensure_ascii=False, indent=2) + '\n').encode('utf-8'))
    print('Source follower art:', len(records), 'files; gap variants:', len(entries),
          'candidate GIFs:', manifest['gapAnimations'], 'for', len(gaps), 'missing direction cases')


if __name__ == '__main__':
    main()
