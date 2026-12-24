#!/usr/bin/env python3
"""
Ability and menu icons for Ashen Crown, from game-icons.net silhouettes (CC BY 3.0, see
Assets/AshenCrown/Resources/Art/Icons/CREDITS.txt).

usage: python3 make_icons.py <game-icons repo dir> <out dir>

Each icon is painted at 256 px:
- a background lit by its element (fire, frost, holy, shadow, nature, blood, steel, gold), with a light burst behind
  the symbol, a grain of mottled texture and the element's own particles (embers, sparkles, smoke, motes);
- the symbol filled with the element's colours, bevelled and lit from the upper left, with a specular edge, an outer
  glow and a drop shadow;
- a bevelled bronze frame with corner studs and a dark vignette.
"""
import io, os, sys, glob, math
import numpy as np
import cairosvg
from PIL import Image, ImageFilter

S = 256
rng = np.random.default_rng(7)

# element -> (background inner, background outer, symbol top, symbol mid, symbol bottom, glow, particles)
EL = {
    "fire":   ((150, 52, 14), (16, 6, 4), (255, 246, 190), (255, 170, 60), (190, 50, 20), (255, 120, 30), "embers"),
    "holy":   ((150, 120, 52), (18, 14, 8), (255, 255, 240), (255, 226, 140), (205, 150, 60), (255, 215, 120), "sparkles"),
    "shadow": ((70, 40, 110), (8, 5, 14), (230, 210, 255), (170, 120, 230), (80, 40, 140), (150, 90, 230), "smoke"),
    "nature": ((40, 100, 50), (6, 14, 8), (230, 255, 210), (140, 220, 120), (40, 130, 70), (120, 230, 120), "motes"),
    "blood":  ((120, 20, 20), (14, 4, 4), (255, 210, 200), (230, 70, 60), (120, 12, 12), (230, 40, 30), "drops"),
    "steel":  ((62, 70, 84), (8, 9, 12), (250, 252, 255), (178, 188, 204), (92, 98, 112), (160, 180, 210), "scratches"),
    "gold":   ((110, 80, 30), (12, 9, 5), (255, 246, 210), (235, 190, 100), (150, 100, 40), (240, 190, 90), "motes"),
    "frost":  ((40, 90, 130), (5, 10, 16), (240, 252, 255), (150, 210, 255), (50, 110, 180), (140, 210, 255), "sparkles"),
}

# icon name in the game -> (svg file, element)
ICONS = {
    # knight
    "Mace": ("flanged-mace", "steel"), "Shield Bash": ("shield-bash", "steel"), "Taunt": ("shouting", "blood"),
    "Guard": ("checked-shield", "steel"), "Judgement": ("hammer-drop", "holy"), "Ground Breaker": ("groundbreaker", "gold"),
    "Rallying Cry": ("sonic-shout", "holy"), "Holy Hammer": ("warhammer", "fire"),
    # pyromancer
    "Firebolt": ("fire-ray", "fire"), "Fireball": ("fireball", "fire"), "Burning Ground": ("burning-embers", "fire"),
    "Blink": ("teleport", "shadow"), "Meteor": ("burning-meteor", "fire"), "Fire Nova": ("fire-ring", "fire"),
    "Flame Wall": ("firewall", "fire"), "Flame Lance": ("flaming-trident", "fire"),
    # rogue
    "Daggers": ("daggers", "steel"), "Shadow Step": ("shadow-follower", "shadow"), "Oil Flask": ("fizzing-flask", "nature"), "Smoke Bomb": ("smoke-bomb", "shadow"),
    "Vanish": ("hooded-assassin", "shadow"), "Death Blossom": ("spinning-blades", "blood"), "Throwing Knife": ("thrown-knife", "steel"),
    "Tar Trap": ("spill", "shadow"), "Twin Fangs": ("broad-dagger", "blood"),
    # warden
    "Axe": ("battle-axe", "steel"), "Mending Light": ("healing", "nature"), "Ward": ("magic-shield", "holy"),
    "Chain Hook": ("harpoon-chain", "steel"), "Sanctuary": ("holy-symbol", "holy"), "Holy Bolt": ("sun-spear", "holy"),
    "Hallowed Ground": ("sunbeams", "holy"), "Great Axe": ("battered-axe", "steel"),
    # skill tree kinds and menus
    "_stat": ("muscle-up", "gold"), "_upgrade": ("upgrade", "gold"), "_passive": ("aura", "holy"),
    "_trophy": ("trophy-cup", "gold"), "_book": ("open-book", "gold"), "_anvil": ("anvil", "fire"), "_skull": ("skull-crack", "blood"),
    "_hourglass": ("hourglass", "gold"), "_campfire": ("campfire", "fire"), "_lore": ("scroll-unfurled", "gold"), "_locked": ("padlock", "steel"),
    # inventory
    "_bag": ("swap-bag", "gold"), "_coin": ("two-coins", "gold"), "_weapon": ("crossed-swords", "steel"), "_armour": ("breastplate", "steel"),
}


