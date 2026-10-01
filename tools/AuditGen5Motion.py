"""Headless motion/shiny triage for the 176 research-prepared Gen 5 appearances.

Flags are review prompts, not automatic art approvals or failures.
No app window, keyboard hook, or user state is accessed.
"""
import hashlib
import json
import statistics
from pathlib import Path
from PIL import Image, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research' / 'gen5-9-sprites'
MANIFEST = RESEARCH / 'gen5-prepared-manifest.json'
OUTPUT = ROOT / 'diagnostics' / 'gen5-motion-review' / 'audit.json'
STATES = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')


def read_gif(path):
    with Image.open(path) as gif:
        size = gif.size
        loop = gif.info.get('loop')
        frames = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
    return size, loop, frames


def changed_pixels(a, b):
    if a.size != b.size:
        return None
    aa, bb = a.tobytes(), b.tobytes()
    return sum(aa[i:i+4] != bb[i:i+4] for i in range(0, len(aa), 4))


def shape_key(frame):
    box = frame.getchannel('A').getbbox()
    if not box:
        return None
    crop = frame.crop(box)
    return (crop.size, hashlib.sha256(crop.tobytes()).hexdigest())


def main():
    manifest = json.loads(MANIFEST.read_text(encoding='utf-8'))
    report = {'scope': 'research-prepared, headless triage only', 'appearances': [], 'flags': []}
    for entry in manifest['entries']:
        identifier = entry['identifier']
        row = {'identifier': identifier, 'number': entry['number'], 'animations': {}, 'flags': []}
        decoded = {}
        for state in STATES:
            path = RESEARCH / entry['outputs'][state]['file']
            size, loop, frames = read_gif(path)
            decoded[state] = frames
            images = [frame for frame, _ in frames]
            changes = [changed_pixels(images[i], images[i+1]) for i in range(len(images)-1)]
            seam = changed_pixels(images[-1], images[0])
            median = statistics.median(changes) if changes else 0
            boxes = [f.getchannel('A').getbbox() for f in images]
            distinct = len({shape_key(f) for f in images})
            row['animations'][state] = {
                'size': size, 'frames': len(frames), 'durationsMs': [d for _, d in frames],
                'distinctCroppedPoses': distinct, 'bounds': boxes,
                'adjacentChangedPixels': changes, 'loopSeamChangedPixels': seam,
                'loopSeamRatio': round(seam / median, 2) if median else None,
            }
            if not frames or any(box is None for box in boxes):
                row['flags'].append(state + ': blank frame')
            if state.endswith('_walk') and distinct < 3:
                row['flags'].append(state + ': fewer than 3 cropped poses')
            if median and seam > max(80, 3 * median):
                row['flags'].append(state + ': large loop seam')
            if loop != 0:
                row['flags'].append(state + ': non-looping GIF')
        for motion in ('idle', 'walk'):
            normal = decoded['normal_' + motion]
            shiny = decoded['shiny_' + motion]
            if len(normal) != len(shiny) or [d for _, d in normal] != [d for _, d in shiny]:
                row['flags'].append(motion + ': normal/shiny timing mismatch')
                continue
            diffs = [changed_pixels(a, b) for (a, _), (b, _) in zip(normal, shiny)]
            if any(v is None for v in diffs):
                row['flags'].append(motion + ': normal/shiny canvas mismatch')
            elif all(v == 0 for v in diffs):
                row['flags'].append(motion + ': shiny visually identical to normal')
            row['animations'][motion + '_normalShinyPixelDiff'] = diffs
        report['appearances'].append(row)
        for flag in row['flags']:
            report['flags'].append({'identifier': identifier, 'number': entry['number'], 'reason': flag})
    report['summary'] = {
        'appearances': len(report['appearances']),
        'animations': len(report['appearances']) * 4,
        'flaggedAppearances': sum(bool(row['flags']) for row in report['appearances']),
        'flags': len(report['flags']),
    }
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(report['summary']))
    for item in report['flags'][:50]:
        print(f"{item['number']} {item['identifier']}: {item['reason']}")
    if len(report['flags']) > 50:
        print(f"... {len(report['flags'])-50} more flags in {OUTPUT}")


if __name__ == '__main__':
    main()
