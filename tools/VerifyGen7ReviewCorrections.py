"""Headless pixel/timing checks and portable before/after contact sheets."""

import csv
import hashlib
import json
from collections import Counter
from pathlib import Path

from PIL import Image, ImageDraw, ImageSequence


PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites'
OUT = ROOT / 'review-corrections-gen7'
ORIGINAL = ROOT / 'gen7-dot-review-original/research/gen5-9-sprites/gen7-app-review-matrix.csv'
CURRENT = ROOT / 'gen7-app-review-matrix.csv'
GROUPS = {
    'plants': [('bounsweet', 'shiny'), ('steenee', 'shiny'), ('tsareena', 'shiny')],
    'minior': [('minior_' + color, 'shiny') for color in
               ('red', 'orange', 'yellow', 'green', 'blue', 'indigo', 'violet')],
    'marshadow': [('marshadow', 'normal'), ('marshadow', 'shiny')],
}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def rows(path):
    with path.open(encoding='utf-8', newline='') as stream:
        return list(csv.DictReader(stream))


def frames(path):
    with Image.open(path) as image:
        return [(frame.convert('RGBA').copy(), frame.info['duration'])
                for frame in ImageSequence.Iterator(image)]


def ink(frame):
    alpha = frame.getchannel('A')
    bbox = alpha.getbbox()
    return (bbox[2] - bbox[0], bbox[3] - bbox[1])


def sheet(name, appearances):
    cell_w, cell_h, label_w = 130, 150, 165
    canvas = Image.new('RGB', (label_w + 4 * cell_w, 32 + len(appearances) * cell_h), '#1e2029')
    pen = ImageDraw.Draw(canvas)
    for col, label in enumerate(('OLD idle', 'NEW idle', 'OLD walk', 'NEW walk')):
        pen.text((label_w + col * cell_w + 12, 10), label, fill='white')
    for row, (key, color) in enumerate(appearances):
        pen.text((8, 42 + row * cell_h), key + '\n' + color, fill='white')
        for motion_index, motion in enumerate(('idle', 'walk')):
            old = frames(ROOT / 'prepared/gen7' / key / (color + '_' + motion + '.gif'))
            new = frames(PROJECT / 'assets/pokemon/gen7' / key / (color + '_' + motion + '.gif'))
            for before_after, sequence in enumerate((old, new)):
                x = label_w + (motion_index * 2 + before_after) * cell_w
                y = 32 + row * cell_h
                pen.rectangle((x + 2, y + 2, x + cell_w - 3, y + cell_h - 3), outline='#555b69')
                for index, frame_number in enumerate((0, len(sequence) // 2)):
                    frame = sequence[frame_number][0]
                    # Same pixel scale in before and after; dimensions stay measurable.
                    enlarged = frame.resize((frame.width * 2, frame.height * 2), Image.Resampling.NEAREST)
                    target_x = x + 7 + index * 58
                    target_y = y + 24
                    canvas.paste(enlarged, (target_x, target_y), enlarged)
                pen.text((x + 8, y + 116), '%dx%d / %df' %
                         (ink(sequence[0][0])[0], ink(sequence[0][0])[1], len(sequence)), fill='#d4d7e2')
    path = OUT / ('before-after-' + name + '.png')
    canvas.save(path)
    return {'file': path.relative_to(PROJECT).as_posix(), 'sha256': digest(path)}


def main():
    before, now = rows(ORIGINAL), rows(CURRENT)
    assert len(before) == len(now) == 942
    decisions = Counter(row['reviewDecision'] for row in now)
    assert decisions == Counter({'outside-51': 891, 'corrected': 39, 'hold': 6, 'maintain': 6})
    changed = 0
    for old, current in zip(before, now):
        assert all(old[field] == current[field] for field in
                   ('number', 'key', 'color', 'motion', 'direction'))
        assert current['dotOriginalSha256'] == old['sha256']
        assert current['staticVisualEvidence'] == old['staticVisualEvidence']
        assert current['evidenceSha256'] == old['evidenceSha256']
        assert current['nativeWindowsReview'] == 'not-run'
        assert digest(PROJECT / current['asset']) == current['sha256']
        if current['reviewDecision'] == 'corrected':
            if current['key'] == 'marshadow' and current['color'] == 'normal':
                # The accepted common pose returns to the pinned calm normal
                # palette; it may exactly match the pre-correction dot hash.
                assert current['sha256'] == old['sha256']
            else:
                assert current['sha256'] != old['sha256']
                changed += 1
        elif current['reviewDecision'] in ('maintain', 'hold'):
            assert current['sha256'] == old['sha256']
    assert changed == 36

    manifest = json.loads((OUT / 'manifest.json').read_text(encoding='utf-8'))
    assert len(manifest['records']) == 36
    for record in manifest['records']:
        source = PROJECT / record['source']
        result = PROJECT / record['file']
        assert digest(source) == record['sourceSha256']
        assert digest(result) == record['sha256']
        current = frames(result)
        assert len(current) == record['frames']
        assert sum(duration for _, duration in current) == record['durationMs']
        assert all(len({frame.tobytes() for frame, _ in current}) > 1 for _ in (0,))
        if record['key'] in ('bounsweet', 'steenee', 'tsareena'):
            old = frames(source)
            assert len(old) == len(current)
            assert all(a.size == b.size and ta == tb and
                       a.getchannel('A').tobytes() == b.getchannel('A').tobytes()
                       for (a, ta), (b, tb) in zip(old, current))
        elif record['key'] == 'minior_meteor':
            from CorrectMiniorMeteorPalette import palette_only
            assert result.read_bytes() == palette_only(source.read_bytes())
        elif record['key'].startswith('minior_'):
            normal_kind = 'normal_' + record['kind'][6:]
            normal = frames(PROJECT / 'assets/pokemon/gen7' / record['key'] /
                            (normal_kind + '.gif'))
            assert len(normal) == len(current) == 12
            assert all(a.size == b.size and ta == tb and
                       a.getchannel('A').tobytes() == b.getchannel('A').tobytes()
                       for (a, ta), (b, tb) in zip(normal, current))
            assert all(ink(a) == ink(b) for (a, _), (b, _) in zip(normal, current))
        elif record['key'] == 'marshadow':
            motion = record['kind'].split('_')[1]
            other = ('shiny_' if record['kind'].startswith('normal_') else 'normal_') + motion
            pair = frames(OUT / 'marshadow' / (other + '.gif'))
            assert len(current) == len(pair)
            assert all(a.size == b.size and ta == tb and
                       a.getchannel('A').tobytes() == b.getchannel('A').tobytes()
                       for (a, ta), (b, tb) in zip(current, pair))
    comparisons = [sheet(group, entries) for group, entries in GROUPS.items()]
    path = OUT / 'comparison-manifest.json'
    with path.open('w', encoding='utf-8', newline='\n') as stream:
        stream.write(json.dumps({'sheets': comparisons, 'verifiedChangedCases': changed,
                                 'correctedDecisionCases': 39, 'restoredOriginalCases': 3,
                                 'maintainedCases': 6, 'heldCases': 6}, indent=2) + '\n')
    print('Verified 51 decisions, 36 correction GIFs and 3 before/after sheets')


if __name__ == '__main__':
    main()
