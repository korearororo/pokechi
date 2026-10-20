"""Plan persistent Gen8/Galar and Hisui appearances; do not change app assets.

Pinned metadata supplies identity/type/names. Explicit policy overrides cover
Eternamax's incorrect battle flag, regional evolution parents and gender art.
"""
import csv
import hashlib
import json
import re
from collections import Counter, defaultdict
from pathlib import Path

from PlanGen7Scope import verify_pinned_metadata

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research/gen5-9-sprites'
META = RESEARCH / 'metadata'
TYPE_NAMES = ('', 'normal', 'fighting', 'flying', 'poison', 'ground', 'rock', 'bug',
              'ghost', 'steel', 'fire', 'water', 'grass', 'electric', 'psychic',
              'ice', 'dragon', 'dark', 'fairy')
DESCRIPTIVE_LABELS = {
    'sinistea-phony': '가짜 모습', 'sinistea-antique': '진짜 모습',
    'polteageist-phony': '가짜 모습', 'polteageist-antique': '진짜 모습',
    'eiscue-ice': '아이스페이스', 'morpeko-full-belly': '배부른 모양',
    'basculin-white-striped': '백색근', 'basculegion-male': '수컷의 모습',
    'basculegion-female': '암컷의 모습', 'enamorus-incarnate': '화신폼',
    'enamorus-therian': '영물폼', 'dialga-origin': '오리진폼',
    'palkia-origin': '오리진폼', 'zarude-dada': '아빠의 모습',
}
REGIONAL_EVOLUTION = {
    'obstagoon': 'linoone_galar', 'perrserker': 'meowth_galar',
    'cursola': 'corsola_galar', 'sirfetchd': 'farfetchd_galar',
    'mr-rime': 'mr_mime_galar', 'runerigus': 'yamask_galar',
    'basculegion-male': 'basculin_white_striped',
    'basculegion-female': 'basculin_white_striped',
    'sneasler': 'sneasel_hisui|sneasel_hisui_female', 'overqwil': 'qwilfish_hisui',
}
REFERENCES = {
    'hisui': 'https://legends.arceus.pokemon.com/en-us/pokemon/',
    'hisui-sneasel': 'https://zukan.pokemon.co.jp/detail/0215-1',
    'sweets': 'https://pokemonkorea.co.kr/sword_shield/menu16?mode=view&number=329',
    'darmanitan': 'https://www.pokemon.co.jp/ex/sword_shield/pokemon/191211_07.html',
    'eternamax': 'https://www.pokemon.com/us/news/eternamax-eternatus-debuts-in-pokemon-go-fest-2025-max-finale-event',
}


def read(path):
    with path.open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def existing_keys():
    text = (ROOT / 'assets/pokemon-data.js').read_text(encoding='utf-8')
    pairs = re.findall(r'^    ([A-Za-z0-9_]+):\s*\{\s*\n\s*id:\s*(\d+)', text, re.M)
    keys = {key for key, number in pairs}
    canonical = {}
    for key, number in pairs:
        canonical.setdefault(int(number), key)
    for generation in (5, 6, 7):
        for entry in read(ROOT / f'assets/pokemon-gen{generation}-data.csv'):
            keys.add(entry['key'])
            canonical.setdefault(int(entry['number']), entry['key'])
    return keys, canonical


