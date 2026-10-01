"""Enlarge the approved Karrablast pixels without inventing anatomy or poses."""
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence
from PrepareGen5Sprites import ROOT as RESEARCH, save_gif

SOURCE = RESEARCH / 'authored/gen5/karrablast/native-review'
OUTPUT = RESEARCH / 'authored/gen5/karrablast/native-draft-scale-v2'
STATES = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    sequences = {}
    union = None
    for name in STATES:
        with Image.open(SOURCE / (name + '.gif')) as gif:
            sequence = [(frame.convert('RGBA').copy(), frame.info['duration'])
                        for frame in ImageSequence.Iterator(gif)]
        sequences[name] = sequence
        for frame, _ in sequence:
            box = frame.getchannel('A').getbbox()
            union = box if union is None else (
                min(union[0], box[0]), min(union[1], box[1]),
                max(union[2], box[2]), max(union[3], box[3]))
    width = round((union[2] - union[0]) * 1.5)
    height = round((union[3] - union[1]) * 1.5)
    assert width < 46 and height < 46
    manifest = {'identifier': 'karrablast', 'source': SOURCE.relative_to(RESEARCH).as_posix(),
                'method': 'nearest-neighbor 1.5x scale of the shared original frame canvas; no pose edits',
                'productionReady': False, 'outputs': {}}
    contact = Image.new('RGB', (800, 800), '#19232d')
    draw = ImageDraw.Draw(contact)
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 15)
    for row, name in enumerate(STATES):
        frames = []
        durations = []
        for frame, duration in sequences[name]:
            crop = frame.crop(union).resize((width, height), Image.Resampling.NEAREST)
            canvas = Image.new('RGBA', (50, 50))
            canvas.paste(crop, ((50 - width) // 2, 48 - height))
            frames.append(canvas)
            durations.append(duration)
        path = OUTPUT / (name + '.gif')
        record = save_gif(frames, durations, path)
        record['parentSha256'] = hashlib.sha256((SOURCE / (name + '.gif')).read_bytes()).hexdigest()
        manifest['outputs'][name] = record
        draw.text((8, row * 200 + 6), name, font=font, fill='white')
        for index, frame in enumerate(frames[:6]):
            scaled = frame.resize((120, 120), Image.Resampling.NEAREST)
            contact.paste(scaled, (index * 130 + 8, row * 200 + 30), scaled)
    (OUTPUT / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    preview = RESEARCH.parents[1] / 'diagnostics/gen5-motion-review/karrablast-scale-v2.png'
    preview.parent.mkdir(parents=True, exist_ok=True)
    contact.save(preview)
    print(preview)


if __name__ == '__main__':
    main()
