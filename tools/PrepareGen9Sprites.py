"""Prepare Gen9 research GIFs from pinned source frames and exact palettes.

No app assets or user state are changed. A source-resolution ledger records
every fallback/alias/limited reference separately from visual approval.
"""
import csv
import json
from collections import Counter
from pathlib import Path

from PIL import Image, ImageSequence
from PlanGen9Scope import build
from PrepareGen5Sprites import extract, save_gif
from PrepareGen7Sprites import normalized
from SupplementGen7Gaps import verify_candidate
from SupplementGen8Gaps import save_per_frame_palette
from SupplementGen9Gaps import FOLDERS
from AuditGen9Assets import rows, sha, write_csv

PROJECT=Path(__file__).resolve().parents[1]
ROOT=PROJECT/'research/gen5-9-sprites'
OUT=ROOT/'prepared/gen9'
FOLLOWER_KEYS=set(FOLDERS)-{'poltchageist_artisan','sinistcha_masterpiece'}
MISSING_KEYS={'koraidon_limited_build','koraidon_sprinting_build','koraidon_swimming_build','koraidon_gliding_build',
 'miraidon_drive_mode','miraidon_aquatic_mode','miraidon_glide_mode'}



def read_gif(path):
    with Image.open(path) as gif:
        result=[(frame.convert('RGBA').copy(),frame.info['duration']) for frame in ImageSequence.Iterator(gif)]
    return [f for f,d in result],[d for f,d in result]


def clean_transparency(frames,key,color):
    for frame in frames:
        assert all(p[3] in (0,255) for p in frame.getdata()),(key,color,'partial alpha needs review')
        frame.putdata([p if p[3] else (0,0,0,0) for p in frame.getdata()])
    return 0


