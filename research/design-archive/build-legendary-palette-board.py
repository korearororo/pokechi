"""Build a static 1–9 legendary/mythical palette board from PokéAPI species data."""

import csv
import html
import io
from pathlib import Path
from urllib.request import urlopen


HERE = Path(__file__).resolve().parent
BASE = "https://raw.githubusercontent.com/PokeAPI/pokeapi/master/data/v2/csv/"


def rows(filename):
    with urlopen(BASE + filename, timeout=20) as response:
        return list(csv.DictReader(io.StringIO(response.read().decode("utf-8-sig"))))


# National Dex number → outer metal, inset seam, prominent secondary/name colour.
# Visual design choices, not canonical Pokémon colours.
palette_text = """
144 C9E0EC 1B364A 69D8EC
145 D6B261 34291B 536CD5
146 C27B57 492922 E74D4D
150 AD9EB4 302B3B 6CC9BD
151 E3C8D0 46323D B39BE9
243 B79C62 3A3150 6D4C9F
244 B16B53 392821 626F89
245 A7D4D2 294B65 B27DD5
249 D8DFDF 1A344D 5362AD
250 C3A05C 582B2A 3B9C80
251 B7CDA4 314D3A E898B4
377 B8A58C 493F37 E77B4C
378 C3E5E9 2F5369 9065B5
379 AAB3BA 303A44 E0AD57
380 DCC1C0 55323B E05262
381 B5C8DC 243F61 477FDF
382 6491BC 183653 E15A65
383 B88867 572A22 67D4C2
384 80B497 1B443F E4C052
385 D9D8CE 43445B 5B83CF
386 C99473 4A344E 76D7D4
480 D8C18C 5A4D3D 5864A7
481 C8ACC1 5D3C52 6ACCA6
482 A5C5DC 324D69 E8B05C
483 A5B9CB 293F58 3573DC
484 D9BACB 4A3554 5B63BB
485 9A8174 3F2C29 E3BD44
486 C8BEA7 454739 658C64
487 777277 211F2B E46068
488 C9C9DB 35425F F0D681
489 B4D5D4 375D64 E8A9A0
490 A2BDD9 273E69 E5B469
491 68717D 1B202B E36B69
492 B3C6A1 3D5335 EF9EBB
493 E0D9C4 3E3D41 DCB94E
494 D7B59A 5E3C30 64A7D9
638 9BAEBB 334858 C18C59
639 B8A890 463E38 7AAEBC
640 A2BDAA 324A3D BFA1D8
641 A9AFAB 3F5050 72B4E4
642 B5A4A0 3D354F F4D561
643 DED9CA 48515A C29E5A
644 58636F 1E2832 E36962
645 B6A27E 493729 7FAE9C
646 A2B8C1 2F4856 C89BCA
647 B5C6D3 28435C C95770
648 D1B8B4 553A55 70BFD7
649 A6A2AE 3E3044 D96682
716 C8C4A9 334C5C 53B3C6
717 69656B 39252E C33D4D
718 789A7F 2D443B E3B64D
719 D9C3CE 54465D 71CCDB
720 B59A8F 443342 EAB95E
721 B88B70 4E342C 52A6D4
772 AEB0A9 363A3C D9AC62
773 AAB4B2 344047 6FBCCF
785 C8A05F 574126 D8514E
786 D4A4B1 603E52 73C9A6
787 A3AD7E 3B4C2D C5636E
788 8CA6B2 28475B D5A9D8
789 98A8C5 293C62 6D64BA
790 A4A1C2 373156 E4B964
791 D8CAB0 483B32 E6A75C
792 A7A7C6 272E56 7CBBD6
800 8F8B91 282B36 E7C762
801 C5B7A4 4C4345 D76682
802 777A83 292937 D65564
807 B4A67E 313B44 6578CB
808 B4A88D 4C4330 6DB4B0
809 9F9C91 3F4039 D96271
888 B6B7C6 2C4166 D9B74F
889 C7A09E 4D343D 617FC8
890 605B68 261E32 DA789B
891 B6A487 473E36 6296B5
892 A78C75 3D332F C95655
893 738472 2B4337 E16D6B
894 D1BB74 423D2A 3FC4B0
895 9D7775 402C31 7AC1C1
896 BFC9D4 374964 D2AE6A
897 8D7C9F 2D2943 6BD0C1
898 A9B6A8 3C493B E7A9C0
905 C8ABC0 5A4260 D9B765
1001 797E62 353C2E CA6560
1002 B3C9D0 364D5B E2A86B
1003 A18C6D 4B392D 609DA7
1004 B08765 44322D E0C45B
1007 B47A68 563226 68C4AC
1008 8398BD 283A6A ED7DA9
1014 938081 3D353E 84C896
1015 9D9AB5 3B395E E8B553
1016 B3A6AC 543948 65B9C4
1017 A9A776 45442A E15862
1024 C9D5DA 344D66 E8ACCA
1025 B8A4AD 4B3150 D9B85B
"""

palettes = {}
for line in palette_text.strip().splitlines():
    dex, metal, seam, accent = line.split()
    palettes[int(dex)] = ("#" + metal, "#" + seam, "#" + accent)

species = [
    row for row in rows("pokemon_species.csv")
    if int(row["id"]) <= 1025 and (row["is_legendary"] == "1" or row["is_mythical"] == "1")
]
names = {
    int(row["pokemon_species_id"]): row["name"]
    for row in rows("pokemon_species_names.csv") if row["local_language_id"] == "3"
}
species.sort(key=lambda row: int(row["id"]))
assert len(species) == 94, len(species)
assert set(palettes) == {int(row["id"]) for row in species}
assert all(int(row["id"]) in names for row in species)

groups = []
for generation in range(1, 10):
    selected = [row for row in species if int(row["generation_id"]) == generation]
    items = []
    for row in selected:
        dex = int(row["id"])
        metal, seam, secondary = palettes[dex]
        kind = "환상" if row["is_mythical"] == "1" else "전설"
        name = html.escape(names[dex])
        swatches = "".join(
            f'<span class="swatch"><span class="paint" style="--paint:{color}"></span>'
            f'<span class="swatch-label">{label} {color}</span></span>'
            for label, color in (("금속", metal), ("보조", secondary), ("홈", seam))
        )
        items.append(
            f'<article class="item" aria-label="{dex}번 {name}, {kind}">'
            f'<div class="item-head"><span class="number">#{dex:04d}</span>'
            f'<span class="name">{name}</span><span class="kind">{kind}</span></div>'
            f'<div class="sample" style="--metal:{metal};--seam:{seam};--secondary:{secondary}">'
            f'<div class="sample-inner">{name}</div></div>'
            f'<div class="swatches">{swatches}</div></article>'
        )
    groups.append(
        f'<section class="gen" data-generation="{generation}">'
        f'<div class="gen-head"><h3>{generation}세대</h3><small>{len(selected)}종</small></div>'
        f'<div class="grid">{"".join(items)}</div></section>'
    )

template = (HERE / "legendary-palette-board-template.html").read_text(encoding="utf-8")
output = HERE / "legendary-palette-board.html"
output.write_text(template.replace("@@GROUPS@@", "\n".join(groups)), encoding="utf-8")
print(output, len(species), output.stat().st_size)
