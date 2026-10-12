"""Offline, non-GUI verification of the Gen6 gap handoff. Does not write files."""
import hashlib
import json
from pathlib import Path

from PIL import Image
from SupplementGen6Gaps import (EXCLUDED, OUT, PRIMARY, REPO, ROOT, TARGETS,
                               colorize, palette, tile, verify_gif)


def main():
    manifest = json.loads((OUT / 'manifest.json').read_text(encoding='utf-8'))
    checksums = json.loads((OUT / 'checksums.json').read_text(encoding='utf-8'))
    baseline = json.loads((OUT / 'preserved-baseline-sha256.json').read_text(encoding='utf-8'))
    for records in (checksums, baseline):
        for relative, expected in records.items():
            assert hashlib.sha256((REPO / relative).read_bytes()).hexdigest() == expected, relative
    assert manifest['appIntegrated'] is False
    assert manifest['redistributionApproved'] is False
    assert len(manifest['entries']) == 10
    assert set(manifest['excludedSizeForms']) == EXCLUDED
    assert {e['identifier'] for e in manifest['entries']} == {t[0] for t in TARGETS}
    counts = {key: 0 for key in PRIMARY}
    checks, extra, static_idle = 0, 0, 0
    for entry in manifest['entries']:
        assert entry['productionReady'] is False and not entry['redistributionApproved']
        identifier = entry['identifier']
        folder = OUT / 'sources' / identifier
        with Image.open(folder / 'overworld.png') as image:
            sheet = image.copy()
        asymmetric = identifier == 'furfrou-debutante'
        for color in ('normal', 'shiny'):
            rgba = colorize(sheet, palette((folder / ('overworld_' + color + '.pal')).read_bytes()))
            right = [6, 7, 7, 6] if asymmetric else [4, 5, 5, 4]
            groups = {color + '_idle': ([tile(rgba, 0)], [1000]),
                      color + '_walk': ([tile(rgba, i, not asymmetric) for i in right], [100] * 4)}
            if asymmetric:
                groups[color + '_walk_left'] = ([tile(rgba, i) for i in (4, 5, 5, 4)], [100] * 4)
            for key, (frames, durations) in groups.items():
                output = entry['outputs'][key]
                path = REPO / output['file']
                assert hashlib.sha256(path.read_bytes()).hexdigest() == output['sha256']
                check = verify_gif(path, frames, durations)
                assert check == output['validation']
                if key in counts:
                    counts[key] += 1
                else:
                    extra += 1
                if '_walk' in key:
                    assert check['distinctCroppedPoses'] >= 2
                else:
                    static_idle += check['decodedFrames'] == 1
                checks += 1
    assert all(n == 10 for n in counts.values()) and extra == 2 and checks == 42
    assert static_idle == 20
    print('PASS: source-indexed colors, exact decoded pixel/timing timelines, nonempty frames, walking pose changes')
    print('PASS: 10 appearances; primary GIF counts', counts, '; native-left companions', extra)
    print('PASS:', len(checksums), 'handoff checksums;', len(baseline), 'existing files unchanged')
    print('NOT VERIFIED: visual fidelity/style, perceived direction, app behavior, redistribution permission')


if __name__ == '__main__':
    main()
