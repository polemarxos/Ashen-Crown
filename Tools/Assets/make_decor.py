#!/usr/bin/env python3
"""
Painted decor textures for Ashen Crown (Assets/AshenCrown/Resources/Art/Decor):

- banner_<name>.png + banner_<name>_alpha.png: woven cloth in a house colour with a dark border, a gold trim, a sleeve
  for the pole, a swallow-tail foot with frayed threads, wear and stains, and an embroidered gold crest
  (game-icons.net silhouettes, CC BY 3.0: see Resources/Art/Icons/CREDITS.txt).
- cobweb.png: a corner web (radial threads + sagging spiral), white with alpha.
- soot.png: a smoke stain that rises and spreads above a torch or candle, black with alpha.
- road_cracks.png: cracks with moss and dirt in the joints, for paved paths.

usage: python3 make_decor.py <game-icons repo dir> <rough_linen diff jpg> <out dir>
"""
import os, sys, glob, math, io
import numpy as np
import cairosvg
from PIL import Image, ImageFilter

rng = np.random.default_rng(11)

def noise(h, w, scale, octaves=4, seed=0):
    r = np.random.default_rng(seed)
    out = np.zeros((h, w), np.float32); amp = 1.0; tot = 0
    for o in range(octaves):
        sh, sw = max(2, int(h / scale * 2 ** o)), max(2, int(w / scale * 2 ** o))
        n = r.random((sh, sw)).astype(np.float32)
        n = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255
        out += n * amp; tot += amp; amp *= 0.5
    return out / tot

def svg_mask(root, name, size):
    hits = glob.glob(os.path.join(root, "**", name + ".svg"), recursive=True)
    hits = [h for h in hits if "/badges/" not in h] or hits
    png = cairosvg.svg2png(url=hits[0], output_width=size, output_height=size)
    im = Image.open(io.BytesIO(png)).convert("RGBA")
    a = np.asarray(im, np.float32)
    # game-icons: white symbol on a black square (or transparent): the symbol is the bright part
    lum = a[..., :3].mean(-1) / 255 * (a[..., 3] / 255)
    return lum

def blur(a, r):
    return np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r)), np.float32) / 255

BANNERS = {
    # name: (cloth colour, crest svg)
    "knight":     ((58, 72, 108), "lion"),
    "pyromancer": ((132, 30, 18), "fire-silhouette"),
    "rogue":      ((30, 62, 36), "daggers"),
    "warden":     ((128, 92, 30), "crossed-axes"),
    "crown":      ((112, 20, 20), "crown"),
    "skull":      ((32, 30, 34), "crowned-skull"),
}

def banner(root, linen, name, col, crest, out):
    W, H = 256, 512
    weave = np.asarray(Image.open(linen).convert("L").resize((W, W)), np.float32) / 255
    weave = np.vstack([weave, weave])[:H]
    weave = (weave - weave.mean()) * 1.1 + 1.0
    base = np.array(col, np.float32) / 255
    img = np.ones((H, W, 3), np.float32) * base
    img *= weave[..., None]
    # dye unevenness, fading toward the foot, grime
    img *= (0.85 + 0.3 * noise(H, W, 90, 4, 1))[..., None]
    y = np.linspace(0, 1, H)[:, None]
    img *= (1.0 - 0.18 * y)[..., None]
    grime = noise(H, W, 40, 5, 2 + len(name))
    img *= (1 - 0.35 * np.clip((grime - 0.55) * 3, 0, 1) * (0.4 + 0.6 * y))[..., None]
    # border: darker band, then a gold trim line
    yy, xx = np.mgrid[0:H, 0:W]
    tail = 70                                         # swallow-tail depth at the foot
    foot = H - 6 - tail * (1 - np.abs(xx - W / 2) / (W / 2))   # the V cut: highest at the centre
    d_side = np.minimum(xx, W - 1 - xx)
    d_foot = foot - yy
    d_edge = np.minimum(d_side, d_foot)
    band = (d_edge < 16) & (yy > 34)
    img[band] *= 0.55
    trim = (np.abs(d_edge - 18) < 2.2) & (yy > 40)
    gold = np.array([0.82, 0.64, 0.28], np.float32)
    img[trim] = gold * (0.8 + 0.4 * noise(H, W, 6, 2, 3)[trim])[:, None]
    # sleeve for the pole at the top
    sleeve = yy < 34
    img[sleeve] *= 0.6
    img[(yy >= 32) & (yy < 36)] = gold * 0.8
    # crest, embroidered: gold with a dark outline, bevel lit from the upper left, thread texture
    S = 170
    m = svg_mask(root, crest, S)
    mm = np.zeros((H, W), np.float32)
    ox, oy = (W - S) // 2, 120
    mm[oy:oy + S, ox:ox + S] = m
    outline = np.clip(blur(mm, 3) * 3 - mm * 3, 0, 1)
    hi = np.clip(mm - np.roll(np.roll(blur(mm, 2), 3, 0), 3, 1), 0, 1)
    lo = np.clip(mm - np.roll(np.roll(blur(mm, 2), -3, 0), -3, 1), 0, 1)
    thread = 0.85 + 0.3 * np.sin((xx + yy) * 1.7) * 0.5
    gold_c = gold[None, None, :] * (thread[..., None]) * (1 + hi[..., None] * 0.6 - lo[..., None] * 0.5)
    img = img * (1 - outline[..., None] * 0.7)
    img = img * (1 - mm[..., None]) + gold_c * mm[..., None]
    # alpha: the cloth, cut at the swallow tail, frayed and holed
    fray = noise(H, W, 8, 3, 4)
    alpha = (d_foot > (fray - 0.5) * 10).astype(np.float32)
    holes = noise(H, W, 14, 3, 5 + sum(map(ord, name)))
    alpha *= ~((holes > 0.8) & (y[:, 0][:, None] > 0.55) & (d_edge > 18))
    alpha[:, :1] = 0; alpha[:, -1:] = 0
    rgb = np.clip(img, 0, 1)
    Image.fromarray((rgb * 255).astype(np.uint8)).save(os.path.join(out, f"banner_{name}.png"))
    Image.fromarray((alpha * 255).astype(np.uint8)).save(os.path.join(out, f"banner_{name}_alpha.png"))

