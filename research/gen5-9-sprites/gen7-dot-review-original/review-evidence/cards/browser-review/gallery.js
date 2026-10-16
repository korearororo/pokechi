'use strict';
// Isolated evidence gallery, not shipped application code. The browser renders
// the same derived local preview and source-selected GIF bytes in each cell.
(() => {
 const api=window.PokechiCardEvidence;if(!api)throw Error('Preview failed to initialize');
 api.pause(); const q=new URLSearchParams(location.search),start=Number(q.get('start')||0),count=Number(q.get('count')||20);
 const records=api.data.species.flatMap(s=>[{s,shiny:false},{s,shiny:true}]).slice(start,start+count);
 const original=document.getElementById('pet'),header=document.querySelector('.qa-toolbar');
 Array.from(header.children).forEach(e=>e.style.display='none'); const banner=document.createElement('div');header.prepend(banner);banner.innerHTML='<div style="font-size:17px;font-weight:bold">Pokechi Gen7 · 카드 화면 '+(start+1)+'–'+(start+records.length)+'/314</div><div>37986aa · dot Linux 브라우저 근사 렌더 · WinForms/DPI 검증 아님 · 원본 GIF 무수정</div>';
 const desktop=document.getElementById('desktop');desktop.style.display='none';const grid=document.createElement('main');grid.id='evidence-grid';document.body.insertBefore(grid,document.querySelector('footer'));
 function create(){
 for(const {s,shiny} of records){
  api.select(s.key,shiny);api.pause();api.drawPet();
  const section=document.createElement('section');section.className='evidence-case';section.dataset.key=s.key;section.dataset.shiny=String(shiny);
  const caption=document.createElement('div');caption.className='case-caption';caption.textContent=s.key+' · '+(shiny?'이로치':'일반');section.append(caption);
  const pet=original.cloneNode(true);pet.removeAttribute('id');pet.classList.add('evidence-pet');
  original.querySelector('#particles').getContext('2d').clearRect(0,0,260,142);const srcCanvases=original.querySelectorAll('canvas');pet.querySelectorAll('canvas').forEach((c,i)=>c.getContext('2d').drawImage(srcCanvases[i],0,0));
  pet.querySelectorAll('[id]').forEach(e=>e.removeAttribute('id'));const sprite=pet.querySelector('img');sprite.classList.add('evidence-pet-sprite');sprite.style.left=(s.key.includes('totem')?101:105)+'px';
  section.append(pet);const card=api.card(s,0);card.classList.add('evidence-dex');section.append(card);grid.append(section);
 }
 document.body.dataset.galleryReady='true';
 }
 const theme=new Image();theme.onload=create;theme.onerror=create;theme.src=api.data.themes[7];
})();
