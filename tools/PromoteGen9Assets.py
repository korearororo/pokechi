"""Install the traced Gen9/Hisui corpus without changing earlier artwork."""
import csv
import hashlib
import json
import re
from pathlib import Path
from PromoteGen6Assets import copy_checked, write_checked

PROJECT=Path(__file__).resolve().parents[1]
RESEARCH=PROJECT/'research/gen5-9-sprites'
ASSETS=PROJECT/'assets'


def read_csv(path):
    with path.open(encoding='utf-8-sig',newline='') as stream:return list(csv.DictReader(stream))


def main():
    scope=[r for r in read_csv(RESEARCH/'gen9-scope.csv') if r['decision']=='include']
    prepared=json.loads((RESEARCH/'gen9-prepared-manifest.json').read_text(encoding='utf-8'))
    source={r['appKey']:r for r in prepared['entries']}
    by_key={r['app_key']:r for r in scope}
    assert set(source)==set(by_key) and len(scope)==139
    records=[];data=['key,number,name,type1,type2,rarity,sprite,region,theme']
    for row in scope:
        key=row['app_key'];name=row['korean_species_name']
        if row['korean_form_name']:name+=' ('+row['korean_form_name']+')'
        values=[key,row['number'],name,row['type1'],row['type2'],row['rarity'],key,row['region'],row['theme_key']]
        assert all(',' not in value for value in values)
        data.append(','.join(values))
        for kind,output in sorted(source[key]['outputs'].items()):
            target=ASSETS/'pokemon/gen9'/key/(kind+'.gif')
            copy_checked(PROJECT/output['file'],target,output['sha256'])
            records.append(dict(form=key,kind=kind,source=output['file'],target=target.relative_to(PROJECT).as_posix(),
                                sha256=output['sha256'],sourceKind=output['source']['method'],
                                limitation=output['source']['limitation']))
    previous_paths=[]
    text=(ASSETS/'pokemon-evolutions.js').read_text(encoding='utf-8')
    for base,stages in re.findall(r"\{ base: '([^']+)', evolutions: \[([^\]]*)\] \}",text):
        previous_paths.append([base]+re.findall(r"'([^']+)'",stages))
    for gen in (5,6,7,8):
        previous_paths.extend([[r[k] for k in ('base','stage1','stage2') if r[k]]
                               for r in read_csv(ASSETS/f'pokemon-gen{gen}-paths.csv')])
    def ancestors(key,trail=()):
        assert key not in trail
        if key not in by_key:
            prefixes={tuple(path[:path.index(key)+1]) for path in previous_paths if key in path}
            assert prefixes,('Unknown prior parent',key)
            return sorted(prefixes)
        parents=by_key[key]['evolution_from'] if key in by_key else ''
        if not parents:return [(key,)]
        return [path+(key,) for parent in parents.split('|') for path in ancestors(parent,trail+(key,))]
    paths=set()
    for row in scope:
        if row['evolution_to']:continue
        for chain in ancestors(row['app_key']):
            assert 1<=len(chain)<=3
            paths.add(chain)
    assert {key for path in paths for key in path if key in by_key}==set(by_key)
    write_checked(ASSETS/'pokemon-gen9-data.csv','\n'.join(data)+'\n')
    write_checked(ASSETS/'pokemon-gen9-paths.csv','base,stage1,stage2\n'+'\n'.join(','.join(list(p)+['']*(3-len(p))) for p in sorted(paths))+'\n')
    write_checked(ASSETS/'pokemon/gen9/provenance.json',json.dumps(records,ensure_ascii=False,indent=2)+'\n')
    write_checked(ASSETS/'pokemon/gen9/README.md',
        '# 9세대 자산\n\n139모습/834 GIF. 코라이돈·미라이돈은 사용자 결정으로 기본형태 각각 1개만 포함한다. '
        '원본·팔레트·저작자 크레딧과 재현 도구는 `research/gen5-9-sprites/GEN9_SUPPLEMENT.md`를 따른다. '
        '차 진위 모습의 원본 공유와 한계는 provenance와 연구 기록에 보존했다.\n')
    print('Promoted',len(scope),'appearances,',len(records),'GIFs,',len(paths),'evolution paths; earlier assets unchanged.')


if __name__=='__main__':main()
