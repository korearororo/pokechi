"""Build the species-colour, type-inlay and material-tier concept board."""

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


# National Dex number → characteristic body colour, distinctive visual feature.
# These are design proposals based on appearance; overlap is intentional.
identity_text = """
144 A7DDEB F1F7F8
145 F1C944 282B3A
146 EA6B42 F8C45D
150 A99BBC 644887
151 EFBACF 81BEDC
243 D9B451 76569A
244 B5503C E6D2A2
245 71B9BF 7966AA
249 E4E8E8 305B85
250 D44F43 E8BC59
251 89C896 E8A3BC
377 B69A7E E18B5A
378 BFEFF3 5BA7C3
379 AAB9BF E7A255
380 E4D9D8 D74658
381 DDE4EC 3E71BC
382 3962A6 E74B5B
383 C54E3F 2A3034
384 4AA66B D6BC5D
385 E6E5D8 E5C854
386 DF6A45 60C7C8
480 E5D16A 928179
481 E89CA9 D5C06C
482 7CB7D8 E5C86B
483 386AA8 B8D2D9
484 D7A8C8 E8E7E4
485 9C5846 E9A142
486 E8DEBD 394753
487 36333B D8AF56
488 D9C5E8 E8D779
489 78C8D5 F1E6D7
490 4E9CC5 E8C96E
491 242936 B24350
492 A6D883 E8A5B8
493 F4F1E3 D4B45F
494 ECA765 EDE1C7
638 6395B4 D6CBA9
639 BAA07E 5F4B3D
640 6AB283 D8C87D
641 90AE9E D7D3CA
642 687CAD E4C55F
643 F2EDE5 EBC172
644 2D3745 527BAF
645 C78B5D ECE3D2
646 A7C5D9 656987
647 64AFBE D75F62
648 D7C3B1 69ABC5
649 92789B C55E79
716 3A587B D8CA90
717 252C37 B43F4C
718 4C8567 272D34
719 E6D5E2 90D3DB
720 C29783 6F4FA0
721 B75F3D 3997B3
772 8C8C84 D2C4AD
773 A3A9AC 555866
785 E9C55E 24272C
786 E49ABF 282B3A
787 C35250 383B32
788 7C95B7 393751
789 7F9CD0 E8B5D4
790 9D80BE E2D391
791 F1E3C7 D7A952
792 373D6E DDC4E9
800 2C2D34 D858B8
801 E6D7B9 C995A8
802 34343A C45769
807 E9C548 2C2D38
808 D9B865 565B60
809 B8A276 4F5358
888 78A6C9 D9BD68
889 C45761 BBC0C5
890 372A42 D0598D
891 AEBCC4 33363B
892 7E837F BE5A4F
893 4B7654 B84D59
894 E3D050 282A34
895 A94F4E 3B3E44
896 D7E6EA 8ABDD4
897 6A567A 2D2938
898 D6E3DF 5E758E
905 DCAFC9 A96FA9
1001 597657 9D6859
1002 CDE1E6 779EB1
1003 A58A62 303934
1004 E77953 2B3137
1007 C65D52 E8BE99
1008 5A78C2 9A77D5
1014 6A696E C18198
1015 7775A5 C79EA9
1016 C88FA1 5B546B
1017 5A8C5C CE8A54
1024 D1E1E9 73B6C7
1025 A98DA8 C66070
"""

identity = {}
for line in identity_text.strip().splitlines():
    dex, body, signature = line.split()
    identity[int(dex)] = ("#" + body, "#" + signature)

# Colour belongs to the type, not the rarity tier. Dual types split the inlay.
type_colours = {
    "normal": "#B4B2A6", "fighting": "#B45E48", "flying": "#8FA9CC",
    "poison": "#A56BBB", "ground": "#B99465", "rock": "#A9976F",
    "bug": "#84A85C", "ghost": "#7765AC", "steel": "#97ABB5",
    "fire": "#E4774A", "water": "#5C9FD1", "grass": "#70B478",
    "electric": "#E3C749", "psychic": "#C779AF", "ice": "#80CFDA",
    "dragon": "#7765C5", "dark": "#656574", "fairy": "#E1A9C5",
}