def main():
    _,plan,_=build();scope=[entry for entry in plan if entry['decision']=='include']
    original={(row['app_key'],row['color'],row['motion'],row['direction']):row for row in rows(ROOT/'gen9-asset-audit.csv')}
    updated={(row['app_key'],row['color'],row['motion'],row['direction']):row for row in rows(ROOT/'gen9-updated-source-audit.csv')}
    supplements=json.loads((ROOT/'supplement-gen9-20261020/manifest.json').read_text(encoding='utf-8'))
    candidates={(row['appKey'],row['color']):row for row in supplements['entries']}
    definition=ROOT/'supplement-gen9-20261020/sources/src/data/pokemon/species_info/gen_9_families.h'
    definitions=definition.read_text(encoding='utf-8')
    for species,label in [('POLTCHAGEIST','Poltchageist'),('SINISTCHA','Sinistcha')]:
        variants=('COUNTERFEIT','ARTISAN') if species=='POLTCHAGEIST' else ('UNREMARKABLE','MASTERPIECE')
        for variant in variants:
            block=definitions.split('[SPECIES_'+species+'_'+variant+'] =',1)[1].split('\n    [SPECIES_',1)[0]
            assert 'sPicTable_'+label+',' in block
    entries=[];ledger=[]
    unresolved=[]
    for appearance in scope:
        if appearance['app_key'] in MISSING_KEYS:
            unresolved.append(dict(appKey=appearance['app_key'],number=appearance['number'],missingCombinations=6,
             reason='Exact field-ride form source unavailable; base-form aliases are not the requested appearance',status='needs-user-disposition'))
            continue
        key=appearance['app_key'];groups={};sources={}
        for color in ('normal','shiny'):
            for motion,direction,suffix in [('idle','front','idle'),('walk','right','walk'),('walk','left','walk_left')]:
                name=color+'_'+suffix;case=(key,color,motion,direction)
                route_key=key;method='pinned-pmd-source';alias='';limitation=''
                if key in FOLLOWER_KEYS:
                    candidate=candidates[key,color];output=candidate['outputs'][suffix]
                    source=PROJECT/output['file'];assert sha(source)==output['sha256']
                    frames,durations=read_gif(source)
                    method='published-indexed-follower-palette'
                    limitation=''
                    evidence=dict(source_file=source.relative_to(PROJECT).as_posix(),source_sha256=sha(source),
                                  source_sheet=candidate['sourceSheet']['file'],source_sheet_sha256=candidate['sourceSheet']['sha256'])
                    if 'sourcePalette' in candidate:
                        evidence.update(source_palette=candidate['sourcePalette']['file'],source_palette_sha256=candidate['sourcePalette']['sha256'])
                else:
                    aliases={'poltchageist_artisan':'poltchageist_counterfeit','sinistcha_masterpiece':'sinistcha_unremarkable'}
                    if key in aliases:
                        route_key=aliases[key];method='shared-visible-form-source';alias=route_key
                        limitation='Upstream species definition shares visible art; underside authenticity mark not separately drawn'
                    row=original[route_key,color,motion,direction]
                    if case in updated and updated[case]['newly_available_structure']=='True':
                        row=updated[case];method='updated-exact-pmd-source'
                    assert row['status']=='structurally-valid',(case,row['status'])
                    source=ROOT/row['local_file'];assert sha(source)==row['sha256']
                    frames,durations=extract(source.parent,'Idle' if motion=='idle' else 'Walk',int(row['source_row']))
                    evidence=dict(source_file=source.relative_to(PROJECT).as_posix(),source_sha256=sha(source),
                                  xml_file=(source.parent/'AnimData.xml').relative_to(PROJECT).as_posix(),xml_sha256=row['xml_sha256'],
                                  source_revision=row['source_revision'],source_row=int(row['source_row']))
                dropped=clean_transparency(frames,key,color)
                if dropped:
                    limitation+='; removed alpha=3 stray pixel during explicit binary GIF conversion, original source unchanged'
                groups[name]=(frames,durations)
                sources[name]=dict(method=method,alias=alias,limitation=limitation,droppedTinyAlphaPixels=dropped,**evidence)
        exports,layout=normalized(groups)
        outputs={}
        for name,(frames,durations) in exports.items():
            target=OUT/key/(name+'.gif')
            color_count=len({pixel[:3] for frame in frames for pixel in frame.getdata() if pixel[3]})
            result=(save_gif(frames,durations,target) if color_count<=255 else save_per_frame_palette(frames,durations,target))
            result['file']=target.relative_to(PROJECT).as_posix()
            result['validation']=verify_candidate(target,frames,durations)
            result['source']=sources[name];outputs[name]=result
            color,motion=name.split('_',1)
            direction='left' if motion=='walk_left' else 'right' if motion=='walk' else 'front'
            ledger.append(dict(app_key=key,color=color,motion='idle' if motion=='idle' else 'walk',direction=direction,
                               method=sources[name]['method'],alias=sources[name]['alias'],file=result['file'],sha256=result['sha256'],
                               source_file=sources[name]['source_file'],source_sha256=sources[name]['source_sha256'],
                               duration_ms=result['durationMs'],source_frames=len(frames),decoded_frames=result['validation']['decodedFrames'],
                               dropped_tiny_alpha_pixels=sources[name]['droppedTinyAlphaPixels'],
                               limitation=sources[name]['limitation'],visual_review='pending',app_integrated=False))
        entries.append(dict(appKey=key,number=appearance['number'],region=appearance['region'],outputs=outputs,
                            layout=layout,status='prepared-for-review',visualReview='pending',productionReady=False))
    assert len(entries)==139 and len(ledger)==834 and not unresolved
    write_csv(ROOT/'gen9-source-resolution.csv',ledger)
    payload=dict(entries=entries,unresolved=unresolved,scopeForms=len(scope),missingCombinations=0,forms=len(entries),gifFiles=len(ledger),sourceMethods=dict(Counter(row['method'] for row in ledger)),
                 droppedTinyAlphaPixels=sum(row['dropped_tiny_alpha_pixels'] for row in ledger),
                 aliasEvidence=dict(file=definition.relative_to(PROJECT).as_posix(),sha256=sha(definition)),
                 sourceResolutionSha256=sha(ROOT/'gen9-source-resolution.csv'),appIntegrated=False,
                 note='Prepared review candidates. Aliases, source timing and explicit tiny-alpha conversion are recorded. No visual acceptance or app asset promotion.')
    (ROOT/'gen9-prepared-manifest.json').write_text(json.dumps(payload,ensure_ascii=False,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(json.dumps({k:payload[k] for k in ('forms','gifFiles','sourceMethods','droppedTinyAlphaPixels')},ensure_ascii=False))


if __name__=='__main__':
    main()
