import csv, json, hashlib, datetime
from pathlib import Path
from PIL import Image,ImageOps,ImageDraw
root=Path.cwd(); ed=root/'review-evidence/live-screenshots'
rows=list(csv.DictReader(open(root/'research/gen5-9-sprites/gen7-app-review-matrix.csv',encoding='utf-8-sig')))
keys=list(dict.fromkeys(r['key'] for r in rows))
assert len(rows)==942 and len(keys)==157
sha=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()
log=json.loads((ed/'capture-log.json').read_text())
log[0].update(phase='a',file='page-01-a.png',normalizationNote='First capture originally logged as b; original file was renamed to a before the second capture. Timestamp preserved.')
notes=[
'Rattata/Raticate poses change; caps retain hats. Totem source scale matches base form.',
'Cap variants retain correct hats and opposing walk direction; static idle sources are intentional.',
'Raichu and Ninetales poses change. Sandshrew/Sandslash shiny palette review candidates remain.',
'Diglett/Dugtrio walking shows earth mounds, a source-art behavior. Other forms render coherently.',
'Graveler/Golem/Grimer/Muk pose changes are visible; Exeggutor tall form fits.',
'Marowak/Totem, Zygarde, Rowlet and Dartrix display coherent poses. Unlit bone is retained source art.',
'Decidueye through Popplio show coherent direction and pose differences.',
'Brionne/Primarina/Pikipek and flying Trumbeak/Toucannon are visible; static idle sources remain intentional.',
'Yungoos through Charjabug render coherently; Gumshoos/Totem static idle is intentional.',
'Vikavolt/Totem, Crabrawler, Crabominable and Oricorio baile show pose differences.',
'Oricorio variants, Cutiefly and Ribombee wings/steps change coherently.',
'Ribombee Totem, Rockruff and three Lycanroc forms retain form/color/direction distinctions.',
'Wishiwashi solo, Mareanie, Toxapex, Mudbray and Mudsdale show pose changes.',
'Dewpider/Araquanid/Totem/Fomantis/Lurantis remain coherent, including bubbles and legs.',
'Lurantis Totem through Salazzle show distinct normal/shiny and correct source crawl directions.',
'Salazzle Totem through Steenee show pose changes. Bounsweet/Steenee shiny leaf palette appears bluer than reference.',
'Tsareena through Wimpod render coherently. Tsareena shiny leaf palette appears bluer than reference.',
'Golisopod through Type: Null render coherently. Sandygast flattened walking mound is retained source behavior.',
'Silvally normal/fighting/flying/poison/ground render coherently. Apparent shiny right/left head mismatch was disproved by crop and all four source walk frames.',
'Silvally rock/bug/ghost/steel/fire loaded completely in samples B/C; sample A was an incomplete navigation-load capture and is excluded.',
'Silvally water/grass/electric/psychic/ice preserve accent colors and opposing walk directions.',
'Silvally dragon/dark/fairy and Minior render. Meteor shiny source/reference conflict remains an art hold, not a conversion defect. Shiny core one-frame clips are intentional.',
'Minior orange/yellow/green/blue/indigo normal pose changes are visible. Intentional one-frame shiny cores are not treated as broken animation.',
'Minior violet, Komala, Turtonator and Togedemaru/Totem render coherently. Komala native rear-facing left view and log are visible.',
'Mimikyu/Totem, Bruxish, Drampa and Dhelmise show pose changes. Dhelmise thin side silhouettes are intact.',
'Jangmo-o, Hakamo-o, Kommo-o/Totem and Tapu Koko preserve colors and directions; sampled walk/bob poses differ.',
'Tapu Lele/Bulu/Fini, Cosmog and Cosmoem render coherently; sampled bob/pose differences are visible.',
'Solgaleo/Lunala/Nihilego/Buzzwole/Pheromosa show clear walk/wing/tentacle changes; all forms fit.',
'Xurkitree/Celesteela/Kartana/Guzzlord/Necrozma show pose changes. Source sprite sizes vary; no native Windows scale conclusion is made.',
'Necrozma dusk/dawn, Magearna/original and Marshadow show coherent forms and sampled pose differences. Art style/palette differences are not conversion defects by this pass.',
'Poipole/Naganadel/Stakataka/Blacephalon/Zeraora show coherent motion samples. Stakataka symmetric silhouette limits anatomical direction judgment.',
'Meltan/Melmetal render with copper shiny distinctions and opposing side views. Meltan side-on nut appears as a bar by source perspective.'
]
pages=[]
for p in range(1,33):
 ks=keys[(p-1)*5:p*5]; rr=[r for r in rows if r['key'] in ks]
 accepted=['b','c'] if p==20 else ['a','b']
 shots=[]
 for phase in accepted:
  rec=next(x for x in log if x['page']==p and x['phase']==phase)
  f=ed/rec['file']; assert f.exists()
  shots.append({'phase':phase,'capturedAt':rec['at'],'path':str(f.relative_to(root)),'sha256':sha(f),'visuallyInspected':True,'allCasesVisible':True})
 pages.append({'page':p,'url':f'http://127.0.0.1:8787/review-evidence/live/page-{p:02}.html','keys':ks,'caseCount':len(rr),'caseIds':[f"{r['key']}|{r['color']}|{r['motion']}|{r['direction']}" for r in rr],'status':'visually-time-sampled-twice','acceptedScreenshots':shots,'observation':notes[p-1]})
