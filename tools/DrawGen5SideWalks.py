"""Author right-facing walk candidates for Simisear and Amoonguss at 50px.

Simisear adapts the locally archived Simisage PMD gait with hand-selected
palette, ears and flame crest. Amoonguss is drawn with pixel primitives. These
are drafts until visually compared in chat; original approved files remain.
"""
import argparse
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence
from PrepareGen5Sprites import save_gif

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research' / 'gen5-9-sprites'
OUT = ROOT / 'diagnostics' / 'gen5-motion-review'

SIMISAGE_NORMAL = {
    (0, 0, 0): (11, 9, 14),
    (1, 125, 53): (143, 39, 33),
    (47, 189, 106): (225, 83, 50),
    (149, 215, 174): (255, 153, 77),
    (215, 167, 0): (243, 181, 72),
    (242, 214, 144): (255, 224, 168),
    (195, 201, 214): (225, 220, 214),
    (140, 147, 164): (128, 105, 101),
    (139, 107, 26): (138, 82, 46),
    (255, 255, 255): (255, 247, 227),
}
SIMISAGE_SHINY = {
    **SIMISAGE_NORMAL,
    (1, 125, 53): (166, 21, 49),
    (47, 189, 106): (248, 55, 80),
    (149, 215, 174): (255, 130, 105),
    (215, 167, 0): (250, 169, 57),
}


def gif_frames(path):
    with Image.open(path) as gif:
        return [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]


def simisear_walk(shiny):
    source = RESEARCH / 'prepared/gen5/simisage/normal_walk.gif'
    decoded = gif_frames(source)
    palette = SIMISAGE_SHINY if shiny else SIMISAGE_NORMAL
    ink = (11, 9, 14, 255)
    red = (248, 55, 80, 255) if shiny else (225, 83, 50, 255)
    bright = (255, 130, 105, 255) if shiny else (255, 153, 77, 255)
    dark = (166, 21, 49, 255) if shiny else (143, 39, 33, 255)
    output = []
    for index, (source_frame, _) in enumerate(decoded[:4]):
        pixels = []
        for r, g, b, a in source_frame.get_flattened_data():
            if not a:
                pixels.append((0, 0, 0, 0))
            else:
                pixels.append((*palette.get((r, g, b), (r, g, b)), 255))
        colored = Image.new('RGBA', source_frame.size)
        colored.putdata(pixels)
        back = Image.new('RGBA', source_frame.size)
        draw = ImageDraw.Draw(back)
        # Broad ears behind the PMD head; the original monkey gait provides
        # four distinct planted-foot positions and a curled tail.
        draw.ellipse((10, 11, 17, 18), fill=dark, outline=ink)
        draw.ellipse((23, 10, 30, 17), fill=red, outline=ink)
        draw.ellipse((25, 12, 28, 15), fill=bright)
        back.alpha_composite(colored)
        draw = ImageDraw.Draw(back)
        # Replace the leaf apex with three staggered flame tongues.
        draw.polygon(((17, 13), (17, 8), (19, 9), (19, 3), (22, 7),
                      (24, 4), (24, 9), (27, 10), (25, 15)), fill=ink)
        draw.polygon(((18, 12), (19, 7), (21, 10), (22, 6),
                      (23, 11), (25, 11), (24, 14)), fill=red)
        draw.line(((20, 9), (22, 10), (23, 12)), fill=bright)
        # Small burning tip on the curled tail.
        draw.polygon(((7, 22), (5, 19), (9, 20), (11, 23), (9, 25)), fill=dark)
        draw.polygon(((7, 21), (9, 22), (10, 24), (8, 23)), fill=bright)
        back = back.resize((43, 43), Image.Resampling.NEAREST)
        canvas = Image.new('RGBA', (50, 50))
        canvas.alpha_composite(back, (3 + (0, 1, 2, 1)[index], 3 + (0, -1, 0, 1)[index]))
        output.append(canvas)
    return output, hashlib.sha256(source.read_bytes()).hexdigest()


