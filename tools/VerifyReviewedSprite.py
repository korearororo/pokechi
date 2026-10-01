"""Headless structural and hash audit for manually reviewed 5th-gen GIFs."""
import argparse
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageSequence

ROOT = Path(__file__).resolve().parents[1] / 'research' / 'gen5-9-sprites'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('identifier')
    parser.add_argument('--candidate', default='native-review')
    args = parser.parse_args()
    assert args.candidate.startswith(('native-review', 'native-draft')) and '/' not in args.candidate and '\\' not in args.candidate
    folder = ROOT / 'authored' / 'gen5' / args.identifier / args.candidate
    manifest = json.loads((folder / 'manifest.json').read_text(encoding='utf-8'))
    records = manifest.get('outputs', manifest.get('animations'))
    required = {'normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk'}
    assert set(records) == required
    report = {'identifier': args.identifier, 'structuralChecksPassed': True, 'animations': {}}
    for name in sorted(required):
        path = folder / (name + '.gif')
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        assert digest == records[name]['sha256'], name + ': stale source hash'
        with Image.open(path) as gif:
            assert gif.size == (50, 50) and gif.info.get('loop') == 0
            frames = [(frame.convert('RGBA').copy(), frame.info['duration']) for frame in ImageSequence.Iterator(gif)]
        assert frames
        shapes = set()
        boxes = []
        for frame, duration in frames:
            assert duration > 0 and duration % 10 == 0
            alpha = frame.getchannel('A')
            assert set(alpha.tobytes()) <= {0, 255}
            box = alpha.getbbox()
            assert box and 0 < box[0] < box[2] < 50 and 0 < box[1] < box[3] < 50, (name, box)
            crop = frame.crop(box)
            shapes.add((crop.size, hashlib.sha256(crop.tobytes()).hexdigest()))
            boxes.append(box)
        if name.endswith('_walk'):
            assert len(shapes) >= 3, name + ': walking frames lack distinct poses'
        report['animations'][name] = {'sha256': digest, 'frames': len(frames),
                                      'distinctCroppedPoses': len(shapes), 'bounds': boxes}
    approval = folder / 'acceptance.json'
    if approval.exists():
        accepted = json.loads(approval.read_text(encoding='utf-8'))
        assert accepted['identifier'] == args.identifier and set(accepted['files']) == required
        for name in required:
            assert accepted['files'][name]['sha256'] == report['animations'][name]['sha256']
        report['matchingReviewRecord'] = accepted['status']
    (folder / 'verification.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(report))


if __name__ == '__main__':
    main()
