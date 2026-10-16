"""Replace GIF color-table bytes only; keep compressed pixels and timing intact."""
import csv
import hashlib
import json
from pathlib import Path
from PIL import Image, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research/gen5-9-sprites'
OUT = RESEARCH / 'review-corrections-gen7'
MAPPING = {
    (0, 0, 0): (0, 0, 0),
    (58, 61, 65): (106, 55, 38),
    (61, 67, 75): (106, 55, 38),
    (80, 83, 88): (123, 82, 74),
    (97, 100, 104): (123, 82, 74),
    (131, 136, 143): (148, 106, 90),
    (170, 175, 182): (148, 106, 90),
    (203, 206, 212): (172, 131, 123),
    (232, 235, 242): (172, 131, 123),
    (255, 255, 255): (172, 131, 123),
    (76, 180, 203): (148, 106, 90),
    (86, 219, 113): (148, 106, 90),
    (219, 86, 143): (148, 106, 90),
    (219, 167, 86): (148, 106, 90),
    (219, 200, 86): (148, 106, 90),
}

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def palette_only(raw):
    data = bytearray(raw)
    positions = set()
    def table(pos, packed):
        if packed & 128:
            end = pos + 3 * (2 ** ((packed & 7) + 1))
            for offset in range(pos, end, 3):
                color = tuple(data[offset:offset+3])
                if color in MAPPING:
                    data[offset:offset+3] = bytes(MAPPING[color])
                    positions.update(range(offset, offset+3))
            return end
        return pos
    def blocks(pos):
        while data[pos]:
            pos += 1 + data[pos]
        return pos + 1
    pos = table(13, data[10])
    while data[pos] != 0x3b:
        if data[pos] == 0x21:
            pos = blocks(pos + 2)
        else:
            assert data[pos] == 0x2c
            pos = table(pos + 10, data[pos + 9])
            pos = blocks(pos + 1)
    assert len(raw) == len(data)
    assert all(a == b or i in positions for i, (a, b) in enumerate(zip(raw, data)))
    return bytes(data)

def frames(path):
    with Image.open(path) as image:
        return [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(image)]

def main():
    prepared = json.loads((RESEARCH / 'gen7-prepared-manifest.json').read_text(encoding='utf-8'))
    entry = next(x for x in prepared['entries'] if x['appKey'] == 'minior_meteor')
    manifest_path = OUT / 'manifest.json'
    manifest = json.loads(manifest_path.read_text(encoding='utf-8'))
    provenance_path = ROOT / 'assets/pokemon/gen7/provenance.json'
    provenance = json.loads(provenance_path.read_text(encoding='utf-8'))
    matrix_path = RESEARCH / 'gen7-app-review-matrix.csv'
    with matrix_path.open(encoding='utf-8', newline='') as stream:
        reader = csv.DictReader(stream)
        fields, rows = reader.fieldnames, list(reader)
    targets = {ROOT / 'assets/pokemon/gen7/minior_meteor' / (k + '.gif')
               for k in ('shiny_idle', 'shiny_walk', 'shiny_walk_left')}
    untouched = {p: digest(p) for p in (ROOT / 'assets').rglob('*') if p.is_file() and p not in targets and p != provenance_path}
    for kind in ('shiny_idle', 'shiny_walk', 'shiny_walk_left'):
        prior = entry['outputs'][kind]
        source = ROOT / prior['file']
        assert digest(source) == prior['sha256']
        output = OUT / 'minior_meteor' / (kind + '.gif')
        output.parent.mkdir(parents=True, exist_ok=True)
        output.write_bytes(palette_only(source.read_bytes()))
        before, after = frames(source), frames(output)
        normal = frames(ROOT / entry['outputs']['normal_' + kind[6:]]['file'])
        normal_colors = {p[:3] for f, _ in normal for p in f.get_flattened_data() if p[3]}
        assert set(MAPPING.values()) <= normal_colors
        assert len(before) == len(after) == 12
        changed = 0
        for (a, ta), (b, tb) in zip(before, after):
            assert a.size == b.size and ta == tb
            assert a.getchannel('A').tobytes() == b.getchannel('A').tobytes()
            for old, new in zip(a.get_flattened_data(), b.get_flattened_data()):
                if old[3]:
                    assert new[:3] == MAPPING[old[:3]]
                    changed += old != new
        record = dict(key='minior_meteor', kind=kind, source=prior['file'], sourceSha256=prior['sha256'],
                      file=output.relative_to(ROOT).as_posix(), sha256=digest(output), frames=12,
                      durationMs=sum(t for _, t in after), changedPixels=changed,
                      method='GIF-color-tables-only-normal-meteor-brown-palette')
        manifest['records'] = [r for r in manifest['records'] if (r['key'], r['kind']) != ('minior_meteor', kind)] + [record]
        target = ROOT / 'assets/pokemon/gen7/minior_meteor' / (kind + '.gif')
        assert digest(target) in (prior['sha256'], record['sha256'])
        target.write_bytes(output.read_bytes())
        p = next(r for r in provenance if r['form'] == 'minior_meteor' and r['kind'] == kind)
        p.update(source=record['file'], sha256=record['sha256'], sourceKind='review-correction', baseSource=prior['file'], baseSha256=prior['sha256'])
        for row in rows:
            if row['asset'] != target.relative_to(ROOT).as_posix():
                continue
            row.update(sha256=record['sha256'], source=record['file'], reviewDecision='corrected',
                       visualReview='brown-shell-palette-corrected-headless;native-runtime-pending')
            note = ' [2026-10-16 user: brown meteor shell, no silver/colored spots; GIF palette bytes only; 12 frames and timing preserved.]'
            if note not in row['reviewNote']:
                row['reviewNote'] += note
    for path, value in ((manifest_path, manifest), (provenance_path, provenance)):
        path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n', encoding='utf-8', newline='\n')
    with matrix_path.open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=fields, lineterminator='\n')
        writer.writeheader(); writer.writerows(rows)
    assert all(digest(p) == value for p, value in untouched.items())
    print('PASS: 3 meteor shiny GIFs, 36 frames, palette bytes only; all other assets unchanged')

if __name__ == '__main__':
    main()
