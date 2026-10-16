"""Export complete Gen7 review GIFs from pinned source sheets and gap art.

This is a mechanical crop/transparent-padding pass. No new pixels, repainting,
or image model is involved. Prepared GIFs are not a visual approval.
"""

import csv
import hashlib
import json
from collections import defaultdict
from pathlib import Path

from PIL import Image, ImageSequence

from PrepareGen5Sprites import extract, save_gif


PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites'
OUT = ROOT / 'prepared/gen7'


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read_csv(path):
    with path.open(encoding='utf-8', newline='') as stream:
        return list(csv.DictReader(stream))


def read_candidate(path):
    with Image.open(path) as gif:
        assert gif.format == 'GIF' and gif.info.get('loop') == 0
        frames = [(frame.convert('RGBA').copy(), frame.info['duration'])
                  for frame in ImageSequence.Iterator(gif)]
    assert frames and all(duration > 0 for _, duration in frames)
    return [frame for frame, _ in frames], [duration for _, duration in frames]


def source_frames(row, candidate):
    if row['status'] == 'source-unlisted':
        name = row['motion']
        if row['direction'] == 'left' and row['motion'] == 'walk':
            name += '_left' if 'walk_left' in candidate['outputs'] else ''
        output = candidate['outputs'][name]
        source = PROJECT / output['file']
        assert digest(source) == output['sha256']
        frames, durations = read_candidate(source)
        method = 'published-indexed-follower-palette'
        direction = 'native-left' if name.endswith('_left') else 'mirror-left' if row['direction'] == 'left' else 'source'
        return frames, durations, source, method, direction
    assert row['status'].startswith('structurally-valid') and row['alpha_status'] == 'binary-transparent'
    source = ROOT / row['local_file']
    assert digest(source) == row['sha256']
    folder = source.parent
    animation = 'Idle' if row['motion'] == 'idle' else 'Walk'
    xml = folder / 'AnimData.xml'
    assert xml.is_file()
    walk_row = 6 if row['direction'] == 'left' and row['left_source_relation'] == 'native-left-differs-from-mirror' else 2
    frames, durations = extract(folder, animation, walk_row)
    method = row['source_revision']
    direction = 'native-left' if walk_row == 6 and row['motion'] == 'walk' else 'mirror-left' if row['direction'] == 'left' else 'source'
    return frames, durations, source, method, direction


def normalized(groups):
    all_frames = [frame for frames, _ in groups.values() for frame in frames]
    canvas = max(max(frame.size) for frame in all_frames)
    centered = {}
    union = None
    for name, (frames, durations) in groups.items():
        series = []
        for frame in frames:
            box = Image.new('RGBA', (canvas, canvas))
            box.paste(frame, ((canvas - frame.width) // 2, (canvas - frame.height) // 2))
            area = box.getbbox()
            assert area is not None
            union = area if union is None else (min(union[0], area[0]), min(union[1], area[1]),
                                               max(union[2], area[2]), max(union[3], area[3]))
            series.append(box)
        centered[name] = (series, durations)
    border = 2
    output_size = max(union[2] - union[0], union[3] - union[1]) + 2 * border
    exports = {}
    for name, (frames, durations) in centered.items():
        series = []
        for frame in frames:
            cropped = frame.crop(union)
            output = Image.new('RGBA', (output_size, output_size))
            output.paste(cropped, ((output_size - cropped.width) // 2,
                                   output_size - cropped.height - border))
            series.append(output)
        exports[name] = (series, durations)
    return exports, {'canvas': canvas, 'sourceUnion': list(union), 'outputSize': output_size,
                     'bottomBorder': border}


def main():
    scope = [row for row in read_csv(ROOT / 'gen7-scope.csv') if row['decision'] == 'include']
    audit = read_csv(ROOT / 'gen7-asset-audit.csv')
    by_case = {(row['app_key'], row['color'], row['motion'], row['direction']): row for row in audit}
    assert len(scope) == 157 and len(by_case) == 942
    supplement = json.loads((ROOT / 'supplement-gen7-20261016/manifest.json').read_text(encoding='utf-8'))
    candidates = {(row['appKey'], row['color']): row for row in supplement['entries']}
    assert len(candidates) == 35 and supplement['gapCases'] == 105
    results = []
    for appearance in scope:
        key = appearance['app_key']
        groups, originals = {}, {}
        for color in ('normal', 'shiny'):
            for motion, direction in (('idle', 'front'), ('walk', 'right'), ('walk', 'left')):
                row = by_case[(key, color, motion, direction)]
                if direction == 'left' and row['left_source_relation'] == 'exact-mirror':
                    continue
                if direction == 'left' and row['status'] == 'source-unlisted' and \
                        'walk_left' not in candidates[(key, color)]['outputs']:
                    continue
                if direction == 'left' and row['left_source_relation'] == 'unknown' and row['status'] != 'source-unlisted':
                    # A one-direction original is mirrored at runtime.
                    continue
                frames, durations, source, method, facing = source_frames(row, candidates.get((key, color)))
                name = color + '_' + motion + ('_left' if direction == 'left' else '')
                groups[name] = (frames, durations)
                originals[name] = {'file': source.relative_to(PROJECT).as_posix(), 'sha256': digest(source),
                                   'method': method, 'direction': facing, 'frames': len(frames),
                                   'durationMs': sum(durations)}
        assert all(color + '_' + motion in groups for color in ('normal', 'shiny') for motion in ('idle', 'walk'))
        exports, layout = normalized(groups)
        outputs = {}
        for name, (frames, durations) in exports.items():
            target = OUT / key / (name + '.gif')
            result = save_gif(frames, durations, target)
            result['file'] = target.relative_to(PROJECT).as_posix()
            outputs[name] = result
        results.append({'appKey': key, 'number': int(appearance['number']),
                        'totemScaleReview': 'totem' in appearance['source_identifier'],
                        'layout': layout, 'sources': originals, 'outputs': outputs,
                        'visualReview': 'pending-on-dot'})
    assert len(results) == 157
    manifest = {'scope': 'gen7-scope.csv', 'sourceAudit': 'gen7-asset-audit.csv',
                'supplement': 'supplement-gen7-20261016/manifest.json',
                'method': 'source-pixel crop and transparent canvas normalization',
                'entries': results, 'visualReview': 'pending-on-dot', 'appIntegrated': False}
    (ROOT / 'gen7-prepared-manifest.json').write_bytes((json.dumps(manifest, ensure_ascii=False, indent=2) + '\n').encode('utf-8'))
    print('Prepared:', len(results), 'forms,', sum(len(row['outputs']) for row in results), 'GIFs')


if __name__ == '__main__':
    main()
