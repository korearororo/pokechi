import json,datetime
from pathlib import Path
p=Path(__file__).resolve().parent; rows=json.load(open(p/'case-manifest.json'));out=[]
for r in rows:
 note='All decoded frames visually inspected against supplied normal/shiny reference; no clear left/right palette swap, wrong-facing frame, clipping or malformed silhouette found. Static all-frame inspection only.'
 verdict='static-visual-no-clear-defect'
 if r['key']=='minior_meteor' and r['color']=='shiny':
  verdict='review-needed-reference-conflict';note='Shiny meteor GIF is silver/gray with colored specks while matrix-linked shiny reference is brown meteor shell, same appearance as normal. Exact provided reference and all GIF frames inspected. Source-style/form interpretation must be reconciled before approval; no recolor recommended without source verification.'
 elif r['key'].startswith('minior_') and r['key']!='minior_meteor' and r['color']=='shiny':
  verdict='review-needed-style-scale-motion';note='Supplement intentionally uses common dark shiny core palette from published indexed follower source; provided refs are differently tinted by core color and cannot establish correctness. Actual shiny sprite is visibly smaller/simpler than normal and has one decoded frame; normal has 12 rotating frames. Left and right colors consistent. Source-preserving, but visual scale/style and static-vs-animated acceptance remain open.'
 elif r['key'].startswith('mimikyu') and r['color']=='shiny':
  note+=' Shiny cloth is warmer gray-beige than the provided neutral gray reference; low-confidence style difference, not classified as a defect.'
 if 'totem' in r['key']:note+=' Totem uses same asset as ordinary form; runtime scaling separately confirmed in source (pet58 vs50; dex70 vs64), actual Windows placement unverified.'
 r.update(verdict=verdict,reviewNote=note,reviewer='dot-cloud-visual',reviewedAt='2026-10-16T03:18:00Z',reviewMethod='all-decoded-frames-static-reference-comparison',realtimePlaybackReviewed=False,actualWindowsAppReviewed=False)
 out.append(r)
json.dump({'scope':'indices108..128','cases':out,'counts':{'keys':21,'cases':len(out),'decodedCaseFrames':sum(r['frames'] for r in out),'reviewNeeded':sum(r['verdict'].startswith('review-needed') for r in out)},'limitations':['Not a Windows native application visual pass','Minior references/source styles disagree; no asset change authorized']},open(p.parent/'late-results.json','w'),ensure_ascii=False,indent=2)
print(len(out),sum(r['frames'] for r in out))
