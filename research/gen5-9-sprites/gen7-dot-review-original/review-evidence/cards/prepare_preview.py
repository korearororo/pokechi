from pathlib import Path
import csv, re, json, hashlib

ROOT=Path(__file__).parent
BROWSER=ROOT/'browser-review'
SRC=ROOT/'source'
OLD=Path('/workspace/shared/pokechi-asset-proof/full-preview/browser-review')
data=json.loads((OLD/'catalog.js').read_text().split('=',1)[1].strip().rstrip(';'))
rows=list(csv.DictReader((SRC/'assets/pokemon-gen7-data.csv').open()))
paths=[[v for v in row.values() if v] for row in csv.DictReader((SRC/'assets/pokemon-gen7-paths.csv').open())]
data['commit']='37986aa3a53aabbcd0c650ecc898086aa5dfe948'
data['species']=[]
for r in rows:
    s={'key':r['key'],'number':int(r['number']),'name':r['name'],'types':[r[k] for k in ['type1','type2'] if r[k]],'rarity':r['rarity'],'generation':7,'paths':[p for p in paths if r['key'] in p]}
    s['sprites']={c+'_'+motion:'../../../assets/pokemon/gen7/'+r['sprite']+'/'+c+'_'+motion+'.gif' for c in ['normal','shiny'] for motion in ['idle','walk']}
    for c in ['normal','shiny']:
        native=ROOT.parent.parent/'assets'/'pokemon'/'gen7'/r['sprite']/(c+'_walk_left.gif')
        if native.exists(): s['sprites'][c+'_walk_left']='../../../assets/pokemon/gen7/'+r['sprite']+'/'+c+'_walk_left.gif'
    data['species'].append(s)
source=(SRC/'Pokechi.cs').read_text(encoding='utf-8-sig')
data['palettes']={n:[a.lower(),b.lower()] for n,a,b in re.findall(r'\{ (\d+), new FramePalette\(0x([0-9A-F]+), 0x([0-9A-F]+)\)',source)}
data['formPalettes']={k:[a.lower(),b.lower()] for k,a,b in re.findall(r'\{ "([a-z_]+)", new FramePalette\(0x([0-9A-F]+), 0x([0-9A-F]+)\)',source)}
data['themes']=['assets/egg-center-v2.png']+[None]*6+['../../../assets/generation-themes/gen7-sun-moon.png']
(BROWSER/'catalog.js').write_text('window.POKECHI_CATALOG = '+json.dumps(data,ensure_ascii=False)+';',encoding='utf-8')
app=(OLD/'app.js').read_text()
app=app.replace('Pokechi 8ef714d','Pokechi source 37986aa (Gen7-only review; not native WinForms)')
app=app.replace('data.species.length !== 730','data.species.length !== 157').replace("'하나'];","'하나','칼로스','알로라'];")
app=app.replace("'snivy'","'rowlet'")
app=app.replace("state.view='growth';state.x=105;","state.view='growth';state.x=key.includes('totem')?101:105;")
app=app.replace("const path=egg?'assets/pokeball.gif':s.sprites[(state.shiny?'shiny':'normal')+'_'+(state.idle?'idle':'walk')];","const color=state.shiny?'shiny':'normal'; const nativeLeft=!state.idle&&state.direction<0&&s.sprites[color+'_walk_left']; const path=egg?'assets/pokeball.gif':nativeLeft||s.sprites[color+'_'+(state.idle?'idle':'walk')];")
app=app.replace('const size=egg?32:50','const size=egg?32:s.key.includes(\'totem\')?58:50')
app=app.replace('const flipped=!egg&&!state.idle&&','const flipped=!egg&&!state.idle&&!nativeLeft&&')
app=app.replace("!data.palettes[s.number]","!(data.formPalettes[s.key]||data.palettes[s.number])")
app=app.replace('let [body,accent]=data.palettes[s.number]','let [body,accent]=data.formPalettes[s.key]||data.palettes[s.number]')
app=app.replace('[150,249,250,382,383,384,483,484,487,643,644,646]','[150,249,250,382,383,384,483,484,487,643,644,646,716,717,718,791,792,800]')
app=app.replace("const name=egg?'알이 부화하는 중':(state.shiny?'★ ':'')+s.name;\n      $('pet-name').textContent=name;$('pet-name').classList.toggle('long',name.length>6);$('pet-name').classList.toggle('shiny',state.shiny&&!egg);", """const raw=egg?'알이 부화하는 중':s.name, [title,form]=splitName(raw), shiny=state.shiny&&!egg;
      $('pet-name').textContent=title;$('pet-form').textContent=form;$('pet-star').textContent=shiny?'★':'';
      $('pet-name').style.left=(shiny?32:19)+'px';$('pet-name').style.top=(form?9:11)+'px';$('pet-name').style.width=(shiny?91:104)+'px';
      $('pet-name').style.fontSize=fit(c,title,title.length>6?8:10.5,6,shiny?91:104)+'px';
      $('pet-form').style.fontSize=fit(c,form,7.5,5.5,104)+'px';
      $('pet-name').classList.toggle('shiny',shiny);$('pet-form').classList.toggle('shiny',shiny);""")
app=app.replace('function drawPet(){',"""function splitName(value){ const name=value.trim().replace(/^★ /,'');const i=name.lastIndexOf('(');return i>0&&name.endsWith(')')?[name.slice(0,i).trimEnd(),name.slice(i+1,-1)]:[name,'']; }
  function fit(c,value,preferred,min,width){for(let pt=preferred;pt>=min;pt-=.25){c.font='bold '+(pt*4/3)+'px "Noto Sans CJK KR"';if(c.measureText(value).width<=width)return pt*4/3;}return min*4/3;}
  function drawPet(){""")
