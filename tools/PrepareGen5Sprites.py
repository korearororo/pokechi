"""Lossless frame extraction/GIF packaging for research review, not release.

No drawing, recoloring, anatomy synthesis or synthetic walking takes place.
Original source sheets remain unchanged. Incomplete appearances are not exported.
"""
import hashlib
import json
import math
import shutil
import xml.etree.ElementTree as ET
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence

ROOT = Path(__file__).resolve().parents[1] / 'research' / 'gen5-9-sprites'
OUT = ROOT / 'prepared' / 'gen5'
DIAGNOSTICS = ROOT.parents[1] / 'diagnostics' / 'gen5-review'

def extract(folder, animation, walk_row=2):
    tree = ET.parse(folder / 'AnimData.xml')
    definitions = {a.findtext('Name'): a for a in tree.findall('./Anims/Anim')}
    definition = definitions[animation]
    seen = set()
    while definition.findtext('CopyOf'):
        alias = definition.findtext('CopyOf')
        if alias in seen:
            raise ValueError('Cyclic animation alias')
        seen.add(alias)
        definition = definitions[alias]
    width, height = int(definition.findtext('FrameWidth')), int(definition.findtext('FrameHeight'))
    ticks = [int(t.text) for t in definition.findall('./Durations/Duration')]
    # GIF stores hundredths of a second. Round cumulative time to avoid drift.
    time, rounded, durations = 0, 0, []
    for tick in ticks:
        time += tick * 1000 / 60
        next_rounded = round(time / 10) * 10
        durations.append(max(10, next_rounded - rounded))
        rounded = next_rounded
    sheet = Image.open(folder / (animation + '-Anim.png')).convert('RGBA')
    # Native PMD row0 faces down/front; row2 faces right. Left is mirrored by
    # the existing desktop pet renderer. Confirmed against Victini/Snivy sheets.
    direction = 0 if animation == 'Idle' or sheet.height == height else walk_row
    frames = [sheet.crop((i * width, direction * height, (i + 1) * width, (direction + 1) * height)) for i in range(len(ticks))]
    if any(f.getbbox() is None for f in frames):
        raise ValueError('Empty output frame')
    return frames, durations

def save_gif(frames, durations, target):
    pixel_frames = [list(zip(*[iter(f.tobytes())] * 4)) for f in frames]
    colors = sorted({rgb[:3] for pixels in pixel_frames for rgb in pixels if rgb[3]})
    if len(colors) > 255:
        raise ValueError('More than 255 visible colors; refusing lossy quantization')
    if any(px[3] not in (0, 255) for pixels in pixel_frames for px in pixels):
        raise ValueError('Partial alpha requires explicit review')
    palette = [0, 0, 0] + [channel for color in colors for channel in color]
    palette += [0] * (768 - len(palette))
    lookup = {color: i + 1 for i, color in enumerate(colors)}
    indexed = []
    for frame, pixels in zip(frames, pixel_frames):
        result = Image.new('P', frame.size)
        result.putpalette(palette)
        result.putdata([lookup[p[:3]] if p[3] else 0 for p in pixels])
        result.info['transparency'] = 0
        indexed.append(result)
    target.parent.mkdir(parents=True, exist_ok=True)
    indexed[0].save(target, save_all=True, append_images=indexed[1:], duration=durations, loop=0, transparency=0, disposal=2, optimize=False)
    return {'file': target.relative_to(ROOT).as_posix(), 'sha256': hashlib.sha256(target.read_bytes()).hexdigest(),
            'size': list(frames[0].size), 'sourceFrames': len(frames), 'durationMs': sum(durations), 'durationsMs': durations}

