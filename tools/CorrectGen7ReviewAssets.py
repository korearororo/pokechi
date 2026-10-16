"""Source-backed Gen7 review corrections; never rewrite the pinned originals.

The shape/timing of each output comes from a pinned prepared GIF. Plant purple
comes from paired reference PNGs. Marshadow's calm-state hair comes from its
pinned normal/shiny PMD palettes. Minior's shared black palette comes from its
published small shiny follower GIF.
"""

import hashlib
import json
from collections import Counter
from pathlib import Path

from PIL import Image, ImageSequence

from PrepareGen5Sprites import save_gif


PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites'
OUT = ROOT / 'review-corrections-gen7'
PREPARED = json.loads((ROOT / 'gen7-prepared-manifest.json').read_text(encoding='utf-8'))
BY_KEY = {entry['appKey']: entry for entry in PREPARED['entries']}
PLANTS = ('bounsweet', 'steenee', 'tsareena')
MINIOR = tuple('minior_' + color for color in
               ('red', 'orange', 'yellow', 'green', 'blue', 'indigo', 'violet'))

# Each destination is an exact RGB from the matching pinned shiny reference.
# Only the blue/grey leaf pixels of the existing shiny PMD source are changed.
LEAF_PALETTES = {
    'bounsweet': {
        (181, 206, 255): (204, 178, 255),
        (132, 156, 255): (153, 134, 191),
        (82, 99, 181): (153, 134, 191),
        (49, 57, 140): (102, 89, 128),
    },
    'steenee': {
        (215, 210, 237): (223, 160, 239),
        (201, 194, 231): (223, 160, 239),
        (179, 169, 206): (183, 107, 207),
        (159, 129, 190): (183, 107, 207),
        (151, 131, 170): (112, 58, 148),
    },
    'tsareena': {
        (181, 206, 255): (223, 160, 239),
        (132, 156, 255): (183, 107, 207),
        (82, 99, 181): (112, 58, 148),
        (49, 57, 140): (112, 58, 148),
    },
}

# Indexed by the pinned PMD red-core palette. All seven normal core animation
# sheets have pixel-identical alpha/pose geometry; their shiny has one shared
# published black palette. Values below are all present in that shiny source.
MINIOR_PALETTE = {
    (0, 0, 0): (0, 0, 0),
    (109, 37, 66): (33, 33, 33),
    (145, 52, 89): (64, 62, 63),
    (183, 71, 114): (112, 65, 81),
    (212, 89, 135): (120, 79, 93),
    (232, 111, 157): (127, 92, 104),
    (211, 137, 167): (132, 132, 132),
    (234, 158, 188): (132, 132, 132),
    (239, 162, 193): (132, 175, 70),
    (232, 194, 207): (132, 132, 132),
    (247, 221, 230): (213, 213, 213),
    (255, 237, 243): (245, 245, 245),
    (255, 255, 255): (255, 255, 255),
}

MARSHADOW_HAIR = {
    'normal': {
        (104, 104, 108): (104, 104, 108),
        (81, 81, 86): (81, 81, 86),
        (64, 64, 69): (64, 64, 69),
        (35, 35, 39): (35, 35, 39),
    },
    'shiny': {
        (104, 104, 108): (97, 97, 97),
        (81, 81, 86): (77, 79, 80),
        (64, 64, 69): (44, 46, 47),
        (35, 35, 39): (44, 46, 47),
    },
}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def source(key, kind):
    record = BY_KEY[key]['outputs'][kind]
    path = PROJECT / record['file']
    assert digest(path) == record['sha256'], path
    with Image.open(path) as image:
        frames = [(frame.convert('RGBA').copy(), frame.info['duration'])
                  for frame in ImageSequence.Iterator(image)]
    assert sum(duration for _, duration in frames) == record['durationMs']
    return frames, record


def rgb_set(path):
    with Image.open(path) as image:
        return {pixel[:3] for pixel in image.convert('RGBA').get_flattened_data() if pixel[3]}


def recolor(frame, mapping):
    output = Image.new('RGBA', frame.size)
    before = list(frame.get_flattened_data())
    output.putdata([(*mapping.get(pixel[:3], pixel[:3]), pixel[3]) if pixel[3] else pixel
                    for pixel in before])
    assert output.getchannel('A').tobytes() == frame.getchannel('A').tobytes()
    return output, sum(pixel[:3] in mapping and mapping[pixel[:3]] != pixel[:3]
                       for pixel in before if pixel[3])


def marshadow(frame, color):
    # The pinned normal PMD state is the common silhouette. The eyes identify
    # the lower edge of the head tuft in each original pose; no outline moves.
    eyes = [y for y in range(frame.height) for x in range(frame.width)
            if (lambda p: p[3] and p[0] > 200 and p[1] < 240 and p[2] < 150)(frame.getpixel((x, y)))]
    assert eyes, 'Marshadow source has no identifiable eyes'
    top = frame.getbbox()[1]
    hair_bottom = min(eyes) - 2
    assert 4 <= hair_bottom - top <= 12, (top, hair_bottom)
    mapping = MARSHADOW_HAIR[color]
    output = frame.copy()
    changed = 0
    for y in range(top, hair_bottom):
        for x in range(frame.width):
            pixel = frame.getpixel((x, y))
            if pixel[3] and pixel[:3] in mapping:
                target = mapping[pixel[:3]]
                if target != pixel[:3]:
                    output.putpixel((x, y), (*target, pixel[3]))
                    changed += 1
    assert (changed or color == 'normal') and output.getchannel('A').tobytes() == frame.getchannel('A').tobytes()
    return output, changed


