"""Check Gen9 policy against independent pinned identity/parent metadata."""
import json
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'tools'))
from PlanGen9Scope import build, existing, RESEARCH, META, read, digest

_,plan,children=build()
inc=[r for r in plan if r['decision']=='include']; by={r['app_key']:r for r in inc}
assert len(plan)==199 and len(inc)==147 and len(by)==147
assert len({r['number'] for r in inc})==123
assert {r['number'] for r in inc if r['number']>=906}==set(range(906,1026))
assert len([r for r in plan if r['decision']=='exclude'])==52
assert not existing()[0].intersection(by)
assert len(by)==len({(r['pokemon_form_id'],r['source_identifier']) for r in inc})
source=[r for r in read(RESEARCH/'FORM_SCOPE.csv') if r['introduced_generation']=='9']
assert {r['source_identifier'] for r in plan}=={r['identifier'] for r in source}
forms={int(r['id']):r for r in read(META/'pokemon_forms.csv')}
for r in plan:
 assert r['pokemon_id']==int(forms[r['pokemon_form_id']]['pokemon_id'])
 if r['decision']=='include':
  assert r['korean_species_name'] and r['type1']
  assert r['color_rule']=='normal-and-shiny-independent'
 else: assert not r['app_key'] and not r['evolution_from']
for key in ['palafin_hero','terapagos_terastal','terapagos_stellar']:
 assert key not in by
for n,count in [(128,3),(194,1),(901,1),(916,2),(925,2),(931,4),(978,3),(982,2),(999,2),(1007,5),(1008,5),(1012,2),(1013,2),(1017,4),(1024,1)]:
 assert len([r for r in inc if r['number']==n])==count,n
expected={'clodsire':'wooper_paldea','annihilape':'primeape','farigiraf':'girafarig',
 'kingambit':'bisharp','archaludon':'duraludon','dipplin':'applin','hydrapple':'dipplin',
 'oinkologne_male':'lechonk','oinkologne_female':'lechonk',
 'maushold_family_of_three':'tandemaus','maushold_family_of_four':'tandemaus',
 'dudunsparce_two_segment':'dunsparce','dudunsparce_three_segment':'dunsparce',
 'sinistcha_masterpiece':'poltchageist_artisan','sinistcha_unremarkable':'poltchageist_counterfeit',
 'gholdengo':'gimmighoul_chest|gimmighoul_roaming','ursaluna_bloodmoon':''}
for child,parent in expected.items(): assert by[child]['evolution_from']==parent,(child,parent)
assert sum(len(v) for v in children.values())==53
for a,b,c in [('sprigatito','floragato','meowscarada'),('fuecoco','crocalor','skeledirge'),('quaxly','quaxwell','quaquaval')]:
 assert by[b]['evolution_from']==a and by[c]['evolution_from']==b
summary=json.loads((RESEARCH/'gen9-scope-summary.json').read_text(encoding='utf-8'))
assert summary['scopeSha256']==digest(RESEARCH/'gen9-scope.csv')
assert summary['sixCombinationRows']==882
print('Gen9 scope: 199 candidates,147 appearances,123 species,120 new species,52 exclusions,53 edges; passed')
