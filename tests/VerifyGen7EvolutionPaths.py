"""Catch swapped evolution links and selection stages without opening the app."""

import copy
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from VerifyGen7Integration import rows, verify_evolution_paths


def rejected(scope, data, paths):
    try:
        verify_evolution_paths(scope, data, paths)
    except AssertionError:
        return True
    return False


def main():
    scope = [row for row in rows(ROOT / 'research/gen5-9-sprites/gen7-scope.csv')
             if row['decision'] == 'include']
    data = rows(ROOT / 'assets/pokemon-gen7-data.csv')
    paths = rows(ROOT / 'assets/pokemon-gen7-paths.csv')
    assert len(verify_evolution_paths(scope, data, paths)) == 63

    swapped = copy.deepcopy(paths)
    rattata = next(row for row in swapped if row['base'] == 'rattata_alola')
    sandshrew = next(row for row in swapped if row['base'] == 'sandshrew_alola')
    rattata['stage1'], sandshrew['stage1'] = sandshrew['stage1'], rattata['stage1']
    assert rejected(scope, data, swapped), 'Swapped but count-preserving evolution links passed'

    wrong_selection = copy.deepcopy(scope)
    rowlet = next(row for row in wrong_selection if row['app_key'] == 'rowlet')
    rowlet['selection_rule'] = 'evolution-or-egg'
    assert rejected(wrong_selection, data, paths), 'Wrong egg stage passed'
    print('PASS: 63 approved Gen7 evolution links and stages; swapped links and egg errors rejected')


if __name__ == '__main__':
    main()
