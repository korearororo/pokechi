"""Hand-pixel four distinct Stunfisk crawling fin poses onto archived source frames.

The archived completed-17 wobble GIFs remain untouched. The output is a review
candidate only, not an approval or installed game asset.
"""
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence
from PrepareGen5Sprites import ROOT as RESEARCH, save_gif


def fin_pose(frame, phase, shiny):
    result = frame.copy()
    box = result.getchannel('A').getbbox()
    x0, y0, x1, _ = box
    body = (227, 175, 93, 255) if shiny else (216, 144, 80, 255)
    light = (238, 163, 136, 255) if shiny else (248, 208, 72, 255)
    ink = (0, 0, 0, 255)
    left = [(-3, -1), (-2, 1), (-3, 2), (-2, 0)][phase]
    right = [(2, 2), (3, -1), (2, 1), (3, -2)][phase]
    draw = ImageDraw.Draw(result)
    lx, ly = x0 + 1, y0 + 6
    rx, ry = x1 - 2, y0 + 6
    draw.polygon([(lx + 1, ly - 2), (lx + left[0], ly + left[1] - 1),
                  (lx + left[0] - 1, ly + left[1] + 1), (lx + 1, ly + 2)], fill=ink)
    draw.polygon([(lx, ly - 1), (lx + left[0], ly + left[1]), (lx, ly + 1)], fill=body)
    draw.point((lx + left[0] + 1, ly + left[1]), fill=light)
    draw.polygon([(rx - 1, ry - 2), (rx + right[0], ry + right[1] - 1),
                  (rx + right[0] + 1, ry + right[1] + 1), (rx - 1, ry + 2)], fill=ink)
    draw.polygon([(rx, ry - 1), (rx + right[0], ry + right[1]), (rx, ry + 1)], fill=body)
    draw.point((rx + right[0] - 1, ry + right[1]), fill=light)
    return result


def main():
    folder = RESEARCH / 'authored' / 'gen5' / 'stunfisk'
    source = folder / 'native-review-pmd'
    output = folder / 'native-review'
    output.mkdir(parents=True, exist_ok=True)
    manifest = {'identifier': 'stunfisk', 'source': 'completed-17/gen5/0618',
                'method': 'manual per-frame fin pixel poses over preserved archived body animation',
                'productionReady': False, 'outputs': {}}
    contact = Image.new('RGB', (760, 720), '#19232d')
    draw = ImageDraw.Draw(contact)
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 16)
    for row, (variant, animation) in enumerate((('normal', 'idle'), ('normal', 'walk'),
                                                 ('shiny', 'idle'), ('shiny', 'walk'))):
        name = variant + '_' + animation
        original_path = source / (name + '.gif')
        with Image.open(original_path) as gif:
            frames = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
        if animation == 'walk':
            assert len(frames) == 4
            images = [fin_pose(frame, phase, variant == 'shiny') for phase, (frame, _) in enumerate(frames)]
        else:
            images = [frame for frame, _ in frames]
        target = output / (name + '.gif')
        # The archived wobble ran in 270ms; a deliberate 480ms crawl reads better
        # at the pet's small native display size.
        durations = [120] * 4 if animation == 'walk' else [1000]
        record = save_gif(images, durations, target)
        record['parentSha256'] = hashlib.sha256(original_path.read_bytes()).hexdigest()
        manifest['outputs'][name] = record
        draw.text((8, row * 180 + 6), name, font=font, fill='white')
        for col, frame in enumerate(images[:4]):
            large = frame.resize((140, 140), Image.Resampling.NEAREST)
            contact.paste(large, (col * 185 + 10, row * 180 + 28), large)
    (output / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    diagnostic = RESEARCH.parents[1] / 'diagnostics' / 'gen5-review' / 'stunfisk-manual-fins.png'
    diagnostic.parent.mkdir(parents=True, exist_ok=True)
    contact.save(diagnostic)
    print(diagnostic)


if __name__ == '__main__':
    main()
