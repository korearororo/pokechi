"""Verify availability evidence; never turn structural checks into art approval."""
import csv
import hashlib
import json
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / 'research/gen5-9-sprites'


def rows(name):
    with (ROOT/name).open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))


def main():
    scope = {row['app_key'] for row in rows('gen8-scope.csv') if row['decision']=='include'}
    matrix = rows('gen8-asset-audit.csv')
    expected = {(key, color, motion, direction) for key in scope for color in ('normal','shiny')
                for motion, direction in [('idle','front'),('walk','right'),('walk','left')]}
    actual = {(row['app_key'],row['color'],row['motion'],row['direction']) for row in matrix}
    assert len(matrix)==len(actual)==1248 and actual==expected
    checked = {}
    def verify(file, expected_hash):
        if file not in checked:
            checked[file] = hashlib.sha256((ROOT/file).read_bytes()).hexdigest()
        assert expected_hash and checked[file]==expected_hash, file
    for row in matrix:
        assert row['visual_review']=='pending'
        if row['status']=='structurally-valid':
            verify(row['local_file'],row['sha256'])
            folder = Path(row['local_file']).parent
            verify((folder/'AnimData.xml').as_posix(),row['xml_sha256'])
            verify((folder/'credits.txt').as_posix(),row['credits_sha256'])
            assert int(row['frames'])==len(row['durations_ticks_60hz'].split('|'))
            assert all(int(value)>0 for value in row['durations_ticks_60hz'].split('|'))
            assert int(row['directions']) in (1,8) and int(row['palette_colors'])>0
            if row['availability']=='available-source':
                assert row['alpha_status']=='binary-transparent'
                assert row['motion']!='walk' or int(row['distinct_poses'])>1
        else:
            assert row['availability']=='missing-source' and not row['sha256']
        if row['legacy_candidate']:
            assert row['legacy_status']=='unverified-approximate-palette'
            verify(row['legacy_candidate'],row['legacy_sha256'])
        if row['battle_reference']:
            verify(row['battle_reference'],row['battle_sha256'])
    summary = json.loads((ROOT/'gen8-asset-summary.json').read_text(encoding='utf-8'))
    assert Counter(row['availability'] for row in matrix)==summary['availability']
    assert summary['matrixSha256']==hashlib.sha256((ROOT/'gen8-asset-audit.csv').read_bytes()).hexdigest()
    gaps = rows('gen8-asset-gaps.csv')
    assert gaps==[row for row in matrix if row['availability']!='available-source']
    assert len(gaps)==293 and sum(row['availability']=='missing-source' for row in gaps)==276
    plan = json.loads((ROOT/'gen8-source-plan.json').read_text(encoding='utf-8'))
    assert len(plan['entries'])==416
    by_case={(row['app_key'],row['color'],row['direction']):row for row in matrix}
    for color in ('normal','shiny'):
        assert by_case['basculin_white_striped',color,'front']['status']=='structurally-valid'
        assert by_case['sneasel_hisui_female',color,'front']['availability']=='missing-source'
        for key in ('sinistea_antique','polteageist_antique'):
            assert by_case[key,color,'front']['status']=='form-source-unlisted'
    inventory = json.loads((ROOT/'gen8-source-files.json').read_text(encoding='utf-8'))
    assert len(inventory['files'])==1296 and all(row['status']=='present' for row in inventory['files'])
    for row in inventory['files']:
        verify(row['file'],row['sha256'])
    references = json.loads((ROOT/'gen8-reference-inventory.json').read_text(encoding='utf-8'))
    assert len(references['entries'])==192
    for row in references['entries']:
        verify(row['file'],row['sha256'])
        assert row['frames']==len(row['durationsMs']) and row['frames']>0
        assert 'not walking' in row['role']
    print('PASS Gen8 asset audit: 1248 exact cases; 955 source-available, 276 missing, 17 held; 1296 source files and 192 battle reference hashes; no visual approvals.')


if __name__=='__main__':
    main()
