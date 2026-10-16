from PIL import Image,ImageDraw,ImageFont,ImageSequence,ImageOps
from pathlib import Path
import csv,json,hashlib
root=Path(__file__).resolve().parents[1]; out=root/'review-evidence/late'; out.mkdir(exist_ok=True)
rows=list(csv.DictReader(open(root/'research/gen5-9-sprites/gen7-app-review-matrix.csv'))); keys=list(dict.fromkeys(r['key'] for r in rows))[108:]
font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',13)
meta=[]
for page in range(0,len(keys),5):
 ks=keys[page:page+5]; sheet=Image.new('RGB',(1440,len(ks)*260),(230,232,234));d=ImageDraw.Draw(sheet)
 for j,key in enumerate(ks):
  rs=[r for r in rows if r['key']==key];y=j*260; d.text((5,y+3),f'{108+page+j}: {key}',fill='black',font=font)
  for c,col in enumerate(['normal','shiny']):
   cr=[r for r in rs if r['color']==col];ref=root/cr[0]['referenceImage']
   if not ref.exists():continue
   cells=[('REF',Image.open(ref).convert('RGBA'))]
   for r in cr:
    p=root/r['asset']
    if not p.exists():continue
    im=Image.open(p);fs=[f.convert('RGBA').copy() for f in ImageSequence.Iterator(im)]; unique={hashlib.sha256(f.tobytes()).hexdigest() for f in fs}
    meta.append(dict(key=key,color=col,motion=r['motion'],direction=r['direction'],frames=len(fs),unique=len(unique),sha256=hashlib.sha256(p.read_bytes()).hexdigest(),matrixSha=r['sha256'],durations=[f.info.get('duration') for f in ImageSequence.Iterator(Image.open(p))]))
    for n in sorted(set([0,len(fs)//2,len(fs)-1])):
     f=fs[n]; f=ImageOps.mirror(f) if r['directionMethod']=='horizontal-mirror' else f
     cells.append((r['motion']+'-'+r['direction']+' f'+str(n),f))
   w=142
   for i,(label,im) in enumerate(cells):
    x=i*w; yy=y+25+c*116;d.text((x+3,yy),col+' '+label,fill='black',font=font)
    box=Image.new('RGBA',(110,90),(205,209,212,255));im.thumbnail((108,86),Image.Resampling.NEAREST)
    if max(im.size)<50: im=im.resize((im.width*2,im.height*2),Image.Resampling.NEAREST)
    box.alpha_composite(im,((110-im.width)//2,(90-im.height)//2));sheet.paste(box.convert('RGB'),(x+6,yy+18))
 sheet.save(out/f'late-{page//5+1:02d}.png')
(out/'frame-metadata.json').write_text(json.dumps(meta,indent=2))
print('built',len(keys),'keys',len(meta),'cases')
