import json,collections,hashlib,datetime,csv
from pathlib import Path
R=Path('/workspace/scratch/a4c784c6e80d/pokechi-gen7-review');O=R/'review-evidence/middle';p=O/'observations.json';o=json.loads(p.read_text());m=json.loads((O/'case-manifest.json').read_text())
notes={
 'wimpod':'Pale shell, purple normal versus coral-red shiny head/tail/legs are preserved through four idle and four native side frames; all right/left silhouettes point correctly.',
 'golisopod':'Green-gray normal shell/purple antennae versus pale-gray shiny shell/red antennae are coherent in all ten idle and four native side gait frames; armor segments and limbs are intact.',
 'sandygast':'Tan normal/red shovel versus charcoal shiny/yellow shovel are coherent. Two idle frames expose the face; three side walk frames deliberately flatten into a burrowing sand mound with shovel visible. This source pose is not an accidental blank frame.',
 'palossand':'Tan normal/red shovel versus charcoal shiny/yellow shovel and blue specks are coherent. Four front idle and five side frames maintain complete castle silhouette and opposing orientation.',
 'pyukumuku':'Dark normal/pink spikes versus green shiny/yellow spikes are coherent in six idle and four native side frames. White rear appendage and small contrasting face features remain attached.',
 'type_null':'Helmet, dark hindbody, green forefeet and tail are intact. Gray normal and tan/gold shiny helmet/mane are coherent through fourteen idle and four mirrored side frames.'}
for k,v in notes.items():o[k]={'status':'static-visual-pass','note':v}
colors={'normal':'white/gray','fighting':'orange','flying':'royal blue','poison':'violet','ground':'ochre/brown','rock':'beige','bug':'yellow-green','ghost':'mauve-purple','steel':'muted periwinkle/gray-blue','fire':'red','water':'bright cyan-blue','grass':'emerald green','electric':'yellow','psychic':'vivid pink','ice':'pale blue','dragon':'turquoise-blue','dark':'charcoal','fairy':'light pink'}
for t,c in colors.items():
 k='silvally_'+t
 n=f'Type accent observed as {c} on exposed crest/tail; normal white-gray and shiny pale-gold bodies remain distinct. All fourteen front idle frames and four mirrored left/right walk frames were viewed. '
 if t=='normal':n+='The supplied normal-form references support the base body and color identification.'
 else:n+='The supplied references are both reused normal-form 773 images, so exact type-color correctness cannot be validated against these references. The visible type accents are internally coherent across normal/shiny and both walking directions.'
 n+=' During head-raised idle frames F1-F13 the broad colored crest area seen in F0 is not exposed; only two type-dependent cheek pixels remain different from the base type, so idle type identification becomes subtle. This is an observed pose/visibility limitation, not a proven recolor defect.'
 o[k]={'status':'static-visual-pass' if t=='normal' else 'review-limited-type-reference','note':n}
p.write_text(json.dumps(o,indent=2))
assert len(o)==55 and len(m)==330
cases=[];now=datetime.datetime.now(datetime.timezone.utc).isoformat()
for c in m:
 d=o[c['key']]; override=d.get('colorOverrides',{}).get(c['color']); status=override['status'] if override else d['status'];note=d['note']+(' '+override['note'] if override else '')
 findings=[]
 if c['totemSizeReview']=='True':findings.append('M-TOTEM-SIZE')
 if status=='review-required-palette':findings.append('M-SHINY-LEAF-PALETTE')
 if status=='review-required-reference-detail':findings.append('M-ORANGURU-FAN')
 if status=='review-limited-type-reference':findings.append('M-SILVALLY-REFERENCE')
 if c['key'].startswith('silvally_') and c['motion']=='idle':findings.append('M-SILVALLY-IDLE-VISIBILITY')
 if c['frames']==1:findings.append('M-STATIC-IDLE')
 if c['key'] in ['lycanroc_midnight','stufful']:findings.append('M-MINOR-PALETTE-VARIATION')
 c.update(visualReview='static-all-decoded-frames-reviewed',disposition=status,reviewNote=note,reviewer='dot cloud visual review: middle range',reviewedAt=now,observedFrameIndices=list(range(c['frames'])),referenceViewed=True,renderedDirectionViewed=True,realTimePlaybackReviewed=False,winFormsUiReviewed=False,hashVerified=c['expectedSha256']==c['actualSha256'],referenceHashVerified=c['referenceSha256']==c['referenceExpectedSha256'],findingIds=findings)
 c['evidenceSha256']=hashlib.sha256((R/c['sheet']).read_bytes()).hexdigest()
 cases.append(c)
