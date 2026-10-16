"""Headless integrity check for Gen7 research GIFs, not a visual approval."""

import csv
import hashlib
import json
from collections import Counter
from pathlib import Path

from PIL import Image, ImageSequence


PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites'


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def rows(path):
    with path.open(encoding='utf-8', newline='') as stream:
        return list(csv.DictReader(stream))


def check_gif(record):
    path = PROJECT / record['file']
    assert path.is_file() and digest(path) == record['sha256'], str(path)
    with Image.open(path) as image:
        assert image.format == 'GIF' and image.info.get('loop') == 0
        assert list(image.size) == record['size']
        frames = [(frame.convert('RGBA').copy(), frame.info['duration'])
                  for frame in ImageSequence.Iterator(image)]
    assert 1 <= len(frames) <= record['sourceFrames']
    assert sum(duration for _, duration in frames) == record['durationMs']
    for frame, duration in frames:
        assert duration > 0 and frame.getbbox() is not None
        width, height = frame.size
        assert not any(frame.getpixel((x, y))[3] for x in range(width) for y in range(height)
                       if x in (0, width - 1) or y in (0, height - 1))


def main():
    scope = [row for row in rows(ROOT / 'gen7-scope.csv') if row['decision'] == 'include']
    audit = rows(ROOT / 'gen7-asset-audit.csv')
    gaps = [row for row in audit if row['status'] == 'source-unlisted']
    supplement = json.loads((ROOT / 'supplement-gen7-20261016/manifest.json').read_text(encoding='utf-8'))
    prepared = json.loads((ROOT / 'gen7-prepared-manifest.json').read_text(encoding='utf-8'))
    assert len(scope) == 157 and len(audit) == 942 and len(gaps) == supplement['gapCases'] == 105
    assert len(prepared['entries']) == len(scope)
    gap_variants = {(row['app_key'], row['color']) for row in gaps}
    assert gap_variants == {(row['appKey'], row['color']) for row in supplement['entries']}
    source_records = {row['file']: row for row in supplement['sourceRecords']}
    for file, record in source_records.items():
        assert digest(PROJECT / file) == record['sha256']
    for entry in supplement['entries']:
        assert digest(PROJECT / entry['reference']['file']) == entry['reference']['sha256']
        for record in entry['outputs'].values():
            check_gif(record)
            assert record['validation']['pixelTimelineMatchesSource']
            assert record['validation']['emptyFrames'] == record['validation']['edgePixels'] == 0
    output_count = Counter()
    for expected, entry in zip(scope, prepared['entries']):
        assert expected['app_key'] == entry['appKey']
        assert int(expected['number']) == entry['number']
        assert all(color + '_' + motion in entry['outputs'] for color in ('normal', 'shiny')
                   for motion in ('idle', 'walk'))
        assert set(entry['outputs']) == set(entry['sources'])
        assert all(output['size'] == [entry['layout']['outputSize']] * 2
                   for output in entry['outputs'].values())
        for name, record in entry['outputs'].items():
            check_gif(record)
            source = entry['sources'][name]
            assert digest(PROJECT / source['file']) == source['sha256']
            output_count[name] += 1
        for motion in ('idle', 'walk'):
            if entry['outputs']['normal_' + motion]['sha256'] == entry['outputs']['shiny_' + motion]['sha256']:
                # Alolan Diglett/Dugtrio are fully underground in their source
                # walk frames; only their idle frames expose color differences.
                assert motion == 'walk' and entry['appKey'] in ('diglett_alola', 'dugtrio_alola')
    assert all(output_count[name] == 157 for name in ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk'))
    assert sum(output_count.values()) == 782
    print('Verified Gen7:', len(scope), 'forms,', len(audit), 'direction cases,',
          len(gaps), 'supplemented cases,', sum(output_count.values()), 'prepared GIFs')
    print('Native left exports:', output_count['normal_walk_left'] + output_count['shiny_walk_left'])
    print('Visual/UI review remains pending.')


if __name__ == '__main__':
    main()
