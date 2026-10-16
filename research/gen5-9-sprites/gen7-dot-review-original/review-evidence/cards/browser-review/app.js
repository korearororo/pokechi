/* Isolated visual adapter for Pokechi source 37986aa (Gen7-only review; not native WinForms). No account, network or persistence adapter. */
'use strict';
(() => {
  const data = window.POKECHI_CATALOG;
  const $ = id => document.getElementById(id);
  if (!data || data.species.length !== 157) { $('status').textContent = '카탈로그 오류 · 번들을 다시 확인하세요'; return; }
  const species = data.species, byKey = new Map(species.map(s => [s.key, s]));
  const names = ['', '관동', '성도', '호연', '신오', '하나','칼로스','알로라'];
  const typeNames = ['노말','격투','비행','독','땅','바위','벌레','고스트','강철','불꽃','물','풀','전기','에스퍼','얼음','드래곤','악','페어리'];
  const typeKeys = ['normal','fighting','flying','poison','ground','rock','bug','ghost','steel','fire','water','grass','electric','psychic','ice','dragon','dark','fairy'];
  const typeColors = ['#a1a9b0','#bf3f65','#8eaedd','#9b5db8','#d67547','#b8ab7d','#84ab2a','#5268a5','#6697a9','#e68147','#4a87c4','#58a455','#eac63d','#d76975','#73bfb7','#335fae','#5b5465','#d98dc5'];
  const state = {key:'rowlet', shiny:false, motion:'auto', direction:1, x:105, idle:false,
    elapsed:0, nextIdleAt:5500, walkAgainAt:0, effectAt:0, xp:0, total:500, view:'growth',
    auto:false, infoVisible:true, generation:0, discoveredOnly:false, fixture:'all',
    discovered:new Set(), shinyKeys:new Set(), previews:new Map(), filtered:[], missing:new Set()};
  const cache = new Map(); let seed=714, petDragging=false, dexDragging=false;
  function random(){seed=(1664525*seed+1013904223)>>>0;return seed/4294967296;}
  function image(path){
    if (!cache.has(path)) { const img=new Image(); img.onload=drawPet;
      img.onerror=()=>{state.missing.add(path);status();}; img.src=path; cache.set(path,img); }
    return cache.get(path);
  }
  function status(){
    const s=byKey.get(state.key);
    $('status').textContent=`${s.key} · ${state.shiny?'shiny':'normal'} · ${state.idle?'idle':'walk'} · x=${state.x} · ${state.direction<0?'←':'→'}${state.missing.size?' · 누락 '+state.missing.size:''}`;
  }
  function applyFixture(value){
    state.fixture=value; state.discovered=new Set(); state.shinyKeys=new Set();state.previews.clear();
    for(let i=0;i<species.length;i++){
      if(value==='all'||(value==='mixed'&&i%3===0))state.discovered.add(species[i].key);
      if(value==='all'||(value==='mixed'&&i%9===0))state.shinyKeys.add(species[i].key);
    }
    if(value==='archive'){
      state.discovered=new Set(['bulbasaur','pikachu','cyndaquil','treecko','piplup']);
      state.shinyKeys=new Set(['pikachu']);
    }
    state.discovered.add(value==='archive'?'bulbasaur':'rowlet');
    select(value==='archive'?'bulbasaur':'rowlet',false);
  }
  function select(key,shiny){
    if(!byKey.has(key))return;
    state.key=key;state.shiny=shiny;state.view='growth';state.x=key.includes('totem')?101:105;state.direction=1;
    state.idle=state.motion==='idle';state.nextIdleAt=state.elapsed+3500+Math.floor(random()*4000);
    state.effectAt=state.elapsed;state.xp=0;sparks=[];
    state.previews.set(key,shiny&&state.shinyKeys.has(key));
    $('species').value=key;$('color').value=shiny?'shiny':'normal';$('view-state').value='growth';$('xp').value=0;$('direction').value='1';
    syncSprite();drawPet();arrange();status();
  }
  function syncSprite(){
    const s=byKey.get(state.key), egg=state.view==='egg';
    const color=state.shiny?'shiny':'normal'; const nativeLeft=!state.idle&&state.direction<0&&s.sprites[color+'_walk_left']; const path=egg?'assets/pokeball.gif':nativeLeft||s.sprites[color+'_'+(state.idle?'idle':'walk')];
    const img=$('pet-sprite');if(img.dataset.path!==path){img.dataset.path=path;img.src=path;}
    img.onerror=()=>{state.missing.add(path);status();};
    const size=egg?32:s.key.includes('totem')?58:50;img.style.width=size+'px';img.style.height=size+'px';
    img.style.left=(egg?114:state.x)+'px';img.style.top=(egg?87:84)+'px';
    // Pokechi.cs: FlipWalkSpriteForDirection; Amoonguss's source faces left.
    const flipped=!egg&&!state.idle&&!nativeLeft&&((state.direction<0)!==(state.key==='amoonguss'));
    img.style.transform=flipped?'scaleX(-1)':'none';img.dataset.flipped=String(flipped);
    img.alt=egg?'검수용 알':s.name+(state.shiny?' 이로치':'')+(state.idle?' 대기':' 이동');
  }
  function polygon(c,pts,fill,stroke){c.beginPath();pts.forEach(([x,y],i)=>i?c.lineTo(x,y):c.moveTo(x,y));c.closePath();if(fill){c.fillStyle=fill;c.fill();}if(stroke){c.strokeStyle=stroke;c.lineWidth=1;c.stroke();}}
  function chamfer(x,y,w,h,cut){return [[x+cut,y],[x+w-1-cut,y],[x+w-1,y+cut],[x+w-1,y+h-1-cut],[x+w-1-cut,y+h-1],[x+cut,y+h-1],[x,y+h-1-cut],[x,y+cut]];}
  function path(c,pts){pts.forEach(([x,y],i)=>i?c.lineTo(x,y):c.moveTo(x,y));c.closePath();}
  function rgb(hex){return [0,2,4].map(i=>parseInt(hex.slice(i,i+2),16));}
  function mix(hex,amount,light=true){return '#'+rgb(hex).map(v=>Math.round(light?v+(255-v)*amount:v*(1-amount)).toString(16).padStart(2,'0')).join('');}
  function ring(c,outer,inner,colors,positions){const g=c.createLinearGradient(5,5,253,79);colors.forEach((col,i)=>g.addColorStop(positions[i],col));c.beginPath();path(c,outer);path(c,inner);c.fillStyle=g;c.fill('evenodd');}
  function diamond(c,x,y,color){polygon(c,[[x,y-2],[x+2,y],[x,y+2],[x-2,y]],color);}
  function rareFrame(c,s){
    if(s.rarity==='normal'||!(data.formPalettes[s.key]||data.palettes[s.number]))return false;
    let [body,accent]=data.formPalettes[s.key]||data.palettes[s.number];const special=s.number===144;
    const jewel=s.rarity==='mythical',faceted=!jewel&&[150,249,250,382,383,384,483,484,487,643,644,646,716,717,718,791,792,800].includes(s.number);
    const reward=s.number===493&&species.filter(t=>t.number===493).every(t=>state.discovered.has(t.key));
    let width=faceted?6:jewel?5:4,light=mix(body,.5),dark=mix(body,.55,false);
    if(reward)width=5;
    const outer=chamfer(5,5,248,74,6),inner=chamfer(5+width,5+width,248-width*2,74-width*2,reward?4:Math.max(2,6-width));
    const cols=special?['#edf8fb','#9eccdf','#43697d','#274252','#93c1d6','#e1f0f7']:
      reward?['#f2f3ed','#9baab2','#e8ede8','#637481','#dbdacf','#f1ede0']:
      faceted?[light,'#'+body,dark,'#'+accent,dark,light]:jewel?[light,'#'+body,dark,'#'+body,'#'+accent,light]:[light,'#'+body,dark,'#'+body,light,light];
    ring(c,outer,inner,cols,reward?[0,.17,.35,.58,.78,1]:[0,.18,.38,.59,.82,1]);
    polygon(c,outer,null,reward?'#f1f6f2':light);polygon(c,inner,null,reward?'#707b8b':dark);
    if(reward){
      const prism=c.createLinearGradient(5,5,253,5);['#9fcfdb4e','#e6c09346','#c9a6dd4c','#9bcba548','#e0a9ae4c','#afc0e34a'].forEach((col,i)=>prism.addColorStop([0,.18,.4,.61,.82,1][i],col));
      c.beginPath();path(c,outer);path(c,inner);c.fillStyle=prism;c.fill('evenodd');
      polygon(c,[[124,5],[134,5],[137,8],[129,13],[121,8]],'#bae8e4','#f3f1e3');
    }else{
      const first=special?'80d9e7':data.inlays[s.types[0]]||body,last=special?'8fa9cc':data.inlays[s.types.at(-1)]||first;
      const g=c.createLinearGradient(120,5,138,5);g.addColorStop(0,'#'+first);g.addColorStop(1,'#'+last);
      polygon(c,[[120,5],[138,5],[134,11],[124,11]],g,light);
    }
    if(jewel||special){diamond(c,14,14,'#'+accent);diamond(c,243,69,'#'+accent);}
    if(faceted){c.strokeStyle='#'+accent+'87';c.beginPath();c.moveTo(12,6);c.lineTo(7,12);c.moveTo(245,77);c.lineTo(250,71);c.stroke();}
    return true;
  }
  function splitName(value){ const name=value.trim().replace(/^★ /,'');const i=name.lastIndexOf('(');return i>0&&name.endsWith(')')?[name.slice(0,i).trimEnd(),name.slice(i+1,-1)]:[name,'']; }
  function fit(c,value,preferred,min,width){for(let pt=preferred;pt>=min;pt-=.25){c.font='bold '+(pt*4/3)+'px "Noto Sans CJK KR"';if(c.measureText(value).width<=width)return pt*4/3;}return min*4/3;}
  function drawPet(){
    const c=$('pet-paint').getContext('2d');c.clearRect(0,0,260,142);
    const s=byKey.get(state.key),egg=state.view==='egg';
    $('pet').classList.toggle('info-hidden',!state.infoVisible);
    if(state.infoVisible){
      const theme=image(data.themes[egg?0:s.generation]);
      if(theme.complete&&theme.naturalWidth){c.imageSmoothingEnabled=true;c.imageSmoothingQuality='high';c.drawImage(theme,5,5,248,74);}
      else {c.fillStyle='#121724';c.fillRect(5,5,248,74);}
      c.fillStyle='rgba(9,13,24,0.588235)';c.fillRect(5,5,248,74);
      if(egg||!rareFrame(c,s)){c.strokeStyle='#253142';c.strokeRect(5.5,5.5,247,73);c.strokeStyle='#8297ae';c.strokeRect(6.5,6.5,245,71);}
      const p=s.paths[0],stage=egg?0:p.indexOf(s.key)+1,canEvolve=egg||stage<p.length;
      const required=[500,1000,2000,0][stage];const ratio=state.view==='viewing'||!canEvolve?1:Math.min(1,state.xp/required);
      c.fillStyle='#080b13';c.fillRect(20,55,218,9);c.strokeStyle='#455069';c.strokeRect(20.5,55.5,218,9);
      const fill=Math.floor(214*ratio);if(fill>0){c.fillStyle='#ffef53';c.fillRect(22,57,fill,6);}
      const raw=egg?'알이 부화하는 중':s.name, [title,form]=splitName(raw), shiny=state.shiny&&!egg;
      $('pet-name').textContent=title;$('pet-form').textContent=form;$('pet-star').textContent=shiny?'★':'';
      $('pet-name').style.left=(shiny?32:19)+'px';$('pet-name').style.top=(form?9:11)+'px';$('pet-name').style.width=(shiny?91:104)+'px';
      $('pet-name').style.fontSize=fit(c,title,title.length>6?8:10.5,6,shiny?91:104)+'px';
      $('pet-form').style.fontSize=fit(c,form,7.5,5.5,104)+'px';
      $('pet-name').classList.toggle('shiny',shiny);$('pet-form').classList.toggle('shiny',shiny);
      $('pet-stage').textContent=(egg?'알':'성장 '+stage+'단계')+' · 누적 '+state.total.toLocaleString('ko-KR');
      $('pet-progress').textContent=state.view==='viewing'?'감상 중':!canEvolve?'성장 완료':state.xp+' / '+required;
      $('pet-auto').classList.toggle('on',state.auto);
    }
  }
  function drawDex(){
    const c=$('dex-paint').getContext('2d');c.clearRect(0,0,790,520);
    const fill=(color,x,y,w,h)=>{c.fillStyle=color;c.fillRect(x,y,w,h);};
    fill('#7a2c36',0,0,790,82);fill('#a94347',0,0,790,5);fill('#4b1f2a',0,70,790,12);
    fill('#6d2935',0,82,190,438);fill('#8d3540',7,82,5,438);fill('#341c29',185,82,5,438);
    c.strokeStyle='#d46b68';c.lineWidth=2;c.strokeRect(1,1,787,517);fill('#cc7b70',1,80,788,3);
    const ellipse=(color,x,y,w,h)=>{c.beginPath();c.ellipse(x+w/2,y+h/2,w/2,h/2,0,0,Math.PI*2);c.fillStyle=color;c.fill();};
    ellipse('#e9ded3',18,13,52,52);ellipse('#257e9e',23,18,42,42);ellipse('#a6f0f8',30,22,16,16);
    ['#e45f5b','#eac46c','#7bb884'].forEach((col,i)=>{ellipse('#3b1923',75+i*16,17,12,12);ellipse(col,77+i*16,19,8,8);});
    for(let i=0;i<4;i++)fill('#3f1d28',637+i*13,27,6,19);
    fill('#122b32',18,103,153,66);c.strokeStyle='#d49783';c.strokeRect(18,103,153,66);c.strokeStyle='#284954';c.strokeRect(22,107,145,58);
    fill('#4e8e83',29,156,82,3);fill('#92c5a5',111,156,17,3);fill('#b26969',19,399,150,2);
    fill('#261e2a',29,453,14,44);fill('#261e2a',14,468,44,14);fill('#7790a6',210,139,560,2);fill('#ffe35e',210,139,84,3);
  }
  function filters(){
    state.filtered=species.filter(s=>(state.generation===0||s.generation===state.generation)&&(!state.discoveredOnly||state.discovered.has(s.key)));
    $('grid').scrollTop=0;
    $('found-count').textContent='발견 '+String(state.discovered.size).padStart(3,'0')+' / 157';
    document.querySelectorAll('#regions button').forEach(b=>b.classList.toggle('selected',Number(b.dataset.generation)===state.generation));
    arrange();
  }
  function node(tag,cls,text){const n=document.createElement(tag);if(cls)n.className=cls;if(text!==undefined)n.textContent=text;return n;}
  function card(s,index){
    const discovered=state.discovered.has(s.key),hasShiny=discovered&&state.shinyKeys.has(s.key),shiny=hasShiny&&state.previews.get(s.key)===true;
    const el=node('div','pokemon-card'+(discovered?' discovered':'')+(shiny?' shiny':''));el.dataset.key=s.key;el.dataset.index=index;el.setAttribute('role','listitem');
    el.tabIndex=discovered?0:-1;el.setAttribute('aria-label','도감 번호 '+s.number+' '+(discovered?s.name:'미발견'));
    const theme=node('img','theme');theme.src=data.themes[s.generation];theme.alt='';el.append(theme,node('div','sprite-well'));
    if(discovered){const img=node('img','card-sprite pixel');img.src=s.sprites[(shiny?'shiny':'normal')+'_idle'];img.alt=s.name;const sz=s.key.includes('totem')?70:64;Object.assign(img.style,{width:sz+'px',height:sz+'px',left:(9+(70-sz)/2)+'px',top:(27+(70-sz)/2)+'px',objectFit:'contain'});el.append(img);}
    else el.append(node('span','unknown','?'));
    el.append(node('span','card-number','No.'+String(s.number).padStart(3,'0')+' · '+names[s.generation]),node('span','card-name',discovered?splitName(s.name)[0]:'미발견'));
    const parts=splitName(s.name);if(discovered&&parts[1]){el.classList.add('has-form');el.append(node('span','card-form',parts[1]));}
    if(discovered){const badges=node('div','card-types');for(const type of s.types){const i=typeKeys.indexOf(type),badge=node('span','badge'),orb=node('span','orb');orb.style.setProperty('--type',typeColors[i]);const icon=node('img');icon.src='assets/type-icons/'+type+'.png';icon.alt='';orb.append(icon);badge.append(orb,document.createTextNode(typeNames[i]));badges.append(badge);}el.append(badges);}
    el.append(node('span','card-state',hasShiny?(shiny?'이로치 모습':'일반 모습'):discovered?'등록 완료':'미등록'));
    const pick=()=>{if(discovered)select(s.key,shiny);};el.onclick=pick;el.onkeydown=e=>{if(e.key==='Enter'||e.key===' '){e.preventDefault();pick();}};
    if(hasShiny){const b=node('button','shiny-toggle'+(shiny?' active':''),'★');b.setAttribute('aria-label',s.name+' 이로치 모습 전환');b.onclick=e=>{e.stopPropagation();state.previews.set(s.key,!shiny);arrange(s.key);};el.append(b);}
    return el;
  }
  function arrange(focusKey){
    const grid=$('grid'),content=$('grid-content'),count=state.filtered.length,scroll=grid.scrollTop;
    // PokedexGrid: Padding 10,8,8,14; cell stride 268x121, card 260x109.
    let cols=Math.max(1,Math.floor((grid.clientWidth-18)/268));
    content.style.height=(22+Math.ceil(count/cols)*121)+'px';
    cols=Math.max(1,Math.floor((grid.clientWidth-18)/268));
    content.style.height=(22+Math.ceil(count/cols)*121)+'px';
    const first=Math.max(0,Math.floor(scroll/121)-1),last=Math.min(Math.ceil(count/cols)-1,Math.floor((scroll+grid.clientHeight)/121)+1);
    const fragment=document.createDocumentFragment();
    for(let row=first;row<=last;row++){
      const y=12+row*121;if(y+109<=scroll||y>=scroll+grid.clientHeight)continue;
      for(let col=0;col<cols;col++){const i=row*cols+col;if(i>=count)break;const el=card(state.filtered[i],i);el.style.left=(14+col*268)+'px';el.style.top=y+'px';fragment.append(el);}
    }
    content.replaceChildren(fragment);
    if(focusKey)content.querySelector('[data-key="'+focusKey+'"] .shiny-toggle')?.focus({preventScroll:true});
    content.dataset.filteredCount=count;content.dataset.visibleCount=content.childElementCount;
  }
  function openDex(){ $('dex').hidden=false;filters(); }
  function drag(el,handle,isPet){
    let start=null;
    handle.addEventListener('pointerdown',e=>{if(e.button!==0||e.target.closest('button'))return;
      start={x:e.clientX,y:e.clientY,left:el.offsetLeft,top:el.offsetTop};handle.setPointerCapture(e.pointerId);if(isPet)petDragging=true;else dexDragging=true;});
    handle.addEventListener('pointermove',e=>{if(!start)return;const desk=$('desktop');
      el.style.left=Math.max(0,Math.min(desk.clientWidth-el.offsetWidth,start.left+e.clientX-start.x))+'px';
      el.style.top=Math.max(0,Math.min(desk.clientHeight-el.offsetHeight,start.top+e.clientY-start.y))+'px';});
    const stop=()=>{start=null;if(isPet)petDragging=false;else dexDragging=false;};handle.addEventListener('pointerup',stop);handle.addEventListener('lostpointercapture',stop);
  }
  function tick(){
    state.elapsed+=45;const s=byKey.get(state.key);
    if(state.view!=='egg'&&!petDragging&&!$('pet').hidden){
      if(state.motion==='auto'){
        if(state.idle&&state.elapsed>=state.walkAgainAt){state.idle=false;state.nextIdleAt=state.elapsed+4000+Math.floor(random()*4500);syncSprite();}
        else if(!state.idle&&state.elapsed>=state.nextIdleAt){state.idle=true;state.walkAgainAt=state.elapsed+1200+Math.floor(random()*1300);syncSprite();}
      }
      // ShinySparkles freezes walking for its 1400 ms lifespan, as in WalkStep.
      if(!state.idle&&!(state.shiny&&state.elapsed-state.effectAt<1400)){
        const next=state.x+state.direction;if(next<=14){state.x=14;state.direction=1;}else if(next>=(s.key.includes('totem')?188:196)){state.x=s.key.includes('totem')?188:196;state.direction=-1;}else state.x=next;
        $('direction').value=String(state.direction);syncSprite();
      }
    }
    particles(s);status();
  }
  let sparks=[];
  function sparkSet(){sparks=Array.from({length:18},(_,i)=>{const a=i*Math.PI*2/18+random()*.28;return {x:Math.cos(a)*(25+Math.floor(random()*15)),y:Math.sin(a)*(15+Math.floor(random()*12)),delay:Math.floor(random()*370),size:Math.floor(random()*3),color:i%4};});}
  function particles(s){
    const c=$('particles').getContext('2d');c.clearRect(0,0,260,142);if(state.view==='egg')return;
    const elapsed=state.elapsed-state.effectAt,cx=state.x+(s.key.includes('totem')?29:25),cy=s.key.includes('totem')?113:109,shiny=state.shiny&&elapsed<1400;
    if(shiny){if(!sparks.length)sparkSet();const colors=['#ffed91','#ffffe1','#a1f0ff','#ffbce9'];
      for(const sp of sparks){const p=(elapsed-sp.delay)/900;if(p<0||p>=1)continue;const x=Math.round(cx+sp.x*(.75+p*.35)),y=Math.round(cy+sp.y*(.75+p*.35)-p*8),arm=p>.72?1:sp.size+2;c.fillStyle=colors[sp.color];c.fillRect(x,y-arm,1,arm*2+1);c.fillRect(x-arm,y,arm*2+1,1);if(sp.size===2)for(const dx of [-2,2])for(const dy of [-2,2])c.fillRect(x+dx,y+dy,1,1);}}
    if(s.rarity!=='normal'&&elapsed<1750&&data.palettes[s.number]){
      c.save();c.beginPath();c.rect(0,82,260,58);c.clip();let count=s.rarity==='legendary'?12:s.rarity==='mythical'?10:8;if(shiny)count=Math.floor(count/2);
      const [body,signature]=data.formPalettes[s.key]||data.palettes[s.number];
      let motif=[144,378].includes(s.number)?0:[145,243].includes(s.number)?1:[146,244,250,383,485].includes(s.number)?2:s.number===150?3:[151,251].includes(s.number)?4:({electric:1,fire:2,psychic:4,fairy:4,water:4,ice:0}[s.types[0]]??5);
      for(let i=0;i<count;i++){const p=(elapsed-i*47)/1250;if(p<0||p>=1)continue;const a=(i+.28+(s.number%11)*.07)*Math.PI*2/count,r=13+p*(23+(s.number+i*7)%12),x=Math.round(cx+Math.cos(a)*r),y=Math.round(cy+Math.sin(a)*r*.53-p*8);c.fillStyle=mix(i%3===0?signature:body,i%3===1?.55:.25);
        if(motif===0){c.fillRect(x,y-3,1,7);c.fillRect(x-3,y,7,1);c.fillRect(x-2,y-2,1,1);c.fillRect(x+2,y+2,1,1);}
        else if(motif===1)polygon(c,[[x+1,y-4],[x-2,y],[x,y],[x-1,y+4],[x+3,y-1],[x+1,y-1]],c.fillStyle);
        else if(motif===2)polygon(c,[[x,y-4],[x+2,y],[x+1,y+3],[x-2,y+2],[x-1,y-1]],c.fillStyle);
        else if(motif===3){c.fillRect(x-2,y+2,2,1);c.fillRect(x,y,2,1);c.fillRect(x+2,y-2,2,1);}
        else if(motif===4){c.fillRect(x-1,y-2,3,1);c.fillRect(x-2,y-1,1,3);c.fillRect(x+2,y-1,1,3);c.fillRect(x-1,y+2,3,1);}
        else polygon(c,[[x,y-3],[x+2,y],[x,y+3],[x-2,y]],c.fillStyle);
      }c.restore();
    }
  }
  function reset(){
    seed=714;state.motion='auto';state.generation=0;state.discoveredOnly=false;state.auto=false;state.infoVisible=true;state.total=500;state.elapsed=0;sparks=[];
    $('motion').value='auto';$('fixture').value='all';$('discovered-only').checked=false;$('total').value=500;
    $('pet').style.left='35px';$('pet').style.top='105px';$('dex').style.left='330px';$('dex').style.top='35px';$('pet').hidden=false;
    applyFixture('all');$('dex').hidden=true;filters();drawPet();
  }
  species.forEach(s=>{const o=node('option',null,`${String(s.number).padStart(3,'0')} · ${s.name}`);o.value=s.key;$('species').append(o);});
  ['7세대 검수 전체','7세대 · 알로라'].forEach((label,j)=>{const i=j?7:0;const b=node('button',null,label);b.style.top=(186+j*34)+'px';b.dataset.generation=i;b.onclick=()=>{state.generation=i;filters();};$('regions').append(b);});
  $('species').onchange=()=>select($('species').value,state.shiny);
  $('color').onchange=()=>{state.shiny=$('color').value==='shiny';state.effectAt=state.elapsed;sparks=[];syncSprite();drawPet();status();};
  $('motion').onchange=()=>{state.motion=$('motion').value;state.idle=state.motion==='idle';state.nextIdleAt=state.elapsed+5500;state.walkAgainAt=state.elapsed+1800;syncSprite();status();};
  $('direction').onchange=()=>{state.direction=Number($('direction').value);syncSprite();status();};
  $('left-edge').onclick=()=>{state.x=14;state.direction=-1;$('direction').value='-1';syncSprite();status();};
  $('right-edge').onclick=()=>{state.x=byKey.get(state.key).key.includes('totem')?188:196;state.direction=1;$('direction').value='1';syncSprite();status();};
  $('view-state').onchange=()=>{state.view=$('view-state').value;syncSprite();drawPet();};
  $('xp').oninput=()=>{state.xp=Math.max(0,Math.min(2000,Number($('xp').value)||0));drawPet();};
  $('total').oninput=()=>{state.total=Math.max(0,Number($('total').value)||0);drawPet();};
  $('pet-auto').onclick=()=>{state.auto=!state.auto;drawPet();};
  $('pet-new').onclick=()=>{state.view='egg';state.xp=0;$('view-state').value='egg';$('xp').value=0;syncSprite();drawPet();};
  $('pet-dex').onclick=openDex;$('open-dex').onclick=openDex;
  $('open-info').onclick=()=>{state.infoVisible=true;$('pet').hidden=false;drawPet();};
  $('hide-info').onclick=()=>{state.infoVisible=false;drawPet();};
  $('pet-minimize').onclick=()=>{$('pet').hidden=true;};$('show-pet').onclick=()=>{$('pet').hidden=false;};
  $('dex-minimize').onclick=()=>{$('dex').hidden=true;};$('dex-close').onclick=()=>{$('dex').hidden=true;};
  $('fixture').onchange=()=>{applyFixture($('fixture').value);filters();};
  $('discovered-only').onchange=()=>{state.discoveredOnly=$('discovered-only').checked;filters();};
  $('backdrop').onchange=()=>{$('desktop').className='desktop '+$('backdrop').value;};$('reset').onclick=reset;
  $('grid').addEventListener('scroll',()=>arrange());
  window.addEventListener('keydown',e=>{if(e.target.closest('input,select'))return;if(e.key==='F7'||e.key==='F8'){e.preventDefault();$('motion').value=e.key==='F7'?'idle':'walk';$('motion').onchange();}});
  drag($('pet'),$('pet'),true);drag($('dex'),$('dex-drag'),false);
  // Read-only diagnostics for the local smoke test; no privileged/native bridge.
  window.PokechiReview=Object.freeze({snapshot:()=>({key:state.key,shiny:state.shiny,x:state.x,direction:state.direction,idle:state.idle,motion:state.motion,view:state.view,infoVisible:state.infoVisible,filteredCount:state.filtered.length,visibleCount:$('grid-content').childElementCount,missing:[...state.missing],commit:data.commit})});
  window.PokechiCardEvidence={select,card,drawPet,splitName,fit,data,state,pause:()=>{clearInterval(window.previewTimer);state.motion='idle';state.idle=true;syncSprite();}};
  drawDex();reset();window.previewTimer=setInterval(tick,45);
})();