app=app.replace("+' / 730'","+' / 157'")
app=app.replace("img.alt=s.name;el.append(img);","img.alt=s.name;const sz=s.key.includes('totem')?70:64;Object.assign(img.style,{width:sz+'px',height:sz+'px',left:(9+(70-sz)/2)+'px',top:(27+(70-sz)/2)+'px',objectFit:'contain'});el.append(img);")
app=app.replace("node('span','card-name',discovered?s.name:'미발견')","node('span','card-name',discovered?splitName(s.name)[0]:'미발견')")
app=app.replace("if(discovered){const badges=", "const parts=splitName(s.name);if(discovered&&parts[1]){el.classList.add('has-form');el.append(node('span','card-form',parts[1]));}\n    if(discovered){const badges=")
app=app.replace("else if(next>=196){state.x=196;","else if(next>=(s.key.includes('totem')?188:196)){state.x=s.key.includes('totem')?188:196;")
app=app.replace("state.x=196;state.direction=1;","state.x=byKey.get(state.key).key.includes('totem')?188:196;state.direction=1;")
app=app.replace("const [body,signature]=data.palettes[s.number]","const [body,signature]=data.formPalettes[s.key]||data.palettes[s.number]")
app=app.replace("const elapsed=state.elapsed-state.effectAt,cx=state.x+25,cy=109", "const elapsed=state.elapsed-state.effectAt,cx=state.x+(s.key.includes('totem')?29:25),cy=s.key.includes('totem')?113:109")
app=app.replace("['전체 도감','1세대 · 관동','2세대 · 성도','3세대 · 호연','4세대 · 신오','5세대 · 하나'].forEach((label,i)=>{", "['7세대 검수 전체','7세대 · 알로라'].forEach((label,j)=>{const i=j?7:0;")
app=app.replace('(186+i*34)', '(186+j*34)')
app=app.replace("  drawDex();reset();setInterval(tick,45);", "  window.PokechiCardEvidence={select,card,drawPet,splitName,fit,data,state,pause:()=>{clearInterval(window.previewTimer);state.motion='idle';state.idle=true;syncSprite();}};\n  drawDex();reset();window.previewTimer=setInterval(tick,45);")
(BROWSER/'app.js').write_text(app,encoding='utf-8')
html=(OLD/'index.html').read_text().replace('730모습','157모습').replace('Pokechi · 시각 검수','Pokechi · 7세대 카드 검수').replace('격리 데이터 · 브라우저 100% · Windows와 동일성 미확정','37986aa · 기존 Linux 검수기 갱신본 · 실제 WinForms 실행 아님')
html=html.replace('<div id="pet-name" class="pet-name"></div>','<div id="pet-star" class="pet-star"></div><div id="pet-name" class="pet-name"></div><div id="pet-form" class="pet-form"></div>')
html=html.replace('<option value="archive">Windows 자료의 5마리</option>','')
html=html[:html.index('  <footer')]+'  <footer class="notes"><p>고정 커밋 원본 GIF와 CSV를 사용한 격리 브라우저 검수입니다. Malgun Gothic/GDI+·Windows DPI·네이티브 창·ImageAnimator 검증을 대체하지 않습니다. 실제 상태 저장·로그인·입력 감지는 없습니다.</p></footer>\n</body></html>'
(BROWSER/'index.html').write_text(html,encoding='utf-8')
css=(OLD/'styles.css').read_text()+'''\n.pet-name{height:21px;line-height:21px}.pet-star{position:absolute;left:19px;top:10px;width:13px;height:17px;color:#ffdb5d;font:bold 10px var(--korean);line-height:17px}.pet-form{position:absolute;left:19px;top:26px;width:104px;height:12px;color:#aebcd3;font:bold 10px var(--korean);line-height:12px;overflow:hidden;white-space:nowrap;text-overflow:ellipsis}.pet-form.shiny{color:#ffdb5d}.pet.info-hidden .pet-form,.pet.info-hidden .pet-star{display:none}.card-name{line-height:22px}.card-form{position:absolute;left:88px;top:51px;width:158px;height:14px;line-height:14px;font:bold 10px var(--korean);overflow:hidden;white-space:nowrap;text-overflow:ellipsis}.has-form .card-name{top:32px}.has-form .card-types{top:66px}.has-form .card-state{top:92px}.card-state{line-height:14px}.shiny .card-form{color:#ffdb5d}.pet-stage{width:159px;height:16px;line-height:16px;overflow:hidden;white-space:nowrap;text-overflow:ellipsis}\n'''
(BROWSER/'styles.css').write_text(css,encoding='utf-8')
manifest={'commit':data['commit'],'base_preview_commit':'8ef714d61b781cc184f6b9df2c9fe97ea26d9283','source_files':{str(p.relative_to(SRC)):hashlib.sha256(p.read_bytes()).hexdigest() for p in SRC.rglob('*') if p.is_file()},'scope':'157 Gen7 forms; derived browser adapter only; no native WinForms verification','inherited_auxiliary_assets':'type icons and egg from existing approved local preview; not reverified against current commit'}
(ROOT/'adapter-manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print(len(data['species']), 'Gen7 species; native-left entries',sum(k.endswith('walk_left') for s in data['species'] for k in s['sprites']))
