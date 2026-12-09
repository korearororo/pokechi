"""Embed existing Pokechi theme and sprites into the inline mockup."""

import base64
import io
from pathlib import Path

from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
template = (HERE / "gen1-legendary-frames-template.html").read_text(encoding="utf-8")


def encode(image: Image.Image) -> str:
    buffer = io.BytesIO()
    image.save(buffer, format="PNG", optimize=True)
    return base64.b64encode(buffer.getvalue()).decode("ascii")


theme = Image.open(ROOT / "assets" / "generation-themes" / "gen1-version-v2.png").convert("RGB")
template = template.replace("@@THEME@@", encode(theme.resize((248, 74), Image.Resampling.LANCZOS)))
for species in ("articuno", "zapdos", "moltres", "mewtwo", "mew"):
    sprite = ROOT / "assets" / "pokemon" / "gen1" / species / "default_idle_8fps.gif"
    template = template.replace("@@" + species.upper() + "@@", encode(Image.open(sprite).convert("RGBA")))
assert "@@" not in template
output = HERE / "gen1-legendary-frames.html"
output.write_text(template, encoding="utf-8")
print(output, output.stat().st_size)
