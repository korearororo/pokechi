"""Map persistent Gen 6 appearances to pinned source entries, without promoting art."""
import csv
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / 'research' / 'gen5-9-sprites'


def main():
    source = json.loads((ROOT / 'metadata/sprite-tracker-source.json').read_text(encoding='utf-8'))
    raw = (ROOT / 'metadata/sprite-tracker.json').read_bytes()
    if hashlib.sha256(raw).hexdigest() != source['sha256']:
        raise ValueError('Pinned tracker hash mismatch')
    tracker = json.loads(raw)
    with (ROOT / 'FORM_SCOPE.csv').open(encoding='utf-8-sig', newline='') as file:
        scope = [r for r in csv.DictReader(file) if r['introduced_generation'] == '6']

    # Source names are not PokeAPI identifiers. Resolve these aliases explicitly.
    aliases = {'savanna': 'Savannah', 'poke-ball': 'Pokeball', 'phd': 'Ph_D'}
    defaults = {'', 'meadow', 'male', 'red', 'natural', 'shield', 'average', '50', 'confined'}
    entries = []
    excluded = []
    for row in scope:
        if row['status'] == 'excluded-temporary':
            excluded.append({'identifier': row['identifier'], 'reason': row['reason']})
            continue
        number, form = int(row['number']), row['form']
        base = str(number).zfill(4)
        node = tracker[base]
        issues = []
        if number in (664, 665):
            # PokeAPI labels the future Vivillon pattern; these have one visible sprite.
            issues.append('Pre-evolution pattern label: retain evolution mapping, do not invent a visible pattern.')
        elif form == 'female':
            base += '/0000/0000/0002'
        elif form not in defaults:
            wanted = aliases.get(form, form.replace('-', '_')).casefold()
            matches = [k for k, child in node['subgroups'].items() if child['name'].casefold() == wanted]
            if len(matches) != 1:
                raise ValueError('Ambiguous source form: ' + row['identifier'])
            base += '/' + matches[0]
        if form == 'female':
            shiny = str(number).zfill(4) + '/0000/0001/0002'
        else:
            shiny = base + ('/0000/0001' if '/' not in base else '/0001')
        variants = {}
        for color, path in [('normal', base), ('shiny', shiny)]:
            current = tracker[path.split('/')[0]]
            for part in path.split('/')[1:]:
                current = current['subgroups'][part]
            variants[color] = {'sourcePath': path, 'idleListed': 'Idle' in current['sprite_files'],
                               'walkListed': 'Walk' in current['sprite_files'],
                               'credits': current['sprite_credit'], 'verifiedLocal': False}
        if number == 25:
            issues.append('Costume appearance: verify normal and shiny references separately; missing art is not permission to recolor.')
        if number in (710, 711):
            issues.append('Persistent size variant: verify displayed size and matching evolution; do not normalize all sizes to one silhouette.')
        entries.append({'number': number, 'identifier': row['identifier'], 'pokemonFormId': int(row['form_id']),
                        'alreadyInApp': row['identifier'] == 'arceus-fairy', 'variants': variants,
                        'reviewNotes': issues, 'visualReview': 'pending', 'productionReady': False})
    if len({e['identifier'] for e in entries}) != len(entries):
        raise ValueError('Duplicate appearance')
    if {e['number'] for e in entries if e['number'] >= 650} != set(range(650, 722)):
        raise ValueError('Missing Gen6 base species')
    missing = [{'identifier': e['identifier'], 'variant': color, 'animation': animation}
               for e in entries if not e['alreadyInApp'] for color, variant in e['variants'].items()
               for animation in ('idle', 'walk') if not variant[animation + 'Listed']]
    payload = {'source': source, 'scope': 'Persistent appearances introduced in Gen6; battle-only forms excluded.',
               'forms': len(entries), 'newAppearances': sum(not e['alreadyInApp'] for e in entries),
               'sourceMissingAnimations': len(missing), 'excludedTemporary': excluded,
               'missing': missing, 'entries': entries,
               'note': 'Source inventory, not art approval or catalog integration. Fairy Arceus is already shipped; do not add it twice.'}
    (ROOT / 'gen6-form-plan.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Gen6 scope:', payload['forms'], 'appearances;', payload['newAppearances'], 'new;',
          len(excluded), 'temporary excluded;', len(missing), 'source animation entries missing')


if __name__ == '__main__':
    main()
