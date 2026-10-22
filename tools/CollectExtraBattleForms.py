"""Collect only the 25 user-selected non-Mega/non-Gmax transformations."""
import concurrent.futures
import json
from collections import Counter
from pathlib import Path

from AuditBattleFormCandidates import ROOT, META, rows, collect, digest
from AuditSpriteSheets import inspect

OUT = ROOT / 'research/extra-battle-forms-20261022'
AUDIT = ROOT / 'research/battle-form-audit-20261022'
PMD_PATHS = {
    'castform-sunny': '0351/0001', 'castform-rainy': '0351/0002', 'castform-snowy': '0351/0003',
    'cherrim-sunshine': '0421/0001', 'darmanitan-zen': '0555/0001',
    'meloetta-pirouette': '0648/0001', 'aegislash-blade': '0681/0001',
    'xerneas-active': '0716', 'greninja-ash': '0658/0001', 'zygarde-complete': '0718/0002',
    'wishiwashi-school': '0746/0001', 'mimikyu-busted': '0778/0001',
    'mimikyu-totem-busted': '0778/0001', 'necrozma-ultra': '0800/0003',
    'darmanitan-galar-zen': '0555/0003', 'cramorant-gulping': '0845/0001',
    'cramorant-gorging': '0845/0002', 'eiscue-noice': '0875/0001', 'morpeko-hangry': '0877/0001',
    'zacian-crowned': '0888/0001', 'zamazenta-crowned': '0889/0001', 'eternatus-eternamax': '0890/0001',
    'palafin-hero': '0964/0001', 'terapagos-terastal': '1024/0001', 'terapagos-stellar': '1024/0002',
}
FOLLOWER = {'greninja-ash': 'greninja/ash', 'darmanitan-galar-zen': 'darmanitan/galar_zen',
            'cramorant-gulping': 'cramorant/gulping', 'cramorant-gorging': 'cramorant/gorging',
            'eternatus-eternamax': 'eternatus/eternamax', 'terapagos-stellar': 'terapagos/stellar'}
FOLLOWER_REV = '7b4344c7ee867c98c8fb9d6026791df4f8eaecf7'


def main():
    OUT.mkdir(parents=True, exist_ok=False)
    previous = json.loads((AUDIT / 'audit.json').read_text(encoding='utf-8'))
    revision = previous['source']['commit']
    tracker = json.loads((AUDIT / 'tracker.json').read_text(encoding='utf-8'))
    scope = [r for r in previous['missing_form_inventory'] if r['category'] in ('requested-three', 'other-transformation')]
    assert len(scope) == 25 and set(PMD_PATHS) == {r['identifier'] for r in scope}
    variants, jobs = [], []
    for appearance in scope:
        identifier = appearance['identifier']
        for color in ('normal', 'shiny'):
            path = PMD_PATHS[identifier]
            if color == 'shiny':
                path += '/0000/0001' if '/' not in path else '/0001'
            parts = path.split('/'); node = tracker.get(parts[0], {})
            for part in parts[1:]:
                node = node.get('subgroups', {}).get(part, {})
            folder = OUT / 'pmd' / identifier / color
            variants.append(dict(identifier=identifier, color=color, sourcePath=path, folder=folder.relative_to(ROOT).as_posix(),
                                 sourceName=node.get('name', ''), credit=node.get('sprite_credit', {}),
                                 listed={a: a in node.get('sprite_files', {}) for a in ('Idle', 'Walk')}))
            for filename in ('AnimData.xml', 'Idle-Anim.png', 'Walk-Anim.png', 'credits.txt'):
                jobs.append((f'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/{revision}/sprite/{path}/{filename}', folder / filename))
        # No separate totem battle sprite in Showdown: share the Busted source as explicitly recorded.
        battle_id = 'mimikyu-busted' if identifier == 'mimikyu-totem-busted' else identifier
        for color in ('normal', 'shiny'):
            jobs.append((f'https://play.pokemonshowdown.com/sprites/{"ani-shiny" if color == "shiny" else "ani"}/{battle_id}.gif',
                         OUT / 'battle' / identifier / (color + '.gif')))
    for identifier, folder in FOLLOWER.items():
        for filename in ('overworld.png', 'overworld_normal.pal', 'overworld_shiny.pal'):
            relative = f'graphics/pokemon/{folder}/{filename}'
            jobs.append((f'https://raw.githubusercontent.com/rh-hideout/pokeemerald-expansion/{FOLLOWER_REV}/{relative}', OUT / 'follower' / relative))
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        downloads = list(pool.map(collect, jobs))
    for variant in variants:
        variant['animations'] = {a: inspect(ROOT / variant['folder'], a) for a in ('Idle', 'Walk')}
    payload = dict(scope=scope, pmdSource=previous['source'], followerRevision=FOLLOWER_REV, variants=variants, downloads=downloads,
                   note='Sources only; user requested 25 independent egg forms. No product/state modified. Totem Busted shares native Busted art with existing larger app rendering.')
    (OUT / 'sources.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Downloads:', Counter(r['status'] for r in downloads))
    for variant in variants:
        print(variant['identifier'], variant['color'], {a: (v['status'], v.get('frames'), v.get('distinctPosesPerDirection')) for a, v in variant['animations'].items()})


if __name__ == '__main__':
    main()
