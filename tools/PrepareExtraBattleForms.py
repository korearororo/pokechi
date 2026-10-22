"""Lossless source-based 25-form export. No new drawing or inferred recoloring."""
import argparse
import csv
import json
import shutil
from collections import Counter
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, ImageOps, ImageSequence
from AuditBattleFormCandidates import ROOT, META, rows, digest
from CollectExtraBattleForms import OUT
from PrepareGen5Sprites import extract
from PrepareGen7Sprites import normalized
from SupplementGen6Gaps import colorize, palette
from SupplementGen8Gaps import save_per_frame_palette
from PlanGen8Scope import TYPE_NAMES

FOLLOWERS = {
    'greninja-ash': ('follower', 'greninja/ash'),
    'darmanitan-galar-zen': ('follower', 'darmanitan/galar_zen'),
    'terapagos-stellar': ('follower', 'terapagos/stellar'),
    'terapagos-terastal': ('alternatives', 'terapagos/terastal'),
    'darmanitan-zen': ('alternatives', 'darmanitan/zen'),
    'aegislash-blade': ('alternatives', 'aegislash/blade'),
}
BATTLE = {'cramorant-gulping', 'cramorant-gorging', 'eternatus-eternamax'}
BASES = {'xerneas-active': 'xerneas_neutral', 'darmanitan-zen': 'darmanitan_standard',
         'darmanitan-galar-zen': 'darmanitan_galar_standard', 'meloetta-pirouette': 'meloetta_aria',
         'aegislash-blade': 'aegislash_shield', 'zygarde-complete': 'zygarde_50',
         'wishiwashi-school': 'wishiwashi_solo', 'mimikyu-busted': 'mimikyu_disguised',
         'mimikyu-totem-busted': 'mimikyu_totem_disguised', 'palafin-hero': 'palafin_zero',
         'eiscue-noice': 'eiscue_ice', 'morpeko-hangry': 'morpeko_full_belly'}
LABELS = {'palafin-hero': '마이티폼', 'terapagos-terastal': '테라스탈폼', 'terapagos-stellar': '스텔라폼',
          'darmanitan-galar-zen': '가라르의 모습 · 달마모드', 'mimikyu-totem-busted': '주인 포켓몬 · 들킨 모습'}
REGIONS = {3: 'hoenn', 4: 'sinnoh', 5: 'unova', 6: 'kalos', 7: 'alola', 8: 'galar', 9: 'paldea'}


