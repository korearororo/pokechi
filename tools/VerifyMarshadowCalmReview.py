"""Verify Marshadow-only calm hair recolor and emit before/after evidence."""

import csv
import hashlib
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageSequence


PROJECT = Path(__file__).resolve().parents[1]
REVIEW = PROJECT / 'research/gen5-9-sprites/marshadow-calm-review'
ASSETS = PROJECT / 'assets/pokemon/gen7/marshadow'
MATRIX = PROJECT / 'research/gen5-9-sprites/gen7-app-review-matrix.csv'
KINDS = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')
BEFORE_SHA = {
    'normal_idle': '92bd15933e73ea32f56acf2f1b1fa8e7761ac38e67dd1cc9b3a75c395733f875',
    'normal_walk': '7e3d96a5f37997dd10b34827972573867ae427c538abc32c004bb1e99c7321e7',
    'shiny_idle': '5b5c09e09e705a20ebb87de45eafb5b9e672c1612914bbff8fa8fe3eac82fdd4',
    'shiny_walk': '6d10644f25519eb8466e9363da76e5179e002f6f761ee4504d18661266f37b8a',
}
BASELINE_SHA = {
    'review-matrix.csv': '7ee68e36c4c1aa32fa7e4736b508970db0570a29aedcdf9a0cf054024f55b08d',
    'correction-manifest.json': '29fe8e05c36e5e708539f8bdb6f718dbcfa7f9ced20523486c15affdf65551c0',
    'comparison-manifest.json': '3b2c078607a8b765b5e09d5c26b9a70766b736e24c953ba8cf8fc764aaecb3c2',
    'previous-comparison.png': '629a39627d4df74287c1d826a14bab8bb87a134d8d270cf1939b0b0f17b04d66',
}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def frames(path):
    with Image.open(path) as image:
        return [(frame.convert('RGBA').copy(), frame.info['duration'])
                for frame in ImageSequence.Iterator(image)]


def hair_edge(frame):
    eye_rows = [y for y in range(frame.height) for x in range(frame.width)
                if (lambda p: p[3] and p[0] > 200 and p[1] < 240 and p[2] < 150)
                (frame.getpixel((x, y)))]
    assert eye_rows
    return min(eye_rows) - 2