def build():
    commit = verify_pinned_metadata()
    extra = json.loads((RESEARCH / 'gen8-additional-metadata-sources.json').read_text(encoding='utf-8'))
    assert extra['pokeapiCommit'] == commit
    for source in extra['files']:
        assert digest(RESEARCH / source['file']) == source['sha256'], source['file']
    species = {int(row['id']): row for row in read(META / 'pokemon_species.csv')}
    tracker_source = json.loads((META / 'sprite-tracker-source.json').read_text(encoding='utf-8'))
    assert digest(META / 'sprite-tracker.json') == tracker_source['sha256']
    tracker = json.loads((META / 'sprite-tracker.json').read_text(encoding='utf-8'))
    assert species[215]['has_gender_differences'] == '1'
    for color in ('0000', '0001'):
        assert tracker['0215']['subgroups']['0001']['subgroups'][color]['subgroups']['0002']['name'] == 'Female'
    species_ko = {int(row['pokemon_species_id']): row['name'] for row in read(META / 'pokemon_species_names.csv')
                  if row['local_language_id'] == '3'}
    forms = {int(row['id']): row for row in read(META / 'pokemon_forms.csv')}
    form_ko = {int(row['pokemon_form_id']): row['form_name'] for row in read(META / 'pokemon_form_names.csv')
               if row['local_language_id'] == '3'}
    versions = {int(row['id']): row for row in read(META / 'version_groups.csv')}
    types = defaultdict(list)
    for row in sorted(read(META / 'pokemon_types.csv'), key=lambda row: int(row['slot'])):
        types[int(row['pokemon_id'])].append(TYPE_NAMES[int(row['type_id'])])
    items = {row['id']: row['identifier'] for row in read(META / 'items.csv')}
    item_ko = {items[row['item_id']]: row['name'] for row in read(META / 'item_names.csv')
               if row['local_language_id'] == '3'}
    source_rows = [row for row in read(RESEARCH / 'FORM_SCOPE.csv') if row['introduced_generation'] == '8']
    # The older survey only expands gender art for species >=494. Hisuian
    # Sneasel retains species #215, so its visibly shorter female feather needs
    # an explicit entry. The pinned artist tracker separately catalogs it.
    female = dict(next(row for row in source_rows if row['identifier'] == 'sneasel-hisui'))
    female.update(identifier='sneasel-hisui-female', gender='female')
    source_rows.append(female)
    previous, canonical = existing_keys()
    cream_names = {forms[number]['identifier'].split('alcremie-', 1)[1].split('-strawberry-sweet')[0]: value
                   for number, value in form_ko.items() if forms[number]['identifier'].startswith('alcremie-')
                   and forms[number]['identifier'].endswith('-strawberry-sweet')}
    planned = []
    for row in source_rows:
        identifier, number = row['identifier'], int(row['number'])
        form = forms[int(row['form_id'])]
        region = 'hisui' if versions[int(form['introduced_in_version_group_id'])]['identifier'] == 'legends-arceus' else 'galar'
        decision = 'exclude' if row['status'] == 'excluded-temporary' or identifier == 'eternatus-eternamax' else 'include'
        reason = ('Temporary battle transformation (explicit Eternamax override)' if identifier == 'eternatus-eternamax'
                  else 'Temporary battle transformation' if decision == 'exclude' else 'Persistent visible appearance')
        label = form_ko.get(int(row['form_id']), '')
        label_source = 'pinned-pokeapi-ko' if label else 'none'
        if identifier.startswith('alcremie-') and identifier != 'alcremie-gmax':
            sweet = None
            for item in item_ko:
                if identifier.endswith('-' + item) and item.endswith('-sweet'):
                    cream = identifier[len('alcremie-'):-len(item)-1]
                    sweet = item
                    break
            assert sweet and cream in cream_names, identifier
            label = cream_names[cream] + ' · ' + item_ko[sweet]
            label_source = 'pinned-pokeapi-ko-cream-and-item'
        elif '-galar' in identifier or '-hisui' in identifier:
            label = '가라르의 모습' if '-galar' in identifier else '히스이의 모습'
            if identifier.endswith('-female'):
                label += ' · 암컷'
            if identifier.endswith('-zen'):
                label += ' · 달마모드'
            label_source = 'regional-label-with-explicit-gender'
        elif not label and identifier in DESCRIPTIVE_LABELS:
            label = DESCRIPTIVE_LABELS[identifier]
            label_source = 'app-description-of-source-form'
        s = species[number]
        rarity = ('mythical' if s['is_mythical'] == '1' else 'legendary' if number in (888, 889, 890, 898)
                  else 'sub-legendary' if s['is_legendary'] == '1' else 'normal')
        type_names = types[int(form['pokemon_id'])]
        planned.append(dict(decision=decision, number=number, species_generation=int(s['generation_id']),
                            introduced_generation=8, region=region, release_order=1 if region == 'galar' else 2,
                            theme_key='sword-shield' if region == 'galar' else 'legends-arceus',
                            source_identifier=identifier, pokemon_form_id=int(row['form_id']), pokemon_id=int(form['pokemon_id']),
                            app_key=identifier.replace('-', '_') if decision == 'include' else '',
                            korean_species_name=species_ko[number], korean_form_name=label, form_label_source=label_source,
                            type1=type_names[0], type2=type_names[1] if len(type_names) > 1 else '', rarity=rarity,
                            evolution_from='', evolution_to='', selection_rule='',
                            color_rule='normal-and-shiny-independent' if decision == 'include' else '', reason=reason))
    included = [entry for entry in planned if entry['decision'] == 'include']
    by_key = {entry['app_key']: entry for entry in included}
    assert len(by_key) == len(included), 'Duplicate app key'
    assert not previous.intersection(by_key), 'Existing app key collision'
    base_by_number = {entry['number']: entry['app_key'] for entry in reversed(included)
                      if entry['number'] >= 810}
    region_by_number = {(entry['number'], entry['region']): entry['app_key'] for entry in reversed(included)
                        if '-galar' in entry['source_identifier'] or '-hisui' in entry['source_identifier']}
    for entry in included:
        identifier = entry['source_identifier']
        parent_number = species[entry['number']]['evolves_from_species_id']
        independent = identifier.startswith(('calyrex-', 'enamorus-', 'pikachu-world-cap', 'zarude-dada', 'dialga-origin', 'palkia-origin'))
        if independent:
            parent = ''
        elif identifier in REGIONAL_EVOLUTION:
            parent = REGIONAL_EVOLUTION[identifier]
        elif identifier.startswith(('sinistea-', 'polteageist-')):
            parent = identifier.replace('polteageist-', 'sinistea-').replace('-', '_') if identifier.startswith('polteageist-') else ''
        elif parent_number:
            number = int(parent_number)
            parent = region_by_number.get((number, entry['region']), base_by_number.get(number, canonical.get(number, '')))
            assert parent, identifier
        else:
            parent = ''
        entry['evolution_from'] = parent
        entry['selection_rule'] = 'evolution-or-egg' if parent else 'egg'
        if independent:
            entry['selection_rule'] = 'independent-form'
        for key in parent.split('|') if parent else []:
            assert key in by_key or key in previous, (identifier, 'unknown parent', key)
    children = defaultdict(list)
    for entry in included:
        for parent in entry['evolution_from'].split('|') if entry['evolution_from'] else []:
            children[parent].append(entry['app_key'])
    for entry in included:
        entry['evolution_to'] = '|'.join(sorted(children[entry['app_key']]))
    # Follow each parent edge: no regional self-loop or evolution cycle.
    def visit(key, trail):
        assert key not in trail, ('Evolution cycle', trail, key)
        if key not in by_key:
            return
        for parent in by_key[key]['evolution_from'].split('|') if by_key[key]['evolution_from'] else []:
            visit(parent, trail + [key])
    for key in by_key:
        visit(key, [])
    assert {entry['number'] for entry in included if entry['number'] >= 810} == set(range(810, 906)), 'Missing new species'
    assert len([entry for entry in included if entry['number'] == 869]) == 63
    assert all(entry['korean_species_name'] for entry in included)
    assert all(entry['korean_form_name'] for entry in included if entry['number'] < 810)
    planned.sort(key=lambda entry: (entry['release_order'], entry['number'], entry['source_identifier']))
    return commit, planned, children


