"""Complete the 17 partially available PMD sprite sets without touching the app.

The eight absent shiny sets are recolored from their normal PMD sheets using
normal/shiny battle GIF color correspondences. The nine absent Walk sheets are
derived from the existing eight-direction Idle sheets as modest motion proxies.
"""

from __future__ import annotations

import json
import shutil
import xml.etree.ElementTree as ET
from collections import Counter
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "research" / "gen5-9-sprites"
OUTPUT = SOURCE / "completed-17"
SHINY_ONLY = {588, 820, 847, 868, 896, 916, 933, 1007}
WALK_ONLY = {618, 683, 733, 929, 945, 990, 1003, 1020, 1021}
TARGETS = SHINY_ONLY | WALK_ONLY
MANIFEST = json.loads((SOURCE / "manifest.json").read_text(encoding="utf-8"))
RECORDS = {entry["id"]: entry for entry in MANIFEST["records"]}


def folder(entry: dict, variant: str, base: Path = SOURCE / "pmd") -> Path:
    return base / f"gen{entry['generation']}" / f"{entry['id']:04d}" / variant


def frame_size(xml_file: Path, name: str) -> tuple[int, int, list[int]]:
    tree = ET.parse(xml_file)
    anim = next((item for item in tree.findall("./Anims/Anim") if item.findtext("Name") == name), None)
    if anim is None:
        raise ValueError(f"{xml_file}: no {name} animation")
    width = int(anim.findtext("FrameWidth"))
    height = int(anim.findtext("FrameHeight"))
    durations = [int(item.text) for item in anim.findall("./Durations/Duration")]
    return width, height, durations


def battle_pair(entry: dict) -> tuple[np.ndarray, np.ndarray]:
    location = SOURCE / "battle" / f"gen{entry['generation']}" / f"{entry['id']:04d}"
    normal = Image.open(location / "normal.gif").convert("RGBA")
    shiny = Image.open(location / "shiny.gif").convert("RGBA")
    if normal.size != shiny.size:
        shiny = shiny.resize(normal.size, Image.Resampling.NEAREST)
    return np.asarray(normal), np.asarray(shiny)


def palette_pairs(entry: dict) -> tuple[np.ndarray, np.ndarray]:
    normal, shiny = battle_pair(entry)
    visible = (normal[:, :, 3] >= 128) & (shiny[:, :, 3] >= 128)
    original = normal[:, :, :3][visible]
    alternate = shiny[:, :, :3][visible]
    if len(original) < 20:
        raise ValueError(f"#{entry['id']}: too few aligned battle pixels")
    pairs = Counter((tuple(a), tuple(b)) for a, b in zip(original, alternate))
    # Keep the most common mapped output for every source color. Battle GIFs
    # share geometry, so coordinate pairs preserve distinct color regions.
    mapping: dict[tuple[int, int, int], tuple[int, int, int]] = {}
    for (a, b), _ in pairs.most_common():
        mapping.setdefault(a, b)
    return np.array(list(mapping), dtype=np.float32), np.array(list(mapping.values()), dtype=np.float32)


def recolor_sheet(source: Path, target: Path, normal_colors: np.ndarray, shiny_colors: np.ndarray) -> None:
    array = np.array(Image.open(source).convert("RGBA"))
    visible = array[:, :, 3] > 0
    colors, inverse = np.unique(array[:, :, :3][visible], axis=0, return_inverse=True)
    # RGB nearest-neighbor is deterministic and keeps the source PMD pixel
    # geometry and alpha exactly. Slight blending avoids severe palette jumps.
    distances = np.sum((colors[:, None, :].astype(np.float32) - normal_colors[None]) ** 2, axis=2)
    nearest = np.argmin(distances, axis=1)
    deltas = shiny_colors[nearest] - normal_colors[nearest]
    out_colors = np.clip(colors.astype(np.float32) + deltas, 0, 255).astype(np.uint8)
    result = array.copy()
    result[:, :, :3][visible] = out_colors[inverse]
    target.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(result, "RGBA").save(target)
    assert np.array_equal(result[:, :, 3], array[:, :, 3])


