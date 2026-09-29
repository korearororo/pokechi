"""Download pinned research metadata; never changes shipped assets."""
import hashlib
import json
import subprocess
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'research' / 'gen5-9-sprites' / 'metadata'

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    provenance_file = OUT / 'sources.json'
    if provenance_file.exists():
        sources = json.loads(provenance_file.read_text(encoding='utf-8'))
    else:
        sha = subprocess.check_output(['git', 'ls-remote', 'https://github.com/PokeAPI/pokeapi.git', 'HEAD'], text=True).split()[0]
        sources = {'pokeapiCommit': sha, 'files': []}
    names = ['pokemon_species.csv', 'pokemon.csv', 'pokemon_forms.csv', 'version_groups.csv',
             'pokemon_species_names.csv', 'pokemon_form_names.csv', 'pokemon_types.csv', 'pokemon_evolution.csv']
    records = []
    for name in names:
        url = 'https://raw.githubusercontent.com/PokeAPI/pokeapi/' + sources['pokeapiCommit'] + '/data/v2/csv/' + name
        file = OUT / name
        if not file.exists():
            with urllib.request.urlopen(url, timeout=40) as response:
                file.write_bytes(response.read())
        records.append({'file': name, 'url': url, 'sha256': hashlib.sha256(file.read_bytes()).hexdigest()})
    sources['files'] = records
    provenance_file.write_text(json.dumps(sources, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    original = json.loads((OUT.parent / 'manifest.json').read_text(encoding='utf-8'))
    sprite_sha = original['source']['pmd']
    tracker_url = 'https://raw.githubusercontent.com/PMDCollab/SpriteCollab/' + sprite_sha + '/tracker.json'
    tracker = OUT / 'sprite-tracker.json'
    if not tracker.exists():
        with urllib.request.urlopen(tracker_url, timeout=40) as response:
            tracker.write_bytes(response.read())
    (OUT / 'sprite-tracker-source.json').write_text(json.dumps({'commit': sprite_sha, 'url': tracker_url,
        'sha256': hashlib.sha256(tracker.read_bytes()).hexdigest()}, indent=2) + '\n', encoding='utf-8')
    print('Pinned metadata:', sources['pokeapiCommit'], len(records), 'files')

if __name__ == '__main__':
    main()
