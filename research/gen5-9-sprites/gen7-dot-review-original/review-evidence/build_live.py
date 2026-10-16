from pathlib import Path
import csv,html
r=Path(__file__).resolve().parents[1];rows=list(csv.DictReader(open(r/'research/gen5-9-sprites/gen7-app-review-matrix.csv'))); keys=list(dict.fromkeys(x['key'] for x in rows));out=r/'review-evidence/live';out.mkdir(exist_ok=True)
for page in range(0,len(keys),5):
 h=['<!doctype html><meta charset="utf-8"><title>Gen7 live '+str(page//5+1)+'</title><style>body{background:#dae1e7;font:14px sans-serif;margin:10px}header{background:#fff;padding:8px}.grid{display:grid;grid-template-columns:repeat(8,1fr)}section{background:#f4f6f8;margin:8px 0;padding:6px}img{width:82px;height:82px;object-fit:contain;image-rendering:pixelated}small{display:block}h2{font-size:16px;margin:3px}.cell{text-align:center}</style><header><b>Gen7 실제 GIF 재생 관찰 '+str(page//5+1)+'/32</b> · 37986aa · 일반/이로치 정면·좌·우 · 원본참고<br>소스별 움직임·대기 자세를 비교합니다. Windows 앱 검증과 구분.</header>']
 for k in keys[page:page+5]:
  rs=[x for x in rows if x['key']==k];h.append('<section><h2>'+html.escape(rs[0]['name'])+' · '+k+'</h2><div class="grid">')
  for c in ['normal','shiny']:
   cr=[x for x in rs if x['color']==c];h.append('<div class="cell"><small>'+c+' 참고</small><img src="../../'+cr[0]['referenceImage']+'"></div>')
   for x in cr:h.append('<div class="cell"><small>'+c+' '+x['motion']+' '+x['direction']+'</small><img style="'+('transform:scaleX(-1)' if x['directionMethod']=='horizontal-mirror' else '')+'" src="../../'+x['asset']+'"></div>')
  h.append('</div></section>')
 h.append('<a href="page-'+str((page//5+1)%32+1).zfill(2)+'.html">다음</a>');(out/f'page-{page//5+1:02d}.html').write_text(''.join(h))
print('32 live pages ready')
