import csv,json,hashlib,collections,shutil
from pathlib import Path
R=Path(__file__).resolve().parents[1];E=R/'review-evidence';M=R/'research/gen5-9-sprites/gen7-app-review-matrix.csv';B=E/'gen7-app-review-matrix.before.csv'
if not B.exists():shutil.copy2(M,B)
rows=list(csv.DictReader(open(B))); original_fields=list(rows[0]); reports={g:json.load(open(E/(g+'-results.json'))) for g in ['early','middle','late','rare']}; cases={}
for g,d in reports.items():
 for c in d['cases']:
  k=tuple(c[x] for x in ['key','color','motion','direction']);assert k not in cases;k0=k;cases[k]=(g,c)
assert len(cases)==942,len(cases)
extra=['previousVisualReview','previousReviewer','previousReviewedAt','previousReviewNote','sourceCommit','staticVisualReview','staticVisualEvidence','evidenceSha256','decodedFramesReviewed','browserCardReview','browserCardEvidence','nativeWindowsReview','realtimeMotionReview','findingIds']
flags=collections.Counter();totalframes=0
keys=list(dict.fromkeys(r['key'] for r in rows))
for r in rows:
 g,c=cases[tuple(r[x] for x in ['key','color','motion','direction'])]
 for f in ['visualReview','reviewer','reviewedAt','reviewNote']:r['previous'+f[0].upper()+f[1:]]=r[f]
 for p,h in [(r['asset'],r['sha256']),(r['referenceImage'],r['referenceSha256']),(r['theme'],r['themeSha256'])]:assert hashlib.sha256((R/p).read_bytes()).hexdigest()==h,p
 outcome=c.get('verdict',c.get('disposition',c.get('frameSheetOutcome',c.get('visualStatus','static-reviewed'))))
 note=c.get('reviewNote',c.get('referenceComparison',c.get('observations','')))
 if 'totem' in r['key']:
  note+=' Browser card approximation verified runtime scale58/50pet70/64dex for all11 Totem forms; native Windows remains unverified.'
  if 'totem' in outcome:outcome='static-reviewed-browser-totem-scale-confirmed'
 if r['key'].startswith('silvally_') and r['key']!='silvally_normal':
  outcome='confirmed-card-type-metadata-defect;type-reference-limited';note+=' Fixed CSV and runtime lookup retain type1=normal. Browser card badge visibly Normal despite named non-Normal form. Independent type-specific refs absent.'
 r.update(visualReview='reviewed-static-and-browser-card;native-runtime-pending',reviewer='dot-cloud-visual',reviewedAt=c.get('reviewedAt','2026-10-16T03:24:00Z'),reviewNote=note,sourceCommit='37986aa3a53aabbcd0c650ecc898086aa5dfe948',staticVisualReview=outcome,staticVisualEvidence=c.get('sheet',''),evidenceSha256=c.get('evidenceSha256',c.get('sheetSha256','')),decodedFramesReviewed=c.get('frames',c.get('frameCount',0)),browserCardReview='visually-reviewed-linux-browser-approximation',nativeWindowsReview='not-run',realtimeMotionReview='not-exhaustively-reviewed',findingIds=';'.join(c.get('findingIds',[])))
 cardidx=keys.index(r['key'])*2+(1 if r['color']=='shiny' else 0);start=cardidx//24*24+1;end=min(start+23,314);r['browserCardEvidence']=f'review-evidence/cards/cards-{start:03d}-{end:03d}.png';assert (R/r['browserCardEvidence']).exists()
 flags[outcome]+=1;totalframes+=int(r['decodedFramesReviewed'])
with open(M,'w',newline='',encoding='utf-8') as f:w=csv.DictWriter(f,fieldnames=original_fields+extra);w.writeheader();w.writerows(rows)
summary={'sourceCommit':rows[0]['sourceCommit'],'appearances':157,'matrixCases':942,'staticVisuallyReviewed':942,'decodedCaseFramesReviewed':totalframes,'gifFiles':782,'referenceFiles':314,'themeFiles':1,'allInputHashesMatch':True,'browserCardColorPairsReviewed':314,'browserCardPages':14,'nativeWindowsCasesReviewed':0,'realtimeMotionCasesExhaustivelyReviewed':0,'outcomes':dict(flags),'previousVerdictsPreserved':True,'remoteRuntimeAssetChanges':False,'gitPush':False}
(E/'review-summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2));print(json.dumps(summary,ensure_ascii=False,indent=2))
