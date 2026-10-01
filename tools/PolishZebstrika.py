"""Hand-palette/outline an existing Zebstrika sheet conversion at 50px.

This script edits only the review GIFs. It does not invent new animation poses or
approve the art automatically; inspect its frame sheet before integration.
"""
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence
from PrepareGen5Sprites import ROOT as RESEARCH, save_gif

SOURCE = RESEARCH / 'authored' / 'gen5' / 'zebstrika' / 'native-review-v2'
OUTPUT = RESEARCH / 'authored' / 'gen5' / 'zebstrika' / 'native-review'


def remap(color, shiny):
    red, green, blue, alpha = color
    if alpha == 0:
        return (0, 0, 0, 0)
    brightness = (red + green + blue) / 3
    if red > 115 and green > 90 and blue < 80:
        return (244, 210, 73, 255)  # eye
    if shiny and blue > red * 1.18 and red > green * 1.12:
        return (100, 62, 133, 255) if brightness < 120 else (146, 93, 174, 255)
    if not shiny and blue > red * 1.25 and blue > green * 1.12:
        return (61, 117, 160, 255)
    if brightness >= 184:
        return (241, 242, 238, 255)
    if brightness >= 118:
        return (159, 168, 168, 255)
    if brightness >= 65:
        return (73, 81, 84, 255) if not shiny else (79, 60, 99, 255)
    return (22, 28, 33, 255) if not shiny else (37, 27, 48, 255)


def outline(frame, shiny):
    ink = (9, 15, 19, 255) if not shiny else (26, 16, 37, 255)
    pixels = list(frame.get_flattened_data())
    colored = [remap(pixel, shiny) for pixel in pixels]
    result = Image.new('RGBA', frame.size)
    result.putdata(colored)
    # Add a one-pixel outside contour only where transparent neighbors remain.
    # Diagonal-only dilation would close the narrow gaps between walking legs.
    border = Image.new('RGBA', frame.size)
    b = border.load()
    for y in range(1, frame.height - 1):
        for x in range(1, frame.width - 1):
            if colored[y * frame.width + x][3]:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if colored[ny * frame.width + nx][3] == 0:
                        b[nx, ny] = ink
    border.alpha_composite(result)
    return border


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    contact = Image.new('RGB', (760, 800), '#19232d')
    draw = ImageDraw.Draw(contact)
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 16)
    manifest = {'identifier': 'zebstrika', 'source': str(SOURCE.relative_to(RESEARCH)).replace('\\', '/'),
                'method': 'manual 7-color family palette and pixel contour over corrected original poses',
                'productionReady': False, 'outputs': {}}
    for row, name in enumerate(('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')):
        source = SOURCE / (name + '.gif')
        with Image.open(source) as gif:
            decoded = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
        frames = [outline(frame, name.startswith('shiny')) for frame, _ in decoded]
        target = OUTPUT / (name + '.gif')
        record = save_gif(frames, [duration for _, duration in decoded], target)
        record['parentSha256'] = hashlib.sha256(source.read_bytes()).hexdigest()
        manifest['outputs'][name] = record
        draw.text((10, row * 200 + 8), name, font=font, fill='white')
        for col, frame in enumerate(frames):
            large = frame.resize((150, 150), Image.Resampling.NEAREST)
            contact.paste(large, (col * 190 + 10, row * 200 + 35), large)
    (OUTPUT / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    target = RESEARCH.parents[1] / 'diagnostics' / 'gen5-review' / 'zebstrika-manual-palette.png'
    target.parent.mkdir(parents=True, exist_ok=True)
    contact.save(target)
    print(target)


if __name__ == '__main__':
    main()
