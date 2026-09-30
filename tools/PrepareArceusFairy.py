"""Package the pinned SpriteCollab Fairy Arceus animation for Pokechi.

Only source-frame extraction, nearest-neighbor scaling and GIF encoding occur.
No hand-drawn or substitute frames are inserted.
"""
from pathlib import Path
import sys

from PIL import Image, ImageChops, ImageDraw, ImageSequence

from PrepareGen5Sprites import extract


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "research" / "arceus-fairy" / "source"
TARGET = ROOT / "assets" / "pokemon" / "gen4" / "arceus_fairy"


def fit(frame, animation):
    # Match the existing 64px Arceus idle/walk apparent sizes and baseline.
    if animation == "Idle":
        size, offset = (42, 77), (11, 20)
    else:
        size, offset = (38, 70), (13, 24)
    scaled = frame.resize(size, Image.Resampling.NEAREST)
    canvas = Image.new("RGBA", (64, 64))
    canvas.paste(scaled, offset, scaled)
    return canvas


def encode(frames, durations, output):
    all_pixels = [list(frame.get_flattened_data()) for frame in frames]
    if any(pixel[3] not in (0, 255) for pixels in all_pixels for pixel in pixels):
        raise ValueError("Source has partial transparency")
    colors = sorted({pixel[:3] for pixels in all_pixels for pixel in pixels if pixel[3]})
    if len(colors) > 255:
        raise ValueError("GIF palette would lose colors")
    palette = [0, 0, 0] + [channel for color in colors for channel in color]
    palette += [0] * (768 - len(palette))
    lookup = {color: i + 1 for i, color in enumerate(colors)}
    indexed = []
    for pixels in all_pixels:
        image = Image.new("P", (64, 64))
        image.putpalette(palette)
        image.putdata([lookup[pixel[:3]] if pixel[3] else 0 for pixel in pixels])
        image.info["transparency"] = 0
        indexed.append(image)
    output.parent.mkdir(parents=True, exist_ok=True)
    indexed[0].save(output, save_all=True, append_images=indexed[1:], duration=durations,
                    loop=0, transparency=0, disposal=2, optimize=False)


def main():
    preview_rows = []
    for variant, color in (("normal", "default"), ("shiny", "shiny")):
        for animation in ("Idle", "Walk"):
            source_frames, durations = extract(SOURCE / variant, animation)
            frames = [fit(frame, animation) for frame in source_frames]
            if any(frame.getbbox() is None for frame in frames):
                raise ValueError("Empty frame")
            target = TARGET / (color + "_" + animation.lower() + "_8fps.gif")
            encode(frames, durations, target)
            with Image.open(target) as gif:
                decoded = [(frame.convert("RGBA").copy(), frame.info["duration"])
                           for frame in ImageSequence.Iterator(gif)]
            if len(decoded) != len(frames) or [duration for _, duration in decoded] != durations:
                raise ValueError("GIF frame timing changed: " + str(target))
            if any(ImageChops.difference(actual, expected).getbbox() is not None
                   for (actual, _), expected in zip(decoded, frames)):
                raise ValueError("GIF pixels changed: " + str(target))
            preview_rows.append((variant + " " + animation.lower(), frames))
            print(target.relative_to(ROOT), len(frames), "frames")
    preview = Image.new("RGB", (880, 420), "#19232d")
    draw = ImageDraw.Draw(preview)
    for row, (label, frames) in enumerate(preview_rows):
        top = 10 + row * 102
        draw.text((8, top), label, fill="white")
        for index, frame in enumerate(frames):
            x = 130 + index * 92
            enlarged = frame.resize((80, 80), Image.Resampling.NEAREST)
            preview.paste(enlarged, (x, top + 15), enlarged)
    preview_path = ROOT / "diagnostics" / "arceus-fairy-motion.png"
    preview_path.parent.mkdir(parents=True, exist_ok=True)
    preview.save(preview_path)
    print(preview_path.relative_to(ROOT))


if __name__ == "__main__":
    sys.exit(main())
