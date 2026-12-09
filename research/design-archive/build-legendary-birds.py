"""Embed small local Pokechi art into the standalone UI comparison fragment."""

import base64
import io
from pathlib import Path

from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
TEMPLATE = (HERE / "legendary-birds-template.html").read_text(encoding="utf-8")


def data(image: Image.Image) -> str:
    buffer = io.BytesIO()
    image.save(buffer, format="PNG", optimize=True)
    return base64.b64encode(buffer.getvalue()).decode("ascii")


theme = Image.open(ROOT / "assets" / "generation-themes" / "gen1-version-v2.png").convert("RGB")
TEMPLATE = TEMPLATE.replace("@@THEME@@", data(theme.resize((248, 74), Image.Resampling.LANCZOS)))
for name in ("articuno", "zapdos", "moltres"):
    path = ROOT / "assets" / "pokemon" / "gen1" / name / "default_idle_8fps.gif"
    TEMPLATE = TEMPLATE.replace("@@" + name.upper() + "@@", data(Image.open(path).convert("RGBA")))
assert "@@" not in TEMPLATE
output = HERE / "legendary-birds.html"
output.write_text(TEMPLATE, encoding="utf-8")
print(output, output.stat().st_size)
