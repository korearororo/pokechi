import json,csv,hashlib
from pathlib import Path
from collections import Counter
from PIL import Image
ROOT=Path(__file__).resolve().parents[2]
P=ROOT/'review-evidence/rare'
manifest=json.loads((P/'case-manifest.json').read_text())
rows={f"{r['key']}|{r['color']}|{r['motion']}|{r['direction']}":r for r in csv.DictReader(open(ROOT/'research/gen5-9-sprites/gen7-app-review-matrix.csv'))}
prepared={e['appKey']:e for e in json.loads((ROOT/'research/gen5-9-sprites/gen7-prepared-manifest.json').read_text())['entries']}
notes={
 'tapu_koko':'Yellow shell and orange crest in normal, black shell and paler orange in shiny, remain distinct through four front idle and four side-motion frames. Mirrored left faces oppose right correctly. Narrow front crest is the head-on source pose, not cropping.',
 'tapu_lele':'Pink normal and black-shell/coral-hair shiny preserve the shell, curls and face across eight idle and five side-motion frames. Mirrored left faces oppose right correctly.',
 'tapu_bulu':'Red normal versus black-shell shiny, gold extremities and horned shell are coherent in all four idle and four side frames. Narrow side shell is a consistent perspective change.',
 'tapu_fini':'Purple normal versus black-shell shiny retain pale blue hair and mermaid shell through four idle and four side frames. Mirrored side orientation is correct.',
 'cosmog':'Dark violet body, cyan cloud puffs and yellow accents are preserved through six idle and seven side-motion frames. Subtle green/coral facial highlight distinction between normal/shiny is visible; references are themselves very similar.',
 'cosmoem':'Gold shell with blue normal versus red/pink shiny core details is recognizable in all four idle and ten side frames. Native side views are nearly symmetric as expected for the compact shell; no broken frame observed.',
 'solgaleo':'White/gold normal and red/gold shiny retain lion mane, blue face and long tail through eight idle and four side gait frames. Source proportions and mirrored direction remain coherent.',
 'lunala':'Purple/white normal and red/pink shiny preserve crescent wings, gold rim and central body through four idle and four side wing-flap frames. Enlarged exact-reference inspection confirms the shiny reference also has pink/dark-magenta skeleton and chest; initial concern about red bones is resolved as non-defect.',
 'nihilego':'Pale blue/white normal and cream/yellow shiny jellyfish colors remain coherent through seven idle and seven side frames. Tentacle changes form a complete source cycle, with no isolated corrupt frame.',
 'buzzwole':'Red/black normal and green-accent shiny preserve muscular insect form through 24 idle flex/turn frames and six wing-flap side frames. The idle source deliberately turns partly sideways in the final pose; this is not a substituted walk-left asset. Tan wing shading is a source-art choice, not a proven palette error.',
 'pheromosa':'Cream/gold normal and white/black shiny retain long antennae, fine limbs and flowing shell through four idle and four native side gait frames. Native directions oppose correctly.',
 'xurkitree':'Black normal and blue shiny cable bodies retain white star heads and orange finger tips through fourteen idle and eight native side-motion frames. Short cyan electric flash frames are deliberate consecutive source effects, not transparency corruption.',
 'celesteela':'Dark green-gray normal and pale mint/white shiny preserve bamboo body, detached-looking arms and central face. Four idle and twelve native side frames are intact; side perspective makes the body triangular.',
 'kartana':'White paper silhouette with yellow/orange normal versus pale-blue/dark-blue shiny accents is preserved in all six idle and six native side frames. Tiny edge-on side profile and folded legs are source poses; these sheets do not establish application display size/readability.',
 'guzzlord':'Dark gray/gold normal and white/orange shiny preserve cyan mouth and multiple arms through fourteen idle and four side frames. Side pose stretches horizontally. Contact-sheet auto-scaling makes it look much shorter; actual union heights are 55px idle and 51px walk on a shared 111px canvas, so the sheet alone does not establish a scale bug.',
 'necrozma':'Black/dark-gray normal and indigo shiny preserve angular prism head, large hands and jointed limbs through eleven idle and eleven side frames. Normal native-left and shiny mirrored-left directions oppose right correctly.',
 'necrozma_dusk':'Correct Dusk Mane lion fusion, pale yellow/black normal and pink/blue shiny. Idle has one supplied static frame; three-frame native side walks show distinct limb poses. This is the documented indexed-follower supplement, not a decode failure. Real-time idle motion cannot be claimed.',
 'necrozma_dawn':'Correct Dawn Wings bat fusion, pale blue/black normal and pink/blue shiny. Idle has one supplied static frame; three-frame native side walks remain coherent. This is the documented indexed-follower supplement, not a decode failure. Real-time idle motion cannot be claimed.',
 'magearna':'Silver/cream and gold normal versus mostly gray/silver shiny preserve mechanical rabbit head and bell-shaped body through two idle and four native side frames. Reference color distinction remains recognizable.',
 'magearna_original':'Original Color red/gold normal and dark-gray/gold shiny skirts and ears are preserved in two idle and four native side frames. Fine body highlights are warmer/pinker than reference, consistent with source shading; no definite swapped-form/color defect found.',
 'marshadow':'Review required: normal and shiny are visibly different drawings, including eye size/expression, head shape and body proportions, not a shared silhouette recolor. Both lack the clearly green normal/purple shiny top flame shown in the exact references; visible sprite flame/body palette is near-neutral gray. Every decoded frame is intact and both side directions are correct. This is an upstream-art consistency/reference mismatch, not a proven application transform or file corruption.',
 'poipole':'Purple/magenta normal and white/gold shiny preserve bulb head, three spikes, face and small tail through four idle and eight mirrored side-motion frames. No anomalous frame or reversed direction observed.',
 'naganadel':'Purple/magenta normal and black/yellow shiny preserve wings, segmented abdomen and stinger through seven idle and four side flight frames. Horizontal flight pose is a coherent source animation, with correct mirrored direction.',
 'stakataka':'Gray normal and gold shiny preserve stacked-stone tower and blue eyes. Twelve idle frames retract the legs into a stationary tower while eyes blink at different heights; four side frames extend legs for walking. Closed idle pose is coherent, not missing leg data.',
 'blacephalon':'White normal and dark-blue shiny head/ruff retain cyan/magenta/yellow accents through ten idle and eight native side frames. Native left/right preserve asymmetric limb colors rather than indiscriminately mirroring them.',
 'zeraora':'Yellow/cyan normal and white/cyan shiny preserve pointed ears, muzzle, claws and long back tuft through six idle and four native running frames. Directions and major shiny distinctions remain coherent.',
 'meltan':'Gold normal versus copper shiny nut and red normal versus blue shiny wire tail remain distinct through two idle and thirteen side frames. The nut is intentionally edge-on in side view, leaving a thin upright silhouette; not an incomplete front crop.',
 'melmetal':'Silver liquid-metal body and dark shoulder nuts stay coherent, with gold normal versus copper shiny head and red/blue tail detail. Seven idle and four side frames preserve the body/arm geometry and correct mirrored direction.'
}
assert set(notes)=={x['key'] for x in manifest}
for x in manifest:
 k=x['key'];x['visualStatus']='review-required-source-art-consistency' if k=='marshadow' else 'static-visual-pass'
 x['inspection']='Every decoded frame in the six-case sheet was directly viewed with view_image; no real-time playback performed by this worker.'
 x['observations']=notes[k]
 x['uncertainty']='No application UI, card layout, DPI, live animation timing or motion-to-idle transition was inspected. Contact-sheet sprites are union-cropped and individually nearest-neighbor scaled, so apparent sheet size is not runtime size.'
 if k=='marshadow':x['uncertainty']+=' Reference mismatch and source drawing differences are directly visible; whether to accept the upstream art or replace/recolor it requires an art decision. No correction was made.'
 if k.startswith('necrozma_'):x['uncertainty']+=' Single-frame idle is a documented source limitation, not proof of a stalled animation.'
 x['referenceSourceUrl']=rows[x['caseId']]['referenceSourceUrl']
 x['assetHashMatchesMatrix']=x['actualSha256']==x['expectedSha256']
 x['referenceHashMatchesMatrix']=x['referenceSha256']==x['referenceExpectedSha256']
 x['sheetSha256']=hashlib.sha256((ROOT/x['sheet']).read_bytes()).hexdigest()
 x['sourceProvenance']=prepared[k]['sources'][x['color']+'_'+x['motion']+('_left' if x['directionMethod']=='native-left' else '')]
 x['additionalEvidence']=[]
 if k in ['lunala','marshadow','magearna_original']:
  fp=P/(k+'-detail.png');x['additionalEvidence']=[{'file':str(fp.relative_to(ROOT)),'sha256':hashlib.sha256(fp.read_bytes()).hexdigest(),'scope':'Exact references plus idle F0 and right-walk F0 at enlarged pixel scale; all other frames reviewed in full sheet.'}]
