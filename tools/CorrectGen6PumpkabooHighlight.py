"""Correct the one mislabeled shiny Small Pumpkaboo hair highlight palette entry.

Edits palette bytes only. GIF image data, timing, alpha and frame structure stay
byte-identical. The prepared research GIF is the immutable input.
"""

import hashlib
import json
import sys
from io import BytesIO
from pathlib import Path

from PIL import Image


OLD = bytes((96, 85, 67))
NEW = bytes((66, 66, 66))
SOURCE_SHA = {
    'idle': '70707c2c2008d36185b35cbac9eb0a423666d2013e0415679ea50170c84847b3',
    'walk': 'dcafa56ca8ad4d40058c8f780ea05fccfa653d65af52e01cc545caa8ca11de45',
}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def palette_offsets(data):
    """Return the index-5 RGB triplet in each GIF color table."""
    assert data[:6] in (b'GIF87a', b'GIF89a')
    pos = 13
    palettes = []
    if data[10] & 0x80:
        size = 2 ** ((data[10] & 7) + 1)
        assert size > 5
        palettes.append(pos + 5 * 3)
        pos += size * 3
    frames = 0
    while pos < len(data):
        tag = data[pos]
        if tag == 0x3B:
            assert pos == len(data) - 1
            break
        if tag == 0x21:
            pos += 2
            size = data[pos]
            pos += 1 + size
            while data[pos]:
                size = data[pos]
                pos += 1 + size
            pos += 1
        elif tag == 0x2C:
            packed = data[pos + 9]
            pos += 10
            frames += 1
            if packed & 0x80:
                size = 2 ** ((packed & 7) + 1)
                assert size > 5
                palettes.append(pos + 5 * 3)
                pos += size * 3
            pos += 1  # LZW minimum code size
            while data[pos]:
                size = data[pos]
                pos += 1 + size
            pos += 1
        else:
            raise ValueError('Unexpected GIF block at ' + str(pos))
    assert frames == 8 and len(palettes) == 8
    return palettes


def correct_bytes(source):
    offsets = palette_offsets(source)
    assert all(source[offset:offset + 3] == OLD for offset in offsets)
    corrected = bytearray(source)
    for offset in offsets:
        corrected[offset:offset + 3] = NEW
    return bytes(corrected), offsets


def frame_evidence(before, after, motion):
    evidence = []
    with Image.open(BytesIO(before)) as old, Image.open(BytesIO(after)) as new:
        assert old.n_frames == new.n_frames == 8
        for frame in range(8):
            old.seek(frame)
            new.seek(frame)
            assert old.size == new.size and old.info.get('duration') == new.info.get('duration')
            a = old.convert('RGBA')
            b = new.convert('RGBA')
            coords = []
            for y in range(a.height):
                for x in range(a.width):
                    original = a.getpixel((x, y))
                    changed = b.getpixel((x, y))
                    if original != changed:
                        assert original == (*OLD, 255) and changed == (*NEW, 255)
                        coords.append([x, y])
            expected = (32 <= len(coords) <= 36) if motion == 'idle' else (18 <= len(coords) <= 20)
            assert expected, (motion, frame, len(coords))
            evidence.append({'frame': frame, 'changedPixels': len(coords),
                             'coordinates': coords, 'durationMs': old.info['duration']})
    return evidence


def main():
    assert sys.argv[1:] in ([], ['--report'], ['--refresh-report'])
    root = Path(__file__).resolve().parents[1]
    source_dir = root / 'research/gen5-9-sprites/prepared/gen6/pumpkaboo-small'
    target_dir = root / 'assets/pokemon/gen6/pumpkaboo-small'
    report = {'form': 'pumpkaboo-small', 'color': 'shiny',
              'reason': 'Palette index 5 retained normal brown on the hair highlight; '
                        'the corresponding large shiny highlight is neutral gray.',
              'paletteEntry': 5, 'beforeRgb': list(OLD), 'afterRgb': list(NEW),
              'sourcePreserved': 'research/gen5-9-sprites/prepared/gen6/pumpkaboo-small/',
              'edits': []}
    with Image.open(target_dir / 'normal_idle.gif') as small_normal, \
         Image.open(root / 'assets/pokemon/gen6/pumpkaboo-large/shiny_idle.gif') as large_shiny:
        normal_palette = small_normal.getpalette()
        large_palette = large_shiny.getpalette()
        assert bytes(normal_palette[4 * 3:4 * 3 + 3]) == OLD
        assert bytes(large_palette[4 * 3:4 * 3 + 3]) == NEW
    report['paletteEvidence'] = {
        'smallNormalHairHighlight': {'paletteIndex': 4, 'rgb': list(OLD)},
        'smallShinyHairHighlightBefore': {'paletteIndex': 5, 'rgb': list(OLD)},
        'largeShinyCorrespondingHighlight': {'paletteIndex': 4, 'rgb': list(NEW)},
        'externalReferenceNote': 'User-provided HOME/X/Y Small shiny comparison: upper fur is black/gray; not a new pixel source.',
    }
    for motion in ('idle', 'walk'):
        source_path = source_dir / ('shiny_' + motion + '.gif')
        target_path = target_dir / ('shiny_' + motion + '.gif')
        source = source_path.read_bytes()
        assert sha(source) == SOURCE_SHA[motion]
        corrected, offsets = correct_bytes(source)
        evidence = frame_evidence(source, corrected, motion)
        assert target_path.read_bytes() in (source, corrected), 'Unexpected existing app asset'
        if target_path.read_bytes() == source:
            target_path.write_bytes(corrected)
        assert target_path.read_bytes() == corrected
        print(motion, 'source', sha(source), 'corrected', sha(corrected),
              'palette offsets', offsets, 'per-frame changed pixels',
              [item['changedPixels'] for item in evidence])
        report['edits'].append({'motion': motion,
                                'source': source_path.relative_to(root).as_posix(),
                                'target': target_path.relative_to(root).as_posix(),
                                'sourceBytes': len(source), 'correctedBytes': len(corrected),
                                'sourceSha256': sha(source), 'correctedSha256': sha(corrected),
                                'paletteByteOffsets': offsets, 'frames': evidence})
    if sys.argv[1:] in (['--report'], ['--refresh-report']):
        baseline = root / 'temp/gen6-app-review-20261012/assets/pokemon/gen6'
        for path in sorted((root / 'assets/pokemon/gen6').rglob('*.gif')):
            if path.parent.name == 'pumpkaboo-small' and path.name in ('shiny_idle.gif', 'shiny_walk.gif'):
                continue
            assert path.read_bytes() == (baseline / path.relative_to(root / 'assets/pokemon/gen6')).read_bytes(), path
        report['otherGen6GifsUnchangedFromPriorReviewSnapshot'] = 476
        report['unchangedParts'] = ['normal Small Pumpkaboo', 'other sizes', 'pumpkin body',
                                    'eyes', 'silhouette', 'alpha', 'GIF frame count and timing',
                                    'all non-index-5 palette entries and compressed image data']
        output = root / 'temp/gen6-app-review-20261012/CORRECTION_REPORT.json'
        if sys.argv[1:] == ['--report']:
            assert not output.exists(), 'Refusing to replace existing correction report'
        else:
            assert output.exists(), 'Cannot refresh missing correction report'
        output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
        print('PASS: 476 other Gen6 GIFs match previous review snapshot')


if __name__ == '__main__':
    main()
