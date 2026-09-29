"""Independently check packaged artwork; this does not approve visual quality."""
import argparse
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageSequence

ROOT = Path(__file__).resolve().parents[1]

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('identifier')
    args = parser.parse_args()
    folder = ROOT / 'research/gen5-9-sprites/authored/gen5' / args.identifier / 'native-review'
    manifest = json.loads((folder / 'manifest.json').read_text(encoding='utf-8'))
    results = {}
    for name in ['normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk']:
        path = folder / (name + '.gif')
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        assert digest == manifest['animations'][name]['sha256'], name + ': stale manifest'
        with Image.open(path) as gif:
            assert gif.size == (50, 50) and gif.info['loop'] == 0
            frames = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
        assert len(frames) == 4
        boxes, signatures = [], set()
        for frame, duration in frames:
            assert duration == (250 if name.endswith('idle') else 120)
            alpha = frame.getchannel('A')
            assert set(alpha.tobytes()) == {0, 255}
            box = alpha.getbbox()
            assert 0 < box[0] < box[2] < 50 and 0 < box[1] < box[3] < 50, (name, box)
            crop = frame.crop(box)
            signatures.add((crop.size, hashlib.sha256(crop.tobytes()).hexdigest()))
            boxes.append(box)
        assert len(signatures) == 4, name + ': poses differ only by translation'
        results[name] = {'sha256': digest, 'frames': 4, 'bounds': boxes,
                         'distinctCroppedPoses': len(signatures), 'durationMs': sum(d for _, d in frames)}
    report = {'identifier': args.identifier, 'structuralChecksPassed': True,
              'visualApproval': False, 'animations': results}
    acceptance_path = folder / 'acceptance.json'
    if acceptance_path.exists():
        acceptance = json.loads(acceptance_path.read_text(encoding='utf-8'))
        assert acceptance['identifier'] == args.identifier
        assert set(acceptance['files']) == set(results)
        for name, evidence in acceptance['files'].items():
            assert evidence['sha256'] == results[name]['sha256'], 'Visual review is stale: ' + name
        report['matchingVisualReviewRecord'] = acceptance['status']
        # Automated checks verify the recorded hashes, not the visual judgment.
    (folder / 'verification.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(report, indent=2))

if __name__ == '__main__':
    main()