def find_svg(root, name):
    hits = glob.glob(os.path.join(root, "**", name + ".svg"), recursive=True)
    if not hits:
        raise SystemExit("missing svg " + name)
    return hits[0]


def mask_of(path, size):
    png = cairosvg.svg2png(url=path, output_width=size, output_height=size)
    im = Image.open(io.BytesIO(png)).convert("L")
    return np.asarray(im, np.float32) / 255.0


def blur(a, r):
    im = Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(r)), np.float32) / 255.0


def shift(a, dx, dy):
    out = np.zeros_like(a)
    h, w = a.shape
    xs, xd = (slice(0, w - dx), slice(dx, w)) if dx >= 0 else (slice(-dx, w), slice(0, w + dx))
    ys, yd = (slice(0, h - dy), slice(dy, h)) if dy >= 0 else (slice(-dy, h), slice(0, h + dy))
    out[yd, xd] = a[ys, xs]
    return out


def noise(scale, octaves=4):
    """Smooth value noise in 0..1 (sum of upscaled random grids)."""
    acc = np.zeros((S, S), np.float32); amp = 1.0; tot = 0.0
    for o in range(octaves):
        n = max(2, int(scale * 2 ** o))
        g = rng.random((n, n)).astype(np.float32)
        im = Image.fromarray((g * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC)
        acc += np.asarray(im, np.float32) / 255.0 * amp; tot += amp; amp *= 0.5
    return acc / tot


def lerp3(a, b, t):
    a = np.array(a, np.float32) / 255; b = np.array(b, np.float32) / 255
    return a[None, None, :] + (b - a)[None, None, :] * t[..., None]


def particles(kind, glow):
    """An RGB layer of the element's particles (additive) and its coverage."""
    layer = np.zeros((S, S, 3), np.float32)
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    g = np.array(glow, np.float32) / 255
    if kind == "embers":
        for _ in range(26):
            x, y = rng.uniform(20, S - 20), rng.uniform(30, S - 20)
            r = rng.uniform(1.2, 3.2); a = rng.uniform(0.4, 1.0)
            d = np.exp(-((xx - x) ** 2 + (yy - y) ** 2) / (2 * r * r))
            layer += d[..., None] * (g * 0.6 + np.array([1, 0.85, 0.5]) * 0.6)[None, None, :] * a
    elif kind == "sparkles":
        for _ in range(14):
            x, y = rng.uniform(24, S - 24), rng.uniform(24, S - 24)
            ln = rng.uniform(5, 12); a = rng.uniform(0.5, 1.0)
            d = np.exp(-np.abs(xx - x) / 1.0) * np.exp(-np.abs(yy - y) / ln) + np.exp(-np.abs(yy - y) / 1.0) * np.exp(-np.abs(xx - x) / ln)
            layer += np.clip(d, 0, 1)[..., None] * (g * 0.5 + 0.5)[None, None, :] * a
    elif kind == "smoke":
        n = noise(3, 5); n = np.clip((n - 0.45) * 2.2, 0, 1) * 0.55
        layer += n[..., None] * g[None, None, :] * 0.8
    elif kind == "motes":
        for _ in range(18):
            x, y = rng.uniform(20, S - 20), rng.uniform(20, S - 20)
            r = rng.uniform(1.5, 4); a = rng.uniform(0.3, 0.8)
            d = np.exp(-((xx - x) ** 2 + (yy - y) ** 2) / (2 * r * r))
            layer += d[..., None] * (g * 0.7 + 0.3)[None, None, :] * a
    elif kind == "drops":
        for _ in range(16):
            x, y = rng.uniform(16, S - 16), rng.uniform(16, S - 16)
            r = rng.uniform(2, 6)
            d = ((xx - x) ** 2 + (yy - y) ** 2) < r * r
            layer -= d[..., None] * 0.25
    elif kind == "scratches":
        for _ in range(22):
            x0, y0 = rng.uniform(0, S), rng.uniform(0, S)
            ang = rng.uniform(-0.6, 0.6) + math.pi / 4; ln = rng.uniform(20, 70)
            t = np.clip(((xx - x0) * math.cos(ang) + (yy - y0) * math.sin(ang)) / ln, 0, 1)
            px = x0 + t * ln * math.cos(ang); py = y0 + t * ln * math.sin(ang)
            d = np.exp(-((xx - px) ** 2 + (yy - py) ** 2) / 0.9)
            layer += d[..., None] * 0.18
    return layer


def frame(img):
    """Bevelled bronze frame with corner studs and a dark vignette, drawn over img (float RGB)."""
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    edge = np.minimum(np.minimum(xx, yy), np.minimum(S - 1 - xx, S - 1 - yy))
    # vignette inside
    c = (S - 1) / 2
    r = np.sqrt((xx - c) ** 2 + (yy - c) ** 2) / (S * 0.72)
    img *= (1 - 0.55 * np.clip(r, 0, 1) ** 2.2)[..., None]
    bronze_hi, bronze, bronze_lo = np.array([1.0, 0.86, 0.55]), np.array([0.62, 0.46, 0.24]), np.array([0.22, 0.15, 0.08])
    fw = 11.0
    band = (edge < fw)
    t = np.clip(edge / fw, 0, 1)
    # a bevel: light on the top-left faces, dark on the bottom-right
    light = np.where((xx + yy) < (S - 1), 1.0, 0.0)
    prof = np.sin(t * math.pi)            # rounded profile across the band
    col = bronze[None, None, :] * (0.55 + 0.45 * prof)[..., None]
    col = col + (bronze_hi - bronze)[None, None, :] * (light * prof * 0.45)[..., None]
    col = col * (1 - (1 - light) * 0.35)[..., None]
    img = np.where(band[..., None], col, img)
    # thin dark lines at the outer and inner edges of the frame
    for e, a in ((0.0, 0.95), (fw, 0.9)):
        d = np.exp(-((edge - e) ** 2) / 1.2)
        img = img * (1 - d * a)[..., None] + (bronze_lo[None, None, :] * d[..., None] * a)
    # corner studs
    for (sx, sy) in ((fw * 0.55, fw * 0.55), (S - 1 - fw * 0.55, fw * 0.55), (fw * 0.55, S - 1 - fw * 0.55), (S - 1 - fw * 0.55, S - 1 - fw * 0.55)):
        d2 = (xx - sx) ** 2 + (yy - sy) ** 2
        stud = d2 < 30
        hl = np.exp(-((xx - sx + 1.5) ** 2 + (yy - sy + 1.5) ** 2) / 4)
        scol = bronze[None, None, :] * 0.9 + bronze_hi[None, None, :] * hl[..., None] * 0.8
        img = np.where(stud[..., None], scol, img)
    return img


def make(svg, el):
    bg_in, bg_out, top, mid, bot, glow, kind = EL[el]
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    c = (S - 1) / 2
    # background: radial light from a little above the middle, mottled
    r = np.clip(np.sqrt((xx - c) ** 2 + (yy - c * 0.88) ** 2) / (S * 0.68), 0, 1)
    img = lerp3(bg_in, bg_out, r ** 1.3)
    img *= (0.82 + 0.36 * noise(4, 5))[..., None]
    # light burst behind the symbol: soft rays
    ang = np.arctan2(yy - c, xx - c)
    rays = (0.5 + 0.5 * np.cos(ang * 9 + 0.4)) ** 6 * np.clip(1 - r * 1.3, 0, 1)
    img += rays[..., None] * (np.array(glow, np.float32) / 255 * 0.22)[None, None, :]
    img += particles(kind, glow) * 0.8

    # symbol mask, inset so it sits inside the frame
    big = mask_of(svg, int(S * 0.7))
    m = np.zeros((S, S), np.float32)
    o = (S - big.shape[0]) // 2
    m[o:o + big.shape[0], o:o + big.shape[1]] = big

    # outer glow and drop shadow
    gl = blur(m, 10) * 1.1
    img += np.clip(gl, 0, 1)[..., None] * (np.array(glow, np.float32) / 255 * 0.75)[None, None, :]
    sh = shift(blur(m, 3), 3, 4)
    img *= (1 - np.clip(sh, 0, 1) * 0.7)[..., None]

    # symbol fill: three-colour vertical gradient across the symbol's own height
    rows = np.where(m.max(axis=1) > 0.3)[0]
    y0, y1 = (rows.min(), rows.max()) if len(rows) else (0, S - 1)
    t = np.clip((yy - y0) / max(1, y1 - y0), 0, 1)
    fill = np.where((t < 0.5)[..., None], lerp3(top, mid, t * 2), lerp3(mid, bot, (t - 0.5) * 2))
    # bevel: a height field from the blurred mask, lit from the upper left
    h = blur(m, 2.2)
    gx = np.gradient(h, axis=1); gy = np.gradient(h, axis=0)
    nx, ny = -gx * 6, -gy * 6
    nz = np.ones_like(nx)
    ln = np.sqrt(nx ** 2 + ny ** 2 + nz ** 2)
    L = np.array([-0.55, -0.65, 0.52]); L /= np.linalg.norm(L)
    diff = np.clip((nx * L[0] + ny * L[1] + nz * L[2]) / ln, 0, 1)
    spec = diff ** 24
    shaded = fill * (0.55 + 0.6 * diff)[..., None] + spec[..., None] * 0.55
    # a dark rim so the symbol reads on any background
    rim = np.clip(blur(m, 1.5) - blur(m, 0.6) * 0.0, 0, 1)
    outline = np.clip(blur((blur(m, 1.2) > 0.05).astype(np.float32), 1.0), 0, 1)
    img = img * (1 - outline * 0.85)[..., None] + np.array([0.03, 0.02, 0.02])[None, None, :] * outline[..., None] * 0.85
    img = img * (1 - m)[..., None] + shaded * m[..., None]

    img = frame(np.clip(img, 0, 1))
    out = np.clip(img * 255, 0, 255).astype(np.uint8)
    return Image.fromarray(out, "RGB")


def slug(n):
    return n.strip("_").lower().replace(" ", "_")


def main():
    root, out = sys.argv[1], sys.argv[2]
    only = set(sys.argv[3:])
    os.makedirs(out, exist_ok=True)
    for name, (svg, el) in ICONS.items():
        if only and slug(name) not in only: continue
        im = make(find_svg(root, svg), el)
        im.save(os.path.join(out, "icon_" + slug(name) + ".png"))
    print(len(ICONS), "icons")


if __name__ == "__main__":
    main()