assert sum(p['caseCount'] for p in pages)==942
assert sum(len(p['acceptedScreenshots']) for p in pages)==64
# Verify pinned matrix hashes without modifying any source asset.
assets={r['asset']:r['sha256'] for r in rows}; refs={r['referenceImage']:r['referenceSha256'] for r in rows}
assert all(sha(root/p)==h for p,h in {**assets,**refs}.items())
# Rebuild the diagnostic contact sheet with dynamic canvas dimensions, replacing the earlier clipped draft.
base=root/'assets/pokemon/gen7/silvally_normal'
items=[('shiny_idle.gif','shiny idle frame 0',False,[0]),('shiny_walk.gif','shiny walk right',False,list(range(4))),('shiny_walk.gif','shiny walk left (mirror)',True,list(range(4)))]
canvas=Image.new('RGB',(1320,830),'#eef2f5'); draw=ImageDraw.Draw(canvas)
draw.text((18,12),'Silvally normal form: source frames, zero-based IDs. Yellow head/mane; white horn crest.',fill='black')
y=50
for fn,label,mirror,ids in items:
 draw.text((18,y),label+' | '+str((base/fn).relative_to(root)),fill='black'); y+=25
 im=Image.open(base/fn)
 for j,i in enumerate(ids):
  im.seek(i); f=im.convert('RGBA'); f=ImageOps.mirror(f) if mirror else f
  f=f.resize((f.width*4,f.height*4),Image.Resampling.NEAREST)
  x=20+j*320;canvas.paste(f,(x,y),f);draw.text((x,y+f.height+4),f'frame {i}',fill='black')
 y+=220
canvas.save(ed/'silvally-normal-frames.png')
result={
 'schemaVersion':1,'sourceCommit':'37986aa3a53aabbcd0c650ecc898086aa5dfe948','reviewer':'dot-cloud-visual','status':'complete-time-sampled-browser-review',
 'completedAt':datetime.datetime.now(datetime.timezone.utc).isoformat(),
 'coverage':{'forms':157,'cases':942,'pages':32,'acceptedScreenshots':64,'totalGalleryCaptures':65,'excludedIncompleteCaptures':1,'uniqueAssetFiles':len(assets),'referenceFiles':len(refs),'sourceAndReferenceHashesMatch':True},
 'method':{'environment':'dot cloud Linux Chrome cdp, visible tab 10','browserApi':'mcp__cua_repl','visualEvidence':'Actual full-page browser screenshots, each inspected by reviewer; no headless render substitutes. Two accepted samples per page separated by useful review/tool work.','caseDefinition':'normal/shiny x idle-front/walk-right/walk-left','continuouslyObservedPlayback':False,'preciseSpeedAndSeamlessLoopsValidated':False,'nativeWindowsWinFormsOrDpiValidated':False,'allAnimatedCasesProvedDifferentBetweenSamples':False,'interpretation':'All 942 cases were seen at two real playback times. Pose changes were observed across the gallery, but same-phase sampling and intentional one-frame sources do not prove or disprove individual motion. No new confirmed sprite rendering/mapping defect was found by this live pass. Existing art/reference holds remain holds.'},
 'findings':[
 {'id':'LIVE-SILVALLY-RESOLVED','status':'resolved-concern-not-defect','keys':['silvally_normal'],'detail':'Initial small overview suggested shiny right walk head was white. Enlarged actual screenshot and source frames 0,1,2,3 show both directions have pale-yellow head/mane and white horn crest. Both directions use the same shiny_walk.gif; left is a horizontal CSS mirror. Concern withdrawn.','asset':'assets/pokemon/gen7/silvally_normal/shiny_walk.gif','sha256':assets['assets/pokemon/gen7/silvally_normal/shiny_walk.gif'],'evidence':['review-evidence/live-screenshots/silvally-live-a-crop.png','review-evidence/live-screenshots/silvally-normal-frames.png']},
 {'id':'LIVE-LOAD-RESOLVED','status':'excluded-incomplete-sample','page':20,'detail':'Navigation sample A contained blank images while loading. Samples B/C loaded all 40 images and were visually inspected in full; no persistent missing-image defect.','excludedEvidence':'review-evidence/live-screenshots/page-20-a.png'},
 {'id':'LIVE-PALETTE-HOLD','status':'art-reference-review-candidate','keys':['sandshrew_alola','sandslash_alola','bounsweet','steenee','tsareena'],'color':'shiny','detail':'Visible source/reference palette differences remain art-review candidates. This live sample does not establish an integration/conversion error. See static results for frame-level findings.'},
 {'id':'LIVE-MINIOR-SOURCE-HOLD','status':'source-art-reference-conflict','keys':['minior_meteor'],'color':'shiny','detail':'Silver/charcoal shiny meteor source differs from brown reference. Parent independently confirmed SpriteCollab original is itself silver; not classified as conversion defect.'},
 {'id':'LIVE-STATIC-SOURCES','status':'intentional-source-behavior','detail':'One-frame idle clips and shiny Minior core clips were not labeled broken merely because static. Totem size and Windows runtime scale remain outside this browser-only determination.'}
 ],
 'pages':pages,
 'excludedScreenshots':[{'path':'review-evidence/live-screenshots/page-20-a.png','reason':'Incomplete loading snapshot; replaced by accepted samples B and C.'}],
 'captureLog':'review-evidence/live-screenshots/capture-log.json',
 'captureLogNormalization':'First capture logged phase b without filename; file was renamed page-01-a.png before second capture. Original timestamp retained in page 1 accepted evidence.',
 'finalVisibleDeliverable':{'url':'http://127.0.0.1:8787/index.html','title':'포켓치 7세대 검수 결과','browserTab':'10','visuallyVerified':True,'markDeliverableSucceeded':True,'evidence':'review-evidence/live-screenshots/final-index.png'}
}
(root/'review-evidence/live-results.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
print(json.dumps({'coverage':result['coverage'],'result':'review-evidence/live-results.json','bytes':(root/'review-evidence/live-results.json').stat().st_size},ensure_ascii=False))
