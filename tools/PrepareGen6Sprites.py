"""Package complete pinned source sets for review, without inventing missing art.

All forms of a species share a canvas and crop, preserving relative size.
The app catalog and existing Gen5 assets are not modified.
"""
import hashlib
import json
from collections import defaultdict
from PIL import Image
from PrepareGen5Sprites import ROOT, extract, save_gif


def main():
    plan = json.loads((ROOT / 'gen6-form-plan.json').read_text(encoding='utf-8'))
    collected = json.loads((ROOT / 'gen6-collected-forms.json').read_text(encoding='utf-8'))
    if plan['source']['commit'] != collected['sourceCommit']:
        raise ValueError('Collection and plan use different source commits')
    for file in collected['files']:
        if file['status'] == 'present' and hashlib.sha256((ROOT / file['file']).read_bytes()).hexdigest() != file['sha256']:
            raise ValueError('Source changed: ' + file['file'])
    variants = {(v['identifier'], v['variant']): v for v in collected['variants']}
    by_species = defaultdict(list)
    results = []
    for entry in plan['entries']:
        identifier = entry['identifier']
        if entry['alreadyInApp']:
            results.append({'identifier': identifier, 'status': 'already-in-app', 'number': entry['number']})
            continue
        missing = [color + '_' + motion.lower() for color in ('normal', 'shiny') for motion in ('Idle', 'Walk')
                   if variants[(identifier, color)]['animations'][motion]['status'] != 'structurally-valid']
        if missing:
            results.append({'identifier': identifier, 'number': entry['number'], 'status': 'incomplete', 'missing': missing})
            continue
        animations = {}
        sources = {}
        for color in ('normal', 'shiny'):
            folder = ROOT / variants[(identifier, color)]['folder']
            sources[color] = folder.relative_to(ROOT).as_posix()
            for motion in ('Idle', 'Walk'):
                animations[color + '_' + motion.lower()] = extract(folder, motion)
        by_species[entry['number']].append((identifier, animations, sources))
    for number, forms in sorted(by_species.items()):
        side = max(max(frame.size) for _, animations, _ in forms for frames, _ in animations.values() for frame in frames)
        union = None
        padded = {}
        for identifier, animations, sources in forms:
            padded[identifier] = {}
            for key, (frames, durations) in animations.items():
                output = []
                for frame in frames:
                    canvas = Image.new('RGBA', (side, side))
                    canvas.paste(frame, ((side - frame.width) // 2, (side - frame.height) // 2))
                    box = canvas.getbbox()
                    if box is None:
                        raise ValueError('Empty frame: ' + identifier)
                    union = box if union is None else (min(union[0], box[0]), min(union[1], box[1]), max(union[2], box[2]), max(union[3], box[3]))
                    output.append(canvas)
                padded[identifier][key] = (output, durations)
        size = max(union[2] - union[0], union[3] - union[1]) + 4
        for identifier, _, sources in forms:
            outputs = {}
            for key, (frames, durations) in padded[identifier].items():
                packaged = []
                for frame in frames:
                    tile = frame.crop(union)
                    canvas = Image.new('RGBA', (size, size))
                    canvas.paste(tile, ((size - tile.width) // 2, size - tile.height - 2))
                    packaged.append(canvas)
                outputs[key] = save_gif(packaged, durations, ROOT / 'prepared/gen6' / identifier / (key + '.gif'))
            results.append({'identifier': identifier, 'number': number, 'status': 'exported-for-review',
                            'sourceFolders': sources, 'sourceCanvas': side, 'sharedSpeciesCrop': list(union),
                            'outputs': outputs, 'visualReview': 'pending', 'productionReady': False})
    results.sort(key=lambda row: (row['number'], row['identifier']))
    payload = {'sourceCommit': collected['sourceCommit'],
               'note': 'Research GIFs; shared species crop preserves size differences. No visual approval or app integration.',
               'exported': sum(r['status'] == 'exported-for-review' for r in results),
               'incomplete': sum(r['status'] == 'incomplete' for r in results), 'entries': results}
    (ROOT / 'gen6-prepared-manifest.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Gen6 prepared:', payload['exported'], 'appearances;', payload['incomplete'], 'incomplete; Fairy Arceus reused')


if __name__ == '__main__':
    main()
