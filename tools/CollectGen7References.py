"""Download existing form-specific Gen7 pixel sprites before drawing gaps.

References are research inputs, not walking animations or approved app assets.
The repository revision, original URL, exact bytes and dimensions are saved.
"""

import concurrent.futures
import csv
import hashlib
import io
import json
import urllib.error
import urllib.request
from collections import Counter
from pathlib import Path

from PIL import Image


PROJECT = Path(__file__).resolve().parents[1]
ROOT = PROJECT / 'research/gen5-9-sprites'
REVISION = 'ba403973fdf9d0ac59175813861e6a1f8ed5020c'
BASE = f'https://raw.githubusercontent.com/PokeAPI/sprites/{REVISION}/sprites/pokemon'


def rows(path):
    with path.open(encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))


def fetch(entry):
    key, color, pokemon_id = entry
    target = ROOT / 'references/gen7' / key / (color + '.png')
    paths = [f'{BASE}/{"shiny/" if color == "shiny" else ""}{pokemon_id}.png',
             f'{BASE}/other/official-artwork/{"shiny/" if color == "shiny" else ""}{pokemon_id}.png']
    errors = []
    for url in paths:
        try:
            with urllib.request.urlopen(url, timeout=25) as response:
                data = response.read()
            with Image.open(io.BytesIO(data)) as image:
                image.load()
                if image.format != 'PNG' or image.convert('RGBA').getbbox() is None:
                    raise ValueError('Empty or non-PNG reference')
                size = list(image.size)
            if target.exists() and target.read_bytes() != data:
                raise ValueError('Existing reference differs: ' + str(target))
            target.parent.mkdir(parents=True, exist_ok=True)
            if not target.exists():
                target.write_bytes(data)
            return {'appKey': key, 'color': color, 'pokemonId': pokemon_id, 'status': 'available',
                    'file': target.relative_to(ROOT).as_posix(), 'url': url,
                    'sha256': hashlib.sha256(data).hexdigest(), 'size': size}
        except urllib.error.HTTPError as error:
            errors.append(f'{error.code}: {url}')
        except (OSError, ValueError) as error:
            errors.append(str(error))
    return {'appKey': key, 'color': color, 'pokemonId': pokemon_id, 'status': 'unavailable', 'errors': errors}


def main():
    form_to_pokemon = {int(row['id']): int(row['pokemon_id']) for row in rows(ROOT / 'metadata/pokemon_forms.csv')}
    scope = [row for row in rows(ROOT / 'gen7-scope.csv') if row['decision'] == 'include']
    jobs = [(row['app_key'], color, form_to_pokemon[int(row['pokemon_form_id'])])
            for row in scope for color in ('normal', 'shiny')]
    with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
        results = list(pool.map(fetch, jobs))
    output = {'source': f'https://github.com/PokeAPI/sprites/tree/{REVISION}',
              'note': 'Form reference only; still image is not an idle/walk animation.',
              'results': results}
    (ROOT / 'gen7-reference-manifest.json').write_text(json.dumps(output, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('Reference images:', dict(Counter(row['status'] for row in results)),
          'pixel sprites:', sum(row['status'] == 'available' and row['size'] == [96, 96] for row in results))


if __name__ == '__main__':
    main()
