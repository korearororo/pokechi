"""Convert a completed-17 PMD-style candidate to review GIFs without UI windows.

The source sheets remain untouched. This is for manual visual judgment, not
automatic approval or app integration.
"""
import argparse
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence
from PrepareGen5Sprites import ROOT as RESEARCH, extract, save_gif


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('identifier')
    parser.add_argument('number', type=int)
    parser.add_argument('--output-dir', default='native-review')
    args = parser.parse_args()
    source = RESEARCH / 'completed-17' / 'gen5' / f'{args.number:04d}'
    if not source.is_dir():
        raise FileNotFoundError(source)
    output = RESEARCH / 'authored' / 'gen5' / args.identifier / args.output_dir
    output.mkdir(parents=True, exist_ok=True)
    source_frames = {}
    for variant in ('normal', 'shiny'):
        for animation in ('Idle', 'Walk'):
            source_frames[(variant, animation)] = extract(source / variant, animation)
    maximum = max(max(frame.size) for frames, _ in source_frames.values() for frame in frames)
    scale = min(1.0, 44.0 / maximum)
    manifest = {'identifier': args.identifier, 'number': args.number,
                'source': source.relative_to(RESEARCH).as_posix(),
                'method': 'original PMD animation frames, common nearest-neighbor scale, 50px canvas',
                'sourceFrameMaxDimension': maximum, 'scale': scale,
                'productionReady': False, 'outputs': {}}
    contact = Image.new('RGB', (1130, 180 * 4), '#19232d')
    draw = ImageDraw.Draw(contact)
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 16)
    for row, (variant, animation) in enumerate((('normal', 'Idle'), ('normal', 'Walk'),
                                                 ('shiny', 'Idle'), ('shiny', 'Walk'))):
        originals, durations = source_frames[(variant, animation)]
        frames = []
        for frame in originals:
            size = (max(1, round(frame.width * scale)), max(1, round(frame.height * scale)))
            tile = frame.resize(size, Image.Resampling.NEAREST)
            canvas = Image.new('RGBA', (50, 50))
            canvas.paste(tile, ((50 - tile.width) // 2, 48 - tile.height), tile)
            frames.append(canvas)
        name = variant + '_' + animation.lower()
        path = output / (name + '.gif')
        record = save_gif(frames, durations, path)
        manifest['outputs'][name] = record
        draw.text((8, row * 180 + 6), name, font=font, fill='white')
        with Image.open(path) as gif:
            decoded = [f.convert('RGBA').copy() for f in ImageSequence.Iterator(gif)]
        for index, frame in enumerate(decoded[:6]):
            large = frame.resize((140, 140), Image.Resampling.NEAREST)
            contact.paste(large, (index * 185 + 10, row * 180 + 28), large)
    (output / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    diagnostic = RESEARCH.parents[1] / 'diagnostics' / 'gen5-review' / (args.identifier + '-completed-candidate.png')
    diagnostic.parent.mkdir(parents=True, exist_ok=True)
    contact.save(diagnostic)
    print(json.dumps({'candidate': args.identifier, 'source': manifest['source'],
                      'outputs': len(manifest['outputs']), 'contact': str(diagnostic)}, indent=2))


if __name__ == '__main__':
    main()
