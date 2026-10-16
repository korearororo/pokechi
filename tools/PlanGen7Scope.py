"""Build the Gen7 appearance policy from pinned PokeAPI metadata.

This is a catalog scope, not an assertion that animation art exists.  Keys are
stable app identifiers; older species introduced with Alolan forms keep their
original National Dex number but use generation 7 for the form's dex filter.
"""

import csv
import hashlib
import json
from collections import Counter, defaultdict
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research' / 'gen5-9-sprites'
META = RESEARCH / 'metadata'
OUTPUT = RESEARCH / 'gen7-scope.csv'

# PokeAPI lists patterns on pre-evolutions without a distinct visible sprite.
# Mothim cloak labels and ability-only variants are similarly not separate art.
NONVISUAL = {'mothim-sandy', 'mothim-trash'}
SPECIAL_SINGLE_STAGE = {'zygarde-10', 'magearna-original', 'necrozma-dusk',
                        'necrozma-dawn'}
TOTEM_FORM_NAME = '주인 포켓몬'


def rows(path):
    with path.open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))


def verify_pinned_metadata():
    source = json.loads((META / 'sources.json').read_text(encoding='utf-8'))
    for entry in source['files']:
        file = META / entry['file']
        if hashlib.sha256(file.read_bytes()).hexdigest() != entry['sha256']:
            raise ValueError('Pinned metadata differs: ' + str(file))
    return source['pokeapiCommit']


def decide(row):
    identifier = row['identifier']
    if row['status'] == 'excluded-temporary':
        return 'exclude', 'Temporary battle transformation'
    if row['status'] == 'review-nonvisual' or identifier in NONVISUAL:
        return 'exclude', 'No separately visible persistent appearance'
    if identifier.startswith(('scatterbug-', 'spewpa-')):
        return 'exclude', 'Inherited Vivillon pattern is not visible before evolution'
    if identifier.startswith('minior-') and identifier.endswith('-meteor') and identifier != 'minior-red-meteor':
        return 'exclude', 'Meteor colors share one visible shell; keep one display key'
    return 'include', 'Persistent visible appearance'


def app_key(identifier):
    return 'minior_meteor' if identifier == 'minior-red-meteor' else identifier.replace('-', '_')


def evolution_parent(row, species_by_number):
    identifier = row['identifier']
    if ('-cap' in identifier or 'totem' in identifier or identifier in SPECIAL_SINGLE_STAGE or
            identifier.startswith('minior-') or identifier.startswith('oricorio-') or
            identifier == 'mimikyu-disguised'):
        return ''
    number = int(row['number'])
    if identifier.endswith('-alola'):
        parent_number = species_by_number[number]['evolves_from_species_id']
        if not parent_number:
            return ''
        parent = species_by_number[int(parent_number)]['identifier'].replace('-', '_')
        return parent + '_alola' if int(parent_number) in (19, 27, 37, 50, 52, 74, 75, 88) else parent
    parent_number = species_by_number[number]['evolves_from_species_id']
    if not parent_number:
        return ''
    parent = species_by_number[int(parent_number)]['identifier'].replace('-', '_')
    return parent


def main():
    commit = verify_pinned_metadata()
    scope = [row for row in rows(RESEARCH / 'FORM_SCOPE.csv') if row['introduced_generation'] == '7']
    species_by_number = {int(row['id']): row for row in rows(META / 'pokemon_species.csv')}
    species_names = {int(row['pokemon_species_id']): row['name'] for row in rows(META / 'pokemon_species_names.csv')
                     if row['local_language_id'] == '3'}
    form_names = {int(row['pokemon_form_id']): row['form_name'] for row in rows(META / 'pokemon_form_names.csv')
                  if row['local_language_id'] == '3'}
    planned = []
    for row in scope:
        number = int(row['number'])
        decision, reason = decide(row)
        form = form_names.get(int(row['form_id']), '')
        if 'totem' in row['identifier'] and decision == 'include':
            form = TOTEM_FORM_NAME if not form else form + ' · ' + TOTEM_FORM_NAME
        if not species_names.get(number):
            raise ValueError('Missing Korean species name: ' + str(number))
        parent = evolution_parent(row, species_by_number) if decision == 'include' else ''
        if decision != 'include':
            selection = ''
        elif ('totem' in row['identifier'] or '-cap' in row['identifier'] or
              row['identifier'] in SPECIAL_SINGLE_STAGE):
            selection = 'independent-form'
        else:
            selection = 'evolution-or-egg' if parent else 'egg'
        planned.append({
            'decision': decision, 'number': number, 'species_generation': int(row['species_generation']),
            'introduced_generation': 7, 'source_identifier': row['identifier'],
            'pokemon_form_id': int(row['form_id']), 'app_key': app_key(row['identifier']) if decision == 'include' else '',
            'korean_species_name': species_names[number], 'korean_form_name': form,
            'evolution_from': parent, 'evolution_to': '', 'selection_rule': selection,
            'color_rule': 'normal-and-shiny-independent' if decision == 'include' else '',
            'reason': reason,
        })
    included = [entry for entry in planned if entry['decision'] == 'include']
    by_key = {entry['app_key']: entry for entry in included}
    if len(by_key) != len(included):
        raise ValueError('Duplicate app key')
    children = defaultdict(list)
    for entry in included:
        if entry['evolution_from']:
            children[entry['evolution_from']].append(entry['app_key'])
    for entry in included:
        entry['evolution_to'] = '|'.join(children[entry['app_key']])
    if {entry['number'] for entry in included if entry['number'] >= 722} != set(range(722, 810)):
        raise ValueError('Gen7 base species missing')
    if any(not entry['korean_form_name'] and entry['source_identifier'].endswith('-alola') for entry in included):
        raise ValueError('Alolan form without Korean label')
    columns = list(planned[0])
    with OUTPUT.open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=columns, lineterminator='\n')
        writer.writeheader()
        writer.writerows(planned)
    counts = Counter(entry['decision'] for entry in planned)
    print(f'PokeAPI {commit}: {len(scope)} candidates, {len(included)} included forms / '
          f'{len({entry["number"] for entry in included})} National Dex species, '
          f'{counts["exclude"]} excluded; {OUTPUT.relative_to(ROOT)}')


if __name__ == '__main__':
    main()