issues=[{
 'id':'RARE-MARSHADOW-ART-01','key':'marshadow','severity':'review-required','classification':'source-art consistency and exact-reference palette mismatch','confidence':'High confidence in observed drawing/palette mismatch; unresolved acceptability and corrective action.',
 'caseIds':[x['caseId'] for x in manifest if x['key']=='marshadow'],
 'observed':notes['marshadow'],
 'evidence':['review-evidence/rare/marshadow.png','review-evidence/rare/marshadow-detail.png'],
 'measurements':{'normal_idle_union_pixels':[17,26],'shiny_idle_union_pixels':[15,23],'normal_walk_union_pixels':[17,25],'shiny_walk_union_pixels':[13,24],'canvas_pixels':[31,31],'normal_idle_frame_count':7,'shiny_idle_frame_count':8,'normal_idle_F0_neutral_body_rgb':[[104,104,108],[81,81,86],[64,64,69],[35,35,39]],'shiny_idle_F0_neutral_body_rgb':[[97,97,97],[77,79,80],[44,46,47]],'reference_normal_top_flame_rgb':[[106,128,109],[44,62,48],[83,97,85]],'reference_shiny_top_flame_rgb':[[126,102,132],[52,43,63],[88,76,102]]},
 'recommendation':'Keep visual acceptance pending for these six cases. Compare and select a consistent normal/shiny source pair, preserving exact origin and hashes; do not silently recolor or replace during this review.'
}]
report={'schema':'pokechi.gen7.static-visual-review.v1','reviewDate':'2026-10-16','sourceCommit':'37986aa3a53aabbcd0c650ecc898086aa5dfe948','reviewer':'rare-sprite-visual-review-worker','scope':{'firstKeyIndexZeroBased':129,'lastKeyIndexZeroBased':156,'keys':28,'cases':168,'range':'tapu_koko through melmetal'},'method':{'kind':'all-frame static visual review','allFrameSheetsViewed':28,'extraDetailSheetsViewed':3,'everyMatrixCaseRendered':True,'everyDecodedFrameVisuallyInspected':True,'leftDirectionsRenderedPerMatrix':True,'exactNormalShinyReferencesBesideCases':True,'realtimePlaybackPerformed':False,'applicationUiInspected':False,'runtimeAssetsModified':False,'runtimeCodeModified':False,'pushed':False,'scaleCaution':'Contact-sheet presentation union-crops images and uses per-block integer nearest-neighbor scaling. Do not infer application size/placement from sheet sizes.'},'summary':{'staticVisualPassCases':162,'reviewRequiredCases':6,'confirmedFileHashMismatchCases':0,'confirmedReferenceHashMismatchCases':0,'decodedFrameInstancesAcrossCases':sum(x['frames'] for x in manifest),'uniqueAssetFiles':len({x['asset'] for x in manifest}),'referenceFiles':len({x['referenceImage'] for x in manifest}),'singleFrameIdleCases':[x['caseId'] for x in manifest if x['motion']=='idle' and x['frames']==1]},'issues':issues,'resolvedConcerns':[{'key':'lunala','status':'not-a-defect','reason':'Enlarged exact shiny reference confirms pink/dark-magenta skeleton and chest. Sprite red/pink bones are not a demonstrated incorrect shiny recolor.','evidence':'review-evidence/rare/lunala-detail.png'},{'key':'guzzlord','status':'not-a-demonstrated-scale-defect','reason':'Sheet uses 2x idle and 1x wide walk crops. Actual union heights 55px and 51px on shared 111px canvases; apparent sheet height disparity is not application evidence.'}],'cases':manifest}
assert len(manifest)==168 and all(x['assetHashMatchesMatrix'] and x['referenceHashMatchesMatrix'] for x in manifest)
(ROOT/'review-evidence/rare-results.json').write_text(json.dumps(report,indent=2,ensure_ascii=False)+'\n')
(P/'observations.json').write_text(json.dumps({k:{'status':'review-required-source-art-consistency' if k=='marshadow' else 'static-visual-pass','note':v} for k,v in notes.items()},indent=2,ensure_ascii=False)+'\n')
print(json.dumps(report['summary'],indent=2));print('WROTE',ROOT/'review-evidence/rare-results.json')
