"""Verify collected research evidence without opening UI or changing product assets."""
import hashlib
import json
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from AuditSpriteSheets import inspect

folder = ROOT / (sys.argv[1] if len(sys.argv) > 1 else 'research/battle-form-audit-20261022')
payload = json.loads((folder / 'audit.json').read_text(encoding='utf-8'))
checks = 0


def check(value, message):
    global checks
    checks += 1
    if not value:
        raise AssertionError(message)


check(hashlib.sha256((folder / 'tracker.json').read_bytes()).hexdigest() == payload['source']['sha256'], 'Tracker hash')
for relative, expected in payload['inputs'].items():
    check(hashlib.sha256((ROOT / relative).read_bytes()).hexdigest() == expected, 'Input changed: ' + relative)
check(len(payload['variants']) == 6 and len(payload['cases']) == 18, '3 forms x 2 colors x 3 directions')
check(len({(r['identifier'], r['color'], r['motion'], r['direction']) for r in payload['cases']}) == 18, 'Duplicate/missing case')
for record in payload['variants']:
    for animation in ('Idle', 'Walk'):
        check(inspect(ROOT / record['folder'], animation) == record[animation], 'Source inspection changed')
for record in payload['downloads']:
    if record['status'] == 'downloaded':
        file = Path(record['file'])
        check(file.is_relative_to(folder), 'Evidence outside output')
        check(hashlib.sha256(file.read_bytes()).hexdigest() == record['sha256'], 'Downloaded hash')
check(dict(Counter(r['status'] for r in payload['cases'])) == payload['counts']['cases'], 'Case summary')
inventory = payload['missing_form_inventory']
check(len({r['identifier'] for r in inventory}) == len(inventory), 'Inventory duplicates')
check(all(r['app_registered'] is False for r in inventory), 'Inventory is not missing-only')
check(dict(Counter(r['category'] for r in inventory)) == payload['counts']['missing_by_category'], 'Inventory summary')
check({r['identifier'] for r in inventory if r['category'] == 'requested-three'} == {'zacian-crowned', 'zamazenta-crowned', 'eternatus-eternamax'}, 'Requested forms')
print(f'PASS {checks} research evidence checks; 18 requested cases; {len(inventory)} missing metadata entries. No UI/product/save/network changes.')