def main():
    for name, expected in BASELINE_SHA.items():
        assert digest(REVIEW / 'before' / name) == expected
    original_manifest = json.loads((REVIEW / 'before/correction-manifest.json').read_text(encoding='utf-8'))
    current_manifest = json.loads((PROJECT / 'research/gen5-9-sprites/review-corrections-gen7/manifest.json').read_text(encoding='utf-8'))
    assert len(original_manifest['records']) == 33
    current_by_key = {(r['key'], r['kind']): r for r in current_manifest['records']}
    assert len(current_by_key) == len(current_manifest['records']) == 36
    original_keys = {(r['key'], r['kind']) for r in original_manifest['records']}
    assert set(current_by_key) - original_keys == {
        ('minior_meteor', 'shiny_' + motion) for motion in ('idle', 'walk', 'walk_left')}
    for previous in original_manifest['records']:
        current = current_by_key[(previous['key'], previous['kind'])]
        if current['key'] != 'marshadow':
            assert previous == current
    results = []
    for kind in KINDS:
        before_path = REVIEW / 'before' / (kind + '.gif')
        after_path = ASSETS / (kind + '.gif')
        assert digest(before_path) == BEFORE_SHA[kind]
        old, new = frames(before_path), frames(after_path)
        assert len(old) == len(new)
        changed = 0
        for (a, ta), (b, tb) in zip(old, new):
            assert a.size == b.size and ta == tb
            assert a.getchannel('A').tobytes() == b.getchannel('A').tobytes()
            assert a.getbbox() == b.getbbox()
            edge = hair_edge(a)
            differences = [(x, y) for y in range(a.height) for x in range(a.width)
                           if a.getpixel((x, y)) != b.getpixel((x, y))]
            assert differences and all(y < edge for x, y in differences)
            changed += len(differences)
        results.append({'kind': kind, 'beforeSha256': digest(before_path),
                        'afterSha256': digest(after_path), 'frames': len(new),
                        'durationMs': sum(t for _, t in new), 'hairPixelsChanged': changed})
    for motion in ('idle', 'walk'):
        normal = frames(ASSETS / ('normal_' + motion + '.gif'))
        shiny = frames(ASSETS / ('shiny_' + motion + '.gif'))
        assert len(normal) == len(shiny)
        assert all(a.size == b.size and ta == tb and
                   a.getchannel('A').tobytes() == b.getchannel('A').tobytes()
                   for (a, ta), (b, tb) in zip(normal, shiny))
        assert any(a.tobytes() != b.tobytes() for (a, _), (b, _) in zip(normal, shiny))

    with MATRIX.open(encoding='utf-8', newline='') as stream:
        rows = list(csv.DictReader(stream))
    with (REVIEW / 'before/review-matrix.csv').open(encoding='utf-8', newline='') as stream:
        prior_rows = list(csv.DictReader(stream))
    assert len(prior_rows) == len(rows) == 942
    for previous, current in zip(prior_rows, rows):
        assert all(previous[field] == current[field] for field in ('key', 'color', 'motion', 'direction'))
        if current['key'] == 'minior_meteor' and current['color'] == 'shiny':
            changed_fields = {'sha256', 'source', 'reviewDecision', 'visualReview', 'reviewNote'}
            assert all(previous[field] == current[field] for field in previous if field not in changed_fields)
            from CorrectMiniorMeteorPalette import palette_only
            kind = 'shiny_' + current['motion'] + ('_left' if current['direction'] == 'left' else '')
            correction = current_by_key[('minior_meteor', kind)]
            assert (PROJECT / current['asset']).read_bytes() == palette_only((PROJECT / correction['source']).read_bytes())
        elif current['key'] != 'marshadow':
            assert all(previous[field] == current[field] for field in previous)
    target = [row for row in rows if row['key'] == 'marshadow']
    assert len(target) == 6
    for row in target:
        kind = row['color'] + ('_idle' if row['motion'] == 'idle' else '_walk')
        assert row['preCalmSha256'] == BEFORE_SHA[kind]
        assert row['sha256'] == digest(ASSETS / (kind + '.gif'))
        assert row['dotOriginalSha256'] and row['evidenceSha256']
        assert row['nativeWindowsReview'] == 'not-run'

    cell_w, cell_h, label_w = 210, 165, 135
    canvas = Image.new('RGB', (label_w + 6 * cell_w, 32 + 2 * cell_h), '#1e2029')
    pen = ImageDraw.Draw(canvas)
    for col, title in enumerate(('BEFORE front', 'CALM front', 'BEFORE right', 'CALM right',
                                 'BEFORE left', 'CALM left')):
        pen.text((label_w + col * cell_w + 10, 9), title, fill='white')
    for row, color in enumerate(('normal', 'shiny')):
        pen.text((8, 48 + row * cell_h), 'marshadow\n' + color, fill='white')
        for motion_index, (motion, direction) in enumerate((('idle', 'front'), ('walk', 'right'), ('walk', 'left'))):
            kind = color + '_' + motion
            for state, base in enumerate((REVIEW / 'before', ASSETS)):
                sequence = frames(base / (kind + '.gif'))
                x, y = label_w + (motion_index * 2 + state) * cell_w, 32 + row * cell_h
                pen.rectangle((x + 2, y + 2, x + cell_w - 3, y + cell_h - 3), outline='#555b69')
                for pos, index in enumerate((0, len(sequence) // 2)):
                    frame = sequence[index][0]
                    if direction == 'left':
                        frame = frame.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
                    scaled = frame.resize((frame.width * 3, frame.height * 3), Image.Resampling.NEAREST)
                    canvas.paste(scaled, (x + 8 + pos * 98, y + 20), scaled)
                pen.text((x + 8, y + 135), '%d frames, %d ms' %
                         (len(sequence), sum(t for _, t in sequence)), fill='#d4d7e2')
    image_path = REVIEW / 'before-after.png'
    canvas.save(image_path)
    sources = [
        {'role': 'official calm normal portrait',
         'file': 'references/portrait.png',
         'url': 'https://www.pokemon.co.jp/ex/sun_moon/common/images/pokemon/maboroshi_02/portrait.png',
         'sha256': '17b073390d3cd2eb2e3af12b456c177eba5b4ed0b51ea8e220051d5cb5a21a1a'},
        {'role': 'official energized normal illustration',
         'file': 'references/evolution2.png',
         'url': 'https://www.pokemon.co.jp/ex/sun_moon/common/images/pokemon/maboroshi_02/evolution2.png',
         'sha256': '3af3fe40e793dc58ee53d3ae0833df10ecd80f0d47146a6e761253e61752cf0b'},
        {'role': 'Sun/Moon shiny game model screenshot (Bulbagarden archive)',
         'file': 'references/game-shiny-sm.png',
         'url': 'https://archives.bulbagarden.net/media/upload/e/e3/Spr_7s_802_s.png',
         'sha256': '63aa4960e9f60964549274e423cec5ecf88f5fc33f8d2b738e84460be5fea7c4'},
        {'role': 'HOME normal model render, pinned PokeAPI mirror',
         'file': 'references/home-normal.png',
         'url': 'https://raw.githubusercontent.com/PokeAPI/sprites/ba403973fdf9d0ac59175813861e6a1f8ed5020c/sprites/pokemon/other/home/802.png',
         'sha256': '8b307608e33b6a111e2d0b30b682777f547f217f5b198fdaf6bea416b8dee7ef'},
        {'role': 'HOME shiny model render, pinned PokeAPI mirror',
         'file': 'references/home-shiny.png',
         'url': 'https://raw.githubusercontent.com/PokeAPI/sprites/ba403973fdf9d0ac59175813861e6a1f8ed5020c/sprites/pokemon/other/home/shiny/802.png',
         'sha256': 'fc4eccdb6ef0a34a688a1167c75bf6ffb0cd01221de82b77b616e9ceff0f523b'},
        {'role': 'official explanation of energized green change',
         'url': 'https://www.pokemon.co.jp/ex/sun_moon/pokemon/maboroshi_02/'},
    ]
    for source in sources:
        if 'file' in source:
            assert digest(REVIEW / source['file']) == source['sha256']
    report = {'scope': 'Marshadow normal/shiny front/right/left only',
              'beforeCommit': '797708493df563b24c1e76fee8c4e5ae894d83ec',
              'gifResults': results, 'sources': sources,
              'directionPolicy': {'front': 'fixed-idle', 'right': 'source-walk',
                                  'left': 'horizontal-mirror-of-source-walk'},
              'preservedBaselineSha256': BASELINE_SHA,
              'comparison': {'file': image_path.relative_to(PROJECT).as_posix(),
                             'sha256': digest(image_path)},
              'conclusion': 'calm hair restored from pinned PMD normal/shiny source palettes; no pose/timing/alpha edits'}
    with (REVIEW / 'evidence.json').open('w', encoding='utf-8', newline='\n') as stream:
        stream.write(json.dumps(report, ensure_ascii=False, indent=2) + '\n')
    print('Verified four Marshadow GIFs / six cases: hair-only color changes; pose, size, timing stable')


if __name__ == '__main__':
    main()
