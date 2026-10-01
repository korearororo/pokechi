"""Generate the local-only Gen5 preview catalog from pinned research metadata."""

import csv
import json
from collections import defaultdict
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / "research/gen5-9-sprites"
META = RESEARCH / "metadata"
TYPE_NAMES = {
    1: "normal", 2: "fighting", 3: "flying", 4: "poison", 5: "ground",
    6: "rock", 7: "bug", 8: "ghost", 9: "steel", 10: "fire",
    11: "water", 12: "grass", 13: "electric", 14: "psychic", 15: "ice",
    16: "dragon", 17: "dark", 18: "fairy",
}
SUB_LEGENDARY = {638, 639, 640, 641, 642, 645}


def read_csv(name):
    with (META / name).open(encoding="utf-8-sig", newline="") as handle:
        return list(csv.DictReader(handle))


def write_csv(path, fields, rows):
    with path.open("w", encoding="utf-8-sig", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=fields, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def main():
    manifest = json.loads((RESEARCH / "gen5-prepared-manifest.json").read_text(encoding="utf-8"))
    entries = manifest["entries"]
    if len(entries) != 176 or manifest["incomplete"] != 0:
        raise ValueError("Gen5 preview requires all 176 prepared appearances")
    species = {int(row["id"]): row for row in read_csv("pokemon_species.csv")}
    pokemon = {row["identifier"]: int(row["id"]) for row in read_csv("pokemon.csv")}
    names = {int(row["pokemon_species_id"]): row["name"] for row in read_csv("pokemon_species_names.csv")
             if row["local_language_id"] == "3"}
    forms = {row["identifier"]: int(row["id"]) for row in read_csv("pokemon_forms.csv")}
    form_names = {int(row["pokemon_form_id"]): row["form_name"] for row in read_csv("pokemon_form_names.csv")
                  if row["local_language_id"] == "3"}
    typed = defaultdict(dict)
    for row in read_csv("pokemon_types.csv"):
        typed[int(row["pokemon_id"])][int(row["slot"])] = TYPE_NAMES.get(int(row["type_id"]))
    rows = []
    by_number = defaultdict(list)
    for entry in entries:
        number = int(entry["number"])
        identifier = entry["identifier"]
        key = identifier.replace("-", "_")
        info = species[number]
        base_name = names[number]
        form_id = forms.get(identifier, number)
        if identifier == "unfezant-female":
            form_label = "암컷의 모습"
        elif identifier == "unfezant":
            form_label = "수컷의 모습"
        else:
            form_label = form_names.get(form_id, "")
        if len([item for item in entries if item["number"] == number]) > 1 and not form_label and identifier != info["identifier"]:
            raise ValueError("Missing Korean form name: " + identifier)
        name = base_name + (" (" + form_label + ")" if form_label else "")
        pokemon_id = pokemon.get(identifier, number)
        type_slots = typed.get(pokemon_id) or typed.get(number)
        if not type_slots or not type_slots.get(1):
            raise ValueError("Missing types: " + identifier)
        rarity = "mythical" if info["is_mythical"] == "1" else (
            "sub-legendary" if number in SUB_LEGENDARY else
            "legendary" if info["is_legendary"] == "1" else "normal")
        rows.append(dict(key=key, number=number, name=name, type1=type_slots[1],
                         type2=type_slots.get(2) or "", rarity=rarity, sprite=identifier))
        by_number[number].append(key)
    if len({row["name"] for row in rows}) != 176:
        raise ValueError("Korean names must distinguish all forms")

    parents = {number: int(info["evolves_from_species_id"])
               for number, info in species.items() if info["evolves_from_species_id"]}
    children = defaultdict(list)
    for number in by_number:
        parent = parents.get(number)
        if parent in by_number:
            children[parent].append(number)
    paths = []
    for leaf in sorted(by_number):
        if children[leaf]:
            continue
        chain = [leaf]
        while parents.get(chain[0]) in by_number:
            chain.insert(0, parents[chain[0]])
        defaults = [by_number[number][0] for number in chain]
        paths.append(defaults)
        for index, number in enumerate(chain):
            for alternate in by_number[number][1:]:
                suffix = alternate.split("_", 1)[-1]
                variant = [next((key for key in by_number[stage] if key.endswith("_" + suffix)),
                                by_number[stage][0]) for stage in chain]
                variant[index] = alternate
                paths.append(variant)
    unique_paths = list(dict.fromkeys(tuple(path) for path in paths))
    all_keys = {key for path in unique_paths for key in path}
    if all_keys != {row["key"] for row in rows}:
        raise ValueError("Evolution paths do not cover all Gen5 forms")
    write_csv(RESEARCH / "gen5-app-preview.csv",
              ["key", "number", "name", "type1", "type2", "rarity", "sprite"], rows)
    write_csv(RESEARCH / "gen5-app-preview-paths.csv",
              ["base", "stage1", "stage2"],
              [dict(zip(["base", "stage1", "stage2"], list(path) + [""] * (3 - len(path))))
               for path in unique_paths])
    print("Gen5 preview:", len(rows), "appearances,", len(unique_paths), "evolution paths")


if __name__ == "__main__":
    main()