totem=[]
for k in ['ribombee','araquanid','lurantis','salazzle']:
 a=R/'assets/pokemon/gen7'/k;b=a.parent/(k+'_totem'); pairs=[]
 for f in a.glob('*.gif'):
  target=b/f.name;pairs.append({'base':str(f.relative_to(R)),'totem':str(target.relative_to(R)),'byteIdentical':f.read_bytes()==target.read_bytes(),'sha256':hashlib.sha256(f.read_bytes()).hexdigest()})
 totem.append({'key':k+'_totem','baseKey':k,'allFilesByteIdentical':all(x['byteIdentical'] for x in pairs),'files':pairs})
findings=[
 {'id':'M-TOTEM-SIZE','severity':'unverified-app-presentation','affectedCases':24,'summary':'Ribombee, Araquanid, Lurantis and Salazzle Totem assets byte-identical to base forms. Enlarged Totem rendering cannot be accepted from asset sheets; application scale must be inspected.','evidence':totem},
 {'id':'M-SHINY-LEAF-PALETTE','severity':'art-review-required','affectedCases':9,'summary':'Bounsweet and Tsareena shiny leaf/head colors are more blue/periwinkle than supplied lavender/purple reference. Steenee shiny leaf hair is much paler gray-lavender than saturated purple reference. This persists across idle and both directions; no normal/shiny or left/right swap demonstrated.','evidence':['review-evidence/middle/bounsweet.png','review-evidence/middle/steenee.png','review-evidence/middle/tsareena.png']},
 {'id':'M-ORANGURU-FAN','severity':'art-review-required','affectedCases':6,'summary':'The prominent green leaf fan in both Oranguru reference images is absent from every sprite pose. Source overworld simplification requires aesthetic acceptance.','evidence':['review-evidence/middle/oranguru.png']},
 {'id':'M-SILVALLY-REFERENCE','severity':'reference-coverage-limitation','affectedCases':102,'summary':'All 17 non-normal Silvally types point to the identical normal-form 773.png/shiny/773.png references. Internal type accent consistency was inspected, but type-specific reference correctness remains unverified.','normalReferenceSha256':'97cac4c08cdc9264b0a3afe26968c5d29ea183ca532adbf7bfaf2b07fd02ecc8','shinyReferenceSha256':'a95138cbd40889f3d554a3ed4be909b650d659df0ca066b71cfbf9ddd10302ab'},
 {'id':'M-SILVALLY-IDLE-VISIBILITY','severity':'observation','affectedCases':36,'summary':'F0 displays broad type-colored crest. During head-raised idle F1-F13 type-dependent colored area shrinks to two cheek pixels in non-normal forms; useful app-scale legibility check. No definite recolor defect established.','evidence':['review-evidence/middle/silvally-idle-detail.png']},
 {'id':'M-STATIC-IDLE','severity':'source-limitation','affectedCases':4,'summary':'Shiinotic and Oranguru normal/shiny idle GIFs are one static frame at 1000ms. Walking GIFs have three frames; no idle animation can be claimed.','evidence':['review-evidence/middle/shiinotic.png','review-evidence/middle/oranguru.png']},
 {'id':'M-MINOR-PALETTE-VARIATION','severity':'observation','affectedCases':12,'summary':'Lycanroc Midnight sprites use orange-red/deeper indigo versus crimson/teal reference; Stufful legs are olive-brown versus dark chocolate reference. Species/color identities remain distinguishable.','evidence':['review-evidence/middle/lycanroc_midnight.png','review-evidence/middle/stufful.png']}
]
summary={'keyCount':55,'caseCount':len(cases),'uniqueGifFiles':len(set(c['asset'] for c in cases)),'decodedFrameObservationsIncludingMirroredDirections':sum(c['frames'] for c in cases),'sheetCount':55,'allExpectedAssetHashesMatch':all(c['hashVerified'] for c in cases),'allExpectedReferenceHashesMatch':all(c['referenceHashVerified'] for c in cases),'dispositionCounts':dict(collections.Counter(c['disposition'] for c in cases)),'unviewedCases':0,'blankOrBrokenFrameDefectsFound':0,'definiteWrongDirectionOrCrossColorFileDefectsFound':0,'realTimePlaybackReviewed':False,'winFormsUiReviewed':False}
result={'schemaVersion':1,'scope':'Ordered unique keys indices 53..107 inclusive: cutiefly through silvally_fairy. Exactly 330 matrix cases.','sourceCommit':'37986aa3a53aabbcd0c650ecc898086aa5dfe948','method':'Each of 55 labeled PNG contact sheets was opened with view_image. Every decoded GIF frame for all six color/motion/direction cases was displayed with supplied reference. Horizontal-mirror cases were rendered after mirroring exactly as matrix specifies. NN integer pixel scaling. No realtime or WinForms runtime review performed. Asset files and review matrix were not modified.','completedAt':now,'summary':summary,'findings':findings,'cases':cases}
(R/'review-evidence/middle-results.json').write_text(json.dumps(result,indent=2))
print(json.dumps(summary,indent=2));print('totems',[(x['key'],x['allFilesByteIdentical']) for x in totem])