def make_walk(idle_file: Path, xml_file: Path, target: Path) -> None:
    width, height, _ = frame_size(xml_file, "Idle")
    idle = Image.open(idle_file).convert("RGBA")
    if idle.height != height * 8 or idle.width % width:
        raise ValueError(f"Unexpected eight-direction idle sheet: {idle_file}")
    frame_count = idle.width // width
    output = Image.new("RGBA", (width * 4, height * 8))
    for direction in range(8):
        for step in range(4):
            original_frame = step % frame_count
            tile = idle.crop((original_frame * width, direction * height,
                              (original_frame + 1) * width, (direction + 1) * height))
            # A one-pixel sway and a one-pixel rise make a restrained walk
            # proxy. They never synthesize anatomy or new facing directions.
            x_offset = (-1, 0, 1, 0)[step]
            y_offset = (0, -1, 0, 0)[step]
            frame = Image.new("RGBA", (width, height))
            frame.alpha_composite(tile, (x_offset, y_offset))
            output.alpha_composite(frame, (step * width, direction * height))
    target.parent.mkdir(parents=True, exist_ok=True)
    output.save(target)


def add_walk_xml(xml_file: Path) -> None:
    tree = ET.parse(xml_file)
    root = tree.getroot()
    anims = root.find("Anims")
    assert anims is not None
    if any(anim.findtext("Name") == "Walk" for anim in anims.findall("Anim")):
        return
    width, height, _ = frame_size(xml_file, "Idle")
    walk = ET.Element("Anim")
    for tag, value in (("Name", "Walk"), ("Index", "0"), ("FrameWidth", str(width)), ("FrameHeight", str(height))):
        ET.SubElement(walk, tag).text = value
    durations = ET.SubElement(walk, "Durations")
    for duration in (4, 4, 4, 4):
        ET.SubElement(durations, "Duration").text = str(duration)
    anims.insert(0, walk)
    ET.indent(tree, space="  ")
    tree.write(xml_file, encoding="utf-8", xml_declaration=True)


