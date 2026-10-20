"""Reproducible persistent Gen9 scope; artwork readiness is audited separately."""
import csv
import json
from collections import Counter, defaultdict
from PlanGen7Scope import verify_pinned_metadata
from PlanGen8Scope import ROOT, RESEARCH, META, TYPE_NAMES, read, digest

LABELS = {
 'tauros-paldea-combat-breed':'팔데아의 모습 · 컴뱃종',
 'tauros-paldea-blaze-breed':'팔데아의 모습 · 블레이즈종',
 'tauros-paldea-aqua-breed':'팔데아의 모습 · 워터종',
 'wooper-paldea':'팔데아의 모습', 'oinkologne-male':'수컷의 모습',
 'oinkologne-female':'암컷의 모습', 'maushold-family-of-four':'네 식구',
 'maushold-family-of-three':'세 식구', 'squawkabilly-green-plumage':'그린 페더',
 'squawkabilly-blue-plumage':'블루 페더', 'squawkabilly-yellow-plumage':'옐로 페더',
 'squawkabilly-white-plumage':'화이트 페더', 'palafin-zero':'나이브폼',
 'tatsugiri-curly':'젖힌 모습', 'tatsugiri-droopy':'늘어진 모습',
 'tatsugiri-stretchy':'뻗은 모습', 'dudunsparce-two-segment':'두 마디 폼',
 'dudunsparce-three-segment':'세 마디 폼', 'gimmighoul-chest':'상자폼',
 'gimmighoul-roaming':'도보폼', 'koraidon-apex-build':'완전형태',
 'koraidon-limited-build':'제한형태', 'koraidon-sprinting-build':'질주형태',
 'koraidon-swimming-build':'유영형태', 'koraidon-gliding-build':'활공형태',
 'miraidon-ultimate-mode':'컴플리트모드', 'miraidon-low-power-mode':'리미티드모드',
 'miraidon-drive-mode':'드라이브모드', 'miraidon-aquatic-mode':'플로트모드',
 'miraidon-glide-mode':'글라이드모드', 'terapagos':'노말폼',
}
REFERENCES = {
 'ride-forms':'https://www.pokemon.co.jp/ex/sv/ja/story/220803_04/',
 'ogerpon-masks':'https://www.pokemon.co.jp/ex/sv_dlc/ja/pokemon/230808_01/',
 'terapagos':'https://www.pokemon.co.jp/ex/sv_dlc/ja/pokemon/230808_02/',
 'bloodmoon':'https://www.pokemon.co.jp/ex/sv_dlc/ja/pokemon/231207_02/',
 'gimmighoul-roaming-evolution':'https://www.pokemonkorea.co.kr/sv/menu189?mode=view&number=2817',
}
BASE_ONLY_SPECIES = {1007:'koraidon-apex-build',1008:'miraidon-ultimate-mode'}

def existing():
 from PlanGen8Scope import existing_keys
 keys, canonical = existing_keys()
 for row in read(ROOT/'assets/pokemon-gen8-data.csv'):
  keys.add(row['key']); canonical.setdefault(int(row['number']), row['key'])
 return keys, canonical

