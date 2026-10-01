"""Copy verified Gen5 research outputs into the app's local asset tree.

This is an asset promotion step, not a redistribution-rights approval.
"""

import hashlib
import json
import shutil
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / "research/gen5-9-sprites"
ASSETS = ROOT / "assets"
TARGET = ASSETS / "pokemon/gen5"


def sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for block in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def copy_checked(source, target, expected=None):
    if expected and sha256(source) != expected:
        raise ValueError("Source hash mismatch: " + str(source))
    if target.exists():
        if sha256(target) != sha256(source):
            raise ValueError("Existing app asset differs; refusing overwrite: " + str(target))
        return
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(source, target)


def main():
    manifest = json.loads((RESEARCH / "gen5-prepared-manifest.json").read_text(encoding="utf-8"))
    if manifest["exported"] != 176 or manifest["incomplete"] != 0:
        raise ValueError("Gen5 research export is incomplete")
    count = 0
    for entry in manifest["entries"]:
        identifier = entry["identifier"]
        for kind in ("normal_idle", "normal_walk", "shiny_idle", "shiny_walk"):
            output = entry["outputs"][kind]
            source = RESEARCH / output["file"]
            target = TARGET / identifier / (kind + ".gif")
            copy_checked(source, target, output["sha256"])
            count += 1
    if count != 704:
        raise ValueError("Expected 704 Gen5 sprites")
    copy_checked(RESEARCH / "gen5-app-preview.csv", ASSETS / "pokemon-gen5-data.csv")
    copy_checked(RESEARCH / "gen5-app-preview-paths.csv", ASSETS / "pokemon-gen5-paths.csv")
    copy_checked(RESEARCH / "licenses/SpriteCollab-LICENSE.md", TARGET / "SpriteCollab-LICENSE.md")
    copy_checked(RESEARCH / "licenses/SpriteCollab-credit_names.txt", TARGET / "SpriteCollab-credit_names.txt")
    copy_checked(RESEARCH / "metadata/sprite-tracker-source.json", TARGET / "sprite-tracker-source.json")
    print("Promoted", count, "verified GIFs and Gen5 catalog data into assets/")


if __name__ == "__main__":
    main()
