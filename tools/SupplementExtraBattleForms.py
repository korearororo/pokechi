"""Collect original indexed follower alternatives; do not invent missing palettes."""
import concurrent.futures
import json
from CollectExtraBattleForms import OUT, FOLLOWER_REV
from AuditBattleFormCandidates import collect

BASE = f'https://raw.githubusercontent.com/rh-hideout/pokeemerald-expansion/{FOLLOWER_REV}/'
FOLDERS = ('terapagos/terastal', 'cramorant/gulping', 'cramorant/gorging', 'eternatus/eternamax',
           'darmanitan/zen', 'aegislash/blade')


def main():
    jobs = []
    for folder in FOLDERS:
        for filename in ('overworld.png', 'overworld_normal.pal', 'overworld_shiny.pal', 'front.png', 'normal.pal', 'shiny.pal'):
            relative = f'graphics/pokemon/{folder}/{filename}'
            jobs.append((BASE + relative, OUT / 'alternatives' / relative))
    for filename in ('README.md', 'CREDITS.md', 'src/data/pokemon/species_info/gen_8_families.h', 'src/data/pokemon/species_info/gen_9_families.h'):
        jobs.append((BASE + filename, OUT / 'alternatives' / filename))
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        records = list(pool.map(collect, jobs))
    (OUT / 'alternative-sources.json').write_text(json.dumps(dict(revision=FOLLOWER_REV, files=records), ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    for row in records:
        print(row['status'], row['url'].split('/' + FOLLOWER_REV + '/')[-1])


if __name__ == '__main__':
    main()
