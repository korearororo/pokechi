"""Build 50px candidate loops from form-correct animated references.

This is a drafting aid, not an approval workflow: front/side readability and
locomotion must be inspected and manually repaired before native-review.
"""
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageOps, ImageSequence
from PrepareGen5Sprites import save_gif

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research' / 'gen5-9-sprites'
SOURCE = RESEARCH / 'authored' / 'references' / 'gen5-missing'
DEST = RESEARCH / 'authored' / 'gen5'

FORMS = {
    'simisear': ('simisear', True),
    'amoonguss': ('amoonguss', False),
    'frillish-male': ('frillish', False),
    'frillish-female': ('frillish-f', False),
    'shelmet': ('shelmet', True),
    'tornadus-therian': ('tornadus-therian', True),
    'thundurus-therian': ('thundurus-therian', True),
    'keldeo-resolute': ('keldeo-resolute', True),
}
POSE_SELECTIONS = {
    # The late battle frames retract Shelmet's face; keep the visible-face cycle.
    'shelmet': {'idle': (0, 4, 8, 12), 'walk': (2, 6, 10, 14)},
    # A wing-open pose must not rescale the entire creature to half its size.
    'tornadus-therian': {'idle': (0, 10, 20, 30), 'walk': (20, 35, 44, 55)},
}


def candidate_frames(path, indices):
    with Image.open(path) as gif:
        decoded = [frame.convert('RGBA').copy() for frame in ImageSequence.Iterator(gif)]
    return [decoded[index % len(decoded)] for index in indices]


def normalize(frames, mirror=False, moving=False):
    # Keep all selected frames at a common native scale and baseline.
    boxes = [frame.getchannel('A').getbbox() for frame in frames]
    min_x = min(box[0] for box in boxes)
    min_y = min(box[1] for box in boxes)
    max_x = max(box[2] for box in boxes)
    max_y = max(box[3] for box in boxes)
    width, height = max_x - min_x, max_y - min_y
    scale = min(44 / width, 44 / height, 1)
    size = (max(1, round(width * scale)), max(1, round(height * scale)))
    output = []
    for index, frame in enumerate(frames):
        cropped = frame.crop((min_x, min_y, max_x, max_y))
        reduced = cropped.resize(size, Image.Resampling.NEAREST)
        if mirror:
            reduced = ImageOps.mirror(reduced)
        canvas = Image.new('RGBA', (50, 50))
        # A short forward-and-return stride, on top of each reference's own
        # limb/tentacle/wing articulation. No fractional-pixel interpolation.
        dx = (0, 1, 2, 1)[index] if moving else 0
        dy = (0, -1, 0, 1)[index] if moving else 0
        canvas.alpha_composite(reduced, ((50 - size[0]) // 2 + dx, 48 - size[1] + dy))
        # Normalize GIF alpha to a binary channel after nearest-neighbor scaling.
        output.append(canvas)
    return output


def normalize_tornadus(frames, mirror=False, moving=False):
    """Anchor torso and clip wing tips, using the same 1/2 scale in every state."""
    output = []
    for index, frame in enumerate(frames):
        reduced = frame.resize((round(frame.width * 0.5), round(frame.height * 0.5)),
                               Image.Resampling.NEAREST)
        dx = (0, 1, 2, 1)[index] if moving else 0
        dy = (0, -1, 0, 1)[index] if moving else 0
        inner = Image.new('RGBA', (48, 48))
        inner.paste(reduced, (-16 + dx, 2 + dy), reduced)
        canvas = Image.new('RGBA', (50, 50))
        canvas.alpha_composite(inner, (1, 1))
        output.append(ImageOps.mirror(canvas) if mirror else canvas)
    return output


def main():
    font = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 15)
    for identifier, (reference, walk_mirror) in FORMS.items():
        folder = DEST / identifier / 'native-draft'
        folder.mkdir(parents=True, exist_ok=True)
        contact = Image.new('RGB', (680, 660), '#19232d')
        draw = ImageDraw.Draw(contact)
        outputs = {}
        for row, state in enumerate(('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')):
            variant, motion = state.split('_')
            source = SOURCE / reference / (variant + '.gif')
            with Image.open(source) as gif:
                count = gif.n_frames
            custom = POSE_SELECTIONS.get(identifier, {}).get(motion)
            if custom:
                indices = list(custom)
            elif motion == 'idle':
                indices = [round(count * portion) % count for portion in (0.0, 0.2, 0.4, 0.6)]
            else:
                indices = [round(count * portion) % count for portion in (0.1, 0.3, 0.5, 0.7)]
            normalizer = normalize_tornadus if identifier == 'tornadus-therian' else normalize
            frames = normalizer(candidate_frames(source, indices), motion == 'walk' and walk_mirror,
                                motion == 'walk')
            target = folder / (state + '.gif')
            entry = save_gif(frames, [150] * len(frames), target)
            entry.update({'referenceSha256': hashlib.sha256(source.read_bytes()).hexdigest(),
                          'referenceFrames': indices, 'mirror': motion == 'walk' and walk_mirror})
            outputs[state] = entry
            draw.text((10, row * 165 + 5), state, font=font, fill='white')
            for col, frame in enumerate(frames):
                x, y = 10 + col * 165, row * 165 + 25
                contact.paste(frame, (x, y), frame)
                large = frame.resize((100, 100), Image.Resampling.NEAREST)
                contact.paste(large, (x + 55, y + 5), large)
        manifest = {
            'identifier': identifier, 'source': 'Pokemon Showdown Gen 5 animated battle references',
            'method': 'nearest-neighbor sampling plus authored integer-pixel stride and direction; manual review pending',
            'productionReady': False, 'approved': False, 'outputs': outputs,
        }
        (folder / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
        review = ROOT / 'diagnostics' / 'gen5-review' / (identifier + '-battle-draft.png')
        review.parent.mkdir(parents=True, exist_ok=True)
        contact.save(review)
        print(review)


if __name__ == '__main__':
    main()
