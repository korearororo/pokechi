"""Embed three existing Pokechi sprites into two frame-only mythical concepts."""

import base64
import io
from pathlib import Path

from PIL import Image


HERE = Path(__file__).resolve().parent
ROOT = Path(__file__).resolve().parents[2]
template = (HERE / "mythical-frame-materials-template.html").read_text(encoding="utf-8")

for species, generation in (("mew", 1), ("jirachi", 3), ("darkrai", 4)):
    path = ROOT / "assets" / "pokemon" / f"gen{generation}" / species / "default_idle_8fps.gif"
    image = Image.open(path).convert("RGBA")
    buffer = io.BytesIO()
    image.save(buffer, format="PNG", optimize=True)
    template = template.replace("@@" + species.upper() + "@@", base64.b64encode(buffer.getvalue()).decode("ascii"))

assert "@@" not in template
output = HERE / "mythical-frame-materials.html"
output.write_text(template, encoding="utf-8")
preview = template.replace('class="variant opal" data-variant="오팔 인레이"', 'class="variant opal" data-variant="오팔 인레이" hidden')
preview = preview.replace('class="variant jewel" data-variant="보석 세공" aria-label="보석 세공 액자" hidden', 'class="variant jewel" data-variant="보석 세공" aria-label="보석 세공 액자"')
preview = preview.replace('class="viz-carousel" aria-label="환상 포켓몬 액자 재질 비교"', 'class="preview" aria-label="환상 포켓몬 액자 재질 비교"')
(HERE / "mythical-frame-materials-jewel-preview.html").write_text(preview, encoding="utf-8")
print(output, output.stat().st_size)
