#!/usr/bin/env python3
"""
Ability and menu icons for Ashen Crown, from game-icons.net silhouettes (CC BY 3.0, see
Assets/AshenCrown/Resources/Art/Icons/CREDITS.txt).

usage: python3 make_icons.py <game-icons repo dir> <out dir>

Each icon: the silhouette in a warm metal gradient with a soft inner shadow and a coloured glow, on a dark
vignetted plate tinted by the kind of power (fire, holy, shadow, steel...), with a thin bevelled frame.
"""
import io, os, sys, glob
import cairosvg
from PIL import Image, ImageFilter, ImageChops, ImageDraw

S = 128

# icon name in the game -> (svg file, tint)
STEEL, FIRE, HOLY, SHADOW, NATURE, GOLD, BLOOD = (150, 165, 190), (255, 120, 40), (255, 215, 120), (150, 110, 210), (120, 200, 110), (230, 190, 110), (200, 60, 50)
ICONS = {
    # knight
    "Mace": ("flanged-mace", STEEL), "Shield Bash": ("shield-bash", STEEL), "Taunt": ("shouting", BLOOD),
    "Guard": ("checked-shield", STEEL), "Judgement": ("hammer-drop", HOLY), "Ground Breaker": ("groundbreaker", GOLD),
    "Rallying Cry": ("sonic-shout", HOLY), "Holy Hammer": ("warhammer", FIRE),
    # pyromancer
    "Firebolt": ("fire-ray", FIRE), "Fireball": ("fireball", FIRE), "Burning Ground": ("burning-embers", FIRE),
    "Blink": ("teleport", SHADOW), "Meteor": ("burning-meteor", FIRE), "Fire Nova": ("fire-ring", FIRE),
    "Flame Wall": ("firewall", FIRE), "Flame Lance": ("flaming-trident", FIRE),
    # rogue
    "Daggers": ("daggers", STEEL), "Shadow Step": ("shadow-follower", SHADOW), "Oil Flask": ("fizzing-flask", NATURE),
    "Vanish": ("invisible", SHADOW), "Death Blossom": ("spinning-blades", BLOOD), "Throwing Knife": ("thrown-knife", STEEL),
    "Tar Trap": ("spill", SHADOW), "Twin Fangs": ("broad-dagger", BLOOD),
    # warden
    "Axe": ("battle-axe", STEEL), "Mending Light": ("healing", NATURE), "Ward": ("magic-shield", HOLY),
    "Chain Hook": ("harpoon-chain", STEEL), "Sanctuary": ("holy-symbol", HOLY), "Holy Bolt": ("sun-spear", HOLY),
    "Hallowed Ground": ("sunbeams", HOLY), "Great Axe": ("battered-axe", STEEL),
    # skill tree kinds and menus
    "_stat": ("muscle-up", GOLD), "_upgrade": ("upgrade", GOLD), "_passive": ("aura", HOLY),
    "_trophy": ("trophy-cup", GOLD), "_book": ("open-book", GOLD), "_anvil": ("anvil", FIRE), "_skull": ("skull-crack", BLOOD),
    "_hourglass": ("hourglass", GOLD), "_campfire": ("campfire", FIRE), "_lore": ("scroll-unfurled", GOLD), "_locked": ("padlock", STEEL),
}


def find_svg(root, name):
    hits = glob.glob(os.path.join(root, "**", name + ".svg"), recursive=True)
    if not hits:
        raise SystemExit("missing svg " + name)
    return hits[0]


def mask_of(path):
    png = cairosvg.svg2png(url=path, output_width=S, output_height=S)
    im = Image.open(io.BytesIO(png)).convert("RGBA")
    # white silhouette on a black square: luminance is the shape
    return im.convert("L")


def vertical(c0, c1):
    g = Image.new("RGB", (1, S))
    for y in range(S):
        t = y / (S - 1)
        g.putpixel((0, y), tuple(int(c0[i] + (c1[i] - c0[i]) * t) for i in range(3)))
    return g.resize((S, S))


def radial(inner, outer, power=1.6):
    im = Image.new("RGB", (S, S))
    px = im.load()
    c = (S - 1) / 2
    for y in range(S):
        for x in range(S):
            d = min(1.0, (((x - c) ** 2 + (y - c * 0.85) ** 2) ** 0.5) / (S * 0.72)) ** power
            px[x, y] = tuple(int(inner[i] + (outer[i] - inner[i]) * d) for i in range(3))
    return im


def make(svg, tint):
    m = mask_of(svg)
    # shrink the shape a little so it sits inside the frame
    shape = Image.new("L", (S, S), 0)
    small = m.resize((int(S * 0.78), int(S * 0.78)), Image.LANCZOS)
    o = (S - small.width) // 2
    shape.paste(small, (o, o))

    plate = radial(tuple(int(v * 0.32) for v in tint), (10, 8, 8))
    # glow behind the silhouette
    glow = shape.filter(ImageFilter.GaussianBlur(7))
    glow_col = Image.new("RGB", (S, S), tint)
    plate = Image.composite(glow_col, plate, glow.point(lambda v: int(v * 0.55)))
    # metal fill: bright at the top, warm toward the bottom, mixed with the tint
    top = tuple(min(255, int((250, 240, 220)[i] * 0.85 + tint[i] * 0.15)) for i in range(3))
    bot = tuple(int((175, 150, 115)[i] * 0.72 + tint[i] * 0.28) for i in range(3))
    metal = vertical(top, bot)
    # inner shadow: darken edges of the shape (offset blur)
    inner = ImageChops.subtract(shape, shape.filter(ImageFilter.GaussianBlur(2)).transform((S, S), Image.AFFINE, (1, 0, -1, 0, 1, -2)))
    shade = Image.new("RGB", (S, S), (40, 30, 25))
    metal = Image.composite(shade, metal, inner.point(lambda v: min(255, v * 2)))
    # a dark outline under the shape so it reads on any plate
    outline = shape.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.2))
    plate = Image.composite(Image.new("RGB", (S, S), (6, 4, 4)), plate, outline.point(lambda v: int(v * 0.85)))
    out = Image.composite(metal, plate, shape)
    # frame: dark border, a bright bevel line inside it
    d = ImageDraw.Draw(out)
    d.rectangle([0, 0, S - 1, S - 1], outline=(8, 6, 5), width=3)
    d.rectangle([3, 3, S - 4, S - 4], outline=tuple(int(v * 0.55 + 60) for v in tint), width=1)
    return out


def slug(n):
    return n.strip("_").lower().replace(" ", "_")


def main():
    root, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    for name, (svg, tint) in ICONS.items():
        im = make(find_svg(root, svg), tint)
        im.save(os.path.join(out, "icon_" + slug(name) + ".png"))
    print(len(ICONS), "icons")


if __name__ == "__main__":
    main()
