"""Create an inline animated comparison of the eight newest Gen 5 appearances.

Only reads prepared research GIFs and writes diagnostics. No GUI is opened.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageSequence

ROOT = Path(__file__).resolve().parents[1]
PREPARED = ROOT / 'research' / 'gen5-9-sprites' / 'prepared' / 'gen5'
OUTPUT = ROOT / 'diagnostics' / 'gen5-motion-review'
NAMES = (
    ('바오키', 'simisear'), ('뽀록나', 'amoonguss'),
    ('탱그릴♂', 'frillish-male'), ('탱그릴♀', 'frillish-female'),
    ('쪼마리', 'shelmet'), ('토네로스 영물', 'tornadus-therian'),
    ('볼트로스 영물', 'thundurus-therian'), ('케르디오 각오', 'keldeo-resolute'),
)
STATES = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')


def decode(path):
    with Image.open(path) as gif:
        frames = [(f.convert('RGBA').copy(), f.info['duration']) for f in ImageSequence.Iterator(gif)]
    return frames


def at_time(frames, t):
    total = sum(duration for _, duration in frames)
    local = t % total
    for frame, duration in frames:
        if local < duration:
            return frame
        local -= duration
    return frames[-1][0]


def main():
    font = ImageFont.truetype('C:/Windows/Fonts/malgun.ttf', 14)
    small = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 12)
    data = {(name, state): decode(PREPARED / name / (state + '.gif'))
            for _, name in NAMES for state in STATES}
    frames = []
    for t in range(0, 1200, 100):
        canvas = Image.new('RGB', (622, 820), '#19232d')
        draw = ImageDraw.Draw(canvas)
        draw.text((8, 8), 'Gen 5 | 50px sprites at 2x nearest-neighbor | 100ms sample', font=small, fill='white')
        for column, label in enumerate(('일반 대기', '일반 이동', '이로치 대기', '이로치 이동')):
            draw.text((112 + column * 126, 28), label, font=font, fill='#d4e5f2')
        for row, (korean, name) in enumerate(NAMES):
            y = 53 + row * 95
            draw.text((8, y + 34), korean, font=font, fill='white')
            for column, state in enumerate(STATES):
                sprite = at_time(data[name, state], t)
                sprite.thumbnail((50, 50), Image.Resampling.NEAREST)
                enlarged = sprite.resize((sprite.width * 2, sprite.height * 2), Image.Resampling.NEAREST)
                x = 110 + column * 126 + (100 - enlarged.width) // 2
                canvas.paste(enlarged, (x, y), enlarged)
        frames.append(canvas)
    OUTPUT.mkdir(parents=True, exist_ok=True)
    path = OUTPUT / 'new-eight-playback.gif'
    frames[0].save(path, save_all=True, append_images=frames[1:], duration=100,
                   loop=0, optimize=False)
    frames[0].save(OUTPUT / 'new-eight-first-frame.png')
    print(path)


if __name__ == '__main__':
    main()
