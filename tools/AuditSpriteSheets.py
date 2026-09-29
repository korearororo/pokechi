"""Inspect existing source sheets without modifying pixels or marking art final."""
import hashlib
import json
import xml.etree.ElementTree as ET
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1] / 'research' / 'gen5-9-sprites'

def inspect(folder, animation):
    xml = folder / 'AnimData.xml'
    image_file = folder / (animation + '-Anim.png')
    if not xml.exists() or not image_file.exists():
        return {'status': 'missing', 'missing': [p.name for p in (xml, image_file) if not p.exists()]}
    try:
        tree = ET.parse(xml)
        animations = {a.findtext('Name'): a for a in tree.findall('./Anims/Anim')}
        definition = animations[animation]
        visited = {animation}
        while definition.findtext('CopyOf'):
            name = definition.findtext('CopyOf')
            if name in visited:
                raise ValueError('Cyclic animation alias')
            visited.add(name)
            definition = animations[name]
        width, height = int(definition.findtext('FrameWidth')), int(definition.findtext('FrameHeight'))
        durations = [int(d.text) for d in definition.findall('./Durations/Duration')]
        with Image.open(image_file) as original:
            sheet = original.convert('RGBA')
        if width <= 0 or height <= 0 or sheet.width % width or sheet.height % height:
            raise ValueError('Sheet does not fit declared frame grid')
        cols, directions = sheet.width // width, sheet.height // height
        if directions not in (1, 8) or len(durations) != cols or not durations or min(durations) <= 0:
            raise ValueError('Unexpected direction count or frame durations')
        empty, poses = [], []
        for direction in range(directions):
            unique = set()
            for frame in range(cols):
                tile = sheet.crop((frame * width, direction * height, (frame + 1) * width, (direction + 1) * height))
                box = tile.getbbox()
                if box is None:
                    empty.append([direction, frame])
                else:
                    cropped = tile.crop(box)
                    unique.add((cropped.size, hashlib.sha256(cropped.tobytes()).hexdigest()))
            poses.append(len(unique))
        return {'status': 'invalid' if empty else 'structurally-valid', 'frameSize': [width, height],
                'frames': cols, 'directions': directions, 'durations': durations, 'emptyFrames': empty,
                'distinctPosesPerDirection': poses, 'sha256': hashlib.sha256(image_file.read_bytes()).hexdigest(),
                'note': 'Structural checks do not establish correct anatomy, palette or convincing walking.'}
    except Exception as error:
        return {'status': 'invalid', 'error': str(error)}

def main():
    manifest = json.loads((ROOT / 'manifest.json').read_text(encoding='utf-8'))
    results = []
    for entry in manifest['records']:
        if entry['generation'] != 5:
            continue
        for variant in ('normal', 'shiny'):
            folder = ROOT / 'pmd' / 'gen5' / str(entry['id']).zfill(4) / variant
            for animation in ('Idle', 'Walk'):
                results.append(dict(number=entry['id'], variant=variant, animation=animation, **inspect(folder, animation)))
    counts = {status: sum(r['status'] == status for r in results) for status in sorted({r['status'] for r in results})}
    payload = {'scope': 'Existing gen5 base-species source sheets only; form assets not yet collected', 'counts': counts, 'records': results}
    (ROOT / 'gen5-sheet-audit.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(counts))
    print('Invalid:', [(r['number'], r['variant'], r['animation'], r.get('error', r.get('emptyFrames'))) for r in results if r['status'] == 'invalid'])

if __name__ == '__main__':
    main()
