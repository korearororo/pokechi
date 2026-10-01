"""Render every shipped Gen 5 walking loop as ordered contact sheets.

Read-only with respect to app assets and user state. Output is under diagnostics/.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
SPRITES = ROOT / 'assets' / 'pokemon' / 'gen5'
OUTPUT = ROOT / 'diagnostics' / 'gen5-walk-audit'


def frames(path):
    with Image.open(path) as gif:
        return [(frame.convert('RGBA').copy(), frame.info.get('duration', 0))
                for frame in ImageSequence.Iterator(gif)]


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    folders = sorted(path for path in SPRITES.iterdir() if path.is_dir())
    if len(folders) != 176:
        raise ValueError('Expected 176 Gen 5 forms; got ' + str(len(folders)))
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 14)
    small = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 12)
    for page_start in range(0, len(folders), 16):
        canvas = Image.new('RGB', (1440, 1440), '#19232d')
        draw = ImageDraw.Draw(canvas)
        for position, folder in enumerate(folders[page_start:page_start + 16]):
            x = (position % 2) * 720
            y = (position // 2) * 180
            draw.text((x + 6, y + 3), folder.name, font=font, fill='#f0f4fa')
            for row, variant in enumerate(('normal', 'shiny')):
                sequence = frames(folder / (variant + '_walk.gif'))
                draw.text((x + 8, y + 28 + row * 69), variant, font=small, fill='#a9c3d3')
                if len(sequence) > 12:
                    raise ValueError('Unexpected walk frame count: ' + folder.name)
                for index, (frame, duration) in enumerate(sequence):
                    scaled = frame.resize((50, 50), Image.Resampling.NEAREST)
                    px = x + 64 + index * 53
                    py = y + 29 + row * 69
                    canvas.paste(scaled, (px, py), scaled)
                    draw.text((px, py + 50), str(duration), font=small, fill='#8da5b7')
        output = OUTPUT / ('walk-' + str(page_start // 16 + 1).zfill(2) + '.png')
        canvas.save(output)
        print(output)


if __name__ == '__main__':
    main()
