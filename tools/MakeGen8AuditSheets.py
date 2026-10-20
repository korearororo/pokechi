"""Cross-check native frame results and build review sheets; no sprite edits."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
from PIL import Image,ImageDraw,ImageSequence

ROOT=Path(__file__).resolve().parents[1]
RESEARCH=ROOT/'research/gen5-9-sprites'
OUT=ROOT/'diagnostics/gen8-render-audit'

def read(path):
    with path.open(encoding='utf-8-sig',newline='') as stream:return list(csv.DictReader(stream))

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--record-reviewed',action='store_true');args=parser.parse_args()
    rows=read(OUT/'results.csv');assert len(rows)==1248
    prepared=json.loads((RESEARCH/'gen8-prepared-manifest.json').read_text(encoding='utf-8'))
    lookup={e['appKey']:e for e in prepared['entries']}
    live=read(ROOT/'diagnostics/gen8-native-qa/live-results.csv')
    by_live={(r['key'],r['color'],r['direction']):r for r in live};assert len(live)==len(by_live)==1248
    for row in rows:
        suffix='idle' if row['direction']=='front' else 'walk_left' if row['direction']=='left' else 'walk'
        asset=lookup[row['key']]['outputs'][row['color']+'_'+suffix]
        app='assets/pokemon/gen8/'+row['key']+'/'+row['color']+'_'+suffix+'.gif'
        assert hashlib.sha256((ROOT/app).read_bytes()).hexdigest()==asset['sha256']
        with Image.open(ROOT/app) as image:
            frames=[(frame.convert('RGBA').copy(),frame.info['duration']) for frame in ImageSequence.Iterator(image)]
        assert len(frames)==int(row['frames']) and sum(t for f,t in frames)==int(row['durationMs'])
        assert len({f.tobytes() for f,t in frames})==int(row['uniqueFrames'])
        native=by_live[row['key'],row['color'],row['direction']]
        assert native['sourceFrames']==row['frames'] and native['uniqueSourceFrames']==row['uniqueFrames']
        assert int(native['timeSamples'])>=30 and native['status'] in ('pass','static-source')
        row.update(asset=app,sha256=asset['sha256'],source_method=asset['source']['method'],source_limitation=asset['source']['limitation'],
                   visual_review='reviewed-all-frame-sheets-against-selected-source' if args.record_reviewed else 'pending',
                   native_review=native['status'],time_samples=native['timeSamples'],unique_live_renders=native['uniqueLiveRenders'])
    for page in range((len(rows)+31)//32):
        sheet=Image.new('RGB',(1600,1120),'#202028');draw=ImageDraw.Draw(sheet)
        for index,row in enumerate(rows[page*32:page*32+32]):
            x=index%2*800;y=index//2*70
            draw.text((x+4,y+2),row['key']+' '+row['color']+' '+row['direction']+' / '+row['frames']+' frames',fill='white')
            with Image.open(OUT/row['render']) as strip:
                sheet.paste(strip.resize((strip.width//2,strip.height//2),Image.Resampling.NEAREST),(x+4,y+19))
        sheet.save(OUT/('all-frames-%02d.png'%page))
    with (RESEARCH/'gen8-render-audit-20261020.csv').open('w',encoding='utf-8',newline='') as stream:
        writer=csv.DictWriter(stream,fieldnames=list(rows[0]),lineterminator='\n');writer.writeheader();writer.writerows(rows)
    with (RESEARCH/'gen8-live-playback-20261020.csv').open('w',encoding='utf-8',newline='') as stream:
        writer=csv.DictWriter(stream,fieldnames=list(live[0]),lineterminator='\n');writer.writeheader();writer.writerows(live)
    print('Verified',len(rows),'cases,',sum(int(r['frames']) for r in rows),'frames; 39 full-frame sheets; live pass',sum(r['status']=='pass' for r in live),'static',sum(r['status']=='static-source' for r in live))

if __name__=='__main__':main()
