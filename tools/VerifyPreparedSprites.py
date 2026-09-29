"""Compare exported animation content/timeline against independent raw sources."""
import hashlib
import json
import xml.etree.ElementTree as ET
from pathlib import Path
from PIL import Image, ImageSequence

ROOT = Path(__file__).resolve().parents[1] / 'research' / 'gen5-9-sprites'

def visible_signature(frame):
    bounds = frame.getchannel('A').getbbox()
    if bounds is None:
        raise AssertionError('Empty frame')
    tile = frame.crop(bounds)
    pixels = bytearray(tile.tobytes())
    for offset in range(0, len(pixels), 4):
        if pixels[offset + 3] == 0:
            pixels[offset:offset + 3] = b'\0\0\0'
    return tile.size, hashlib.sha256(pixels).hexdigest(), bounds

def verify(source, animation, output, walk_row):
    definitions = {a.findtext('Name'): a for a in ET.parse(source / 'AnimData.xml').findall('./Anims/Anim')}
    spec = definitions[animation]
    while spec.findtext('CopyOf'):
        spec = definitions[spec.findtext('CopyOf')]
    w, h = int(spec.findtext('FrameWidth')), int(spec.findtext('FrameHeight'))
    ticks = [int(d.text) for d in spec.findall('./Durations/Duration')]
    sheet = Image.open(source / (animation + '-Anim.png')).convert('RGBA')
    row = 0 if animation == 'Idle' or sheet.height == h else walk_row
    originals = [sheet.crop((i*w, row*h, (i+1)*w, (row+1)*h)) for i in range(len(ticks))]
    with Image.open(ROOT / output['file']) as gif:
        decoded = [(frame.convert('RGBA').copy(), frame.info['duration']) for frame in ImageSequence.Iterator(gif)]
        assert gif.info.get('loop') == 0, 'Not looping'
        assert list(gif.size) == output['size'], 'Canvas changed'
    assert sum(ms for _, ms in decoded) == output['durationMs'], 'Export duration mismatch'
    assert abs(sum(ms for _, ms in decoded) - sum(ticks) * 1000/60) <= 10, 'Source duration drift'
    timeline = []
    for frame, duration in decoded:
        assert duration > 0 and duration % 10 == 0, 'Invalid GIF duration'
        timeline.extend([frame] * (duration // 10))
    tick_sum, previous_end, position_delta = 0, 0, None
    for original, ticks_in_frame in zip(originals, ticks):
        tick_sum += ticks_in_frame
        end = round(tick_sum * 100 / 60)
        expected_size, expected_hash, expected_box = visible_signature(original)
        for actual in timeline[previous_end:end]:
            actual_size, actual_hash, actual_box = visible_signature(actual)
            assert expected_size == actual_size and expected_hash == actual_hash, 'Pixels, palette or frame order changed'
            delta = (actual_box[0] - expected_box[0], actual_box[1] - expected_box[1])
            position_delta = delta if position_delta is None else position_delta
            assert delta == position_delta, 'Frame-to-frame relative motion changed'
        previous_end = end
    assert previous_end == len(timeline), 'Timeline length mismatch'
    return len(originals)

def main():
    manifest = json.loads((ROOT / 'gen5-prepared-manifest.json').read_text(encoding='utf-8'))
    collection = json.loads((ROOT / 'gen5-collected-forms.json').read_text(encoding='utf-8'))
    overrides = json.loads((ROOT / 'gen5-direction-overrides.json').read_text(encoding='utf-8'))['walkRows']
    variants = {(v['identifier'], v['variant']): v for v in collection['variants']}
    checked, frames, authored_files, authored_frames = 0, 0, 0, 0
    for entry in manifest['entries']:
        if entry['status'] != 'exported-for-review':
            continue
        sizes = {tuple(data['size']) for data in entry['outputs'].values()}
        assert len(sizes) == 1, 'Normal/shiny/idle/walk canvas mismatch'
        if entry.get('sourceType') == 'authored-approved':
            approval = json.loads((ROOT / entry['acceptance']).read_text(encoding='utf-8'))
            assert approval['identifier'] == entry['identifier']
            assert approval['status'] == 'accepted-for-generation-integration'
            assert set(approval['files']) == set(entry['outputs'])
            for name, data in entry['outputs'].items():
                evidence = approval['files'][name]
                expected = hashlib.sha256((ROOT / evidence['path']).read_bytes()).hexdigest()
                actual = hashlib.sha256((ROOT / data['file']).read_bytes()).hexdigest()
                assert actual == expected == evidence['sha256'] == data['sha256'], 'Authored approval/copy mismatch'
                with Image.open(ROOT / data['file']) as gif:
                    assert gif.info.get('loop') == 0 and list(gif.size) == data['size']
                    decoded = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
                assert len(decoded) == data['sourceFrames']
                assert [d for _, d in decoded] == data['durationsMs']
                assert sum(d for _, d in decoded) == data['durationMs']
                for frame, duration in decoded:
                    assert frame.getchannel('A').getbbox() is not None
                    assert set(frame.getchannel('A').tobytes()) <= {0, 255}
                    assert duration > 0 and duration % 10 == 0
                authored_files += 1
                authored_frames += len(decoded)
            continue
        expected_row = overrides.get(entry['identifier'], 2)
        assert entry['walkSourceRow'] == expected_row, 'Wrong source direction'
        assert len(sizes) == 1, 'Normal/shiny/idle/walk canvas mismatch'
        for name, data in entry['outputs'].items():
            variant, animation = name.split('_')
            try:
                assert hashlib.sha256((ROOT / data['file']).read_bytes()).hexdigest() == data['sha256'], 'Stale output hash'
                frames += verify(ROOT / variants[(entry['identifier'], variant)]['folder'], animation.title(), data, expected_row)
            except Exception as error:
                raise AssertionError(entry['identifier'] + '/' + name + ': ' + str(error)) from error
            checked += 1
    report = {'filesChecked': checked, 'sourceFramesChecked': frames,
              'authoredFilesChecked': authored_files, 'authoredFramesChecked': authored_frames,
              'checks': ['visible pixels', 'palette', 'alpha', 'frame order', 'relative motion', 'loop', 'canvas equality', 'timing within GIF precision'],
              'visualReview': 'Separate; pixel identity does not validate source art.'}
    (ROOT / 'gen5-export-verification.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(report))

if __name__ == '__main__':
    main()
