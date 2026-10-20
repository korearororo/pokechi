"""Collect later exact artist sources only for the original audit's open cases."""
import argparse
import csv
import hashlib
import json
import urllib.request
from collections import Counter, defaultdict
from pathlib import Path

from AuditGen8Assets import ROOT, audit, download, make_plan, rows, sha, write_csv
from PlanGen8Scope import build

REVISION = '209eb143d6f354f40c32f592440d5ba92b2cc36d'


def main():
    parser = argparse.ArgumentParser(); parser.add_argument('--revision', default=REVISION); args = parser.parse_args()
    tracker_file = ROOT / 'gen8-updated-tracker.json'
    url = f'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/{args.revision}/tracker.json'
    record_file = ROOT/'gen8-updated-tracker-source.json'
    if tracker_file.exists():
        record = json.loads(record_file.read_text(encoding='utf-8'))
        assert record['commit']==args.revision and record['sha256']==sha(tracker_file), 'Existing later source differs'
    else:
        data = urllib.request.urlopen(url, timeout=40).read()
        tracker_file.write_bytes(data)
        record = dict(commit=args.revision, url=url, sha256=sha(tracker_file))
        record_file.write_text(json.dumps(record,indent=2)+'\n',encoding='utf-8',newline='\n')
    tracker = json.loads(tracker_file.read_text(encoding='utf-8'))
    _, plan, _ = build(); scope = [row for row in plan if row['decision']=='include']
    pending = rows(ROOT/'gen8-asset-gaps.csv')
    by_case = {(r['app_key'],r['color'],r['motion'],r['direction']):r for r in pending}
    needed = defaultdict(set)
    for row in pending:
        needed[row['app_key'],row['color']].add('Idle' if row['motion']=='idle' else 'Walk')
    entries = [row for row in make_plan(scope, tracker) if (row['appKey'],row['color']) in needed]
    folders = {}
    for row in entries:
        if row['sourcePath'] not in folders:
            folders[row['sourcePath']] = (Path('forms-updated/gen8')/row['appKey']/row['color']).as_posix()
        # Empty source paths must not share a folder with a different missing form.
        row['sourceFolder'] = folders[row['sourcePath']] if row['sourcePath'] else (Path('forms-updated/gen8')/row['appKey']/row['color']).as_posix()
        row['requestedAnimations'] = sorted(needed[row['appKey'],row['color']])
        row['sourceListed'] = {key:value and key in row['requestedAnimations'] for key,value in row['sourceListed'].items()}
    files = download(entries,args.revision)
    cases = []
    for row in audit(entries,args.revision):
        key = row['app_key'],row['color'],row['motion'],row['direction']
        if key not in by_case:
            continue
        old = by_case[key]
        row['previous_status'] = old['status']; row['previous_availability'] = old['availability']
        row['previous_sha256'] = old['sha256']; row['previous_xml_sha256'] = old['xml_sha256']
        row['png_changed'] = bool(row['sha256'] and row['sha256'] != old['sha256'])
        row['newly_available_structure'] = old['status']!='structurally-valid' and row['status']=='structurally-valid'
        cases.append(row)
    assert len(cases)==len(pending) and len({(r['app_key'],r['color'],r['motion'],r['direction']) for r in cases})==len(pending)
    write_csv(ROOT/'gen8-updated-source-audit.csv',cases)
    output=dict(source=record,originalAuditSha256=sha(ROOT/'gen8-asset-audit.csv'),entries=entries,files=files,
                summary=dict(cases=len(cases),variants=len(entries),statuses=dict(Counter(r['status'] for r in cases)),
                             availability=dict(Counter(r['availability'] for r in cases)),
                             newlyAvailableStructure=sum(r['newly_available_structure'] for r in cases),
                             changedPngCases=sum(r['png_changed'] for r in cases),
                             collection=dict(Counter(r['status'] for r in files))),
                note='Later exact artist sources for old open cases only; structure is not art approval or app integration.')
    (ROOT/'gen8-updated-source-manifest.json').write_text(json.dumps(output,ensure_ascii=False,indent=2)+'\n',encoding='utf-8',newline='\n')
    print(json.dumps(output['summary'],ensure_ascii=False))
    if output['summary']['collection'].get('error'):
        raise SystemExit('Some exact sources could not be fetched; inspect manifest before retry')


if __name__=='__main__':
    main()
