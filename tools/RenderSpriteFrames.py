"""Render every decoded GIF frame for visual review without changing assets."""
import argparse
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence

ROOT = Path(__file__).resolve().parents[1]

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('identifiers', nargs='+')
    args = parser.parse_args()
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 14)
    output = ROOT / 'diagnostics/gen5-motion-review'
    output.mkdir(parents=True, exist_ok=True)
    for identifier in args.identifiers:
        rows = []
        for variant in ['normal', 'shiny']:
            for animation in ['idle', 'walk']:
                path = ROOT / 'research/gen5-9-sprites/prepared/gen5' / identifier / (variant + '_' + animation + '.gif')
                with Image.open(path) as gif:
                    frames = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
                for start in range(0, len(frames), 8):
                    rows.append((variant + ' ' + animation, start, frames[start:start+8]))
        canvas = Image.new('RGB', (1216, 35 + 160 * len(rows)), '#19232d')
        draw = ImageDraw.Draw(canvas)
        draw.text((8, 8), identifier + ' | all frames, native scale 50px + enlarged', font=font, fill='white')
        for row, (label, start, frames) in enumerate(rows):
            top = 35 + row * 160
            draw.text((8, top), label, font=font, fill='white')
            for column, (frame, duration) in enumerate(frames):
                x = column * 152 + 8
                draw.text((x, top + 20), str(start + column) + ' / ' + str(duration) + 'ms', font=font, fill='white')
                # Match PictureBox Zoom aspect fit; retain the whole canvas.
                scale = min(50 / frame.width, 50 / frame.height)
                small = frame.resize((round(frame.width*scale), round(frame.height*scale)), Image.Resampling.NEAREST)
                canvas.paste(small, (x, top+45), small)
                large = small.resize((small.width*2, small.height*2), Image.Resampling.NEAREST)
                canvas.paste(large, (x+40, top+52), large)
        path = output / (identifier + '.png')
        canvas.save(path)
        print(path)

if __name__ == '__main__':
    main()
