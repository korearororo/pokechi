"""Embed Pokechi's local Gen 1 theme and Mew/Mewtwo sprite frames."""

import base64
import io
from pathlib import Path

from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
fragment = (HERE / "psychic-legends-template.html").read_text(encoding="utf-8")


def encode(image: Image.Image) -> str:
    stream = io.BytesIO()
    image.save(stream, "PNG", optimize=True)
    return base64.b64encode(stream.getvalue()).decode("ascii")


theme = Image.open(ROOT / "assets" / "generation-themes" / "gen1-version-v2.png").convert("RGB")
fragment = fragment.replace("@@THEME@@", encode(theme.resize((248, 74), Image.Resampling.LANCZOS)))
for key in ("mewtwo", "mew"):
    sprite = Image.open(ROOT / "assets" / "pokemon" / "gen1" / key / "default_idle_8fps.gif").convert("RGBA")
    fragment = fragment.replace("@@" + key.upper() + "@@", encode(sprite))
assert "@@" not in fragment
output = HERE / "psychic-legends.html"
output.write_text(fragment, encoding="utf-8")
print(output, output.stat().st_size)
