"""Export every current Gen5 GIF frame for manual inspection; never marks a pass."""
import csv, hashlib, json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence
ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'research/gen5-9-sprites/inapp-frame-review'

def main():
    OUT.mkdir(exist_ok=True)
    rows = sorted(csv.DictReader((ROOT / 'assets/pokemon-gen5-data.csv').open(encoding='utf-8-sig')), key=lambda r:(int(r['number']),r['key']))
    font=ImageFont.truetype('C:/Windows/Fonts/consola.ttf',11)
    pages=[]; records=[]; sheet=None; draw=None; count=0
    for row in rows:
        for name in ('normal_idle','normal_walk','shiny_idle','shiny_walk'):
            path=ROOT/'assets/pokemon/gen5'/row['sprite']/(name+'.gif')
            digest=hashlib.sha256(path.read_bytes()).hexdigest()
            with Image.open(path) as gif:
                for index,frame in enumerate(ImageSequence.Iterator(gif)):
                    if count%100==0:
                        if sheet is not None:
                            filename='page-%03d.png'%len(pages);sheet.save(OUT/filename);pages[-1]['file']=filename
                        sheet=Image.new('RGB',(1200,1000),'#19232d');draw=ImageDraw.Draw(sheet)
                        pages.append({'page':len(pages)+1,'firstFrame':count,'count':0})
                    slot=count%100;x=slot%10*120;y=slot//10*100
                    key=row['key'];label=key if len(key)<=18 else key[:18]+'\n'+key[18:]
                    draw.text((x+3,y+2),label,fill='white',font=font)
                    draw.text((x+3,y+28),name.replace('normal','N').replace('shiny','S')+' #'+str(index),fill='#aaccdd',font=font)
                    rgba=frame.convert('RGBA');tile=rgba
                    # Production Gen5 sprites can have varying canvas sizes. Fit only
                    # if needed, and label scale explicitly in the frame manifest.
                    scale=min(1,50/rgba.width,50/rgba.height)
                    if scale<1: tile=rgba.resize((round(rgba.width*scale),round(rgba.height*scale)),Image.Resampling.NEAREST)
                    sheet.paste(tile,(x+35,y+45),tile)
                    records.append({'key':key,'animation':name,'frame':index,'durationMs':frame.info.get('duration'), 'sha256':digest,'page':len(pages),'slot':slot,'scale':scale})
                    pages[-1]['count']+=1;count+=1
    if sheet is not None:
        filename='page-%03d.png'%len(pages);sheet.save(OUT/filename);pages[-1]['file']=filename
    (OUT/'manifest.json').write_text(json.dumps({'scope':'All decoded current Gen5 frames, for manual static review only. No review is inferred from export success.','forms':len(rows),'frames':count,'pages':pages,'records':records},ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    print('Exported %d frames across %d pages; manual inspection pending.'%(count,len(pages)))
if __name__=='__main__': main()
