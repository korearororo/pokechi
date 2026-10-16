"""Preserve dot's unmodified review matrix and its referenced visual evidence."""

import hashlib
import zipfile
from pathlib import Path


PROJECT = Path(__file__).resolve().parents[1]
DOWNLOADS = Path.home() / 'Downloads'
OUT = PROJECT / 'research/gen5-9-sprites/gen7-dot-review-original'
PREFIX = 'pokechi-gen7-review/'
MATRIX = 'research/gen5-9-sprites/gen7-app-review-matrix.csv'
EXPECTED_MATRIX_SHA256 = '7350a6c152006751d17155c7ccdd3aa156615b31dd36942efd51c791b6f2d993'


def digest(data):
    return hashlib.sha256(data).hexdigest()


def main():
    files = {}
    archives = []
    for part in (1, 2, 3):
        path = DOWNLOADS / ('Pokechi-Gen7-review-part%d.zip' % part)
        archives.append({'file': path.name, 'sha256': digest(path.read_bytes())})
        with zipfile.ZipFile(path) as archive:
            for entry in archive.infolist():
                if entry.is_dir() or not entry.filename.startswith(PREFIX):
                    continue
                relative = entry.filename[len(PREFIX):]
                if relative != MATRIX and not relative.startswith('review-evidence/'):
                    continue
                content = archive.read(entry)
                if relative in files:
                    assert files[relative] == content, 'Conflicting review evidence: ' + relative
                files[relative] = content
    assert digest(files[MATRIX]) == EXPECTED_MATRIX_SHA256
    assert len([name for name in files if name.startswith('review-evidence/')]) == 362
    for name, content in files.items():
        target = OUT / name
        assert target.resolve().is_relative_to(OUT.resolve())
        target.parent.mkdir(parents=True, exist_ok=True)
        if target.exists():
            assert target.read_bytes() == content, 'Archived evidence changed: ' + name
        else:
            target.write_bytes(content)
    import json
    path = OUT / 'archive-manifest.json'
    manifest = {'sourceArchives': archives, 'originalMatrixSha256': EXPECTED_MATRIX_SHA256,
                'evidenceFiles': 362, 'note': 'Unmodified dot matrix and visual evidence; native Windows review was not run.'}
    content = (json.dumps(manifest, indent=2) + '\n').encode()
    if path.exists():
        assert path.read_bytes() == content
    else:
        path.write_bytes(content)
    print('Archived original dot matrix and 362 evidence files:', OUT)


if __name__ == '__main__':
    main()
