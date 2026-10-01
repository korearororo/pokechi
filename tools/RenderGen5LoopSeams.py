"""Show the end/start frames of GIF loops flagged by AuditGen5Motion."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'assets' / 'pokemon' / 'gen5'
OUTPUT = ROOT / 'diagnostics' / 'gen5-walk-audit' / 'loop-seams.png'
CASES = (
    ('watchog', 'idle'), ('cinccino', 'idle'),
    ('tynamo', 'idle'), ('tynamo', 'walk'), ('heatmor', 'idle'),
)


def main():
    canvas = Image.new('RGB', (800, len(CASES) * 135), '#19232d')
    draw = ImageDraw.Draw(canvas)
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 16)
    for row, (name, motion) in enumerate(CASES):
        y = row * 135
        draw.text((8, y + 5), name + ' ' + motion + ' | last 2 -> first 2', font=font, fill='white')
        for variant_col, color in enumerate(('normal', 'shiny')):
            with Image.open(SOURCE / name / (color + '_' + motion + '.gif')) as gif:
                frames = [frame.convert('RGBA').copy() for frame in ImageSequence.Iterator(gif)]
            for index, frame in enumerate(frames[-2:] + frames[:2]):
                frame.thumbnail((50, 50), Image.Resampling.NEAREST)
                frame = frame.resize((frame.width * 2, frame.height * 2), Image.Resampling.NEAREST)
                x = 58 + variant_col * 380 + index * 90
                canvas.paste(frame, (x, y + 30), frame)
            draw.text((58 + variant_col * 380, y + 113), color, font=font, fill='#a9c3d3')
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(OUTPUT)
    print(OUTPUT)


if __name__ == '__main__':
    main()
