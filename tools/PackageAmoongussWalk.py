"""Convert the generated 2x4 walk sheet to GIF, preserving existing idle bytes.

Format conversion only: uniform cell sampling, binary alpha, shared quantization.
Original sheet stays intact; no invented poses or pixel repainting occurs here.
"""
import hashlib
import json
import shutil
from pathlib import Path
from PIL import Image, ImageDraw, ImageSequence
from PrepareGen5Sprites import save_gif

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research/gen5-9-sprites'
FOLDER = RESEARCH / 'authored/gen5/amoonguss'
OUT = FOLDER / 'native-draft-shaded-walk'


def main():
    source = FOLDER / 'walk-sheet-20261001.png'
    image = Image.open(source).convert('RGBA')
    if image.width != 2 * image.height:
        raise ValueError('Expected a 2:1 sheet of eight square cells')
    OUT.mkdir(exist_ok=True)
    outputs = {}
    cell = image.width // 4
    review_rows = []
    for row, color in enumerate(('normal', 'shiny')):
        frames = [image.crop((col * cell, row * cell, (col + 1) * cell, (row + 1) * cell)).resize((50, 50), Image.Resampling.NEAREST) for col in range(4)]
        samples = [p[:3] for frame in frames for p in frame.getdata() if p[3] >= 128]
        sample = Image.new('RGB', (len(samples), 1)); sample.putdata(samples)
        palette = sample.quantize(colors=63, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        colors = [tuple(palette.getpalette()[i:i + 3]) for i in range(0, 63 * 3, 3)]
        lookup = {rgb: min(colors, key=lambda c: sum((a-b)**2 for a,b in zip(rgb,c))) for rgb in set(samples)}
        converted = []
        for frame in frames:
            converted_frame = Image.new('RGBA', frame.size)
            converted_frame.putdata([(*lookup[p[:3]], 255) if p[3] >= 128 else (0,0,0,0) for p in frame.getdata()])
            converted.append(converted_frame)
        outputs[color + '_walk'] = save_gif(converted, [150] * 4, OUT / (color + '_walk.gif'))
        idle = FOLDER / 'native-review' / (color + '_idle.gif')
        shutil.copy2(idle, OUT / idle.name)
        with Image.open(idle) as gif:
            decoded = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
        outputs[color + '_idle'] = {'file': (OUT / idle.name).relative_to(RESEARCH).as_posix(),
            'sha256': hashlib.sha256(idle.read_bytes()).hexdigest(), 'size':[50,50],
            'sourceFrames':len(decoded), 'durationMs':sum(d for _,d in decoded), 'durationsMs':[d for _,d in decoded]}
        review_rows.extend(([f for f,_ in decoded], converted))
    manifest = {'identifier':'amoonguss', 'method':'Built-in image_gen walk art; 2x4 sheet uniformly sampled to 50px, alpha >=128, 63-color undithered palette per variant; original idle copied unchanged.',
        'source':source.relative_to(RESEARCH).as_posix(), 'sourceSha256':hashlib.sha256(source.read_bytes()).hexdigest(),
        'productionReady':False, 'outputs':outputs}
    (OUT / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    contact = Image.new('RGB',(720,640),'#19232d'); draw = ImageDraw.Draw(contact)
    for row, frames in enumerate(review_rows):
        draw.text((8,row*160+5),['normal idle unchanged','normal walk new','shiny idle unchanged','shiny walk new'][row],fill='white')
        for col,frame in enumerate(frames):
            contact.paste(frame,(col*180+8,row*160+30),frame)
            large=frame.resize((100,100),Image.Resampling.NEAREST)
            contact.paste(large,(col*180+66,row*160+30),large)
    contact.save(OUT / 'frames.png')
    print(OUT / 'frames.png')


if __name__ == '__main__':
    main()