def save(key, kind, frames, prior, method, changed):
    target = OUT / key / (kind + '.gif')
    saved = save_gif([frame for frame, _ in frames],
                     [duration for _, duration in frames], target)
    with Image.open(target) as image:
        decoded = [(frame.convert('RGBA').copy(), frame.info['duration'])
                   for frame in ImageSequence.Iterator(image)]
    assert len(decoded) == len(frames)
    assert all(a.tobytes() == b.tobytes() and ta == tb
               for (a, ta), (b, tb) in zip(frames, decoded)), target
    return {'key': key, 'kind': kind, 'source': prior['file'],
            'sourceSha256': prior['sha256'], 'file': target.relative_to(PROJECT).as_posix(),
            'sha256': saved['sha256'], 'frames': len(frames),
            'durationMs': saved['durationMs'], 'changedPixels': changed,
            'method': method}


def main():
    records = []
    for key in PLANTS:
        reference = ROOT / 'references/gen7' / key / 'shiny.png'
        assert set(LEAF_PALETTES[key].values()) <= rgb_set(reference)
        for kind in ('shiny_idle', 'shiny_walk', 'shiny_walk_left'):
            if kind not in BY_KEY[key]['outputs']:
                continue
            old, prior = source(key, kind)
            converted = [(*recolor(frame, LEAF_PALETTES[key]), duration)
                         for frame, duration in old]
            assert all(changed for _, changed, _ in converted)
            records.append(save(key, kind, [(frame, duration) for frame, _, duration in converted],
                                prior, 'pinned-PMD-palette-to-paired-shiny-reference',
                                sum(changed for _, changed, _ in converted)))

    # The palette is taken from the existing indexed follower shiny, but pose,
    # canvas, alpha and 12-frame timing come from the matching PMD normal form.
    donor = set()
    for kind in ('shiny_idle', 'shiny_walk'):
        donor |= {pixel[:3] for frame, _ in source('minior_red', kind)[0]
                  for pixel in frame.get_flattened_data() if pixel[3]}
    assert set(MINIOR_PALETTE.values()) <= donor
    for key in MINIOR:
        for motion in ('idle', 'walk', 'walk_left'):
            kind = 'normal_' + motion
            old, prior = source(key, kind)
            red, _ = source('minior_red', kind)
            assert len(old) == len(red) == 12
            converted = []
            changed_pixels = 0
            for (frame, duration), (reference, ref_duration) in zip(old, red):
                assert duration == ref_duration and frame.size == reference.size
                assert frame.getchannel('A').tobytes() == reference.getchannel('A').tobytes()
                colors = {p[:3] for p in reference.get_flattened_data() if p[3]}
                assert colors <= MINIOR_PALETTE.keys()
                recolored, changed = recolor(reference, MINIOR_PALETTE)
                changed_pixels += changed
                converted.append((recolored, duration))
            target_kind = 'shiny_' + motion
            records.append(save(key, target_kind, converted, prior,
                                'pinned-PMD-12-pose-and-published-shiny-palette',
                                changed_pixels))

    shiny_source_colors = {pixel[:3] for motion in ('idle', 'walk')
                           for frame, _ in source('marshadow', 'shiny_' + motion)[0]
                           for pixel in frame.get_flattened_data() if pixel[3]}
    assert set(MARSHADOW_HAIR['shiny'].values()) <= shiny_source_colors
    for color in ('normal', 'shiny'):
        for motion in ('idle', 'walk'):
            old, prior = source('marshadow', 'normal_' + motion)
            converted = []
            for frame, duration in old:
                result, changed = marshadow(frame, color)
                converted.append((result, duration, changed))
            records.append(save('marshadow', color + '_' + motion,
                                [(frame, duration) for frame, duration, _ in converted], prior,
                                'common-pinned-PMD-normal-pose-and-calm-source-hair',
                                sum(changed for _, _, changed in converted)))

    assert len(records) == 33  # 8 plant, 21 Minior, 4 Marshadow GIFs
    # Preserve the separately reproducible GIF color-table correction.
    existing = OUT / 'manifest.json'
    if existing.exists():
        records.extend(r for r in json.loads(existing.read_text(encoding='utf-8'))['records']
                       if r['key'] == 'minior_meteor')
    manifest = {'originalPreparedManifest': 'gen7-prepared-manifest.json',
                'sourceCommit': '53e446556fbe5b63b503da41b38db1ae7a795a5a',
                'note': 'Original GIFs are untouched; no generated silhouette or new dot art.',
                'records': records}
    with (OUT / 'manifest.json').open('w', encoding='utf-8', newline='\n') as stream:
        stream.write(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n')
    print('Corrected source-backed Gen7 GIFs:', len(records))


if __name__ == '__main__':
    main()