def original_frames(identifier, color, motion, sources):
    evidence = {}
    if identifier in FOLLOWERS:
        parent, folder = FOLLOWERS[identifier]
        location = OUT / parent / 'graphics/pokemon' / folder
        sheet_file = location / 'overworld.png'
        palette_file = location / ('overworld_' + color + '.pal')
        with Image.open(sheet_file) as image:
            image.load(); sheet = image.copy()
        assert sheet.mode == 'P' and sheet.width % sheet.height == 0 and max(sheet.tobytes()) < 16
        count, side = sheet.width // sheet.height, sheet.height
        assert count in (6, 8), (identifier, sheet.size)
        pixels = colorize(sheet, palette(palette_file.read_bytes()))
        def tile(index):
            return pixels.crop((side * index, 0, side * (index + 1), side))
        if motion == 'idle':
            frames, durations = [tile(0)], [1000]
        elif motion == 'walk_left':
            frames, durations = [tile(i) for i in (4, 5, 5, 4)], [100] * 4
        else:
            indices = (4, 5, 5, 4) if count == 6 else (6, 7, 7, 6)
            frames = [ImageOps.mirror(tile(i)) if count == 6 else tile(i) for i in indices]
            durations = [100] * 4
        evidence = dict(method='published-indexed-follower', file=sheet_file.relative_to(ROOT).as_posix(), sha256=digest(sheet_file),
                        palette=palette_file.relative_to(ROOT).as_posix(), paletteSha256=digest(palette_file),
                        direction='front' if motion == 'idle' else 'native-left' if motion == 'walk_left' else 'native-right' if count == 8 else 'mirrored-native-left')
    elif identifier in BATTLE:
        file = OUT / 'battle' / identifier / (color + '.gif')
        with Image.open(file) as image:
            decoded = [(f.convert('RGBA').copy(), f.info.get('duration', 100)) for f in ImageSequence.Iterator(image)]
        frames, durations = [f for f, d in decoded], [d for f, d in decoded]
        assert all(d >= 10 and d % 10 == 0 for d in durations)
        # Showdown's front-quarter bird faces left. Eternamax is a floating vortex;
        # its front motion is preserved on both sides instead of inventing a gait.
        if identifier.startswith('cramorant') and motion == 'walk':
            frames = [ImageOps.mirror(frame) for frame in frames]
        evidence = dict(method='user-approved-battle-animation', file=file.relative_to(ROOT).as_posix(), sha256=digest(file),
                        direction='mirrored-front-motion' if identifier.startswith('cramorant') and motion == 'walk' else 'original-front-motion',
                        limitation='Existing front battle motion during movement, not a newly drawn directional walking cycle')
    else:
        record = sources[identifier, color]
        assert all(v['status'] == 'structurally-valid' for v in record['animations'].values()), (identifier, color)
        folder = ROOT / record['folder']
        frames, durations = extract(folder, 'Idle' if motion == 'idle' else 'Walk', 6 if motion == 'walk_left' else 2)
        file = folder / ('Idle-Anim.png' if motion == 'idle' else 'Walk-Anim.png')
        evidence = dict(method='exact-pmd-source', file=file.relative_to(ROOT).as_posix(), sha256=digest(file),
                        xml=(folder / 'AnimData.xml').relative_to(ROOT).as_posix(), xmlSha256=digest(folder / 'AnimData.xml'),
                        direction='front' if motion == 'idle' else 'native-left' if motion == 'walk_left' else 'native-right',
                        sharedTotemArt=identifier == 'mimikyu-totem-busted')
    # GIF palette encoders may attach RGB to fully transparent pixels. Canonical
    # transparent black changes no visible pixel and allows byte-exact validation.
    for frame in frames:
        frame.putdata([p if p[3] else (0, 0, 0, 0) for p in frame.getdata()])
    return frames, durations, evidence


