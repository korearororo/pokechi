"""Update only Marshadow's six review rows after calm-state hair correction."""

import csv
import hashlib
from pathlib import Path


PROJECT = Path(__file__).resolve().parents[1]
MATRIX = PROJECT / 'research/gen5-9-sprites/gen7-app-review-matrix.csv'
BEFORE = PROJECT / 'research/gen5-9-sprites/marshadow-calm-review/before'
AFTER = PROJECT / 'assets/pokemon/gen7/marshadow'
KINDS = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    with MATRIX.open(encoding='utf-8', newline='') as stream:
        reader = csv.DictReader(stream)
        fields, rows = reader.fieldnames, list(reader)
    assert len(rows) == 942
    assert not any('preCalmSha256' in row for row in rows), 'Calm review already merged'
    before = {kind: digest(BEFORE / (kind + '.gif')) for kind in KINDS}
    after = {kind: digest(AFTER / (kind + '.gif')) for kind in KINDS}
    assert all(before[kind] != after[kind] for kind in KINDS)
    updated = 0
    for row in rows:
        row['preCalmSha256'] = ''
        row['calmReviewAt'] = ''
        row['calmReviewEvidence'] = ''
        if row['key'] != 'marshadow':
            continue
        kind = row['color'] + ('_idle' if row['motion'] == 'idle' else '_walk')
        assert row['sha256'] == before[kind]
        assert row['reviewDecision'] == 'corrected' and row['nativeWindowsReview'] == 'not-run'
        row['preCalmSha256'] = row['sha256']
        row['sha256'] = after[kind]
        row['calmReviewAt'] = '2026-10-16'
        row['calmReviewEvidence'] = 'research/gen5-9-sprites/marshadow-calm-review/before-after.png'
        row['visualReview'] = 'calm-palette-corrected-headless;dot-rereview-and-native-runtime-pending'
        row['reviewNote'] += ' [2026-10-16: green/purple hair belonged to an unverified state; calm-state source palettes restored without pose/timing edits. See calm-review sources and comparison.]'
        updated += 1
    assert updated == 6
    with MATRIX.open('w', encoding='utf-8', newline='\n') as stream:
        writer = csv.DictWriter(stream, fieldnames=fields +
                                ['preCalmSha256', 'calmReviewAt', 'calmReviewEvidence'],
                                lineterminator='\n')
        writer.writeheader()
        writer.writerows(rows)
    print('Reconciled six Marshadow review rows; earlier dot verdict/hash/evidence retained')


if __name__ == '__main__':
    main()
