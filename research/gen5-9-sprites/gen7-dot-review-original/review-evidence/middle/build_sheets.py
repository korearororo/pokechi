import csv,json,hashlib,math
from pathlib import Path
from PIL import Image,ImageOps,ImageDraw,ImageFont
ROOT=Path('/workspace/scratch/a4c784c6e80d/pokechi-gen7-review')
OUT=ROOT/'review-evidence/middle'
rows=list(csv.DictReader(open(ROOT/'research/gen5-9-sprites/gen7-app-review-matrix.csv')))
keys=list(dict.fromkeys(r['key'] for r in rows))[53:108]
FONT=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',12)
BOLD=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',16)

def frames(path,mirror=False):
 i=Image.open(path); a=[]; dur=[]
 for n in range(i.n_frames):
  i.seek(n); f=i.convert('RGBA'); a.append(ImageOps.mirror(f) if mirror else f); dur.append(i.info.get('duration'))
 return a,dur

def bounds(imgs):
 bb=[im.getbbox() for im in imgs if im.getbbox()];return (min(b[0] for b in bb),min(b[1] for b in bb),max(b[2] for b in bb),max(b[3] for b in bb))

def put(img,im,x,y,w,h,scale=3):
 im=im.copy(); scale=min(scale,max(1,w//im.width),max(1,h//im.height));im=im.resize((im.width*scale,im.height*scale),Image.Resampling.NEAREST)
 img.alpha_composite(im,(int(x+(w-im.width)/2),int(y+(h-im.height)/2)))

manifest=[]
for key in keys:
 rr=[r for r in rows if r['key']==key]
 if not all((ROOT/r['asset']).exists() and (ROOT/r['referenceImage']).exists() for r in rr):continue
 md=[]; blocks=[]
 try:
  for r in rr:
   fs,durs=frames(ROOT/r['asset'],r['directionMethod']=='horizontal-mirror'); ref=Image.open(ROOT/r['referenceImage']).convert('RGBA')
   b=bounds(fs); cropfs=[f.crop(b) for f in fs]; ref=ref.crop(ref.getbbox()); loops=math.ceil(len(fs)/6)
   blocks.append((r,cropfs,ref,durs,loops)); bb=[f.getbbox() for f in fs]
   md.append(dict(caseId=f"{key}|{r['color']}|{r['motion']}|{r['direction']}",key=key,color=r['color'],motion=r['motion'],direction=r['direction'],directionMethod=r['directionMethod'],asset=r['asset'],expectedSha256=r['sha256'],actualSha256=hashlib.sha256((ROOT/r['asset']).read_bytes()).hexdigest(),referenceImage=r['referenceImage'],referenceSha256=hashlib.sha256((ROOT/r['referenceImage']).read_bytes()).hexdigest(),referenceExpectedSha256=r['referenceSha256'],frames=len(fs),durationMs=durs,canvas=list(fs[0].size),frameBounds=bb,unionBounds=b,totemSizeReview=r['totemSizeReview'],sheet=f'review-evidence/middle/{key}.png'))
  h=70+sum(b[4]*150+22 for b in blocks); im=Image.new('RGBA',(1200,h),'#e6e9ef');d=ImageDraw.Draw(im)
  d.text((12,10),key,font=BOLD,fill='black');d.text((12,35),'All decoded GIF frames; reference at left. NN pixel scaling. Mirrored left cases explicitly rendered. Not realtime playback.',font=FONT,fill='#222222')
  y=70
  for r,fs,ref,durs,loops in blocks:
   d.rectangle((0,y,1200,y+loops*150+20),fill='#f6f7fb' if r['color']=='normal' else '#e8e0ef')
   d.text((8,y+4),f"{r['color']}  {r['motion']}-{r['direction']}   {r['directionMethod']}  {len(fs)} frame(s) / {sum(x or 0 for x in durs)}ms",font=FONT,fill='black')
   for l in range(loops):
    yy=y+22+l*150
    if l==0:
     put(im,ref,0,yy,180,128,3);d.text((6,yy+132),'Provided reference',font=FONT,fill='#222222')
    for c,f in enumerate(fs[l*6:(l+1)*6]):
     xx=180+c*170; put(im,f,xx,yy,170,128,3);n=l*6+c;d.text((xx+8,yy+132),f"F{n} / {durs[n]}ms",font=FONT,fill='#333333')
   y+=loops*150+22
  im.convert('RGB').save(OUT/f'{key}.png');manifest.extend(md)
 except Exception as e:
  print('ERROR',key,str(e))
json.dump(manifest,open(OUT/'case-manifest.json','w'),indent=2)
print('GENERATED',len(manifest),'cases',len(manifest)//6,'keys','MISSING',[k for k in keys if k not in {r['key'] for r in manifest}])
