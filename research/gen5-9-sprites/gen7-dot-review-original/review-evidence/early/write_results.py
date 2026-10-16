import json,datetime,hashlib
from collections import Counter
from pathlib import Path
R=Path('/workspace/scratch/a4c784c6e80d/pokechi-gen7-review');D=R/'review-evidence/early';cases=json.load(open(D/'cases.json'))
notes={
'rattata_alola':'Dark gray/blue normal and burgundy shiny coats, pale muzzle, whiskers and curled tail remain recognizable through the crouch/run phases.',
'raticate_alola':'Bulky cheeks, pale belly and curled tail are retained; normal slate/tan and shiny burgundy/pink remain distinct through bob and leap phases.',
'raticate_totem_alola':'Same visible cheek/body silhouette and exact GIF bytes as raticate_alola. The source asset contains no independent Totem enlargement.',
'pikachu_original_cap':'Original red/white cap with green front detail is retained in front and native left/right poses; shiny changes the body toward orange.',
'pikachu_hoenn_cap':'Hoenn dark/red cap and small green front detail are retained; body/tail and native opposite-side poses remain consistent.',
'pikachu_sinnoh_cap':'Sinnoh dark crown, red cap band and blue front detail remain visible; shiny body recolor does not replace the cap palette.',
'pikachu_unova_cap':'Unova light cap front and blue detail remain visible; three walk poses face their labeled directions.',
'pikachu_kalos_cap':'Kalos red cap with light curved front motif remains visible; shiny body is orange and opposing native poses are coherent.',
'pikachu_alola_cap':'Alola cap light/blue diagonal front detail remains present in both directional walks; normal/shiny body distinction remains clear.',
'pikachu_partner_cap':'Partner cap green front mark and red/white cap are present; low native resolution limits logo detail but no opposite-side cap swap is visible.',
'raichu_alola':'Long ear curls and surfboard-like tail are intact; golden normal and brown/orange shiny match their reference color roles. Native left/right tail perspectives are coherent.',
'sandshrew_alola':'Ice-shell tiles, pale belly in normal and blue belly in shiny are recognizable. Shiny shell is markedly gray rather than the blue ice-shell hue in the provided reference; see palette finding EARLY-P01.',
'sandslash_alola':'Ice spikes, long claws and face survive all four walk phases. Shiny face/body darkening is considerably weaker/paler than in the provided reference; see palette finding EARLY-P02.',
'vulpix_alola':'White body, curled head tuft and grouped tails remain visible. Shiny uses lavender highlights; native left/right running poses have matching anatomy and colors.',
'ninetales_alola':'Pale blue normal and lavender shiny flowing hair/tails remain distinct. All 14 idle frames and four walking phases were viewed; no cut-off tail or mismatched directional recolor is visible.',
'diglett_alola':'Idle shows the gold hair tufts, brown/orange body and shiny blue nose. Walking renders only moving earth with the body fully submerged, so facing cannot be established from anatomy.',
'dugtrio_alola':'Idle has three heads with blond hair; shiny body/nose recolor is present. Walking renders only earth mounds and hides all three heads in every phase; facing cannot be established from anatomy.',
'meowth_alola':'Forehead coin, whiskers and curled tail remain recognizable. Normal gray and shiny blue/purple, including darker paw/tail accents, remain consistent across native sides.',
'persian_alola':'Round face, forehead gem and curled tail remain recognizable. Shiny blue/lilac recolor is consistent; idle is a single static front pose.',
'geodude_alola':'Brow/hair magnet details and arm shapes remain present; normal gray and orange shiny remain distinct. Arm phase changes and mirrored side pose are coherent.',
'graveler_alola':'Rocky body, raised arms and yellow accents remain visible. Four side-walk phases and all 14 idle frames preserve gray normal versus orange shiny.',
'golem_alola':'Back cannon, beard and rocky shell remain recognizable. Normal source palette is bluer/golder than the subdued reference rendering; shiny orange shell is distinct. No contradictory color frame or wrong-facing walk was seen.',
'grimer_alola':'Green normal versus purple shiny and yellow mouth band remain consistent; changing lower-body blobs preserve face orientation on both sides.',
'muk_alola':'Multicolor yellow/blue/pink bands remain present; normal green head changes to lavender-gray in shiny. Native sides retain the arm and band arrangement without a visible palette discontinuity.',
'exeggutor_alola':'Tall neck, palm crown and tail head fit within every viewed canvas. Normal brown/green and shiny yellow/brown-red remain distinct. Native sides preserve the tail on the rear side.',
'marowak_alola':'Alolan skull mark, dark normal body and blue shiny body remain present. The bone is unlit in all provided frames, unlike the reference flame effect; this is a source-art difference, not evidence of failed GIF compositing.',
'marowak_totem':'Same visible Alolan skull/body and exact GIF bytes as marowak_alola, including an unlit bone. The source asset contains no independent Totem enlargement.',
'zygarde_10':'Dog form, long green/cyan neck extension and asymmetric leg markings are retained. Black/green normal becomes white/cyan shiny. All 14 idle phases and native walks remain coherent.',
'rowlet':'Round owl body, bow tie and face discs are clear; tan normal and mint shiny stay distinct through bobbing and four step phases.',
'dartrix':'Swept leaf fringe, bow tie and white wing panels remain visible; asymmetric native sides are coherent. Brown/green normal becomes charcoal/blue shiny.',
'decidueye':'Hood, orange face/bow and spotted wing cloak remain visible. Green/tan normal and blue/charcoal shiny are consistent. Side poses are extremely narrow/hood-dominant; enlarged inspection retains opposite-facing side features.',
'litten':'Dark normal versus white shiny body, red/orange markings and forked tail remain recognizable throughout five run phases.',
 'torracat':'Neck bell, large head and raised tail are retained; black normal regions become white in shiny while orange/red fur remains consistent. Mirrored walking phases face correctly.',
'incineroar':'Head tufts, chest, fiery belt and tail remain visible; shiny pale regions replace normal dark fur without losing the red body pattern or native facing.',
'popplio':'Round nose, neck frill and flippers remain recognizable. Bright-blue normal and indigo shiny retain matching two-frame idle and four-step anatomy.',
'brionne':'Head frills, waist skirt and flippers remain visible; blue normal and purple shiny retain the same five walk phases and opposing mirrored direction.',
'primarina':'Long hair, star/ruff details and tail remain intact across all six idle and seven movement frames. Shiny changes hair to pale gold with pink/cream accents; native left/right swim-like motion is coherent.',
'pikipek':'Crest, long beak, dark body and pale face remain intact through hopping phases. Shiny pink crest and green eye-area accents remain consistent on both mirrored sides.',
 'trumbeak':'Long beak and crest remain present; walking is represented as three flying/flapping poses. Shiny has a pink beak/green-gray body. Idle is a single wings-spread front pose.',
 'toucannon':'Large multicolor bill, white chest and blue feet remain intact; shiny bill shifts to violet/pink. Native walks preserve bill shape and direction; idle is a single front pose.',
'yungoos':'Long low body and bright head/back stripe remain visible. Normal yellow stripe changes to pink/lilac in shiny; all 14 idle frames and four mirrored walk phases were inspected.',
'gumshoos':'Upright mongoose form and broad hair crest remain visible; normal tan/gold and shiny reddish/pink remain distinct. Idle is a single front pose and walking uses three compact poses.',
'gumshoos_totem':'Same compact mongoose silhouette and exact GIF bytes as gumshoos. The source asset contains no independent Totem enlargement; idle is a single front pose.',
'grubbin':'Pale segmented body and large mandibles remain visible; yellow/orange normal accents become red shiny accents. Native sides and four movement phases are coherent.',
'charjabug':'Box-like segmented shell, face panel and mandibles remain visible. Green normal and red shiny remain distinct through two idle and six movement frames.',
'vikavolt':'Mandibles, wing plates and flying silhouette remain intact throughout 12 idle and 16 side-motion phases. Blue/yellow normal versus silver/light-green shiny remains consistent; no clipped antenna or wing was seen.',
'vikavolt_totem':'Same flying mandibles/wing silhouette and exact GIF bytes as vikavolt. The source asset contains no independent Totem enlargement; all 12 idle/16-per-side phases were viewed.',
'crabrawler':'Asymmetric eye stalk/hair and large gloves remain visible; blue normal gloves become orange-red shiny gloves. Native left/right images retain the asymmetric view consistently.',
'crabominable':'Large furry claws, face and yellow head tuft remain recognizable. Blue normal claw pads become pink/red shiny; four phases preserve all extremities.',
'oricorio_baile':'Raised fan-wing idle and compact walk retain the red/black dancing form. Shiny reverses the dominant red/black roles consistently across native left/right poses.',
'oricorio_pom_pom':'Pom-poms, yellow/cream body and pink beak/feet remain intact. All 16 idle and 12-per-side phases were viewed; shiny white pom-poms remain distinct with pale yellow body.',
'oricorio_pau':'Head fan, flower-like wrists and skirt remain visible. Normal pink body/cream skirt changes to cream body/pink skirt in shiny, consistently across the native side poses.',
'oricorio_sensu':'Fan sleeves, head ornament and purple normal/cyan shiny body remain visible. Nine idle dance poses and four native side phases fit the canvas and preserve their color roles.'
}
totems={'raticate_totem_alola':'raticate_alola','marowak_totem':'marowak_alola','gumshoos_totem':'gumshoos','vikavolt_totem':'vikavolt'}
findings=[
 {'id':'EARLY-P01','kind':'palette-review-candidate','severity':'review','confidence':'medium','key':'sandshrew_alola','color':'shiny','motions':['idle-front','walk-right','walk-left'],'observation':'The provided shiny reference retains an icy blue shell while changing the belly to blue. In the actual GIF frames, the shell shifts to noticeably gray/slate and the belly is blue. This is visible in all three shiny cases.','disposition':'Needs art/source approval or a palette correction decision; not a proven runtime or mapping defect.','evidence':['review-evidence/early/11-sandshrew_alola.png','review-evidence/early/sandshrew-sandslash-colors.png']},
 {'id':'EARLY-P02','kind':'palette-review-candidate','severity':'review','confidence':'medium','key':'sandslash_alola','color':'shiny','motions':['idle-front','walk-right','walk-left'],'observation':'The provided shiny reference has noticeably dark blue/teal face and body. Actual shiny frames shift some blue tones but stay very pale overall, so the normal/shiny distinction is weaker than the supplied reference. Spikes and claws are intact.','disposition':'Needs art/source approval or a palette correction decision; stylized shading may account for part of the difference.','evidence':['review-evidence/early/12-sandslash_alola.png','review-evidence/early/sandshrew-sandslash-colors.png']},
 {'id':'EARLY-T01','kind':'totem-size-open','severity':'pending-runtime-check','keys':list(totems),'observation':'All six cases of each of the four Totem forms use byte-identical GIFs to their ordinary form, with the same native canvas dimensions. No independent size distinction is present in source imagery.','disposition':'Parent must verify whether app rendering applies an approved Totem scale; this frame review cannot establish a display-size defect.','evidence':['review-evidence/early/02-raticate_totem_alola.png','review-evidence/early/26-marowak_totem.png','review-evidence/early/42-gumshoos_totem.png','review-evidence/early/46-vikavolt_totem.png']},
 {'id':'EARLY-S01','kind':'static-idle-source-observation','severity':'informational','observation':'24 idle color cases contain one source frame: seven Pikachu caps, Alolan Persian, Trumbeak, Toucannon, Gumshoos and Totem Gumshoos.','disposition':'Do not call these idle clips animated. Static source imagery is not itself an integration defect.'},
 {'id':'EARLY-B01','kind':'burrow-walk-source-observation','severity':'informational','keys':['diglett_alola','dugtrio_alola'],'observation':'All normal/shiny right/left walking frames show earth mounds with the Pokemon bodies fully submerged. Left/right transform/native source was shown, but anatomical facing is not visible.','disposition':'Source behavior requires acceptance if the user expects the Pokemon body to remain visible while moving; not classified as a decode or mapping defect.'},
 {'id':'EARLY-M01','kind':'reference-effect-difference','severity':'informational','keys':['marowak_alola','marowak_totem'],'observation':'All source poses have an unlit bone, whereas the supplied reference depicts green fire. The Alolan skull/body identity is retained.','disposition':'Source-art difference; no claim that the app lost an effect.'}
]
reviewed='2026-10-16T03:17:00Z'
for r in cases:
 k=r['key'];r['caseId']=f"{k}:{r['color']}:{r['motion']}:{r['direction']}"
 r['visualInspection']='completed-all-decoded-frames'
 r['visualMethod']='view_image of reference-plus-full-frame contact sheets; nearest-neighbor native pixels x3; horizontal-mirror applied only where matrix declares it'
 r['reviewedAt']=reviewed;r['reviewer']='dot cloud visual reviewer early range'
 r['hashVerified']=r['expectedSha256']==r['actualSha256'] and r['expectedReferenceSha256']==r['actualReferenceSha256']
 r['frameSheetOutcome']='no-visible-defect-observed'
 r['referenceComparison']=notes[k]
 r['findingIds']=[]
 if k in ['sandshrew_alola','sandslash_alola'] and r['color']=='shiny':
  r['frameSheetOutcome']='palette-review-needed';r['findingIds'].append('EARLY-P01' if k=='sandshrew_alola' else 'EARLY-P02')
 if k in totems:
  r['frameSheetOutcome']='source-appearance-reviewed-totem-size-open';r['findingIds'].append('EARLY-T01');r['byteIdenticalBaseForm']=totems[k]
 if r['frameCount']==1:r['findingIds'].append('EARLY-S01')
 if k in ['diglett_alola','dugtrio_alola'] and r['motion']=='walk':r['findingIds'].append('EARLY-B01')
 if k in ['marowak_alola','marowak_totem']:r['findingIds'].append('EARLY-M01')
 r['frameIntegrity']='No visible clipped extremity, opaque corruption, empty frame, or anomalous normal/shiny frame was observed in the displayed phases.'
 r['directionInspection']='Front-fixed source pose reviewed.' if r['motion']=='idle' else ('Only the earth mound is visible; anatomical facing cannot be verified.' if k in ['diglett_alola','dugtrio_alola'] else f"All shown walking phases face {r['direction']}; opposite-side colors and silhouettes were compared.")
 r['runtimeAnimationReviewed']=False;r['nativeWinFormsUiReviewed']=False;r['cardLayoutReviewed']=False
 r['animationObservation']='Single-frame static idle source.' if r['frameCount']==1 else 'All decoded phase frames and their declared durations were inspected; real-time playback smoothness, speed and loop cadence remain unverified.'
 r['evidenceSha256']=hashlib.sha256((R/r['sheet']).read_bytes()).hexdigest()
