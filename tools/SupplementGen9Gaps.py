"""Collect/convert existing indexed follower art for exact Gen9 gap identities.

Original PMD and new artist sheets remain untouched. Published normal/shiny
palettes are applied by index; no inferred color or invented gait is used.
"""
import concurrent.futures
import json
import urllib.request
from pathlib import Path

from PIL import Image, ImageOps
from PIL import ImageSequence
from PrepareGen5Sprites import save_gif
from SupplementGen6Gaps import colorize, palette
from SupplementGen7Gaps import pad, verify_candidate

PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites'
OUT = ROOT / 'supplement-gen9-20261020'
COMMIT = '7b4344c7ee867c98c8fb9d6026791df4f8eaecf7'
BASE = f'https://raw.githubusercontent.com/rh-hideout/pokeemerald-expansion/{COMMIT}/'
# Both colors use the same original indexed body when one PMD color is missing.
FOLDERS = {'bombirdier':'bombirdier','brambleghast':'brambleghast','brute_bonnet':'brute_bonnet',
 'chien_pao':'chien_pao','dolliv':'dolliv','dudunsparce_three_segment':'dudunsparce/three_segment',
 'espathra':'espathra','flamigo':'flamigo','gimmighoul_chest':'gimmighoul','gouging_fire':'gouging_fire',
 'grafaiai':'grafaiai','iron_boulder':'iron_boulder','iron_crown':'iron_crown','iron_jugulis':'iron_jugulis',
 'iron_treads':'iron_treads','kingambit':'kingambit','klawf':'klawf','koraidon_apex_build':'koraidon',
 'mabosstiff':'mabosstiff','maschiff':'maschiff','miraidon_ultimate_mode':'miraidon','naclstack':'naclstack',
 'oinkologne_female':'oinkologne/f','oinkologne_male':'oinkologne','okidogi':'okidogi','pecharunt':'pecharunt',
 'poltchageist_artisan':'poltchageist','rabsca':'rabsca','raging_bolt':'raging_bolt','shroodle':'shroodle',
 'sinistcha_masterpiece':'sinistcha','squawkabilly_blue_plumage':'squawkabilly/blue',
 'squawkabilly_green_plumage':'squawkabilly','squawkabilly_white_plumage':'squawkabilly/white',
 'squawkabilly_yellow_plumage':'squawkabilly/yellow','ting_lu':'ting_lu','toedscruel':'toedscruel','wo_chien':'wo_chien'}


def digest(data):
    import hashlib
    return hashlib.sha256(data).hexdigest()


def fetch(relative):
    file=OUT/'sources'/relative
    url=BASE+relative
    if not file.exists():
        file.parent.mkdir(parents=True,exist_ok=True)
        file.write_bytes(urllib.request.urlopen(url,timeout=30).read())
    return dict(file=file.relative_to(PROJECT).as_posix(),url=url,sha256=digest(file.read_bytes()))


def save_per_frame_palette(frames,durations,target):
    # The original World Cap GIF has 308 colors over its timeline, but each
    # frame fits a lossless GIF local palette. Do not quantize the union.
    encoded=[]
    for frame in frames:
        pixels=list(frame.getdata());colors=sorted({p[:3] for p in pixels if p[3]})
        assert len(colors)<=255 and all(p[3] in (0,255) for p in pixels)
        pal=[0,0,0]+[channel for color in colors for channel in color]
        pal += [0]*(768-len(pal));lookup={color:i+1 for i,color in enumerate(colors)}
        image=Image.new('P',frame.size);image.putpalette(pal)
        image.putdata([lookup[p[:3]] if p[3] else 0 for p in pixels]);image.info['transparency']=0;encoded.append(image)
    target.parent.mkdir(parents=True,exist_ok=True)
    encoded[0].save(target,save_all=True,append_images=encoded[1:],duration=durations,loop=0,
                    transparency=0,disposal=2,optimize=False,include_color_table=True)
    return dict(file=target.relative_to(PROJECT).as_posix(),sha256=digest(target.read_bytes()),
                sourceFrames=len(frames),durationMs=sum(durations),size=list(frames[0].size),
                validation=verify_candidate(target,frames,durations))


def main():
    names={'CREDITS.md','README.md','src/data/object_events/object_event_anims.h',
           'src/data/pokemon/species_info/gen_9_families.h'}
    for key,folder in FOLDERS.items():
        for name in ('overworld.png',
                     'overworld_normal.pal','overworld_shiny.pal'):
            names.add('graphics/pokemon/'+folder+'/'+name)
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        records=list(pool.map(fetch,sorted(names)))
    by_path={row['url'][len(BASE):]:row for row in records}
    entries=[]
    for key,folder in FOLDERS.items():
        sheet_path='graphics/pokemon/'+folder+'/'+('overworld.png')
        with Image.open(OUT/'sources'/sheet_path) as image:
            image.load(); size=image.size
            assert image.mode=='P' and image.width%image.height==0 and image.width//image.height in (6,8),(key,image.mode,size)
            assert max(image.tobytes())<16,key
            count=image.width//image.height; side=image.height
            for color in ('normal','shiny'):
                pal_path='graphics/pokemon/'+folder+'/overworld_'+color+'.pal'
                pixels=colorize(image,palette((OUT/'sources'/pal_path).read_bytes()))
                def tile(index):
                    # The source encodes its own 32/64-pixel tile size.
                    return pixels.crop((side*index,0,side*(index+1),side))
                right_indices=(4,5,5,4) if count==6 else (6,7,7,6)
                right=[tile(i) for i in right_indices]
                if count==6:
                    right=[ImageOps.mirror(frame) for frame in right]
                groups={'idle':([tile(0)],[1000]),'walk':(right,[100]*4),
                        'walk_left':([tile(i) for i in (4,5,5,4)],[100]*4)}
                outputs={}
                for motion,(frames,durations) in groups.items():
                    # Add transparent border only; source pixels and gait stay intact.
                    bordered=[]
                    for frame in frames:
                        output=Image.new('RGBA',(side+2,side+2));output.paste(frame,(1,1));bordered.append(output)
                    target=OUT/'candidates'/key/(color+'_'+motion+'.gif')
                    result=save_gif(bordered,durations,target)
                    result['file']=target.relative_to(PROJECT).as_posix()
                    result['validation']=verify_candidate(target,bordered,durations)
                    result['sourceStaticPose']=motion!='idle' and result['validation']['distinctCroppedPoses']<2
                    outputs[motion]=result
                entries.append(dict(appKey=key,color=color,sourceSheet=by_path[sheet_path],sourcePalette=by_path[pal_path],
                                    sheetSize=list(size),tileSize=side,outputs=outputs,
                                    geometry='original indexed follower poses; transparent border only',visualReview='pending'))
    payload=dict(sourceRepository='rh-hideout/pokeemerald-expansion',sourceCommit=COMMIT,
                 sourceRecords=records,entries=entries,
                 note='Exact published indexed follower art/palettes. Tea form source sharing is pending species-definition verification. Ride forms without exact art remain unresolved. No app integration or visual approval.')
    (OUT/'manifest.json').write_text(json.dumps(payload,ensure_ascii=False,indent=2)+'\n',encoding='utf-8',newline='\n')
    print('Collected',len(records),'source files;',len(entries),'color variants;',sum(len(e['outputs']) for e in entries),'candidate GIFs;',
          sum(o['sourceStaticPose'] for e in entries for o in e['outputs'].values()),'static source motions flagged')


if __name__=='__main__':
    main()
