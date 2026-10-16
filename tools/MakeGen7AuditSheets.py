"""Join the offscreen GDI+ audit to pinned source references, without editing sprites."""
import csv
import json
from collections import Counter
from pathlib import Path
from PIL import Image, ImageDraw, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'diagnostics/gen7-render-audit'

def read(path):
    with path.open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))

def main():
    matrix = read(ROOT / 'research/gen5-9-sprites/gen7-app-review-matrix.csv')
    audit = read(OUT / 'results.csv')
    by_case = {(r['key'], r['color'], r['direction']): r for r in audit}
    assert len(audit) == len(by_case) == len(matrix) == 942
    keys = list(dict.fromkeys(r['key'] for r in matrix))
    for row in matrix:
        a = by_case[row['key'], row['color'], row['direction']]
        with Image.open(ROOT / row['asset']) as image:
            sequence = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(image)]
        assert len(sequence) == int(a['frames'])
        assert sum(t for _, t in sequence) == int(a['durationMs'])
        assert len({f.tobytes() for f, _ in sequence}) == int(a['uniqueFrames'])
    # Two time samples from each of all 942 GDI-rendered directions, plus pinned references.
    for page in range((len(keys) + 7) // 8):
        sheet = Image.new('RGB', (1100, 8 * 145 + 32), '#202028')
        pen = ImageDraw.Draw(sheet)
        pen.text((8, 8), 'GDI+ offscreen: normal reference / front-right-left / shiny front-right-left / shiny reference', fill='white')
        for index, key in enumerate(keys[page*8:page*8+8]):
            y = 32 + index * 145
            pen.text((8, y), key, fill='white')
            for color in ('normal', 'shiny'):
                source = next(r for r in matrix if r['key'] == key and r['color'] == color)
                reference = Image.open(ROOT / source['referenceImage']).convert('RGBA')
                reference.thumbnail((110, 110), Image.Resampling.NEAREST)
                sheet.paste(reference, (8 if color == 'normal' else 980, y+20), reference)
                for direction_index, direction in enumerate(('front', 'right', 'left')):
                    a = by_case[key, color, direction]
                    strip = Image.open(OUT / a['render'])
                    x = 130 + (direction_index + (3 if color == 'shiny' else 0)) * 140
                    for sample, frame in enumerate((0, int(a['frames'])//2)):
                        sheet.paste(strip.crop((frame*64, 0, frame*64+64, 72)), (x+sample*64, y+22))
                    pen.text((x, y+100), direction + ' ' + a['frames'] + 'f', fill='#d0d0d0')
        sheet.save(OUT / ('overview-%02d.png' % page))
    cards = [(key, color) for key in keys for color in ('normal', 'shiny')]
    for page in range((len(cards)+19)//20):
        sheet = Image.new('RGB', (4*270, 5*140), '#202028')
        pen = ImageDraw.Draw(sheet)
        for index, (key, color) in enumerate(cards[page*20:page*20+20]):
            x, y = index%4*270, index//4*140
            pen.text((x+3,y), key+' '+color, fill='white')
            sheet.paste(Image.open(OUT / (key+'-'+color+'-card.png')), (x,y+24))
        sheet.save(OUT / ('cards-%02d.png' % page))
    for page in range((len(audit)+31)//32):
        sheet = Image.new('RGB', (1600, 16*70), '#202028')
        pen = ImageDraw.Draw(sheet)
        for index, row in enumerate(audit[page*32:page*32+32]):
            x, y = index%2*800, index//2*70
            pen.text((x+4,y+2), row['key']+' '+row['color']+' '+row['direction']+' / '+row['frames']+' frames', fill='white')
            strip = Image.open(OUT / row['render'])
            strip = strip.resize((strip.width//2,strip.height//2),Image.Resampling.NEAREST)
            sheet.paste(strip,(x+4,y+19))
        sheet.save(OUT / ('all-frames-%02d.png' % page))
    summary = {'forms':len(keys), 'cases':len(audit), 'frames':sum(int(r['frames']) for r in audit),
               'statusCounts':dict(Counter(r['status'] for r in audit)),
               'staticCases':[r for r in audit if r['status']=='static-source'],
               'method':'Every frame decoded by Windows GDI+ and independently checked against Pillow; production card/sprite controls rendered offscreen. Visual sheets contain two samples per case.',
               'notTested':['visible-window playback','Windows DPI changes','physical mouse clicks','live account sync']}
    (OUT / 'summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(json.dumps({k:v for k,v in summary.items() if k!='staticCases'},ensure_ascii=False))

if __name__ == '__main__':
    main()
