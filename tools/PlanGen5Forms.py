"""Map the approved persistent gen5 form scope to pinned source tracker paths."""
import csv
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / 'research' / 'gen5-9-sprites'
OVERRIDES = {
    'basculin-blue-striped': '0550/0001',
    'deerling-summer': '0585/0001', 'deerling-autumn': '0585/0002', 'deerling-winter': '0585/0003',
    'sawsbuck-summer': '0586/0001', 'sawsbuck-autumn': '0586/0002', 'sawsbuck-winter': '0586/0003',
    'tornadus-therian': '0641/0001', 'thundurus-therian': '0642/0001', 'landorus-therian': '0645/0001',
    'kyurem-black': '0646/0001', 'kyurem-white': '0646/0002', 'keldeo-resolute': '0647/0001',
    'genesect-douse': '0649/0001', 'genesect-shock': '0649/0002', 'genesect-burn': '0649/0003', 'genesect-chill': '0649/0004',
}

def main():
    tracker = json.loads((ROOT / 'metadata' / 'sprite-tracker.json').read_text(encoding='utf-8'))
    source = json.loads((ROOT / 'metadata' / 'sprite-tracker-source.json').read_text(encoding='utf-8'))
    with (ROOT / 'FORM_SCOPE.csv').open(encoding='utf-8-sig', newline='') as file:
        scope = [r for r in csv.DictReader(file) if r['introduced_generation'] == '5' and r['status'] != 'excluded-temporary']
    entries = []
    for row in scope:
        number = int(row['number'])
        identifier = row['identifier']
        base = OVERRIDES.get(identifier, str(number).zfill(4))
        female = identifier in ('unfezant-female', 'frillish-female', 'jellicent-female')
        normal = base + '/0000/0000/0002' if female else base
        shiny = base + '/0000/0001/0002' if female else base + ('/0000/0001' if '/' not in base else '/0001')
        variants = {}
        for variant, path in [('normal', normal), ('shiny', shiny)]:
            node = tracker[path.split('/')[0]]
            for part in path.split('/')[1:]:
                node = node['subgroups'][part]
            animations = node.get('sprite_files', {})
            variants[variant] = {'sourcePath': path, 'idleListed': 'Idle' in animations,
                                 'walkListed': 'Walk' in animations, 'trackerCompletion': node['sprite_complete'],
                                 'credits': node['sprite_credit'], 'verifiedLocal': False}
        entries.append({'number': number, 'identifier': identifier, 'pokemonFormId': int(row['form_id']),
                        'variants': variants, 'visualReview': 'pending', 'productionReady': False})
    assert len(entries) == 176
    assert len({r['number'] for r in entries}) == 156
    assert len({r['identifier'] for r in entries}) == len(entries)
    missing = [{'identifier': r['identifier'], 'variant': v, 'animation': a}
               for r in entries for v, data in r['variants'].items()
               for a in ('idle', 'walk') if not data[a + 'Listed']]
    output = {'scope': 'Gen5-introduced persistent appearances: 156 species, 176 forms. Includes Unfezant female; excludes Darmanitan Zen and Meloetta Pirouette.',
              'source': source, 'forms': len(entries), 'sourceMissingAnimations': len(missing), 'missing': missing, 'entries': entries}
    (ROOT / 'gen5-form-plan.json').write_text(json.dumps(output, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Gen5:', len(entries), 'forms;', len(missing), 'normal/shiny animation entries absent in tracker')

if __name__ == '__main__':
    main()
