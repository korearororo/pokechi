"""Validate the entire new corpus against its source pixels/timeline, no UI."""
import json
import sys
from pathlib import Path
from PIL import Image, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from AuditBattleFormCandidates import digest, rows
from CollectExtraBattleForms import OUT
from PrepareExtraBattleForms import original_frames
from PrepareGen7Sprites import normalized

checks = 0


def check(value, message):
    global checks
    checks += 1
    if not value:
        raise AssertionError(message)


source = json.loads((OUT / 'sources.json').read_text(encoding='utf-8'))
manifest = json.loads((OUT / 'prepared.json').read_text(encoding='utf-8'))
by_variant = {(r['identifier'], r['color']): r for r in source['variants']}
catalog = {r['key']: r for r in rows(ROOT / 'assets/pokemon-battle-forms.csv')}
check(len(catalog) == len(manifest['entries']) == 25, 'Manifest/catalog count')
for p, sha in json.loads((OUT / 'existing-assets-before.json').read_text(encoding='utf-8')).items():
    check(digest(ROOT / p) == sha, 'Existing asset changed: ' + p)
for record in source['downloads']:
    if record['status'] == 'downloaded':
        check(digest(Path(record['file'])) == record['sha256'], 'Collected source changed')
frame_count = 0
motion_rows = []
for entry in manifest['entries']:
    check({k: str(v) for k, v in entry['metadata'].items()} == catalog[entry['key']], 'Prepared/catalog metadata mismatch')
    groups = {}
    for color in ('normal', 'shiny'):
        for motion in ('idle', 'walk', 'walk_left'):
            frames, durations, evidence = original_frames(entry['identifier'], color, motion, by_variant)
            groups[color + '_' + motion] = frames, durations
            check(evidence == entry['outputs'][color + '_' + motion]['source'], 'Source choice/evidence changed')
    exports, layout = normalized(groups)
    check(layout == entry['layout'], 'Shared normal/shiny crop changed')
    for name, (expected_frames, expected_durations) in exports.items():
        output = entry['outputs'][name]
        prepared = ROOT / output['file']
        installed = ROOT / 'assets/pokemon/battle-forms' / entry['key'] / (name + '.gif')
        check(digest(prepared) == output['sha256'] == digest(installed), 'Prepared/app hash mismatch')
        with Image.open(installed) as image:
            check(image.info.get('loop') == 0, 'No infinite loop')
            decoded = [(f.convert('RGBA').copy(), f.info.get('duration')) for f in ImageSequence.Iterator(image)]
        frame_count += len(decoded)
        check(sum(expected_durations) == sum(d for f, d in decoded), 'Total duration changed')
        ei = ai = 0; er = expected_durations[0]; ar = decoded[0][1]
        while ei < len(expected_frames) and ai < len(decoded):
            check(expected_frames[ei].size == decoded[ai][0].size and expected_frames[ei].tobytes() == decoded[ai][0].tobytes(), 'Visible pixel/timeline changed')
            step = min(er, ar); er -= step; ar -= step
            if er == 0:
                ei += 1
                if ei < len(expected_frames): er = expected_durations[ei]
            if ar == 0:
                ai += 1
                if ai < len(decoded): ar = decoded[ai][1]
        check(ei == len(expected_frames) and ai == len(decoded), 'Timeline incomplete')
        signatures = {f.tobytes() for f, d in decoded}
        motion_rows.append(dict(key=entry['key'], motion=name, decodedFrames=len(decoded), pixelFrames=len(signatures),
                                distinctPoses=output['validation']['distinctCroppedPoses'],
                                moving=len(signatures) > 1, durationMs=sum(d for f, d in decoded)))
check(frame_count == 4700, 'Expected entire new GIF corpus')
report = dict(checks=checks, forms=25, gifFiles=150, decodedFrames=frame_count,
              moving=sum(r['moving'] for r in motion_rows), static=sum(not r['moving'] for r in motion_rows), cases=motion_rows,
              note='Static original idle poses and native hovering kept; no invented motion. This is not human visual acceptance.')
(OUT / 'asset-validation.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(f'PASS {checks} source/hash/pixel/timeline checks, 150 GIFs/{frame_count} frames; moving {report["moving"]}, static {report["static"]}. Existing assets untouched.')
