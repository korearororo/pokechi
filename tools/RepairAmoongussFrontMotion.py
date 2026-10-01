"""Use the original front-facing motion with the exact existing idle transform.

User approved front-facing locomotion and source-image extraction. No new anatomy,
palette, sideways pose, synthetic wobble or source speed change is introduced.
"""
import hashlib
import json
import shutil
import sys
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageSequence
from PrepareGen5Sprites import save_gif

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research/gen5-9-sprites'
IDENTIFIER = sys.argv[1] if len(sys.argv) > 1 else 'amoonguss'
FOLDER = RESEARCH / 'authored/gen5' / IDENTIFIER
OUT = FOLDER / 'native-draft-front-motion'


def main():
    OUT.mkdir(exist_ok=True)
    outputs = {}
    details = {}
    for color in ('normal', 'shiny'):
        source = RESEARCH / 'authored/references/gen5-missing' / IDENTIFIER / (color + '.gif')
        with Image.open(source) as gif:
            frames = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
        indices = [round(len(frames) * p) % len(frames) for p in (0, .2, .4, .6)]
        boxes = [frames[i][0].getbbox() for i in indices]
        crop = (min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes))
        width, height = crop[2]-crop[0], crop[3]-crop[1]
        scale = min(44 / width, 44 / height, 1)
        size = (max(1,round(width*scale)),max(1,round(height*scale)))
        converted = []
        for frame, _ in frames:
            # Keep the idle sampling scale/origin, including source pixels just
            # outside the four idle poses' union. They fit in the existing margin.
            left, top = (50-size[0])//2, 48-size[1]
            sx, sy = size[0]/width, size[1]/height
            reduced = frame.transform((50,50), Image.Transform.AFFINE,
                (1/sx,0,crop[0]-left/sx,0,1/sy,crop[1]-top/sy), Image.Resampling.NEAREST)
            canvas=Image.new('RGBA',(50,50)); canvas.alpha_composite(reduced)
            box=canvas.getbbox()
            assert box and 0<box[0] and 0<box[1] and box[2]<50 and box[3]<50, 'Insufficient frame margin'
            converted.append(canvas)
        idle=FOLDER/'native-review'/(color+'_idle.gif')
        with Image.open(idle) as gif:
            old=[f.convert('RGBA').copy() for f in ImageSequence.Iterator(gif)]
        # Exact displayed pixels at the four existing idle poses prove style continuity.
        for expected,index in zip(old,indices):
            assert expected.tobytes()==converted[index].tobytes(), 'Idle pixel alignment mismatch'
        outputs[color+'_walk']=save_gif(converted,[ms for _,ms in frames],OUT/(color+'_walk.gif'))
        shutil.copy2(idle,OUT/idle.name)
        previous=json.loads((FOLDER/'native-review/manifest.json').read_text())
        outputs[color+'_idle']=dict(previous['outputs'][color+'_idle'])
        outputs[color+'_idle']['file']=(OUT/idle.name).relative_to(RESEARCH).as_posix()
        details[color]={'source':source.relative_to(RESEARCH).as_posix(),'sha256':hashlib.sha256(source.read_bytes()).hexdigest(),
                       'crop':crop,'size':size,'idleSourceFrames':indices,'idlePixelsMatch':True}
        contact=Image.new('RGB',(800,math.ceil(len(converted)/8)*100),'#19232d');draw=ImageDraw.Draw(contact)
        for i,frame in enumerate(converted):
            x=i%8*100;y=i//8*100
            draw.text((x+3,y+2),str(i),fill='white');contact.paste(frame,(x+25,y+24),frame)
        contact.save(OUT/(color+'-frames.png'))
    (OUT/'manifest.json').write_text(json.dumps({'identifier':IDENTIFIER,'source':details,
        'method':'Original full front-facing motion; nearest-neighbor transform identical to existing idle; source frame timing preserved.',
        'productionReady':False,'outputs':outputs},indent=2)+'\n',encoding='utf-8')
    print(IDENTIFIER + ': both colors retain all source frames, exact idle-pose pixels, original timing, no cropped source frame.')


if __name__=='__main__':
    main()
