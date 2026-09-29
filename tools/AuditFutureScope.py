"""Build a reviewable form inventory from pinned PokeAPI metadata.

This is a research inventory, not a ready-to-ship catalog. Gender variants and
nonvisual stat variants require explicit review before asset production.
"""
import csv
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / 'research' / 'gen5-9-sprites'
META = ROOT / 'metadata'

def rows(name):
    with (META / (name + '.csv')).open(encoding='utf-8', newline='') as file:
        return list(csv.DictReader(file))

def main():
    species = {int(r['id']): r for r in rows('pokemon_species')}
    pokemon = {int(r['id']): r for r in rows('pokemon')}
    versions = {int(r['id']): r for r in rows('version_groups')}
    forms = rows('pokemon_forms')
    result = []
    for form in forms:
        p = pokemon[int(form['pokemon_id'])]
        s = species[int(p['species_id'])]
        number = int(s['id'])
        generation = int(s['generation_id'])
        version = versions.get(int(form['introduced_in_version_group_id'] or 0))
        introduced = int(version['generation_id']) if version else generation
        if number > 1025 or introduced < 5 or introduced > 9:
            continue
        identifier = form['identifier']
        excluded = form['is_battle_only'] == '1' or form['is_mega'] == '1' or '-gmax' in identifier
        status = 'excluded-temporary' if excluded else 'candidate-persistent'
        reason = 'PokeAPI battle-only/mega or Gigantamax' if excluded else 'PokeAPI non-battle-only form; verify distinct visible appearance'
        if not excluded and any(token in identifier for token in ('power-construct', 'battle-bond', '-starter', '-own-tempo')):
            status = 'review-nonvisual'
            reason = 'Ability/stat variant may share an existing appearance'
        result.append(dict(number=number, species=s['identifier'], form_id=int(form['id']),
                           identifier=identifier, form=form['form_identifier'], introduced_generation=introduced,
                           species_generation=generation, gender='source-form', status=status, reason=reason))
    # Species metadata records visual gender differences not always represented
    # by distinct pokemon_forms rows. Inventory them separately, never silently
    # reuse male art for the female.
    for number, s in species.items():
        if not 494 <= number <= 1025 or s['has_gender_differences'] != '1':
            continue
        candidates = [r for r in result if r['number'] == number and r['status'] == 'candidate-persistent']
        if any('female' in r['form'] for r in candidates):
            continue
        for original in candidates:
            female = dict(original)
            female.update(identifier=original['identifier'] + '-female', gender='female',
                          status='review-gender', reason='Species has gender differences; confirm this form needs female art')
            result.append(female)
    result.sort(key=lambda r: (r['introduced_generation'], r['number'], r['form_id'], r['gender']))
    output = ROOT / 'FORM_SCOPE.csv'
    with output.open('w', encoding='utf-8-sig', newline='') as file:
        writer = csv.DictWriter(file, fieldnames=list(result[0]))
        writer.writeheader()
        writer.writerows(result)
    counts = {str(g): {status: sum(r['introduced_generation'] == g and r['status'] == status for r in result)
                      for status in sorted({r['status'] for r in result})} for g in range(5, 10)}
    (ROOT / 'form-scope-summary.json').write_text(json.dumps(counts, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(counts, indent=2))
    print('Research inventory only; form and gender review still required.')

if __name__ == '__main__':
    main()