def build():
 commit=verify_pinned_metadata()
 species={int(r['id']):r for r in read(META/'pokemon_species.csv')}
 names={int(r['pokemon_species_id']):r['name'] for r in read(META/'pokemon_species_names.csv') if r['local_language_id']=='3'}
 forms={int(r['id']):r for r in read(META/'pokemon_forms.csv')}
 labels={int(r['pokemon_form_id']):r['form_name'] for r in read(META/'pokemon_form_names.csv') if r['local_language_id']=='3'}
 types=defaultdict(list)
 for r in sorted(read(META/'pokemon_types.csv'),key=lambda r:int(r['slot'])):
  types[int(r['pokemon_id'])].append(TYPE_NAMES[int(r['type_id'])])
 candidates=[r for r in read(RESEARCH/'FORM_SCOPE.csv') if r['introduced_generation']=='9']
 keys,canonical=existing(); planned=[]
 for r in candidates:
  n=int(r['number']); identifier=r['identifier']; f=forms[int(r['form_id'])]; s=species[n]
  base_only_exclusion=n in BASE_ONLY_SPECIES and identifier!=BASE_ONLY_SPECIES[n]
  decision='exclude' if r['status']=='excluded-temporary' or base_only_exclusion else 'include'
  label=labels.get(int(r['form_id']), '') or LABELS.get(identifier,'')
  source='pinned-pokeapi-ko' if labels.get(int(r['form_id'])) else 'app-description-of-source-form' if label else 'none'
  t=types[int(f['pokemon_id'])]
  planned.append(dict(decision=decision,number=n,species_generation=int(s['generation_id']),introduced_generation=9,
   region='paldea',release_order=1,theme_key='scarlet-violet',source_identifier=identifier,
   pokemon_form_id=int(r['form_id']),pokemon_id=int(f['pokemon_id']),app_key=identifier.replace('-','_') if decision=='include' else '',
   korean_species_name=names[n],korean_form_name=label,form_label_source=source,type1=t[0],type2=t[1] if len(t)>1 else '',
   rarity='mythical' if s['is_mythical']=='1' else 'legendary' if n in (1007,1008,1024) else 'sub-legendary' if s['is_legendary']=='1' else 'normal',
   evolution_from='',evolution_to='',selection_rule='',color_rule='normal-and-shiny-independent' if decision=='include' else '',
   reason='User decision 2026-10-20: Koraidon/Miraidon base form only' if base_only_exclusion else 'Temporary battle transformation' if decision=='exclude' else 'Persistent visible appearance'))
 included=[r for r in planned if r['decision']=='include']; by_key={r['app_key']:r for r in included}
 assert len(by_key)==len(included) and not keys.intersection(by_key)
 default={r['number']:r['app_key'] for r in reversed(included)}
 children=defaultdict(list)
 for r in included:
  identifier=r['source_identifier']; p=species[r['number']]['evolves_from_species_id']
  if identifier=='ursaluna-bloodmoon': parent='' # special individual, not an Ursaring evolution
  elif identifier=='clodsire': parent='wooper_paldea'
  elif identifier=='sinistcha-unremarkable': parent='poltchageist_counterfeit'
  elif identifier=='sinistcha-masterpiece': parent='poltchageist_artisan'
  elif identifier=='gholdengo': parent='gimmighoul_chest|gimmighoul_roaming'
  else: parent=default.get(int(p),canonical.get(int(p),'')) if p else ''
  assert not p or parent or identifier=='ursaluna-bloodmoon',identifier
  r['evolution_from']=parent
  r['selection_rule']='evolution-or-egg' if parent else 'independent-form' if r['number'] in (901,1007,1008,1017) else 'egg'
  for key in parent.split('|') if parent else []:
   assert key in by_key or key in keys,(identifier,key)
   children[key].append(r['app_key'])
 for r in included: r['evolution_to']='|'.join(sorted(children[r['app_key']]))
 def visit(key,trail):
  assert key not in trail,('cycle',trail,key)
  if key in by_key:
   for p in by_key[key]['evolution_from'].split('|') if by_key[key]['evolution_from'] else []: visit(p,trail+[key])
 for key in by_key: visit(key,[])
 assert {r['number'] for r in included if r['number']>=906}==set(range(906,1026))
 assert all(r['korean_species_name'] for r in included)
 return commit,planned,children

def main():
 commit,planned,children=build();included=[r for r in planned if r['decision']=='include']
 target=RESEARCH/'gen9-scope.csv'
 with target.open('w',encoding='utf-8',newline='') as s:
  w=csv.DictWriter(s,fieldnames=list(planned[0]),lineterminator='\n');w.writeheader();w.writerows(planned)
 edges=[(p,c) for p in sorted(children) for c in sorted(children[p])]
 with (RESEARCH/'gen9-evolution-edges.csv').open('w',encoding='utf-8',newline='') as s:
  w=csv.writer(s,lineterminator='\n');w.writerow(['parent_key','child_key']);w.writerows(edges)
 report=dict(pokeapiCommit=commit,candidateRows=len(planned),includedForms=len(included),includedNationalSpecies=len({r['number'] for r in included}),
  newSpecies=120,excludedForms=len(planned)-len(included),sixCombinationRows=len(included)*6,evolutionEdges=len(edges),
  formLabels=dict(Counter(r['form_label_source'] for r in included)),officialReferences=REFERENCES,scopeSha256=digest(target),
  policy='Persistent appearance/gender/regional included; Koraidon/Miraidon base only by user decision; temporary battle changes excluded.',
  limitations=['Art readiness and visual acceptance are separate stages.', 'Korean descriptive labels are distinguished from pinned localized form labels.',
  'Bloodmoon Ursaluna is an independent special individual, not an Ursaring evolution.', 'Both Gimmighoul forms evolve to Gholdengo; tea authenticity lineages stay separate.'])
 (RESEARCH/'gen9-scope-summary.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
 print(json.dumps(report,ensure_ascii=False))

if __name__=='__main__': main()
