"""Headless, app-speed left/right walk filmstrips for all shipped Gen 5 sprites.

Renders every normal and shiny walk GIF without opening the app or touching saves.
Eight 125 ms samples cover 875 ms; sprite motion uses the app's 1 px / 45 ms.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'assets' / 'pokemon' / 'gen5'
OUTPUT = ROOT / 'diagnostics' / 'gen5-walk-audit'
SAMPLES = range(0, 1000, 125)


def decode(path):
    with Image.open(path) as gif:
        return [(frame.convert('RGBA').copy(), frame.info.get('duration', 100))
                for frame in ImageSequence.Iterator(gif)]


def at_time(sequence, time):
    time %= sum(duration for _, duration in sequence)
    for frame, duration in sequence:
        if time < duration:
            return frame
        time -= duration
    return sequence[-1][0]


def app_size(frame):
    scale = min(50 / frame.width, 50 / frame.height)
    size = (round(frame.width * scale), round(frame.height * scale))
    reduced = frame.resize(size, Image.Resampling.NEAREST)
    canvas = Image.new('RGBA', (50, 50))
    canvas.paste(reduced, ((50 - size[0]) // 2, (50 - size[1]) // 2))
    return canvas


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    folders = sorted(path for path in SOURCE.iterdir() if path.is_dir())
    if len(folders) != 176:
        raise ValueError('Expected 176 Gen 5 forms')
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 13)
    for page_start in range(0, 176, 8):
        canvas = Image.new('RGB', (1180, 1080), '#19232d')
        draw = ImageDraw.Draw(canvas)
        for item, folder in enumerate(folders[page_start:page_start + 8]):
            y = item * 135
            draw.text((4, y + 3), folder.name, font=font, fill='white')
            for variant_col, color in enumerate(('normal', 'shiny')):
                sequence = decode(folder / (color + '_walk.gif'))
                x0 = variant_col * 590
                draw.text((x0 + 3, y + 22), color, font=font, fill='#a9c3d3')
                for direction_row, direction in enumerate(('right', 'left')):
                    row_y = y + 31 + direction_row * 52
                    draw.text((x0 + 3, row_y + 20), 'R' if direction == 'right' else 'L', font=font, fill='#a9c3d3')
                    for index, time in enumerate(SAMPLES):
                        x = x0 + 25 + index * 70
                        frame = app_size(at_time(sequence, time))
                        if direction == 'left':
                            frame = ImageOps.mirror(frame)
                        interval = 2 if folder.name in ('zebstrika', 'amoonguss', 'karrablast') else 1
                        travel = round(time / (45 * interval))
                        offset = travel if direction == 'right' else 20 - travel
                        canvas.paste(frame, (x + offset, row_y), frame)
                        draw.line((x, row_y + 50, x + 69, row_y + 50), fill='#526777')
        output = OUTPUT / ('motion-' + str(page_start // 8 + 1).zfill(2) + '.png')
        canvas.save(output)
        print(output)


if __name__ == '__main__':
    main()