result={
 'schemaVersion':1,'sourceCommit':'37986aa3a53aabbcd0c650ecc898086aa5dfe948','matrix':'research/gen5-9-sprites/gen7-app-review-matrix.csv','range':{'startKeyIndex':0,'endKeyIndex':52,'firstKey':'rattata_alola','lastKey':'oricorio_sensu'},
 'summary':{'formsVisuallyInspected':53,'casesVisuallyInspected':len(cases),'uniqueGifPaths':len(set(r['asset'] for r in cases)),'uniqueReferencePaths':len(set(r['reference'] for r in cases)),'allDecodedCaseFramesVisuallyInspected':sum(r['frameCount'] for r in cases),'hashMismatches':sum(not r['hashVerified'] for r in cases),'staticIdleCases':sum(r['frameCount']==1 for r in cases),'outcomes':dict(Counter(r['frameSheetOutcome'] for r in cases)),'definitiveRenderingOrDirectionDefects':0,'paletteReviewCandidateCases':6,'totemSizingOpenCases':24},
 'inspectionLimitations':['Actual GIFs and supplied references were inspected on the cloud computer through view_image contact sheets, not on the user computer.','Every decoded frame was displayed for every declared case, including matrix-directed horizontal mirrors. This establishes frame-level visual review, not real-time animation playback.','Windows/WinForms rendering, actual pet motion, application card layout, DPI, and Totem display scaling were not inspected by this worker.','Source-art style differences were not automatically treated as defects. Two concrete shiny palette discrepancies are review candidates.'],
 'findings':findings,'cases':cases}
json.dump(result,open(R/'review-evidence/early-results.json','w'),ensure_ascii=False,indent=2)
print(json.dumps(result['summary'],ensure_ascii=False,indent=2))