def render_preview() -> None:
    thumb = 112
    line_height = 150
    canvas = Image.new("RGB", (600, line_height * len(TARGETS) + 38), "#202330")
    draw = ImageDraw.Draw(canvas)
    draw.text((12, 12), "Normal idle     Shiny idle       Normal walk      Shiny walk", fill="white")
    for row, pokemon_id in enumerate(sorted(TARGETS)):
        entry = RECORDS[pokemon_id]
        draw.text((8, 47 + row * line_height), f"#{pokemon_id} {entry['name']}", fill="white")
        for column, (variant, action) in enumerate((("normal", "Idle"), ("shiny", "Idle"), ("normal", "Walk"), ("shiny", "Walk"))):
            location = folder(entry, variant, OUTPUT)
            width, height, _ = frame_size(location / "AnimData.xml", action)
            sheet = Image.open(location / f"{action}-Anim.png").convert("RGBA")
            tile = sheet.crop((0, 0, width, height))
            tile.thumbnail((thumb, thumb), Image.Resampling.NEAREST)
            tile = tile.resize((tile.width * 3, tile.height * 3), Image.Resampling.NEAREST)
            tile.thumbnail((thumb, thumb), Image.Resampling.NEAREST)
            x = 140 + column * 115
            y = 48 + row * line_height
            background = Image.new("RGBA", (thumb, thumb), "#343845")
            background.alpha_composite(tile, ((thumb - tile.width) // 2, (thumb - tile.height) // 2))
            canvas.paste(background.convert("RGB"), (x, y))
    canvas.save(OUTPUT / "preview-contact-sheet.png")


def validate() -> None:
    for pokemon_id in TARGETS:
        entry = RECORDS[pokemon_id]
        for variant in ("normal", "shiny"):
            complete = folder(entry, variant, OUTPUT)
            xml_file = complete / "AnimData.xml"
            for action in ("Idle", "Walk"):
                width, height, durations = frame_size(xml_file, action)
                image = Image.open(complete / f"{action}-Anim.png").convert("RGBA")
                if image.size != (width * len(durations), height * 8):
                    raise ValueError(f"Invalid dimensions: #{pokemon_id} {variant} {action}: {image.size}")
                if image.getbbox() is None:
                    raise ValueError(f"Blank sprite: #{pokemon_id} {variant} {action}")
                if action == "Walk" and pokemon_id in WALK_ONLY:
                    frames = [image.crop((width * i, 0, width * (i + 1), height)).tobytes() for i in range(4)]
                    if len(set(frames)) < 2:
                        raise ValueError(f"No walk motion: #{pokemon_id} {variant}")
        if pokemon_id in SHINY_ONLY:
            normal = Image.open(folder(entry, "normal", OUTPUT) / "Idle-Anim.png").convert("RGBA")
            shiny = Image.open(folder(entry, "shiny", OUTPUT) / "Idle-Anim.png").convert("RGBA")
            if normal.size != shiny.size or normal.getchannel("A").tobytes() != shiny.getchannel("A").tobytes():
                raise ValueError(f"Shiny silhouette changed: #{pokemon_id}")
            if normal.tobytes() == shiny.tobytes():
                raise ValueError(f"Shiny is identical: #{pokemon_id}")


def main() -> None:
    OUTPUT.mkdir(parents=True, exist_ok=True)
    report = ["# 보완된 17종", "", "원본은 `../pmd/`에 보존했습니다. 이 폴더는 현재 앱과 설치 파일에 연결되지 않습니다.", ""]
    for pokemon_id in sorted(TARGETS):
        entry = RECORDS[pokemon_id]
        for variant in ("normal", "shiny"):
            original = folder(entry, variant)
            complete = folder(entry, variant, OUTPUT)
            complete.mkdir(parents=True, exist_ok=True)
            for name in ("Idle-Anim.png", "Walk-Anim.png", "AnimData.xml"):
                if (original / name).exists():
                    shutil.copy2(original / name, complete / name)
        if pokemon_id in SHINY_ONLY:
            normal_colors, shiny_colors = palette_pairs(entry)
            for name in ("Idle-Anim.png", "Walk-Anim.png"):
                recolor_sheet(folder(entry, "normal") / name,
                              folder(entry, "shiny", OUTPUT) / name,
                              normal_colors, shiny_colors)
            shutil.copy2(folder(entry, "normal") / "AnimData.xml", folder(entry, "shiny", OUTPUT) / "AnimData.xml")
            method = "일반 PMD 시트를 배틀 GIF의 일반↔이로치 색 대응으로 재채색"
        else:
            for variant in ("normal", "shiny"):
                complete = folder(entry, variant, OUTPUT)
                make_walk(complete / "Idle-Anim.png", complete / "AnimData.xml", complete / "Walk-Anim.png")
                add_walk_xml(complete / "AnimData.xml")
            method = "기존 8방향 대기 시트로 4프레임 움직임 대체 시트 제작"
        report.append(f"- #{pokemon_id} {entry['name']}: {method}")
    report.extend(("", "이로치 재채색은 색 대응의 근사치입니다. 걷기 대체 시트는 흔들림/상하 움직임이며 새로운 다리 자세는 아닙니다.",
                   "포켓몬 이미지의 재배포 권한은 별도 확인이 필요합니다.", ""))
    (OUTPUT / "README.md").write_text("\n".join(report), encoding="utf-8")
    validate()
    render_preview()
    print(f"Completed {len(TARGETS)} sprite sets: {OUTPUT}")


if __name__ == "__main__":
    main()