def main():
    parser = argparse.ArgumentParser(); parser.add_argument('--promote', action='store_true'); parser.add_argument('--promote-only', action='store_true'); args = parser.parse_args()
    protection = OUT / 'existing-assets-before.json'
    if not protection.exists():
        protection.write_text(json.dumps({p.relative_to(ROOT).as_posix(): digest(p) for p in (ROOT / 'assets').rglob('*') if p.is_file()}, indent=2) + '\n', encoding='utf-8')
    protected = json.loads(protection.read_text(encoding='utf-8'))
    assert all(digest(ROOT / p) == value for p, value in protected.items()), 'Existing asset changed'
    if args.promote_only:
        payload = json.loads((OUT / 'prepared.json').read_text(encoding='utf-8'))
        promote(payload['entries'])
        assert all(digest(ROOT / p) == value for p, value in protected.items()), 'Existing asset overwritten'
        print('Promoted 25 forms/150 verified GIFs; unchanged existing assets:', len(protected))
        return
    source = json.loads((OUT / 'sources.json').read_text(encoding='utf-8'))
    by_variant = {(r['identifier'], r['color']): r for r in source['variants']}
    forms = {r['id']: r for r in rows(META / 'pokemon_forms.csv')}
    species = {r['id']: r for r in rows(META / 'pokemon_species.csv')}
    types = {}
    for row in sorted(rows(META / 'pokemon_types.csv'), key=lambda r: int(r['slot'])):
        types.setdefault(row['pokemon_id'], []).append(TYPE_NAMES[int(row['type_id'])])
    manifests, data, thumbnails = [], [], []
    for appearance in source['scope']:
        identifier = appearance['identifier']; key = identifier.replace('-', '_')
        groups, evidence = {}, {}
        for color in ('normal', 'shiny'):
            for motion in ('idle', 'walk', 'walk_left'):
                frames, durations, entry = original_frames(identifier, color, motion, by_variant)
                groups[color + '_' + motion] = frames, durations
                evidence[color + '_' + motion] = entry
        exports, layout = normalized(groups)
        outputs = {}
        for name, (frames, durations) in exports.items():
            target = OUT / 'prepared' / key / (name + '.gif')
            outputs[name] = save_per_frame_palette(frames, durations, target)
            outputs[name]['source'] = evidence[name]
            outputs[name]['staticSource'] = outputs[name]['validation']['distinctCroppedPoses'] == 1
        form = forms[appearance['metadata_form_id']]; number = appearance['number']
        t = types[form['pokemon_id']]
        label = LABELS.get(identifier, appearance['korean_form'])
        assert label, ('Missing Korean form label', identifier)
        name = appearance['korean_name'] + ' (' + label + ')'
        generation = int(appearance['introduced_generation'])
        parent = BASES.get(identifier, species[str(number)]['identifier'])
        rarity = 'mythical' if number == 648 else 'legendary' if number in (716, 718, 800, 888, 889, 890, 1024) else 'normal'
        data.append(dict(key=key, number=number, name=name, type1=t[0], type2=t[1] if len(t) > 1 else '',
                         rarity=rarity, sprite=key, region=REGIONS[generation], generation=generation, base_key=parent))
        manifests.append(dict(key=key, identifier=identifier, outputs=outputs, layout=layout, metadata=data[-1], artReview='pending',
                              sourcePolicy='both colors use same source family; no inferred colors or new poses'))
        thumbnails.append((key, [exports[c + '_idle'][0][0] for c in ('normal', 'shiny')]))
    assert len(manifests) == 25 and sum(len(m['outputs']) for m in manifests) == 150
    with (OUT / 'catalog.csv').open('w', encoding='utf-8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(data[0])); writer.writeheader(); writer.writerows(data)
    (OUT / 'prepared.json').write_text(json.dumps(dict(forms=25, files=150, entries=manifests), ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    # Diagnostic montage only; original/full-resolution assets remain unmodified.
    font = ImageFont.truetype('C:/Windows/Fonts/malgun.ttf', 12)
    board = Image.new('RGB', (900, 5 * 150), '#17202c'); draw = ImageDraw.Draw(board)
    for i, (key, pictures) in enumerate(thumbnails):
        x, y = i % 5 * 180, i // 5 * 150
        draw.text((x + 4, y + 2), data[i]['name'], font=font, fill='white')
        for j, frame in enumerate(pictures):
            frame = frame.copy(); frame.thumbnail((76, 110), Image.Resampling.NEAREST)
            board.paste(frame, (x + 6 + j * 84, y + 28), frame)
    board.save(OUT / 'contact-sheet.png')
    if args.promote:
        promote(manifests)
        assert all(digest(ROOT / p) == value for p, value in protected.items()), 'Existing asset overwritten'
    print('Prepared 25 forms / 150 GIFs. Source methods:', Counter(o['source']['method'] for m in manifests for o in m['outputs'].values()))
    print('Static source outputs:', [(m['key'], n) for m in manifests for n, o in m['outputs'].items() if o['staticSource']])
    print('Promoted:', args.promote, '; source pixels/timing preserved. Montage:', OUT / 'contact-sheet.png')


def promote(manifests):
    assert len(manifests) == 25 and sum(len(r['outputs']) for r in manifests) == 150
    for row in manifests:
        for name, output in row['outputs'].items():
            original = ROOT / output['file']; target = ROOT / 'assets/pokemon/battle-forms' / row['key'] / (name + '.gif')
            assert digest(original) == output['sha256'], 'Prepared asset changed'
            target.parent.mkdir(parents=True, exist_ok=True)
            assert not target.exists() or digest(target) == output['sha256'], 'Refusing asset overwrite'
            shutil.copyfile(original, target)
    shutil.copyfile(OUT / 'catalog.csv', ROOT / 'assets/pokemon-battle-forms.csv')
    target = ROOT / 'assets/pokemon/battle-forms/provenance.json'
    target.write_text(json.dumps(dict(source='research/extra-battle-forms-20261022/prepared.json', entries=manifests), ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    main()
