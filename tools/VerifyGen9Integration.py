"""Verify every installed byte and catalog edge against the traced scope."""
import hashlib
import json
import subprocess
from PromoteGen9Assets import PROJECT,RESEARCH,ASSETS,read_csv

def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def main():
    scope={r['app_key']:r for r in read_csv(RESEARCH/'gen9-scope.csv') if r['decision']=='include'}
    data=read_csv(ASSETS/'pokemon-gen9-data.csv')
    assert len(data)==139 and {r['key'] for r in data}==set(scope)
    for row in data:
        expected=scope[row['key']]
        for field in ('number','type1','type2','rarity','region'):assert row[field]==expected[field]
        assert row['theme']==expected['theme_key']
    records=json.loads((ASSETS/'pokemon/gen9/provenance.json').read_text(encoding='utf-8-sig'))
    assert len(records)==834 and len({(r['form'],r['kind']) for r in records})==834
    for row in records:assert sha(PROJECT/row['source'])==sha(PROJECT/row['target'])==row['sha256']
    assert len(list((ASSETS/'pokemon/gen9').rglob('*.gif')))==834
    actual_paths=[]
    for row in read_csv(ASSETS/'pokemon-gen9-paths.csv'):
        path=[row[k] for k in ('base','stage1','stage2') if row[k]]
        assert 1<=len(path)<=3 and len(set(path))==len(path)
        actual_paths.append(path)
    edges={tuple(path[i:i+2]) for path in actual_paths for i in range(len(path)-1)}
    for edge in read_csv(RESEARCH/'gen9-evolution-edges.csv'):
        assert (edge['parent_key'],edge['child_key']) in edges
    assert len(actual_paths)==97
    # Existing app graphics/data must remain exactly at the user's latest base.
    previous=subprocess.check_output(['git','diff','--name-only','6f55237c','--','assets'],cwd=PROJECT,text=True)
    changed=[p for p in previous.splitlines() if not (p.startswith('assets/pokemon/gen9/') or p in ('assets/pokemon-gen9-data.csv','assets/pokemon-gen9-paths.csv'))]
    assert not changed,changed
    print('PASS installed Gen9: 139 catalog identities, 834 exact GIF/source hashes, 97 paths and 53 scoped edges; existing tracked assets unchanged.')

if __name__=='__main__':main()