def amoonguss_walk(shiny):
    ink = '#211a20'
    body = '#e6dfc7' if not shiny else '#ded5aa'
    body_shadow = '#b2a98f' if not shiny else '#a6a07d'
    cap = '#c26f96' if not shiny else '#7560ad'
    cap_light = '#ed9aba' if not shiny else '#a58bcd'
    cap_shadow = '#8f4b74' if not shiny else '#4f4281'
    brim = '#c9bcb3' if not shiny else '#c8b99f'
    mushroom = '#d283a3' if not shiny else '#9180bc'
    mushroom_dark = '#924e73' if not shiny else '#584882'
    frames = []
    for index in range(4):
        canvas = Image.new('RGBA', (50, 50))
        draw = ImageDraw.Draw(canvas)
        shift = 0
        bob = (0, -1, 0, 1)[index]
        # Far arm and back foot sit behind the body.
        draw.line(((17+shift, 29+bob), (12+shift, 33+bob)), fill=ink, width=3)
        draw.ellipse((7+shift, 30+bob, 17+shift, 40+bob), fill=body, outline=ink)
        draw.pieslice((8+shift, 31+bob, 16+shift, 39+bob), 180, 360, fill=mushroom)
        draw.line(((9+shift, 36+bob), (15+shift, 36+bob)), fill=ink)
        draw.point((12+shift, 36+bob), fill=mushroom_dark)
        back_x = 16 + (-3, 0, 3, 0)[index]
        draw.line(((20, 36+bob), (back_x+2, 43+bob)), fill=ink, width=3)
        draw.rectangle((back_x, 43+bob, back_x+5, 46+bob), fill=ink)
        # Round stalk/body with a shaded left contour.
        draw.ellipse((15+shift, 18+bob, 38+shift, 44+bob), fill=ink)
        draw.ellipse((17+shift, 20+bob, 36+shift, 42+bob), fill=body)
        draw.arc((18+shift, 22+bob, 34+shift, 41+bob), 85, 185, fill=body_shadow, width=3)
        # The mushroom cap projects toward the travel direction (right).
        draw.polygon(((9+shift, 21+bob), (11+shift, 16+bob),
                      (17+shift, 11+bob), (28+shift, 9+bob),
                      (38+shift, 12+bob), (43+shift, 17+bob),
                      (44+shift, 22+bob), (40+shift, 25+bob),
                      (12+shift, 25+bob)), fill=ink)
        draw.polygon(((11+shift, 20+bob), (17+shift, 13+bob),
                      (24+shift, 11+bob), (30+shift, 11+bob), (37+shift, 14+bob),
                      (42+shift, 19+bob), (40+shift, 22+bob),
                      (12+shift, 22+bob)), fill=cap)
        draw.polygon(((16+shift, 14+bob), (23+shift, 12+bob),
                      (31+shift, 13+bob), (35+shift, 16+bob),
                      (23+shift, 15+bob)), fill=cap_light)
        draw.polygon(((13+shift, 18+bob), (19+shift, 15+bob),
                      (23+shift, 15+bob), (20+shift, 19+bob)), fill=cap_shadow)
        draw.polygon(((30+shift, 13+bob), (37+shift, 15+bob),
                      (40+shift, 18+bob), (36+shift, 18+bob)), fill=cap_shadow)
        draw.line(((23+shift, 12+bob), (29+shift, 12+bob)), fill=brim, width=1)
        draw.point((18+shift, 17+bob), fill=cap_light)
        draw.point((19+shift, 17+bob), fill=cap_light)
        draw.point((35+shift, 16+bob), fill=cap_light)
        draw.point((36+shift, 17+bob), fill=cap_light)
        draw.line(((13+shift, 21+bob), (39+shift, 21+bob)), fill=cap_shadow, width=2)
        draw.line(((13+shift, 23+bob), (40+shift, 23+bob)), fill=brim, width=2)
        draw.line(((18+shift, 31+bob), (18+shift, 38+bob)), fill=body_shadow)
        draw.line(((20+shift, 40+bob), (28+shift, 42+bob)), fill=body_shadow)
        draw.point((23+shift, 29+bob), fill='#fff5dc')
        draw.point((24+shift, 34+bob), fill=body_shadow)
        # One visible side eye and a small smile, not a front-facing face.
        draw.rectangle((32+shift, 27+bob, 34+shift, 29+bob), fill=ink)
        draw.point((33+shift, 27+bob), fill='#fff9e6')
        draw.line(((31+shift, 33+bob), (35+shift, 34+bob)), fill=ink)
        # Near mushroom arm changes angle each step.
        arm_y = (30, 28, 30, 32)[index] + bob
        draw.line(((36+shift, 30+bob), (41+shift, arm_y+3)), fill=ink, width=4)
        draw.ellipse((37+shift, arm_y, 45+shift, arm_y+10), fill=body, outline=ink)
        draw.pieslice((38+shift, arm_y+1, 44+shift, arm_y+9), 180, 360, fill=mushroom)
        draw.line(((38+shift, arm_y+6), (44+shift, arm_y+6)), fill=ink)
        draw.point((40+shift, arm_y+3), fill='#f6d8dc' if not shiny else '#c6b5dc')
        draw.point((41+shift, arm_y+6), fill=ink)
        # Alternating little feet leave a definite right-facing stride.
        front_x = 29 + (3, 0, -3, 0)[index]
        front_bottom = (46, 43, 46, 44)[index] + bob
        draw.polygon(((front_x, 39+bob), (front_x+5, 41+bob),
                      (front_x+6, front_bottom), (front_x+1, front_bottom)), fill=ink)
        draw.rectangle((front_x+1, front_bottom-3, front_x+4, front_bottom-2), fill=body_shadow)
        frames.append(canvas)
    return frames, 'original 50px pixel-primitives; battle normal/shiny used as color/anatomy reference'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--species', choices=('simisear', 'amoonguss'))
    parser.add_argument('--draft-name', default='native-draft-side')
    args = parser.parse_args()
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 15)
    OUT.mkdir(parents=True, exist_ok=True)
    for name, producer in (('simisear', simisear_walk), ('amoonguss', amoonguss_walk)):
        if args.species and name != args.species:
            continue
        target = RESEARCH / 'authored' / 'gen5' / name / args.draft_name
        source = RESEARCH / 'authored' / 'gen5' / name / 'native-review'
        target.mkdir(parents=True, exist_ok=True)
        contact = Image.new('RGB', (680, 660), '#19232d')
        draw = ImageDraw.Draw(contact)
        outputs = {}
        provenance = {}
        for row, state in enumerate(('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')):
            if state.endswith('idle'):
                frames_and_durations = gif_frames(source / (state + '.gif'))
                frames = [f for f, _ in frames_and_durations]
                durations = [d for _, d in frames_and_durations]
                provenance[state] = hashlib.sha256((source / (state + '.gif')).read_bytes()).hexdigest()
            else:
                frames, provenance[state] = producer(state.startswith('shiny'))
                durations = [150] * len(frames)
            outputs[state] = save_gif(frames, durations, target / (state + '.gif'))
            draw.text((10, row * 165 + 5), state, font=font, fill='white')
            for col, frame in enumerate(frames):
                x, y = 10 + col * 165, row * 165 + 25
                contact.paste(frame, (x, y), frame)
                large = frame.resize((100, 100), Image.Resampling.NEAREST)
                contact.paste(large, (x + 55, y + 5), large)
        manifest = {'identifier': name, 'source': provenance,
                    'method': 'manual code-based right-facing side walk draft',
                    'productionReady': False, 'approved': False, 'outputs': outputs}
        (target / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
        preview = OUT / (name + '-' + args.draft_name + '.png')
        contact.save(preview)
        print(preview)


if __name__ == '__main__':
    main()
