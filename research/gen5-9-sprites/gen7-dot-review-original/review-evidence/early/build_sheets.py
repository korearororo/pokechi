from PIL import Image,ImageOps,ImageDraw,ImageFont
import csv,json,os,hashlib
from pathlib import Path
ROOT=Path('/workspace/scratch/a4c784c6e80d/pokechi-gen7-review')
OUT=ROOT/'review-evidence/early'
rows=list(csv.DictReader(open(ROOT/'research/gen5-9-sprites/gen7-app-review-matrix.csv')))
keys=list(dict.fromkeys(r['key'] for r in rows))[:53]
font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',13)
small=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',10)
SCALE=3
metadata=[]
for ki,key in enumerate(keys):
 rs=[r for r in rows if r['key']==key]
 if not all((ROOT/r['asset']).exists() and (ROOT/r['referenceImage']).exists() for r in rs):continue
 blocks=[]; records=[]
 for ri,r in enumerate(rs):
  path=ROOT/r['asset']; im=Image.open(path); frames=[]; times=[]
  for fi in range(im.n_frames):
   im.seek(fi); f=im.convert('RGBA');times.append(im.info.get('duration',0))
   if r['directionMethod']=='horizontal-mirror':f=ImageOps.mirror(f)
   frames.append(f)
  sw,sh=frames[0].size; cols=min(8,len(frames)); nr=(len(frames)+cols-1)//cols
  cw=max(83,sw*SCALE+8);ch=sh*SCALE+20;bw=180+cols*cw;bh=max(115,32+nr*ch)
  b=Image.new('RGB',(bw,bh),'#eef2f5');d=ImageDraw.Draw(b)
  label=f"{r['color']} {r['motion']} {r['direction']}"
  d.text((7,6),label,fill='black',font=font)
  ref=Image.open(ROOT/r['referenceImage']).convert('RGBA');box=ref.getbbox()
  if box:ref=ref.crop(box)
  ref.thumbnail((95,92),Image.Resampling.NEAREST)
  b.paste(ref,(6,27),ref)
  d.text((105,29),f'{sw}x{sh}',fill='#222222',font=small)
  d.text((105,45),f'{len(frames)} frames',fill='#222222',font=small)
  d.text((105,61),str(sum(times))+'ms',fill='#222222',font=small)
  d.text((105,78),r['directionMethod'].replace('horizontal-',''),fill='#222222',font=small)
  for fi,f in enumerate(frames):
   x=180+(fi%cols)*cw;y=29+(fi//cols)*ch
   d.rectangle((x,y,x+cw-4,y+ch-18),fill='#dbe2e8')
   f=f.resize((sw*SCALE,sh*SCALE),Image.Resampling.NEAREST)
   b.paste(f,(x+(cw-f.width)//2,y),f)
   d.text((x+2,y+sh*SCALE+1),f'{fi} | {times[fi]}ms',fill='#333333',font=small)
  rec={"matrixRow":rows.index(r)+2,"key":key,"color":r['color'],"motion":r['motion'],"direction":r['direction'],"directionMethod":r['directionMethod'],"asset":r['asset'],"expectedSha256":r['sha256'],"actualSha256":hashlib.sha256(path.read_bytes()).hexdigest(),"reference":r['referenceImage'],"expectedReferenceSha256":r['referenceSha256'],"actualReferenceSha256":hashlib.sha256((ROOT/r['referenceImage']).read_bytes()).hexdigest(),"canvas":[sw,sh],"frameCount":len(frames),"durationsMs":times,"sheet":f'review-evidence/early/{ki:02d}-{key}.png'}
  records.append(rec);blocks.append(b)
 width=max(b.width for b in blocks);height=29+sum(b.height+3 for b in blocks)
 sheet=Image.new('RGB',(width,height),'white');d=ImageDraw.Draw(sheet);d.text((7,7),f'{ki:02d} {key} | reference left; decoded frames, native pixels x3; source 37986aa3',fill='black',font=font)
 y=29
 for b in blocks:sheet.paste(b,(0,y));y+=b.height+3
 sheet.save(OUT/f'{ki:02d}-{key}.png');metadata.extend(records)
json.dump(metadata,open(OUT/'cases.json','w'),indent=2)
print('Built',len(metadata)//6,'species',len(metadata),'cases')
