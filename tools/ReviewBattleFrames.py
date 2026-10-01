"""Inspect archived battle animation poses inline, without opening a window."""
import argparse
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence

ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('number')
    parser.add_argument('--reference-name', action='store_true')
    args = parser.parse_args()
    if args.reference_name:
        folder = ROOT / 'research' / 'gen5-9-sprites' / 'authored' / 'references' / 'gen5-missing' / args.number
    else:
        folder = ROOT / 'research' / 'gen5-9-sprites' / 'battle' / 'gen5' / args.number.zfill(4)
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 15)
    result = Image.new('RGB', (800, 500), '#19232d')
    draw = ImageDraw.Draw(result)
    for row, kind in enumerate(('normal', 'shiny')):
        path = folder / (kind + '.gif')
        with Image.open(path) as gif:
            frames = [frame.convert('RGBA').copy() for frame in ImageSequence.Iterator(gif)]
        draw.text((10, row * 250 + 5), f'{args.number} {kind}: {len(frames)} frames', font=font, fill='white')
        for column in range(8):
            index = round(column * (len(frames) - 1) / 7)
            frame = frames[index]
            frame.thumbnail((85, 190), Image.Resampling.NEAREST)
            x = column * 100 + 5
            y = row * 250 + 35
            result.paste(frame, (x + (90 - frame.width) // 2, y), frame)
            draw.text((x, row * 250 + 225), str(index), font=font, fill='#afc6d9')
    output = ROOT / 'diagnostics' / 'gen5-review' / (args.number + '-battle-frames.png')
    output.parent.mkdir(parents=True, exist_ok=True)
    result.save(output)
    print(output)


if __name__ == '__main__':
    main()
