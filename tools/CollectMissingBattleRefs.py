"""Cache form-correct animated references for the eight unfinished Gen 5 sprites.

These are research references only. They are not approved for redistribution or
app packaging and are never copied to assets/pokemon or prepared/gen5.
"""
import hashlib
import json
from pathlib import Path
from urllib.request import Request, urlopen
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
TARGET = ROOT / 'research' / 'gen5-9-sprites' / 'authored' / 'references' / 'gen5-missing'
NAMES = (
    'simisear', 'amoonguss', 'frillish', 'frillish-f', 'shelmet',
    'tornadus-therian', 'thundurus-therian', 'keldeo-resolute',
)


def main():
    record = {'purpose': 'research reference only; not a distribution license', 'files': {}}
    for name in NAMES:
        folder = TARGET / name
        folder.mkdir(parents=True, exist_ok=True)
        record['files'][name] = {}
        for variant in ('normal', 'shiny'):
            set_name = 'gen5ani' if variant == 'normal' else 'gen5ani-shiny'
            url = f'https://play.pokemonshowdown.com/sprites/{set_name}/{name}.gif'
            path = folder / (variant + '.gif')
            if not path.exists():
                request = Request(url, headers={'User-Agent': 'Pokechi research reference collector'})
                with urlopen(request, timeout=30) as response:
                    data = response.read()
                if not data.startswith((b'GIF87a', b'GIF89a')):
                    raise ValueError(f'Not a GIF: {url}')
                path.write_bytes(data)
            with Image.open(path) as gif:
                frames = gif.n_frames
                size = gif.size
            record['files'][name][variant] = {
                'url': url, 'path': str(path.relative_to(ROOT)).replace('\\', '/'),
                'sha256': hashlib.sha256(path.read_bytes()).hexdigest(),
                'size': size, 'frames': frames,
            }
    (TARGET / 'sources.json').write_text(json.dumps(record, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(TARGET)
    print(json.dumps({name: [record['files'][name][v]['frames'] for v in ('normal', 'shiny')]
                      for name in NAMES}))


if __name__ == '__main__':
    main()
