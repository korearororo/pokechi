"""Independent coverage/edge invariants for HAN-272; no app/window/user save."""
import csv
import hashlib
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from PlanGen8Scope import build, existing_keys


def main():
    commit, plan, children = build()
    included = {row['app_key']: row for row in plan if row['decision'] == 'include'}
    excluded = {row['source_identifier'] for row in plan if row['decision'] == 'exclude'}
    old, canonical = existing_keys()
    assert len(old) == 1006 and not old.intersection(included)
    assert len(included) == 208
    assert {row['number'] for row in included.values() if row['number'] >= 810} == set(range(810, 906))
    assert len({row['number'] for row in included.values()}) == 135
    assert len(excluded) == 42
    assert {'eternatus-eternamax', 'zacian-crowned', 'zamazenta-crowned',
            'darmanitan-galar-zen', 'eiscue-noice', 'morpeko-hangry',
            'cramorant-gulping', 'cramorant-gorging'}.issubset(excluded)
    assert not any('gmax' in key for key in included)
    assert len([row for row in included.values() if row['number'] == 869]) == 63
    assert len({row['korean_form_name'] for row in included.values() if row['number'] == 869}) == 63
    assert {row['region'] for row in included.values() if row['number'] >= 899} == {'hisui'}
    assert sum(row['region'] == 'hisui' for row in included.values()) == 29
    assert all(row['introduced_generation'] == 8 for row in included.values())
    parents = {
        'rapidash_galar': 'ponyta_galar', 'slowbro_galar': 'slowpoke_galar',
        'slowking_galar': 'slowpoke_galar', 'weezing_galar': 'koffing',
        'mr_mime_galar': 'mimeJr', 'mr_rime': 'mr_mime_galar',
        'obstagoon': 'linoone_galar', 'perrserker': 'meowth_galar',
        'cursola': 'corsola_galar', 'sirfetchd': 'farfetchd_galar',
        'runerigus': 'yamask_galar', 'wyrdeer': 'stantler', 'kleavor': 'scyther',
        'ursaluna': 'ursaring', 'basculegion_male': 'basculin_white_striped',
        'basculegion_female': 'basculin_white_striped',
        'sneasler': 'sneasel_hisui|sneasel_hisui_female', 'overqwil': 'qwilfish_hisui',
        'typhlosion_hisui': 'quilava', 'samurott_hisui': 'dewott',
        'decidueye_hisui': 'dartrix', 'goodra_hisui': 'sliggoo_hisui',
        'polteageist_phony': 'sinistea_phony', 'polteageist_antique': 'sinistea_antique',
        'toxtricity_amped': 'toxel', 'toxtricity_low_key': 'toxel',
        'urshifu_single_strike': 'kubfu', 'urshifu_rapid_strike': 'kubfu',
    }
    for key, expected in parents.items():
        assert included[key]['evolution_from'] == expected, (key, expected, included[key]['evolution_from'])
    for key in ('dialga_origin', 'palkia_origin', 'calyrex_ice', 'calyrex_shadow', 'enamorus_therian', 'pikachu_world_cap'):
        assert included[key]['selection_rule'] == 'independent-form' and included[key]['evolution_from'] == ''
    for key, types in {'meowth_galar': ('steel', ''), 'zoroark_hisui': ('normal', 'ghost'),
                       'lilligant_hisui': ('grass', 'fighting'), 'urshifu_rapid_strike': ('fighting', 'water')}.items():
        assert (included[key]['type1'], included[key]['type2']) == types
    # Every source Gen8 form must have a disposition; the only extra catalog
    # identity is an explicitly reviewed gender appearance, not a new species.
    with (ROOT / 'research/gen5-9-sprites/FORM_SCOPE.csv').open(encoding='utf-8-sig') as stream:
        source_ids = {row['identifier'] for row in csv.DictReader(stream) if row['introduced_generation'] == '8'}
    assert {row['source_identifier'] for row in plan} == source_ids | {'sneasel-hisui-female'}
    meta = ROOT / 'research/gen5-9-sprites/metadata'
    def rows(name):
        with (meta / (name + '.csv')).open(encoding='utf-8-sig') as stream:
            return list(csv.DictReader(stream))
    versions = {row['id']: row['generation_id'] for row in rows('version_groups')}
    pokemon = {row['id']: row['species_id'] for row in rows('pokemon')}
    species = {row['id']: row for row in rows('pokemon_species')}
    raw_ids = {row['identifier'] for row in rows('pokemon_forms')
               if versions.get(row['introduced_in_version_group_id'], species[pokemon[row['pokemon_id']]]['generation_id']) == '8'}
    assert source_ids == raw_ids, 'Old survey omits a raw Gen8 form'
    for row in included.values():
        assert row['korean_species_name'] and row['color_rule'] == 'normal-and-shiny-independent'
        for parent in row['evolution_from'].split('|') if row['evolution_from'] else []:
            assert parent in old or parent in included
            assert row['app_key'] in children[parent]
    scope = ROOT / 'research/gen5-9-sprites/gen8-scope.csv'
    report = json.loads((scope.parent / 'gen8-scope-summary.json').read_text(encoding='utf-8'))
    assert report['scopeSha256'] == hashlib.sha256(scope.read_bytes()).hexdigest()
    with scope.open(encoding='utf-8') as stream:
        written = list(csv.DictReader(stream))
    assert len(written) == len(plan) and report['sixCombinationRows'] == 1248
    print('PASS Gen8/Hisui scope: 96 new species; 208 appearances/135 species; 42 exclusions; 63 Alcremie; 28 named parent edges; types, all candidates, stable keys, region and output hash. No app assets changed.')


if __name__ == '__main__':
    main()