def main():
    commit, planned, children = build()
    included = [entry for entry in planned if entry['decision'] == 'include']
    target = RESEARCH / 'gen8-scope.csv'
    with target.open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(planned[0]), lineterminator='\n')
        writer.writeheader(); writer.writerows(planned)
    edges = [(parent, child) for parent, keys in sorted(children.items()) for child in sorted(keys)]
    with (RESEARCH / 'gen8-evolution-edges.csv').open('w', encoding='utf-8', newline='') as stream:
        writer = csv.writer(stream, lineterminator='\n'); writer.writerow(['parent_key', 'child_key']); writer.writerows(edges)
    report = dict(pokeapiCommit=commit, candidateRows=len(planned), includedForms=len(included),
                  includedNationalSpecies=len({entry['number'] for entry in included}), newSpecies=96,
                  excludedForms=len(planned)-len(included), sixCombinationRows=len(included)*6,
                  regionCounts={region: dict(forms=sum(entry['region'] == region for entry in included),
                                            species=len({entry['number'] for entry in included if entry['region'] == region}))
                                for region in ('galar', 'hisui')}, evolutionEdges=len(edges),
                  formLabels=dict(Counter(entry['form_label_source'] for entry in included)),
                  officialReferences=REFERENCES, scopeSha256=digest(target),
                  scopePolicy='Persistent visible forms and gender differences; no temporary battle transformations; Galar then Hisui.',
                  notes=['Form labels marked app-description are Korean display descriptions, not a claim of official localized form terminology.',
                         '63 Alcremie cream/sweet identities remain distinct even when shiny body palettes coincide.',
                         'Sneasel Hisui female added explicitly from species gender flag and separately cataloged SpriteCollab female subgroup.',
                         'No art readiness, visual acceptance, runtime registration or new shiny availability claim.'])
    (RESEARCH / 'gen8-scope-summary.json').write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', encoding='utf-8',newline='\n')
    print(json.dumps({key: report[key] for key in ('candidateRows', 'includedForms', 'includedNationalSpecies', 'excludedForms', 'regionCounts', 'evolutionEdges')}, ensure_ascii=False))


if __name__ == '__main__':
    main()