def main():
    collected = json.loads((ROOT / 'gen5-collected-forms.json').read_text(encoding='utf-8'))
    plan = json.loads((ROOT / 'gen5-form-plan.json').read_text(encoding='utf-8'))
    direction_overrides = json.loads((ROOT / 'gen5-direction-overrides.json').read_text(encoding='utf-8'))['walkRows']
    variants = {(v['identifier'], v['variant']): v for v in collected['variants']}
    results, previews, authored_count = [], [], 0
    for entry in plan['entries']:
        identifier = entry['identifier']
        if any(variants[(identifier, v)]['animations'][a]['status'] != 'structurally-valid' for v in ('normal', 'shiny') for a in ('Idle', 'Walk')):
            approval_path = ROOT / 'authored' / 'gen5' / identifier / 'native-review' / 'acceptance.json'
            if approval_path.exists():
                approval = json.loads(approval_path.read_text(encoding='utf-8'))
                assert approval['identifier'] == identifier and approval['status'] == 'accepted-for-generation-integration'
                names = ['normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk']
                assert set(approval['files']) == set(names), 'Incomplete authored approval'
                outputs, frames = {}, []
                for name in names:
                    evidence = approval['files'][name]
                    source = ROOT / evidence['path']
                    assert hashlib.sha256(source.read_bytes()).hexdigest() == evidence['sha256'], 'Stale authored approval: ' + identifier
                    target = OUT / identifier / (name + '.gif')
                    target.parent.mkdir(parents=True, exist_ok=True)
                    shutil.copyfile(source, target)
                    with Image.open(target) as gif:
                        decoded = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
                        size = list(gif.size)
                    frames.append(decoded[0][0])
                    outputs[name] = {'file': target.relative_to(ROOT).as_posix(), 'sha256': evidence['sha256'], 'size': size,
                                     'sourceFrames': len(decoded), 'durationMs': sum(d for _, d in decoded), 'durationsMs': [d for _, d in decoded]}
                results.append({'identifier': identifier, 'number': entry['number'], 'status': 'exported-for-review',
                                'sourceType': 'authored-approved', 'acceptance': approval_path.relative_to(ROOT).as_posix(),
                                'outputs': outputs, 'visualReview': 'approved-authored-hashes', 'productionReady': False})
                previews.append((identifier, frames))
                authored_count += 1
                continue
            results.append({'identifier': identifier, 'status': 'incomplete-source', 'productionReady': False})
            continue
        animations = {}
        for variant in ('normal', 'shiny'):
            for animation in ('Idle', 'Walk'):
                animations[(variant, animation)] = extract(ROOT / variants[(identifier, variant)]['folder'], animation, direction_overrides.get(identifier, 2))
        # Keep a common center and crop across all four animations. Do not align
        # each frame separately: that would remove intentional gait/breathing.
        max_width = max(f.width for fs, _ in animations.values() for f in fs)
        max_height = max(f.height for fs, _ in animations.values() for f in fs)
        canvas_size = max(max_width, max_height)
        padded = {}
        union = None
        for key, (frames, durations) in animations.items():
            output_frames = []
            for frame in frames:
                output = Image.new('RGBA', (canvas_size, canvas_size))
                output.paste(frame, ((canvas_size - frame.width) // 2, (canvas_size - frame.height) // 2))
                box = output.getbbox()
                union = box if union is None else (min(union[0], box[0]), min(union[1], box[1]), max(union[2], box[2]), max(union[3], box[3]))
                output_frames.append(output)
            padded[key] = (output_frames, durations)
        border = 2
        size = max(union[2] - union[0], union[3] - union[1]) + border * 2
        preview_frames, outputs = [], {}
        for (variant, animation), (frames, durations) in padded.items():
            normalized = []
            for frame in frames:
                tile = frame.crop(union)
                output = Image.new('RGBA', (size, size))
                output.paste(tile, ((size - tile.width) // 2, size - tile.height - border))
                normalized.append(output)
            target = OUT / identifier / (variant + '_' + animation.lower() + '.gif')
            outputs[variant + '_' + animation.lower()] = save_gif(normalized, durations, target)
            preview_frames.append(normalized[0])
        results.append({'identifier': identifier, 'number': entry['number'], 'status': 'exported-for-review',
                        'outputs': outputs, 'walkSourceRow': direction_overrides.get(identifier, 2), 'visualReview': 'pending', 'productionReady': False})
        previews.append((identifier, preview_frames))
    DIAGNOSTICS.mkdir(parents=True, exist_ok=True)
    for page in range(math.ceil(len(previews) / 16)):
        sheet = Image.new('RGB', (880, 1024), '#19232d')
        draw = ImageDraw.Draw(sheet)
        font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 16)
        for index, (identifier, frames) in enumerate(previews[page * 16: (page + 1) * 16]):
            x, y = (index % 2) * 440, (index // 2) * 128
            draw.text((x + 8, y + 6), identifier, font=font, fill='white')
            for col, frame in enumerate(frames):
                factor = min(2, 80 // max(frame.size))
                scaled = frame.resize((frame.width * max(1, factor), frame.height * max(1, factor)), Image.Resampling.NEAREST)
                sheet.paste(scaled, (x + col * 105 + 10, y + 34), scaled)
        sheet.save(DIAGNOSTICS / ('page-' + str(page + 1).zfill(2) + '.png'))
    payload = {'note': 'Research exports only. Authored approvals are hash-bound; generation-wide review and app integration remain incomplete.',
               'directions': {'idle': 'PMD front (row0); authored appearances follow their REVIEW.md',
                              'walk': 'PMD right (row2 or explicit override); authored appearances follow their REVIEW.md, with frontal floating for Frillish'},
               'exported': len(previews), 'authoredApproved': authored_count, 'incomplete': len(results) - len(previews), 'entries': results}
    (ROOT / 'gen5-prepared-manifest.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Exported for review:', len(previews), 'appearances;', len(results) - len(previews), 'incomplete')

if __name__ == '__main__':
    main()