# Non-official visual hierarchy for this design exercise; mythical status stays official.
super_ids = {
    150, 249, 250, 382, 383, 384, 483, 484, 487, 643, 644, 646,
    716, 717, 718, 789, 790, 791, 792, 800, 888, 889, 890, 898,
    1007, 1008, 1017, 1024,
}

species = [
    row for row in rows("pokemon_species.csv")
    if int(row["id"]) <= 1025 and (row["is_legendary"] == "1" or row["is_mythical"] == "1")
]
names = {
    int(row["pokemon_species_id"]): row["name"]
    for row in rows("pokemon_species_names.csv") if row["local_language_id"] == "3"
}
pokemon_types = {}
for row in rows("pokemon_types.csv"):
    dex = int(row["pokemon_id"])
    pokemon_types.setdefault(dex, []).append((int(row["slot"]), int(row["type_id"])))
type_identifiers = {int(row["id"]): row["identifier"] for row in rows("types.csv")}
type_names = {
    int(row["type_id"]): row["name"]
    for row in rows("type_names.csv") if row["local_language_id"] == "3"
}
species.sort(key=lambda row: int(row["id"]))
assert len(species) == 94, len(species)
assert set(identity) == {int(row["id"]) for row in species}
assert super_ids <= set(identity)

groups = []
for generation in range(1, 10):
    selected = [row for row in species if int(row["generation_id"]) == generation]
    items = []
    for row in selected:
        dex = int(row["id"])
        name = html.escape(names[dex])
        body, signature = identity[dex]
        if row["is_mythical"] == "1":
            tier, tier_label = "mythical", "환상"
        elif dex in super_ids:
            tier, tier_label = "super", "초전설"
        else:
            tier, tier_label = "sub", "준전설"
        type_ids = [type_id for _, type_id in sorted(pokemon_types[dex])]
        assert 1 <= len(type_ids) <= 2, (dex, type_ids)
        type_colours_for_species = [type_colours[type_identifiers[type_id]] for type_id in type_ids]
        type_a = type_colours_for_species[0]
        type_b = type_colours_for_species[-1]
        typed = "/".join(type_names[type_id] for type_id in type_ids)
        type_caption = " / ".join(type_colours_for_species)
        swatches = "".join(
            f'<span class="swatch"><span class="paint" style="--paint:{colour}"></span>'
            f'<span class="swatch-label">{label} {colour}</span></span>'
            for label, colour in (("주색", body), ("상징", signature), ("타입", type_a))
        )
        items.append(
            f'<article class="item {tier}" aria-label="{dex}번 {name}, {tier_label}, {typed}">'
            f'<div class="item-head"><span class="number">#{dex:04d}</span>'
            f'<span class="name">{name}</span><span class="tier-label">{tier_label}</span></div>'
            f'<div class="types">{html.escape(typed)} · 타입 인레이 {type_caption}</div>'
            f'<div class="sample" style="--metal:{body};--signature:{signature};--type-a:{type_a};--type-b:{type_b}">'
            f'<div class="sample-inner">{name}</div><i class="type-inlay"></i></div>'
            f'<div class="swatches">{swatches}</div></article>'
        )
    groups.append(
        f'<section class="gen" data-generation="{generation}">'
        f'<div class="gen-head"><h3>{generation}세대</h3><small>{len(selected)}종</small></div>'
        f'<div class="grid">{"".join(items)}</div></section>'
    )

template = (HERE / "legendary-material-palette-template.html").read_text(encoding="utf-8")
output = HERE / "legendary-material-palette.html"
output.write_text(template.replace("@@GROUPS@@", "\n".join(groups)), encoding="utf-8")
print(output, len(species), output.stat().st_size)
