from pathlib import Path
import csv,json,hashlib
r=Path(__file__).resolve().parents[1];e=r/'review-evidence'
live=json.loads((e/'live-results.json').read_text())
p=r/'research/gen5-9-sprites/gen7-app-review-matrix.csv';rows=list(csv.DictReader(p.open()));fields=list(rows[0]);keys=list(dict.fromkeys(x['key'] for x in rows))
for f in ['liveBrowserReview','liveBrowserEvidence','liveEvidenceSha256']:
 if f not in fields:fields.append(f)
for x in rows:
 page=keys.index(x['key'])//5+1
 record=next(v for v in live['pages'] if v['page']==page)
 evidence=[v['path'] for v in record['acceptedScreenshots']]
 assert len(evidence)==2
 for v in record['acceptedScreenshots']:assert v['visuallyInspected'] and v['allCasesVisible'] and hashlib.sha256((r/v['path']).read_bytes()).hexdigest()==v['sha256']
 assert all((r/y).exists() for y in evidence)
 x['realtimeMotionReview']='visually-reviewed-live-browser-time-samples;continuous-timing-not-certified'
 x['liveBrowserReview']='two-time-separated-live-render-samples-viewed'
 x['liveBrowserEvidence']=';'.join(evidence)
 x['liveEvidenceSha256']=';'.join(hashlib.sha256((r/y).read_bytes()).hexdigest() for y in evidence)
with p.open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=fields);w.writeheader();w.writerows(rows)
s=json.loads((e/'review-summary.json').read_text());s.update(liveBrowserCasesTimeSampled=942,liveBrowserPages=32,liveBrowserScreenshots=64,realtimeMotionCasesExhaustivelyReviewed=0);(e/'review-summary.json').write_text(json.dumps(s,ensure_ascii=False,indent=2))
before=list(csv.DictReader((e/'gen7-app-review-matrix.before.csv').open()));protected=[f for f in before[0] if f not in ['visualReview','reviewer','reviewedAt','reviewNote']]
assert len(rows)==942 and len({(x['key'],x['color'],x['motion'],x['direction']) for x in rows})==942
assert all(all(x[f]==y[f] for f in protected) for x,y in zip(rows,before))
for x,y in zip(rows,before):
 for f in ['visualReview','reviewer','reviewedAt','reviewNote']:assert x['previous'+f[0].upper()+f[1:]]==y[f]
i=json.loads((e/'review-integrity.json').read_text());i.update(matrixSha256=hashlib.sha256(p.read_bytes()).hexdigest(),liveScreenshotFilesVerified=64);(e/'review-integrity.json').write_text(json.dumps(i,indent=2))
report=r/'GEN7-VISUAL-REVIEW.ko.md';t=report.read_text().replace('- 원본 검수표 Git blob', '- **32페이지의 실제 GIF 재생 942조합도 전수 확인**했습니다. 페이지마다 시간 간격을 둔 실제 브라우저 화면 2장을 관찰·보관했습니다(64장). 이는 시간표본 관찰이며 연속 영상의 모든 프레임 속도/끊김을 인증하는 검사는 아닙니다.\n- 원본 검수표 Git blob');report.write_text(t)
index=r/'index.html';t=index.read_text().replace('314색상 카드쌍을 클라우드 브라우저에서 직접 검수.','314색상 카드쌍과 실제 GIF 재생32페이지(942조합)를 클라우드 브라우저에서 직접 검수.');index.write_text(t)
print('Final matrix, report, summary and integrity verified; live JSON keys:',list(live))
