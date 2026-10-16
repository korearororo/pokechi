"""Prove rerunning the Gen7 verifier preserves dot's reviewed rows."""

import csv
import sys
import tempfile
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools'))
from VerifyGen7Integration import save_review_matrix


def main():
    fields = ['key', 'sha256', 'visualReview', 'reviewer', 'reviewedAt', 'reviewNote']
    pending = dict(zip(fields, ('rowlet', 'first-hash', 'pending-dot-cloud-pc', '', '', '')))
    with tempfile.TemporaryDirectory(prefix='pokechi-gen7-review-') as folder:
        path = Path(folder) / 'matrix.csv'
        assert not save_review_matrix(path, [pending])
        reviewed = dict(pending, visualReview='pass', reviewer='dot',
                        reviewedAt='2026-10-16', reviewNote='Actual cloud PC observation')
        with path.open('w', encoding='utf-8', newline='') as stream:
            writer = csv.DictWriter(stream, fieldnames=fields, lineterminator='\n')
            writer.writeheader()
            writer.writerow(reviewed)
        saved = path.read_bytes()
        assert save_review_matrix(path, [pending]) and path.read_bytes() == saved
        changed_source = dict(pending, sha256='different-hash')
        try:
            save_review_matrix(path, [changed_source])
        except AssertionError:
            pass
        else:
            raise AssertionError('Changed source did not stop a reviewed matrix verification')
        assert path.read_bytes() == saved
    print('PASS: reviewed Gen7 matrix preserved; changed source rejected without overwrite')


if __name__ == '__main__':
    main()
