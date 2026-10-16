"""Create in-repository comparison sheets for the 35 supplemented variants."""

import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, ImageOps


PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites/supplement-gen7-20261016'
OUT = ROOT / 'review'


def image(record, width, height):
    with Image.open(PROJECT / record['file']) as original:
        rgba = original.convert('RGBA')
    scale = max(1, min(width // rgba.width, height // rgba.height))
    return rgba.resize((rgba.width * scale, rgba.height * scale), Image.Resampling.NEAREST)


def main():
    manifest = json.loads((ROOT / 'manifest.json').read_text(encoding='utf-8'))
    entries = manifest['entries']
    OUT.mkdir(parents=True, exist_ok=True)
    columns = [('reference', 110), ('idle', 105), ('walk right', 105), ('walk left', 105)]
    width = 120 + sum(size for _, size in columns)
    font = ImageFont.load_default()
    for page in range((len(entries) + 4) // 5):
        subset = entries[page * 5:(page + 1) * 5]
        sheet = Image.new('RGB', (width, 24 + 120 * len(subset)), (28, 34, 46))
        draw = ImageDraw.Draw(sheet)
        draw.text((8, 5), 'GEN7 GAP REVIEW - SOURCE REFERENCE / PINNED GIF CANDIDATES', font=font,
                  fill=(230, 230, 230))
        for index, entry in enumerate(subset):
            top = 24 + index * 120
            draw.rectangle((0, top, width, top + 119), outline=(82, 97, 111), width=1)
            draw.text((5, top + 9), entry['appKey'][:17], font=font, fill=(255, 255, 255))
            draw.text((5, top + 26), entry['color'], font=font,
                      fill=(245, 220, 114) if entry['color'] == 'shiny' else (190, 216, 235))
            x = 120
            for name, cell_width in columns:
                draw.text((x, top + 5), name, font=font, fill=(177, 192, 206))
                if name == 'reference':
                    record = entry['reference']
                elif name == 'walk left':
                    record = entry['outputs'].get('walk_left', entry['outputs'].get('walk'))
                else:
                    record = entry['outputs'].get('walk' if name == 'walk right' else 'idle')
                if record:
                    picture = image(record, cell_width - 6, 95)
                    if name == 'walk left' and 'walk_left' not in entry['outputs']:
                        picture = ImageOps.mirror(picture)
                    sheet.paste(picture, (x + (cell_width - picture.width) // 2,
                                          top + 21 + (95 - picture.height) // 2), picture)
                x += cell_width
        sheet.save(OUT / ('gaps-%02d.png' % (page + 1)))
    print('Created', (len(entries) + 4) // 5, 'gap comparison sheets')


if __name__ == '__main__':
    main()
