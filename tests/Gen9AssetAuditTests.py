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
    scope = {row['app_key'] for row in rows('gen9-scope.csv') if row['decision']=='include'}
    matrix = rows('gen9-asset-audit.csv')
    expected = {(key, color, motion, direction) for key in scope for color in ('normal','shiny')
                for motion, direction in [('idle','front'),('walk','right'),('walk','left')]}
    actual = {(row['app_key'],row['color'],row['motion'],row['direction']) for row in matrix}
    assert len(matrix)==len(actual)==882 and actual==expected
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
    summary = json.loads((ROOT/'gen9-asset-summary.json').read_text(encoding='utf-8'))
    assert Counter(row['availability'] for row in matrix)==summary['availability']
    assert summary['matrixSha256']==hashlib.sha256((ROOT/'gen9-asset-audit.csv').read_bytes()).hexdigest()
    gaps = rows('gen9-asset-gaps.csv')
    assert gaps==[row for row in matrix if row['availability']!='available-source']
    assert len(gaps)==245 and sum(row['availability']=='missing-source' for row in gaps)==237
    plan = json.loads((ROOT/'gen9-source-plan.json').read_text(encoding='utf-8'))
    assert len(plan['entries'])==294
    by_case={(row['app_key'],row['color'],row['direction']):row for row in matrix}
    for color in ('normal','shiny'):
        for key in ('tauros_paldea_combat_breed','tauros_paldea_blaze_breed','tauros_paldea_aqua_breed','wooper_paldea','ursaluna_bloodmoon'):
            assert by_case[key,color,'front']['status']=='structurally-valid'
        for key in ('poltchageist_artisan','sinistcha_masterpiece','koraidon_gliding_build'):
            assert by_case[key,color,'front']['status']=='form-source-unlisted'
    inventory = json.loads((ROOT/'gen9-source-files.json').read_text(encoding='utf-8'))
    assert len(inventory['files'])==880 and all(row['status']=='present' for row in inventory['files'])
    for row in inventory['files']:
        verify(row['file'],row['sha256'])
    references = json.loads((ROOT/'gen9-reference-inventory.json').read_text(encoding='utf-8'))
    assert len(references['entries'])==212
    for row in references['entries']:
        verify(row['file'],row['sha256'])
        assert row['frames']==len(row['durationsMs']) and row['frames']>0
        assert 'not walking' in row['role']
    print('PASS Gen9 asset audit:882 cases;637 source-available,237 missing,8 held;880 source files and212 base-form battle reference hashes;no visual approval.')


if __name__=='__main__': main()