def cobweb(out):
    S = 512
    a = np.zeros((S, S), np.float32)
    from PIL import ImageDraw
    im = Image.new("L", (S, S), 0); d = ImageDraw.Draw(im)
    cx, cy = 6, 6                         # anchored in the corner (top left)
    spokes = [math.radians(a_) for a_ in np.linspace(3, 87, 9) + rng.normal(0, 3, 9)]
    for ang in spokes:
        L = S * (0.92 + rng.random() * 0.1)
        d.line([(cx, cy), (cx + math.cos(ang) * L, cy + math.sin(ang) * L)], fill=200, width=2)
    r = 26
    while r < S * 0.95:
        pts = []
        for k, ang in enumerate(spokes):
            rr = r * (1 + rng.normal(0, 0.03))
            pts.append((cx + math.cos(ang) * rr, cy + math.sin(ang) * rr))
        for p, q in zip(pts, pts[1:]):
            # each strand sags toward the corner between spokes
            mx, my = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
            sag = 0.975 - 0.02 * rng.random()
            mid = (cx + (mx - cx) * sag, cy + (my - cy) * sag)
            d.line([p, mid, q], fill=150, width=1)
        r *= 1.17 + rng.random() * 0.06
    a = np.asarray(im.filter(ImageFilter.GaussianBlur(0.7)), np.float32) / 255
    a *= 0.6 + 0.4 * noise(S, S, 60, 3, 6)
    a = np.clip(a * 1.6, 0, 1)
    rgba = np.dstack([np.full((S, S), 235), np.full((S, S), 232), np.full((S, S), 225), a * 255]).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(out, "cobweb.png"))

def soot(out):
    W, H = 256, 512
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    v = 1 - yy / H                          # 0 at the bottom (the flame), 1 at the top
    spread = 0.12 + 0.38 * v
    dx = (xx - W / 2) / (W / 2)
    shape = np.exp(-(dx / spread) ** 2) * np.clip(1 - v * 1.05, 0, 1) ** 0.7 * np.clip(v * 8, 0, 1)
    shape *= 0.55 + 0.45 * noise(H, W, 50, 4, 7)
    a = np.clip(shape * 1.2, 0, 1) * 0.85
    rgba = np.dstack([np.full((H, W), 8), np.full((H, W), 7), np.full((H, W), 6), a * 255]).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(out, "soot.png"))

def road_cracks(out):
    S = 512
    from PIL import ImageDraw
    im = Image.new("L", (S, S), 0); d = ImageDraw.Draw(im)
    for k in range(5):
        x, y = rng.random() * S, rng.random() * S
        ang = rng.random() * math.tau
        for step in range(40):
            ang += rng.normal(0, 0.45)
            nx, ny = x + math.cos(ang) * 14, y + math.sin(ang) * 14
            w = max(1, int(4 - step * 0.08))
            d.line([(x, y), (nx, ny)], fill=255, width=w)
            if rng.random() < 0.12:              # a side branch
                bx, by, ba = nx, ny, ang + rng.choice([-1, 1]) * (0.8 + rng.random())
                for s2 in range(8):
                    ba += rng.normal(0, 0.4)
                    ex, ey = bx + math.cos(ba) * 10, by + math.sin(ba) * 10
                    d.line([(bx, by), (ex, ey)], fill=220, width=1)
                    bx, by = ex, ey
            x, y = nx % S, ny % S
    crack = np.asarray(im, np.float32) / 255
    moss = np.clip(blur(crack, 6) * 2.2, 0, 1) * (0.5 + 0.5 * noise(S, S, 30, 3, 8))
    a = np.clip(crack * 0.95 + moss * 0.75, 0, 1)
    dark = np.array([0.06, 0.05, 0.04]); green = np.array([0.2, 0.26, 0.1]); dirt = np.array([0.24, 0.2, 0.14])
    mix = noise(S, S, 40, 3, 9)[..., None]
    col = (dark * crack[..., None] + (green * mix + dirt * (1 - mix)) * (1 - crack[..., None]))
    rgba = np.dstack([np.clip(col, 0, 1) * 255, a * 255]).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(out, "road_cracks.png"))

def main():
    root, linen, out = sys.argv[1:4]
    os.makedirs(out, exist_ok=True)
    for name, (col, crest) in BANNERS.items():
        banner(root, linen, name, col, crest, out)
    cobweb(out); soot(out); road_cracks(out)
    print("decor textures in", out)

if __name__ == "__main__":
    main()
