"""Render evenly spaced source GIF frames as a labeled, headless contact sheet."""
import argparse
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'research/gen5-9-sprites/authored/references/gen5-missing'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('name')
    parser.add_argument('--count', type=int, default=24)
    args = parser.parse_args()
    columns = 8
    rows_per_variant = (args.count + columns - 1) // columns
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 14)
    canvas = Image.new('RGB', (columns * 150, 2 * rows_per_variant * 145 + 36), '#19232d')
    draw = ImageDraw.Draw(canvas)
    draw.text((8, 8), args.name + ' | normal and shiny reference timeline', font=font, fill='white')
    for variant_index, variant in enumerate(('normal', 'shiny')):
        path = SOURCE / args.name / (variant + '.gif')
        with Image.open(path) as gif:
            frames = [frame.convert('RGBA').copy() for frame in ImageSequence.Iterator(gif)]
        for i in range(args.count):
            index = round(i * (len(frames) - 1) / (args.count - 1))
            frame = frames[index]
            frame.thumbnail((60, 60), Image.Resampling.NEAREST)
            enlarged = frame.resize((frame.width * 2, frame.height * 2), Image.Resampling.NEAREST)
            col, row = i % columns, i // columns + variant_index * rows_per_variant
            x, y = col * 150 + 4, row * 145 + 36
            draw.text((x, y), variant + ' ' + str(index), font=font, fill='white')
            canvas.paste(enlarged, (x + (140 - enlarged.width) // 2, y + 20), enlarged)
    output = ROOT / 'diagnostics/gen5-motion-review' / (args.name + '-source-timeline.png')
    output.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(output)
    print(output)


if __name__ == '__main__':
    main()
