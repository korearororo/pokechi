"""Package a generated 4x4 sheet at the pet's native 50px display size.

This is an explicit, measured format conversion for review. Original RGBA art
is preserved. GIF conversion uses binary alpha and an undithered shared palette;
it does not add/recolor body parts or synthesize animation poses.
"""
import argparse
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research' / 'gen5-9-sprites'

def pixels(image):
    return list(zip(*[iter(image.tobytes())] * 4))

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('identifier')
    parser.add_argument('--sheet', default='sheet-v2.png')
    parser.add_argument('--adaptive-columns', action='store_true', help='Separate nonuniform generated columns using transparent gutters')
    parser.add_argument('--flip-walk', action='store_true', help='Mirror each walking pose when the source sheet faces left')
    parser.add_argument('--palette-colors', type=int, default=255, help='Visible colors per normal/shiny variant (1-255)')
    parser.add_argument('--alpha-threshold', type=int, default=128, help='Minimum source alpha kept in the final pixel art (1-255)')
    parser.add_argument('--output-dir', default='native-review', help='Sibling review directory; never overwrite the source sheet')
    args = parser.parse_args()
    if not 1 <= args.palette_colors <= 255 or not 1 <= args.alpha_threshold <= 255:
        raise ValueError('Palette colors and alpha threshold must be within 1..255')
    folder = RESEARCH / 'authored' / 'gen5' / args.identifier
    source = folder / args.sheet
    image = Image.open(source).convert('RGBA')
    output = folder / args.output_dir
    output.mkdir(exist_ok=True)
    all_frames = []
    alpha = image.getchannel('A').tobytes()
    row_counts = [sum(value >= 128 for value in alpha[y * image.width:(y + 1) * image.width]) for y in range(image.height)]
    spans, start = [], None
    for y, count in enumerate(row_counts + [0]):
        if count > 10 and start is None:
            start = y
        if count <= 10 and start is not None:
            spans.append((start, y))
            start = None
    if len(spans) != 4:
        raise ValueError('Cannot identify exactly4 separate animation rows; manual layout review required')
    boundaries = [0] + [(spans[i-1][1] + spans[i][0]) // 2 for i in range(1, 4)] + [image.height]
    cell_width = image.width / 4
    column_boundaries = [i * cell_width for i in range(5)]
    if args.adaptive_columns:
        counts = [sum(alpha[y * image.width + x] >= 128 for y in range(image.height)) for x in range(image.width)]
        column_spans, start = [], None
        for x, count in enumerate(counts + [0]):
            if count > 10 and start is None:
                start = x
            if count <= 10 and start is not None:
                column_spans.append((start, x))
                start = None
        if len(column_spans) != 4:
            raise ValueError('Cannot identify exactly4 columns; inspect the generated layout')
        column_boundaries = [0] + [(column_spans[i-1][1] + column_spans[i][0]) // 2 for i in range(1, 4)] + [image.width]
        cell_width = max(b-a for a,b in zip(column_boundaries, column_boundaries[1:])) * 1.05
    for row in range(4):
        frames = []
        # Isolate each full row before padding so adjacent poses cannot leak
        # into a cell. Shift the entire row equally, preserving gait offsets.
        band = image.crop((0, boundaries[row], image.width, boundaries[row+1]))
        origin_y = spans[row][1] - cell_width * 48 / 50 - boundaries[row]
        for column in range(4):
            if args.adaptive_columns:
                left, right = column_boundaries[column:column+2]
                cell = band.crop((left, 0, right, band.height))
                origin_x = (cell.width - cell_width) / 2
                box = (origin_x, origin_y, origin_x + cell_width, origin_y + cell_width)
            else:
                cell = band
                box = (column * cell_width, origin_y, (column + 1) * cell_width, origin_y + cell_width)
            frame = cell.transform((50, 50), Image.Transform.EXTENT, box, Image.Resampling.NEAREST)
            if args.flip_walk and row in (1, 3):
                frame = ImageOps.mirror(frame)
            frames.append(frame)
        all_frames.append(frames)
    report = {'identifier': args.identifier, 'source': args.sheet,
              'sourceSha256': hashlib.sha256(source.read_bytes()).hexdigest(),
              'size': [50, 50], 'alphaThreshold': args.alpha_threshold, 'paletteColorsPerVariant': args.palette_colors,
              'sourceContentRows': spans, 'sourceRowBoundaries': boundaries, 'footBaseline': 48,
              'dither': False, 'productionReady': False, 'animations': {}}
    if args.flip_walk:
        report['walkDirectionCorrection'] = 'mirrored each original left-facing walking pose to face right; frame order preserved'
    if args.adaptive_columns:
        report['sourceColumnBoundaries'] = column_boundaries
        report['sampleCellSize'] = cell_width
    decoded_rows = []
    for variant, rows in [('normal', [0, 1]), ('shiny', [2, 3])]:
        rgb_pixels = [p[:3] for row in rows for frame in all_frames[row] for p in pixels(frame) if p[3] >= args.alpha_threshold]
        sample = Image.new('RGB', (len(rgb_pixels), 1))
        sample.putdata(rgb_pixels)
        palette = sample.quantize(colors=args.palette_colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
        colors = palette.getpalette()[:args.palette_colors*3]
        palette_rgb = [tuple(colors[i:i+3]) for i in range(0, len(colors), 3)]
        # Pillow's fast fixed-palette mapper can reuse coarse RGB buckets.
        # Exact nearest-color lookup avoids large errors on tiny yellow eyes.
        lookup = {color: min(range(len(palette_rgb)), key=lambda i: sum((color[c] - palette_rgb[i][c]) ** 2 for c in range(3)))
                  for color in set(rgb_pixels)}
        gif_palette = [0, 0, 0] + colors + [0] * (768 - 3 - len(colors))
        for row, animation in zip(rows, ['idle', 'walk']):
            indexed_frames, alphas, errors = [], [], []
            for frame in all_frames[row]:
                original = pixels(frame)
                indices = [lookup[p[:3]] if p[3] >= args.alpha_threshold else 0 for p in original]
                values = bytes(index + 1 if p[3] >= args.alpha_threshold else 0 for index, p in zip(indices, original))
                indexed = Image.frombytes('P', (50, 50), values)
                indexed.putpalette(gif_palette)
                indexed.info['transparency'] = 0
                indexed_frames.append(indexed)
                alphas.append(sum(0 < p[3] < 255 for p in original))
                for index, p in zip(indices, original):
                    if p[3] >= args.alpha_threshold:
                        errors.extend(abs(p[c] - colors[index*3+c]) for c in range(3))
            target = output / (variant + '_' + animation + '.gif')
            # GIF timing is expressed in10ms units. Use exactly120ms rather
            # than pretending125ms can be represented without alternation.
            duration = 250 if animation == 'idle' else 120
            indexed_frames[0].save(target, save_all=True, append_images=indexed_frames[1:], duration=duration,
                                   loop=0, transparency=0, disposal=2, optimize=False)
            with Image.open(target) as gif:
                decoded = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
            signatures = [hashlib.sha256(f.tobytes()).hexdigest() for f, _ in decoded]
            assert len(decoded) == 4, 'Frame collapsed or missing; inspect the generated poses'
            assert len(set(signatures)) == 4, 'Repeated pose; inspect the generated motion'
            assert all(set(f.getchannel('A').tobytes()) <= {0, 255} for f, _ in decoded)
            report['animations'][variant + '_' + animation] = {
                'file': target.relative_to(RESEARCH).as_posix(), 'sha256': hashlib.sha256(target.read_bytes()).hexdigest(),
                'frames': len(decoded), 'durationMs': sum(d for _, d in decoded), 'distinctFrames': len(set(signatures)),
                'partialAlphaPixelsBeforeGif': alphas, 'meanChannelQuantizationError': round(sum(errors) / len(errors), 3),
                'maxChannelQuantizationError': max(errors), 'review': 'pending'}
            decoded_rows.append([f for f, _ in decoded])
    (output / 'manifest.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    sheet = Image.new('RGB', (760, 800), '#19232d')
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 16)
    for row, frames in enumerate(decoded_rows):
        draw.text((10, row*200+8), ['normal idle', 'normal walk', 'shiny idle', 'shiny walk'][row], font=font, fill='white')
        for column, frame in enumerate(frames):
            large = frame.resize((150, 150), Image.Resampling.NEAREST)
            sheet.paste(large, (column*190+10, row*200+35), large)
    diagnostics = ROOT / 'diagnostics' / 'gen5-review'
    diagnostics.mkdir(parents=True, exist_ok=True)
    sheet.save(diagnostics / (args.identifier + '-' + args.output_dir + '-frames.png'))
    print(json.dumps(report, indent=2))

if __name__ == '__main__':
    main()
