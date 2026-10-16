"""Carry dot's original verdicts/evidence into the corrected 942-case matrix."""

import csv
import hashlib
from collections import Counter
from pathlib import Path


PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites'
CURRENT = ROOT / 'gen7-app-review-matrix.csv'
ORIGINAL = ROOT / 'gen7-dot-review-original/research/gen5-9-sprites/gen7-app-review-matrix.csv'
MINIOR = {'minior_' + color for color in ('red', 'orange', 'yellow', 'green', 'blue', 'indigo', 'violet')}
PLANTS = {'bounsweet', 'steenee', 'tsareena'}
HOLD = {'sandshrew_alola', 'sandslash_alola', 'minior_meteor'}
IDENTITY = ('number', 'key', 'color', 'motion', 'direction')
REVIEW = ('visualReview', 'reviewer', 'reviewedAt', 'reviewNote')
DATE = '2026-10-16'


def rows(path):
    with path.open(encoding='utf-8', newline='') as stream:
        reader = csv.DictReader(stream)
        return reader.fieldnames, list(reader)


def status(row):
    key, color = row['key'], row['color']
    if key == 'oranguru':
        return 'maintain'
    if color == 'shiny' and key in PLANTS | MINIOR:
        return 'corrected'
    if key == 'marshadow':
        return 'corrected'
    if color == 'shiny' and key in HOLD:
        return 'hold'
    return 'outside-51'


def main():
    assert hashlib.sha256(ORIGINAL.read_bytes()).hexdigest() == \
        '7350a6c152006751d17155c7ccdd3aa156615b31dd36942efd51c791b6f2d993'
    fields, current = rows(CURRENT)
    dot_fields, original = rows(ORIGINAL)
    assert len(current) == len(original) == 942
    assert all(tuple(a[f] for f in IDENTITY) == tuple(b[f] for f in IDENTITY)
               for a, b in zip(current, original))
    merged = []
    decisions = Counter()
    for now, before in zip(current, original):
        decision = status(now)
        decisions[decision] += 1
        assert before['nativeWindowsReview'] == 'not-run'
        differences = {field for field in fields if now[field] != before[field]} - set(REVIEW)
        permitted = set()
        if now['key'].startswith('silvally_') and now['key'] != 'silvally_normal':
            permitted.add('type1')
        if decision == 'corrected':
            permitted.update(('sha256', 'source'))
            if now['key'] in MINIOR and now['direction'] == 'left':
                permitted.update(('asset', 'directionMethod'))
        assert differences <= permitted, (now['key'], now['color'], differences)
        result = dict(now)
        result.update({field: before[field] for field in dot_fields if field not in fields})
        result.update({field: before[field] for field in REVIEW})
        result['dotOriginalSha256'] = before['sha256']
        result['dotOriginalAsset'] = before['asset']
        result['dotOriginalSource'] = before['source']
        result['dotOriginalDirectionMethod'] = before['directionMethod']
        result['dotOriginalType1'] = before['type1']
        result['reviewDecision'] = decision
        result['reviewDecisionAt'] = DATE if decision != 'outside-51' else ''
        if decision == 'maintain':
            result['visualReview'] = 'accepted-source-consistent;native-runtime-pending'
            result['reviewNote'] += ' [User decision 2026-10-16: source-consistent missing leaf fan; retain GIF.]'
        elif decision == 'hold':
            result['visualReview'] = 'held-source-reference-conflict;native-runtime-pending'
            result['reviewNote'] += ' [User decision 2026-10-16: preserve existing GIF pending stronger form-specific evidence.]'
        elif decision == 'corrected':
            result['visualReview'] = 'corrected-headless;dot-rereview-and-native-runtime-pending'
            result['reviewNote'] += ' [2026-10-16 source-backed correction; original dot verdict and evidence archived separately.]'
        merged.append(result)
    assert decisions == Counter({'outside-51': 891, 'corrected': 36, 'hold': 9, 'maintain': 6})
    additions = [field for field in dot_fields if field not in fields]
    additions += ['dotOriginalSha256', 'dotOriginalAsset', 'dotOriginalSource',
                  'dotOriginalDirectionMethod', 'dotOriginalType1',
                  'reviewDecision', 'reviewDecisionAt']
    with CURRENT.open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=fields + additions, lineterminator='\n')
        writer.writeheader()
        writer.writerows(merged)
    print('Reconciled dot review: maintain 6, corrected 36, hold 9, outside 891')


if __name__ == '__main__':
    main()
