"""Check the complete prepared corpus, provenance and Pillow/GDI expectations."""
import csv
import hashlib
import json
from collections import Counter
from pathlib import Path
from PIL import Image, ImageSequence

ROOT=Path(__file__).resolve().parents[1]
RESEARCH=ROOT/'research/gen5-9-sprites'


def main():
    manifest=json.loads((RESEARCH/'gen9-prepared-manifest.json').read_text(encoding='utf-8'))
    with (RESEARCH/'gen9-scope.csv').open(encoding='utf-8') as stream:
        expected_keys={row['app_key'] for row in csv.DictReader(stream) if row['decision']=='include'}
    assert {row['appKey'] for row in manifest['entries']} | {row['appKey'] for row in manifest['unresolved']} == expected_keys
    assert not manifest['unresolved'] and manifest['missingCombinations']==0
    assert manifest['forms']==139 and manifest['gifFiles']==834 and not manifest['appIntegrated']
    assert manifest['droppedTinyAlphaPixels']==0
    cases=[];seen={};native=[]
    def verify(file,wanted):
        if file not in seen:
            seen[file]=hashlib.sha256((ROOT/file).read_bytes()).hexdigest()
        assert seen[file]==wanted,file
    for entry in manifest['entries']:
        assert entry['status']=='prepared-for-review' and entry['visualReview']=='pending' and not entry['productionReady']
        assert set(entry['outputs'])=={color+'_'+motion for color in ('normal','shiny') for motion in ('idle','walk','walk_left')}
        sizes=set()
        for name,output in entry['outputs'].items():
            verify(output['file'],output['sha256']);source=output['source']
            for path,hash_key in [('source_file','source_sha256'),('source_sheet','source_sheet_sha256'),('source_palette','source_palette_sha256'),('xml_file','xml_sha256')]:
                if path in source:verify(source[path],source[hash_key])
            with Image.open(ROOT/output['file']) as gif:
                assert gif.format=='GIF' and gif.info.get('loop')==0
                frames=[(frame.convert('RGBA').copy(),frame.info['duration']) for frame in ImageSequence.Iterator(gif)]
            assert len(frames)==output['validation']['decodedFrames']
            assert sum(d for f,d in frames)==output['durationMs']
            assert output['validation']['pixelTimelineMatchesSource'] and output['validation']['edgePixels']==0
            sizes.add(tuple(frames[0][0].size))
            native.append([output['file'],len(frames),output['durationMs'],*frames[0][0].size])
            cases.append((entry['appKey'],name))
        assert len(sizes)==1,entry['appKey']
    assert len(cases)==len(set(cases))==834
    evidence=manifest['aliasEvidence'];verify(evidence['file'],evidence['sha256'])
    supplemental=json.loads((RESEARCH/'supplement-gen9-20261020/manifest.json').read_text(encoding='utf-8'))
    for record in supplemental['sourceRecords']:
        verify(record['file'],record['sha256'])
    with (RESEARCH/'gen9-source-resolution.csv').open(encoding='utf-8') as stream:
        ledger=list(csv.DictReader(stream))
    assert len(ledger)==834 and all(row['visual_review']=='pending' for row in ledger)
    assert manifest['sourceResolutionSha256']==hashlib.sha256((RESEARCH/'gen9-source-resolution.csv').read_bytes()).hexdigest()
    assert Counter(row['method'] for row in ledger)==manifest['sourceMethods']
    out=ROOT/'diagnostics/gen9-gdi-expected.csv';out.parent.mkdir(exist_ok=True)
    with out.open('w',encoding='utf-8',newline='') as stream:
        writer=csv.writer(stream,lineterminator='\n');writer.writerow(['path','frames','duration','width','height']);writer.writerows(native)
    print('PASS prepared Gen9: 139 exact scope identities, 834 GIFs, provenance/output hashes, timing/layout, 0 partial alpha changes;base-only Koraidon/Miraidon user scope; visual acceptance and app integration pending.')


if __name__=='__main__':main()
