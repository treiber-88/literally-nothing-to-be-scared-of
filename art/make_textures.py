"""Builds the game's custom textures from the CC0 source scans plus procedural painting.

Run with system Python (needs numpy, scipy, Pillow):
    python art/make_textures.py
Outputs: art/generated/*.jpg|png (used by the Blender kit) and game/assets/ui/*.png (book pages).
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from scipy.ndimage import gaussian_filter

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "textures_cc0")
OUT = os.path.join(HERE, "generated")
UI = os.path.join(HERE, "..", "game", "assets", "ui")
os.makedirs(OUT, exist_ok=True)
os.makedirs(UI, exist_ok=True)


# ---------------------------------------------------------------- helpers
def load(name, kind, size=1024):
    im = Image.open(os.path.join(SRC, f"{name}_{kind}.jpg")).convert("RGB")
    if im.size != (size, size):
        im = im.resize((size, size), Image.LANCZOS)
    return np.asarray(im).astype(np.float32) / 255.0


def save(arr, name, quality=90):
    arr = np.clip(arr, 0, 1)
    im = Image.fromarray((arr * 255 + 0.5).astype(np.uint8))
    path = os.path.join(OUT, name)
    if name.endswith(".jpg"):
        im.save(path, quality=quality)
    else:
        im.save(path)
    return path


def tile(a, n):
    return np.tile(a, (n, n, 1))


def noise(shape, sigma, rng, wrap=True):
    n = rng.standard_normal(shape).astype(np.float32)
    n = gaussian_filter(n, sigma, mode="wrap" if wrap else "reflect")
    n -= n.min()
    n /= max(n.max(), 1e-6)
    return n


def fbm(shape, rng, base=96, octaves=4):
    out = np.zeros(shape, np.float32)
    amp, tot = 1.0, 0.0
    s = base
    for _ in range(octaves):
        out += amp * noise(shape, s, rng)
        tot += amp
        amp *= 0.5
        s = max(1.0, s / 2)
    return out / tot


def height_to_normal_xy(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5
    return -dx * strength, dy * strength  # GL convention, image y is down


def combine_normal(base_rgb, add_x, add_y):
    n = base_rgb * 2 - 1
    x = n[..., 0] + add_x
    y = n[..., 1] + add_y
    z = np.maximum(n[..., 2], 0.05)
    l = np.sqrt(x * x + y * y + z * z)
    return np.stack([x / l, y / l, z / l], -1) * 0.5 + 0.5


def font(names, size):
    for n in names:
        p = os.path.join("C:\\Windows\\Fonts", n)
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


SERIF = ["georgiab.ttf", "georgia.ttf", "timesbd.ttf", "times.ttf"]
HAND = ["Inkfree.ttf", "segoesc.ttf", "comic.ttf"]
STENCIL = ["STENCIL.TTF", "impact.ttf", "arialbd.ttf"]


# ---------------------------------------------------------------- walls
def make_wall(tag, seed, bursts=0, singles=0, heavy_stain=False, stencil=None):
    rng = np.random.default_rng(seed)
    S = 2048
    ppm = S / 3.0  # pixels per metre, wall is 3 m x 3 m
    conc = tile(load("concrete_wall_008", "Diffuse"), 2) * 0.78
    conc_n = tile(load("concrete_wall_008", "nor_gl"), 2)
    conc_arm = tile(load("concrete_wall_008", "arm"), 2)
    paint = tile(load("painted_concrete", "Diffuse"), 2)
    paint_n = tile(load("painted_concrete", "nor_gl"), 2)

    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    height_m = (S - yy) / ppm  # metres above the floor

    # --- institutional green dado up to 1.35 m, chipped where the source scan is chipped
    sat = paint.max(-1) - paint.min(-1)
    lum = paint.mean(-1)
    chip = np.clip((lum - 0.42) * 4.0, 0, 1) * np.clip(1.2 - sat * 4, 0, 1)
    wear = fbm((S, S), rng, 120, 4)
    chip = np.clip(chip + np.clip((wear - 0.62) * 6, 0, 1), 0, 1)
    chip = gaussian_filter(chip, 0.8)
    edge_wobble = (noise((1, S), 40, rng)[0] - 0.5) * 0.012
    dado = 1.35 + edge_wobble[None, :]
    in_paint = np.clip((dado - height_m) * ppm / 1.5, 0, 1)
    paint_col = paint * np.array([0.42, 0.50, 0.40], np.float32)
    paint_col = paint_col * (0.75 + 0.5 * wear[..., None])
    pm = (in_paint * (1 - chip))[..., None]
    col = conc * (1 - pm) + paint_col * pm
    # dark trim line on top of the dado
    stripe = np.clip(1 - np.abs(height_m - (dado + 0.02)) * ppm / 9.0, 0, 1) * (1 - chip * 0.7)
    col = col * (1 - 0.55 * stripe[..., None])

    rough = conc_arm[..., 1] * (1 - pm[..., 0]) + 0.52 * pm[..., 0]
    nrm = conc_n * (1 - pm) + paint_n * pm
    hmap = np.zeros((S, S), np.float32)
    hmap += pm[..., 0] * 0.6  # paint film has thickness

    # --- grime: floor splash-back, ceiling soot, blotches
    grime = fbm((S, S), rng, 160, 5)
    low = np.clip(1 - height_m / 0.55, 0, 1) ** 1.6
    high = np.clip((height_m - 2.55) / 0.45, 0, 1) ** 1.5
    g = low * (0.55 + 0.45 * grime) * 0.75 + high * 0.45
    blot = np.clip((grime - (0.50 if heavy_stain else 0.60)) * 3.5, 0, 1) * (0.55 if heavy_stain else 0.32)
    g = np.clip(g + blot, 0, 0.92)
    col = col * (1 - g[..., None]) + np.array([0.035, 0.03, 0.022], np.float32) * g[..., None] * 0.6
    rough = np.clip(rough + g * 0.25, 0, 1)

    # --- water / rust streaks running down from the top
    n_streak = 14 if heavy_stain else 7
    streak = np.zeros((S, S), np.float32)
    for _ in range(n_streak):
        x0 = rng.uniform(0, S)
        w = rng.uniform(6, 30)
        length = rng.uniform(0.5, 2.6) * ppm
        top = rng.uniform(0, 0.25) * ppm
        d = np.minimum(np.abs(xx - x0), S - np.abs(xx - x0))
        prof = np.exp(-(d / w) ** 2)
        fall = np.clip((yy - top) / 40, 0, 1) * np.clip(1 - (yy - top) / length, 0, 1) ** 0.8
        streak = np.maximum(streak, prof * fall * rng.uniform(0.35, 0.9))
    streak *= 0.55 + 0.45 * noise((S, S), 3, rng)
    rusty = np.array([0.20, 0.11, 0.05], np.float32)
    col = col * (1 - streak[..., None] * 0.78) + rusty * streak[..., None] * 0.30
    rough = np.clip(rough - streak * 0.28, 0.12, 1)

    # --- stencilled signage
    if stencil:
        im = Image.new("L", (S, S), 0)
        d = ImageDraw.Draw(im)
        f = font(STENCIL, 150)
        text, cx, cy_m = stencil
        box = d.textbbox((0, 0), text, font=f)
        d.text((cx * S - (box[2] - box[0]) / 2, S - cy_m * ppm - (box[3] - box[1]) / 2), text, fill=255, font=f)
        m = np.asarray(im).astype(np.float32) / 255.0
        m = gaussian_filter(m, 1.0) * np.clip(0.25 + 1.1 * fbm((S, S), rng, 30, 3), 0, 1) * (1 - chip * 0.8)
        col = col * (1 - m[..., None] * 0.82) + np.array([0.02, 0.02, 0.02], np.float32) * m[..., None]

    # --- bullet holes
    holes = []
    for _ in range(bursts):
        n = int(rng.integers(4, 9))
        x = rng.uniform(0.2, 2.8)
        y = rng.uniform(1.0, 1.9)
        ang = rng.uniform(-0.25, 0.25)
        step = rng.uniform(0.13, 0.26)
        for i in range(n):
            holes.append((x + i * step * math.cos(ang) + rng.normal(0, 0.03),
                          y + i * step * math.sin(ang) + rng.normal(0, 0.05)))
    for _ in range(singles):
        holes.append((rng.uniform(0, 3), rng.uniform(0.3, 2.5)))
    pale = conc * 1.10 + 0.03
    pix = noise((S, S), 1.2, rng)
    for hx, hy in holes:
        cx = (hx % 3.0) * ppm
        cy = S - hy * ppm
        r_c = rng.uniform(11, 25)
        r_h = rng.uniform(4.5, 8.5)
        R = int(r_c * 2.4)
        ys = np.arange(int(cy) - R, int(cy) + R)
        xs = np.arange(int(cx) - R, int(cx) + R)
        ys = ys[(ys >= 0) & (ys < S)]
        gy, gx = np.meshgrid(ys, xs % S, indexing="ij")
        dxp = (np.meshgrid(ys, xs, indexing="ij")[1] - cx)
        dyp = gy - cy
        dist = np.sqrt(dxp ** 2 + dyp ** 2)
        angp = np.arctan2(dyp, dxp)
        lobes = np.ones_like(dist)
        for hmn in (2, 3, 4, 5, 7, 9, 12):
            lobes += rng.uniform(0.04, 0.42 / hmn ** 0.5) * np.sin(hmn * angp + rng.uniform(0, 6.28))
        rough_edge = (pix[gy, gx] - 0.5) * 7.0
        crater = np.clip((r_c * lobes - dist + rough_edge) / 2.5, 0, 1)
        hole = np.clip((r_h * (0.85 + 0.3 * lobes) * 0.87 - dist) / 1.8, 0, 1)
        depth = np.clip(1 - dist / (r_c * lobes + 1e-3), 0, 1)
        c = col[gy, gx]
        chipped = pale[gy, gx] * (1.0 - 0.55 * depth[..., None]) * (0.8 + 0.4 * pix[gy, gx][..., None])
        c = c * (1 - crater[..., None]) + chipped * crater[..., None]
        c = c * (1 - hole[..., None] * 0.97)
        soot = np.clip(1 - dist / (r_c * 2.2), 0, 1) ** 2 * 0.22
        c = c * (1 - soot[..., None])
        col[gy, gx] = c
        hmap[gy, gx] += -crater * (1.5 + 4.0 * depth) - hole * 9.0
        rough[gy, gx] = np.clip(rough[gy, gx] + crater * 0.2, 0, 1)
        # hairline cracks radiating out
        for _k in range(int(rng.integers(2, 5))):
            a = rng.uniform(0, 6.28)
            ln = rng.uniform(1.3, 2.6) * r_c
            px, py = cx + math.cos(a) * r_c * 0.7, cy + math.sin(a) * r_c * 0.7
            for t in range(int(ln)):
                a += rng.normal(0, 0.09)
                px += math.cos(a)
                py += math.sin(a)
                ix, iy = int(px) % S, int(py)
                if 0 <= iy < S:
                    col[iy, ix] *= 0.45
                    hmap[iy, ix] -= 1.5

    hmap = gaussian_filter(hmap, 0.7, mode="wrap")
    ax, ay = height_to_normal_xy(hmap, 0.9)
    nrm = combine_normal(nrm, ax, ay)
    orm = np.stack([conc_arm[..., 0], rough, np.zeros_like(rough)], -1)
    save(col, f"wall_{tag}_col.jpg")
    save(nrm, f"wall_{tag}_nrm.jpg", 92)
    save(orm, f"wall_{tag}_orm.jpg")
    print("wall", tag, "holes", len(holes))


# ---------------------------------------------------------------- floor / ceiling / metals
def make_floor():
    rng = np.random.default_rng(11)
    S = 1024
    col = load("damaged_concrete_floor", "Diffuse") * 0.85
    arm = load("damaged_concrete_floor", "arm")
    nrm = load("damaged_concrete_floor", "nor_gl")
    damp = np.clip((fbm((S, S), rng, 110, 4) - 0.56) * 7, 0, 1)
    damp = gaussian_filter(damp, 9, mode="wrap")
    col = col * (1 - 0.22 * damp[..., None])
    rough = arm[..., 1] * (1 - damp) + 0.24 * damp
    n = nrm * 2 - 1
    n[..., 0] *= (1 - 0.6 * damp)
    n[..., 1] *= (1 - 0.6 * damp)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    save(col, "floor_col.jpg")
    save(n * 0.5 + 0.5, "floor_nrm.jpg", 92)
    save(np.stack([arm[..., 0], rough, np.zeros_like(rough)], -1), "floor_orm.jpg")


def make_ceiling():
    rng = np.random.default_rng(12)
    S = 1024
    col = load("dirty_concrete", "Diffuse")
    stain = fbm((S, S), rng, 90, 4)
    col = col * 0.50 * (0.6 + 0.6 * stain[..., None]) * np.array([1.0, 0.97, 0.90], np.float32)
    save(col, "ceiling_col.jpg")
    save(load("dirty_concrete", "nor_gl"), "ceiling_nrm.jpg", 92)
    arm = load("dirty_concrete", "arm")
    arm[..., 2] = 0
    save(arm, "ceiling_orm.jpg")


def make_metals():
    def variant(src, tag, mul, metal=None, rough_add=0.0):
        col = load(src, "Diffuse") * np.array(mul, np.float32)
        arm = load(src, "arm").copy()
        if metal is not None:
            arm[..., 2] = metal
        arm[..., 1] = np.clip(arm[..., 1] + rough_add, 0, 1)
        save(col, f"{tag}_col.jpg")
        save(load(src, "nor_gl"), f"{tag}_nrm.jpg", 92)
        save(arm, f"{tag}_orm.jpg")

    variant("green_metal_rust", "door", (0.62, 0.66, 0.60), metal=0.0)
    variant("rust_coarse_01", "bars", (0.42, 0.36, 0.32), metal=0.35)
    variant("rusty_metal_02", "steel", (0.55, 0.52, 0.48), metal=0.5)
    variant("rusty_painted_metal", "locker", (0.36, 0.40, 0.42), metal=0.0)
    variant("metal_plate", "plate", (0.75, 0.75, 0.75), metal=0.4)
    variant("decrepit_wallpaper", "mattress", (0.72, 0.66, 0.52), metal=0.0, rough_add=0.2)
    variant("brown_leather", "grip", (0.38, 0.30, 0.26), metal=0.0)
    variant("brown_leather", "glove", (0.085, 0.075, 0.07), metal=0.0, rough_add=-0.12)


# ---------------------------------------------------------------- hand-drawn sketches
class Sketch:
    """Jittery ink drawing, rendered at 2x and downsampled."""

    def __init__(self, size=600, seed=0):
        self.s = size
        self.k = 2
        self.im = Image.new("L", (size * 2, size * 2), 0)
        self.d = ImageDraw.Draw(self.im)
        self.r = random.Random(seed)

    def line(self, pts, w=2.0, passes=2, jit=1.6):
        for _ in range(passes):
            q = [((x + self.r.gauss(0, jit)) * self.k, (y + self.r.gauss(0, jit)) * self.k) for x, y in pts]
            self.d.line(q, fill=255, width=max(1, int(w * self.k)), joint="curve")

    def curve(self, fn, t0, t1, n=60, **kw):
        self.line([fn(t0 + (t1 - t0) * i / n) for i in range(n + 1)], **kw)

    def ellipse(self, cx, cy, rx, ry, rot=0.0, **kw):
        c, s = math.cos(rot), math.sin(rot)
        self.curve(lambda t: (cx + rx * math.cos(t) * c - ry * math.sin(t) * s,
                              cy + rx * math.cos(t) * s + ry * math.sin(t) * c), 0, 6.5, **kw)

    def hatch_ellipse(self, cx, cy, rx, ry, rot=0.0, n=26):
        c, s = math.cos(rot), math.sin(rot)
        for i in range(n):
            u = -1 + 2 * (i + 0.5) / n
            h = math.sqrt(max(0, 1 - u * u))
            a = (u * rx, -h * ry)
            b = (u * rx, h * ry)
            self.line([(cx + a[0] * c - a[1] * s, cy + a[0] * s + a[1] * c),
                       (cx + b[0] * c - b[1] * s, cy + b[0] * s + b[1] * c)], w=1.6, passes=2, jit=1.0)
        self.ellipse(cx, cy, rx, ry, rot, w=2.2)

    def text(self, xy, s, size=22):
        self.d.text((xy[0] * self.k, xy[1] * self.k), s, fill=235, font=font(HAND, size * self.k))

    def arrow(self, a, b):
        self.line([a, b], w=1.4, passes=1)
        ang = math.atan2(b[1] - a[1], b[0] - a[0])
        for da in (2.6, -2.6):
            self.line([b, (b[0] + 12 * math.cos(ang + da), b[1] + 12 * math.sin(ang + da))], w=1.4, passes=1)

    def mask(self):
        im = self.im.resize((self.s, self.s), Image.LANCZOS)
        return np.asarray(im).astype(np.float32) / 255.0


def sketch_grey():
    k = Sketch(seed=1)
    k.curve(lambda t: (300 + (175 - 85 * max(0.0, math.sin(t))) * math.cos(t), 250 + 205 * math.sin(t)), 0, 6.4, n=90, w=2.6)
    k.hatch_ellipse(225, 265, 62, 30, 0.45)
    k.hatch_ellipse(375, 265, 62, 30, -0.45)
    k.hatch_ellipse(300, 150, 34, 17, 0.0, n=16)   # the third one
    k.line([(292, 345), (296, 356)], w=1.5)
    k.line([(308, 345), (304, 356)], w=1.5)
    k.line([(265, 448), (250, 560)], w=2.2)
    k.line([(335, 448), (350, 560)], w=2.2)
    k.line([(250, 560), (120, 598)], w=2.2)
    k.line([(350, 560), (480, 598)], w=2.2)
    k.text((408, 110), "third one opens", 20)
    k.text((408, 134), "when you sleep", 20)
    k.arrow((404, 128), (340, 150))
    k.text((40, 400), "no mouth.", 22)
    k.text((40, 426), "it still asked.", 22)
    return k.mask()


def sketch_doorway():
    k = Sketch(seed=2)
    k.line([(60, 40), (540, 40), (540, 580), (60, 580), (60, 40)], w=2.4)
    k.line([(220, 170), (380, 170), (380, 450), (220, 450), (220, 170)], w=2.2)
    for a, b in (((60, 40), (220, 170)), ((540, 40), (380, 170)), ((60, 580), (220, 450)), ((540, 580), (380, 450))):
        k.line([a, b], w=1.8)
    k.line([(262, 220), (338, 220), (338, 450)], w=2.0)   # the door frame
    k.line([(262, 220), (262, 450)], w=2.0)
    k.line([(262, 220), (300, 240), (300, 462), (262, 450)], w=2.0)   # door, half shut
    # the tall one
    k.ellipse(322, 252, 7, 11, w=2.0)
    k.line([(322, 263), (321, 360)], w=2.4)
    k.line([(321, 275), (310, 350), (313, 420)], w=1.8)
    k.line([(322, 275), (334, 352), (331, 424)], w=1.8)
    k.line([(321, 360), (316, 448)], w=2.0)
    k.line([(321, 360), (327, 448)], w=2.0)
    for i in range(14):
        y = 60 + i * 9
        k.line([(80 + i * 2, y), (120 + i * 3, y + 30)], w=1.0, passes=1)
    k.text((392, 300), "only moves", 20)
    k.text((392, 324), "when the", 20)
    k.text((392, 348), "door moves", 20)
    k.text((80, 520), "who shut it ?", 24)
    return k.mask()


def sketch_radial():
    k = Sketch(seed=3)
    k.ellipse(300, 300, 58, 54, w=2.6)
    k.hatch_ellipse(300, 300, 26, 14, 0.2, n=12)
    n = 9
    for i in range(n):
        a = i * 2 * math.pi / n + 0.2
        ph = k.r.uniform(0, 6)
        L = k.r.uniform(150, 215)

        def f(t, a=a, ph=ph, L=L):
            r = 58 + t * L
            aa = a + 0.28 * math.sin(t * 5 + ph) * t
            return (300 + r * math.cos(aa), 300 + r * math.sin(aa))

        k.curve(f, 0, 1, n=40, w=2.2)
        ex, ey = f(1.0)
        k.ellipse(ex, ey, 13, 8, a, w=1.8)
        k.ellipse(ex, ey, 3, 3, w=2.0)
    k.text((30, 30), "specimen 9 of 8", 26)
    k.text((350, 548), "counted twice.", 22)
    k.text((350, 572), "one more each time.", 22)
    return k.mask()


def sketch_penrose():
    k = Sketch(seed=4)
    cx, cy, R, w = 300, 330, 235, 46

    def rot(p, a):
        c, s = math.cos(a), math.sin(a)
        return (cx + p[0] * c - p[1] * s, cy + p[0] * s + p[1] * c)

    for i in range(3):
        a = i * 2 * math.pi / 3
        outer_a = (-R * 0.866, R * 0.5)
        outer_b = (R * 0.866, R * 0.5)
        k.line([rot((outer_a[0] + w * 0.6, outer_a[1]), a), rot((outer_b[0] + w * 1.15, outer_b[1]), a)], w=2.4)
        k.line([rot((outer_a[0] + w * 1.7, outer_a[1] - w), a), rot((outer_b[0] - w * 0.6, outer_b[1] - w), a)], w=2.4)
        k.line([rot((outer_a[0] + w * 2.9, outer_a[1] - 2 * w), a), rot((outer_b[0] - w * 1.75, outer_b[1] - 2 * w), a)], w=2.4)
        k.line([rot((outer_b[0] + w * 1.15, outer_b[1]), a), rot((outer_b[0] + w * 0.55, outer_b[1] - w * 1.05), a)], w=2.4)
    k.hatch_ellipse(300, 318, 40, 20, 0.0, n=16)
    k.ellipse(300, 318, 58, 30, w=1.6)
    k.text((40, 20), "floor plan, level -9", 26)
    k.text((40, 52), "three right angles. every stair goes down.", 20)
    k.text((330, 560), "i walked it. it closes.", 22)
    return k.mask()


def sketch_hand():
    k = Sketch(seed=5)
    k.curve(lambda t: (300 + 105 * math.cos(t), 420 + 95 * math.sin(t)), 0.25, 2.9, n=40, w=2.6)
    n = 7
    for i in range(n):
        a = -math.pi + 0.28 + i * (math.pi - 0.56) / (n - 1)
        bx, by = 300 + 105 * math.cos(a), 420 + 95 * math.sin(a) * 0.55 - 20
        L = 150 + 60 * math.sin(i * math.pi / (n - 1)) + (40 if i == 3 else 0)
        dx, dy = math.cos(a) * 0.55, -1.0
        l = math.hypot(dx, dy)
        dx, dy = dx / l, dy / l
        nx, ny = -dy, dx
        wdt = 15
        tip = (bx + dx * L, by + dy * L)
        k.line([(bx - nx * wdt, by - ny * wdt), (tip[0] - nx * wdt * 0.7, tip[1] - ny * wdt * 0.7)], w=2.2)
        k.line([(bx + nx * wdt, by + ny * wdt), (tip[0] + nx * wdt * 0.7, tip[1] + ny * wdt * 0.7)], w=2.2)
        k.ellipse(tip[0], tip[1], wdt * 0.75, wdt * 0.75, w=2.0)
        for j in (0.38, 0.68):
            m = (bx + dx * L * j, by + dy * L * j)
            k.line([(m[0] - nx * wdt * 0.8, m[1] - ny * wdt * 0.8), (m[0] + nx * wdt * 0.8, m[1] + ny * wdt * 0.8)], w=1.4, passes=1)
    k.hatch_ellipse(300, 430, 30, 15, 0.0, n=12)
    k.text((36, 24), "print left on cell door 14", 24)
    k.text((36, 54), "from the inside. cell was empty.", 20)
    k.text((400, 560), "7 (seven)", 24)
    return k.mask()


def sketch_kennel():
    k = Sketch(seed=6)
    # long low body, too many legs, joints the wrong way
    k.curve(lambda t: (300 + 190 * math.cos(t), 300 + 62 * math.sin(t) + 14 * math.sin(3 * t)), 0, 6.4, n=80, w=2.6)
    for i in range(9):
        x = 135 + i * 41
        knee = (x + (18 if i % 2 else -18), 420 - (i % 3) * 14)
        k.line([(x, 352), knee, (x + (-10 if i % 2 else 12), 505)], w=2.2)
        k.ellipse(x + (-10 if i % 2 else 12), 510, 9, 4, w=1.6)
    # neck and the head that is mostly throat
    k.line([(470, 270), (520, 190), (505, 120)], w=2.4)
    k.line([(486, 300), (548, 200), (540, 118)], w=2.4)
    k.curve(lambda t: (522 + 44 * math.cos(t), 92 + 34 * math.sin(t)), 0.9, 5.6, n=40, w=2.4)
    k.hatch_ellipse(540, 98, 22, 15, 0.3, n=10)
    for i in range(5):
        k.ellipse(470 + i * 9, 62 + (i % 2) * 8, 3, 3, w=1.8)
    k.line([(112, 300), (60, 262), (38, 300), (58, 250)], w=1.8)
    k.text((36, 34), "kennel 4. fed twice daily.", 24)
    k.text((36, 64), "it has never been in kennel 4.", 20)
    k.text((300, 548), "howls at the count,", 22)
    k.text((300, 574), "not at the moon. no moon here.", 20)
    return k.mask()


def sketch_table():
    k = Sketch(seed=7)
    k.ellipse(300, 330, 170, 78, w=2.6)
    k.ellipse(300, 338, 170, 78, w=1.4)
    seats = [(-1.25, 0), (-0.72, 0), (-0.2, 0), (0.35, 0), (0.9, 0), (1.4, 0)]
    for i in range(7):
        a = math.pi + 0.35 + i * (math.pi - 0.7) / 6
        hx, hy = 300 + 215 * math.cos(a), 300 + 150 * math.sin(a)
        if i == 3:
            k.line([(hx - 22, hy + 60), (hx - 22, hy + 6), (hx + 22, hy + 6), (hx + 22, hy + 60)], w=2.0)   # the empty chair
            k.text((hx - 30, hy - 34), "yours", 22)
            continue
        k.ellipse(hx, hy - 34, 15, 26, w=2.2)
        k.line([(hx - 30, hy + 60), (hx - 14, hy), (hx + 14, hy), (hx + 30, hy + 60)], w=2.2)
        k.hatch_ellipse(hx, hy - 38, 9, 5, 0, n=6)
    for i in range(5):
        a = 0.45 + i * (math.pi - 0.9) / 4
        hx, hy = 300 + 205 * math.cos(a), 345 + 105 * math.sin(a)
        k.line([(hx - 28, hy + 52), (hx - 16, hy - 8), (hx + 16, hy - 8), (hx + 28, hy + 52)], w=2.2)
        k.ellipse(hx, hy - 36, 15, 24, w=2.2)
    k.hatch_ellipse(300, 330, 34, 14, 0.0, n=12)
    k.text((36, 30), "they stop when you listen.", 24)
    k.text((36, 60), "eleven voices. one mouth, on the table.", 20)
    return k.mask()


def sketch_stairs():
    k = Sketch(seed=8)
    x, y = 70, 110
    pts = [(x, y)]
    for i in range(11):
        x += 34
        pts.append((x, y))
        y += 30
        pts.append((x, y))
    k.line(pts, w=2.4)
    k.line([(70, 110), (70, 60)], w=2.0)
    k.line([(pts[-1][0], pts[-1][1]), (pts[-1][0] + 90, pts[-1][1])], w=2.4)
    # the flight comes back round to its own top
    k.curve(lambda t: (300 + 250 * math.cos(t), 300 + 255 * math.sin(t)), 0.75, 4.0, n=70, w=1.4, passes=1)
    k.arrow((118, 122), (78, 96))
    # the one waiting at the bottom, looking up
    bx, by = 500, 440
    k.ellipse(bx, by - 150, 12, 19, w=2.2)
    k.line([(bx, by - 131), (bx - 3, by - 40)], w=2.6)
    k.line([(bx, by - 120), (bx - 26, by - 30), (bx - 22, by + 18)], w=1.8)
    k.line([(bx, by - 120), (bx + 24, by - 34), (bx + 28, by + 22)], w=1.8)
    k.line([(bx - 3, by - 40), (bx - 12, by)], w=2.0)
    k.line([(bx - 3, by - 40), (bx + 8, by)], w=2.0)
    k.hatch_ellipse(bx, by - 152, 7, 4, 0, n=5)
    k.text((36, 20), "-9", 30)
    k.text((440, 470), "-10", 30)
    k.text((36, 520), "20 steps down. 19 up.", 24)
    k.text((36, 552), "who keeps the other one ?", 22)
    return k.mask()


def sketch_parts():
    k = Sketch(seed=9)
    # a tall thing drawn as an exploded diagram: every part has been replaced
    k.ellipse(300, 96, 46, 58, w=2.4)
    k.hatch_ellipse(280, 92, 15, 8, 0.4, n=8)
    k.hatch_ellipse(322, 92, 15, 8, -0.4, n=8)
    k.line([(288, 168), (284, 208), (316, 208), (312, 168)], w=2.0)
    k.line([(240, 228), (360, 228), (346, 372), (254, 372), (240, 228)], w=2.4)
    for i in range(5):
        k.line([(252, 250 + i * 26), (348, 250 + i * 26)], w=1.2, passes=1)
    for s in (-1, 1):
        k.line([(300 + s * 84, 232), (300 + s * 122, 320)], w=2.2)
        k.line([(300 + s * 130, 340), (300 + s * 118, 450)], w=2.2)
        for f in range(4):
            k.line([(300 + s * 118, 462), (300 + s * (100 + f * 13), 520)], w=1.5, passes=1)
        k.line([(300 + s * 30, 392), (300 + s * 38, 480)], w=2.2)
        k.line([(300 + s * 40, 498), (300 + s * 34, 580)], w=2.2)
    for a, b, n in (((392, 70), (350, 88), "1"), ((416, 250), (364, 262), "2"), ((466, 300), (428, 300), "3"), ((180, 440), (190, 400), "4")):
        k.arrow(a, b)
        k.text((a[0] + 4, a[1] - 16), n, 22)
    k.text((36, 24), "no original part", 24)
    k.text((36, 54), "remains.", 24)
    k.text((36, 540), "it remembers being", 20)
    k.text((36, 564), "all of them.", 20)
    return k.mask()


def sketch_round():
    k = Sketch(seed=10)
    # a broad shape with holes straight through it; the holes are older than the shots
    k.curve(lambda t: (300 + (150 + 22 * math.sin(5 * t)) * math.cos(t), 300 + (215 + 14 * math.cos(3 * t)) * math.sin(t)), 0, 6.4, n=100, w=2.6)
    for cx, cy, r in ((250, 200, 20), (345, 240, 16), (290, 330, 24), (360, 400, 15), (235, 420, 18), (305, 130, 12), (300, 470, 13)):
        k.hatch_ellipse(cx, cy, r, r * 0.85, 0.3, n=8)
    k.ellipse(268, 96, 6, 6, w=2.0)
    k.ellipse(332, 96, 6, 6, w=2.0)
    k.arrow((60, 330), (255, 330))
    k.arrow((325, 330), (545, 330))
    k.text((40, 290), "in", 22)
    k.text((500, 290), "out", 22)
    k.text((36, 24), "seven holes. i had fired none.", 22)
    k.text((36, 548), "it stood so they would line up.", 20)
    return k.mask()


def sketch_pipes():
    k = Sketch(seed=11)
    # five lines down from one header, a wheel on each; the fourth goes on down past the edge of the page
    k.line([(70, 120), (530, 120)], w=3.0)
    k.line([(70, 138), (530, 138)], w=3.0)
    for i in range(5):
        x = 110 + i * 95
        bottom = 590 if i == 3 else 430
        k.line([(x - 9, 138), (x - 9, bottom)], w=2.0)
        k.line([(x + 9, 138), (x + 9, bottom)], w=2.0)
        k.ellipse(x, 270, 26, 26, w=2.2)
        k.line([(x - 18, 252), (x + 18, 288)], w=1.3, passes=1)
        k.line([(x - 18, 288), (x + 18, 252)], w=1.3, passes=1)
        if i != 3:
            k.line([(x - 22, 430), (x + 22, 430)], w=2.2)
            k.hatch_ellipse(x, 448, 20, 9, 0.0, n=6)
        k.text((x - 7, 180), str(i + 1), 22)
    k.ellipse(395, 270, 44, 44, w=1.6)
    k.arrow((500, 380), (425, 300))
    k.text((36, 24), "only one may be open.", 24)
    k.text((36, 54), "it was built that way. it prefers it.", 20)
    k.text((440, 392), "this one", 20)
    k.text((440, 416), "does not end.", 20)
    return k.mask()


def sketch_cells():
    k = Sketch(seed=12)
    # nine enclosures in a row of three by three, numbered; the seventh has no door drawn and nothing in it
    n = 1
    for r in range(3):
        for c in range(3):
            x, y = 90 + c * 150, 120 + r * 140
            k.line([(x, y), (x + 120, y), (x + 120, y + 105), (x, y + 105), (x, y)], w=2.4)
            if n != 7:
                for b in range(1, 6):
                    k.line([(x + b * 20, y + 4), (x + b * 20, y + 101)], w=1.2, passes=1)
                k.hatch_ellipse(x + 60, y + 62, 22 + 3 * ((n * 5) % 4), 14 + 2 * (n % 3), 0.3 * n, n=7)
            k.text((x + 4, y - 30), str(n), 22)
            n += 1
    k.arrow((520, 560), (165, 470))
    k.text((300, 548), "7: nothing to draw.", 22)
    k.text((36, 24), "do not describe them.", 24)
    k.text((36, 54), "not here. not anywhere.", 20)
    return k.mask()


def sketch_seventeen():
    k = Sketch(seed=13)
    # seventeen strokes, counted in fives the way people count on walls, and then counted again
    for row, y in enumerate((170, 330)):
        for i in range(17):
            x = 70 + i * 27 + (i // 5) * 16
            k.line([(x, y), (x - 4, y + 90)], w=2.6)
        for g in range(3):
            x0 = 70 + g * 5 * 27 + g * 16
            k.line([(x0 - 14, y + 74), (x0 + 4 * 27 + 12, y + 18)], w=2.2)
        k.text((36, y - 44), "gained" if row == 0 else "lost", 26)
    k.text((440, 470), "?", 80)
    k.text((36, 24), "17. and then 17.", 26)
    k.text((36, 548), "it is the same number both times.", 20)
    return k.mask()


def sketch_plan():
    k = Sketch(seed=14)
    # the building in section: the floors stacked, the labs under the prison, and the way things were brought in
    for i, name in enumerate(("-9", "-10", "-11", "-12", "-13", "-14")):
        y = 110 + i * 68
        k.line([(130, y), (470, y), (470, y + 52), (130, y + 52), (130, y)], w=2.2 if i < 4 else 3.0)
        k.text((70, y + 10), name, 24)
        if i < 4:
            for b in range(1, 12):
                k.line([(130 + b * 28, y + 8), (130 + b * 28, y + 44)], w=1.0, passes=1)
    k.line([(500, 60), (500, 110)], w=2.0)
    k.line([(486, 60), (514, 60)], w=3.0)
    k.text((424, 28), "sealed", 22)
    k.line([(300, 518), (300, 572), (560, 572)], w=2.6)
    k.arrow((500, 572), (570, 572))
    k.text((316, 532), "the way they were brought in", 20)
    k.text((36, 24), "prison on top, so nobody asks.", 22)
    k.text((36, 54), "us underneath.", 22)
    return k.mask()


def sketch_sprinkler():
    k = Sketch(seed=37)
    # the main along the bottom, three lines up from it, a wheel on each
    k.line([(60, 450), (540, 450)], w=3.0)
    k.line([(60, 470), (540, 470)], w=3.0)
    for i, x in enumerate((150, 300, 450)):
        k.line([(x - 9, 450), (x - 9, 250)], w=2.0)
        k.line([(x + 9, 450), (x + 9, 250)], w=2.0)
        k.ellipse(x, 350, 26, 26, w=2.2)
        k.line([(x - 18, 332), (x + 18, 368)], w=1.3, passes=1)
        k.line([(x - 18, 368), (x + 18, 332)], w=1.3, passes=1)
        k.text((x - 7, 480), str(i + 1), 22)
    # the middle one is the way down, and somebody has crossed it out hard
    k.line([(258, 308), (342, 392)], w=3.4, passes=3)
    k.line([(258, 392), (342, 308)], w=3.4, passes=3)
    k.arrow((300, 510), (300, 580))
    k.text((316, 540), "down. always.", 20)
    # the third goes up, to the heads over the hall
    k.line([(441, 250), (441, 150)], w=2.0)
    k.line([(459, 250), (459, 168)], w=2.0)
    k.line([(441, 150), (570, 150)], w=2.0)
    k.line([(459, 168), (570, 168)], w=2.0)
    for hx in (490, 540):
        k.line([(hx, 168), (hx, 186)], w=2.2)
        for d in (-12, 0, 12):
            k.line([(hx + d * 0.5, 196), (hx + d * 1.5, 232)], w=1.2, passes=1)
    k.arrow((120, 250), (120, 180))
    k.text((40, 150), "from the room", 20)
    k.text((36, 24), "water is lazy.", 24)
    k.text((36, 54), "leave it a way down and it will never go up.", 20)
    return k.mask()


def sketch_tally():
    k = Sketch(seed=41)
    counts = [3, 3, 5, 4, 7, 9, 8, 11, 12, 14, 18]
    for row, c in enumerate(counts):
        y = 70 + row * 44
        x = 60
        for g in range(c // 5):
            for j in range(4):
                k.line([(x + j * 11, y), (x + j * 11 + 2, y + 30)], w=2.0)
            k.line([(x - 6, y + 24), (x + 40, y + 6)], w=2.0)
            x += 62
        for j in range(c % 5):
            k.line([(x + j * 11, y), (x + j * 11 + 2, y + 30)], w=2.0)
        if row >= 9:
            k.text((470, y - 2), str(c), 30)
            k.ellipse(490, y + 16, 36, 22, w=2.2)
    return k.mask()


def make_arrow():
    """Scratched on a wall of -12 in the same hand as the tripod: this way. It is in evidence."""
    k = Sketch(seed=31)
    W = dict(w=6.0, passes=3, jit=3.5)
    k.line([(520, 250), (90, 262)], **W)
    k.line([(90, 262), (200, 180)], **W)
    k.line([(90, 262), (206, 340)], **W)
    for dx, dy in ((0, 0), (1.5, 1.0)):
        k.text((150 + dx, 372 + dy), "it is in EVIDENCE", 40)
        k.text((150 + dx, 424 + dy), "17 people later", 34)
        k.text((400 + dx, 474 + dy), "- J.P.", 30)
    rng = np.random.default_rng(31)
    rub = 0.55 + 0.45 * fbm((600, 600), rng, 40, 4)
    grain = 0.7 + 0.3 * rng.random((600, 600)).astype(np.float32)
    out = np.zeros((600, 600, 4), np.float32)
    out[..., :3] = np.array([0.20, 0.035, 0.025])
    out[..., 3] = np.clip(k.mask() * 1.2, 0, 1) * rub * grain * 0.92
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, "drawing_arrow.png"))


def make_funny_gun():
    """On the armoury wall of -14: a talk given to the staff about the rifle, as if nobody had ever seen one."""
    S = 1000
    k = Sketch(size=S, seed=47)
    W = dict(w=5.0, passes=3, jit=2.6)
    T = dict(w=3.6, passes=2, jit=2.0)

    def say(x, y, s, size):
        for dx, dy in ((0, 0), (1.5, 1.0)):
            k.text((x + dx, y + dy), s, size)

    def point(a, b):
        k.line([a, b], **T)
        ang = math.atan2(b[1] - a[1], b[0] - a[0])
        for da in (2.6, -2.6):
            k.line([b, (b[0] + 20 * math.cos(ang + da), b[1] + 20 * math.sin(ang + da))], **T)

    say(215, 22, "THE FUNNY GUN", 76)
    k.line([(205, 118), (800, 110)], **W)
    k.line([(230, 130), (770, 124)], **T)
    say(250, 140, "how it works  (nobody had guessed)", 30)

    # the thing itself, drawn large and with great care, by somebody who has only just understood it
    k.line([(120, 300), (220, 290), (220, 338), (120, 362), (120, 300)], **W)                 # the end you hold
    k.line([(220, 285), (410, 285), (410, 340), (220, 340), (220, 285)], **W)
    k.line([(250, 285), (260, 262), (340, 262), (350, 285)], **T)
    k.line([(252, 340), (236, 402), (268, 404), (284, 340)], **W)
    k.curve(lambda t: (312 + 28 * math.cos(t), 340 + 26 * math.sin(t)), 0, math.pi, n=14, **T)
    k.line([(312, 340), (307, 358)], **T)
    k.line([(342, 340), (332, 428), (382, 434), (388, 340)], **W)                             # the box
    for i in range(4):
        k.line([(344 - i * 2, 358 + i * 18), (386 - i, 360 + i * 18)], w=2.5, passes=1, jit=1.5)
    k.line([(410, 292), (580, 292), (580, 334), (410, 334)], **W)
    for i in range(6):
        k.ellipse(432 + i * 25, 313, 6, 9, w=2.5, passes=1, jit=1.2)
    k.line([(560, 292), (562, 264), (574, 292)], **T)
    k.line([(580, 305), (712, 305)], **W)
    k.line([(580, 320), (712, 320)], **W)
    for a in range(7):                                                                        # what it does
        ang = -1.2 + a * 0.4
        k.line([(724 + 8 * math.cos(ang), 312 + 8 * math.sin(ang)), (724 + 34 * math.cos(ang), 312 + 34 * math.sin(ang))], **T)
    for i in range(5):
        k.line([(772 + i * 24, 312), (784 + i * 24, 312)], **T)
    k.ellipse(930, 312, 34, 36, **T)
    k.ellipse(930, 312, 14, 15, **T)
    k.hatch_ellipse(930, 312, 5, 5, 0.3, n=4)

    say(60, 208, "hold THIS end", 30)
    point((150, 248), (170, 292))
    say(560, 196, "it comes out HERE", 30)
    point((690, 236), (712, 296))
    say(800, 232, "arrives", 28)
    say(800, 372, "THERE", 34)
    say(596, 346, "NOT this end", 30)
    point((650, 348), (650, 326))
    say(40, 428, "pull this: LOUD", 30)
    point((210, 428), (300, 366))
    say(410, 420, "box.  holds 20.", 30)
    say(410, 454, "then it is EMPTY (!!)", 30)
    point((404, 440), (386, 420))

    # the one giving the talk, up on a crate, one of them held up where everybody can see it
    k.ellipse(120, 600, 27, 29, **W)
    k.line([(121, 630), (124, 740)], **W)
    k.line([(124, 740), (96, 826)], **W)
    k.line([(124, 740), (154, 826)], **W)
    k.line([(56, 828), (200, 824), (204, 892), (58, 896), (56, 828)], **W)
    k.line([(122, 660), (72, 596)], **W)
    k.line([(16, 586), (128, 548)], **W)
    k.line([(16, 586), (20, 606), (44, 590)], **T)
    k.line([(70, 568), (76, 592)], **T)
    k.line([(122, 664), (172, 620)], **W)
    k.line([(172, 620), (330, 478)], **T)                                                     # and a stick to point with
    k.line([(110, 606), (132, 606)], w=3, passes=1, jit=1.5)                                  # he is pleased
    k.curve(lambda t: (121 + 12 * math.cos(t), 606 + 10 * math.sin(t)), 0.2, math.pi - 0.2, n=8, w=3, passes=1, jit=1)
    say(236, 548, "1.  point it", 32)
    say(236, 586, "2.  pull", 32)
    say(236, 624, "3.  it happens", 32)
    say(286, 660, "OVER THERE", 34)
    k.line([(222, 540), (500, 534), (508, 708), (224, 712), (222, 540)], **T)
    k.line([(222, 640), (160, 610)], **T)

    # the rest of the staff, with their badges on
    for i, x in enumerate((560, 640, 720, 800)):
        y = 760 + (i % 2) * 8
        k.ellipse(x, y, 20, 22, **T)
        k.line([(x, y + 23), (x + 2, y + 104)], **T)
        k.line([(x + 2, y + 104), (x - 18, y + 168)], **T)
        k.line([(x + 2, y + 104), (x + 22, y + 168)], **T)
        k.line([(x + 4, y + 44), (x + 16, y + 44), (x + 16, y + 60), (x + 4, y + 60), (x + 4, y + 44)], w=2.5, passes=1, jit=1.2)
        if i == 1:
            k.line([(x, y + 40), (x + 26, y - 30)], **T)                                      # a question
            k.line([(x, y + 40), (x - 24, y + 80)], **T)
        else:
            k.line([(x, y + 40), (x - 24, y + 80)], **T)
            k.line([(x, y + 40), (x + 24, y + 80)], **T)
        k.ellipse(x - 7, y - 4, 4, 4, w=2.5, passes=1, jit=0.8)                                # eyes very round
        k.ellipse(x + 7, y - 4, 4, 4, w=2.5, passes=1, jit=0.8)
        if i != 1:
            say(x - 8, y - 70, "!" if i != 3 else "!!", 36)
    say(600, 664, "does it work both ways?", 26)
    # one of them is lying down
    k.ellipse(872, 918, 20, 19, **T)
    k.line([(892, 920), (980, 924)], **T)
    k.line([(920, 921), (940, 890)], **T)
    k.line([(866, 912), (874, 920)], w=2.5, passes=1, jit=0.8)
    k.line([(874, 912), (866, 920)], w=2.5, passes=1, jit=0.8)
    say(852, 812, "no.", 30)
    say(852, 846, "we checked", 26)

    say(40, 912, "do NOT look in the hole", 26)
    say(40, 944, "to see if it is working.", 26)
    say(330, 946, "attendance was mandatory", 24)

    rng = np.random.default_rng(47)
    rub = 0.6 + 0.4 * fbm((S, S), rng, 60, 4)
    grain = 0.72 + 0.28 * rng.random((S, S)).astype(np.float32)
    out = np.zeros((S, S, 4), np.float32)
    out[..., :3] = np.array([0.20, 0.035, 0.025])
    out[..., 3] = np.clip(k.mask() * 1.2, 0, 1) * rub * grain * 0.92
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, "drawing_funny.png"))


def sketch_skull():
    m = np.zeros((600, 600), np.float32)
    m[110:490, 110:490] = skull_mask(380)
    return m * 0.95


def sketch_gavel():
    k = Sketch(seed=61)
    # the gavel, coming down, and the table with a crack in it
    k.line([(250, 150), (392, 96), (414, 152), (272, 206), (250, 150)], w=2.6)
    for i in range(5):
        k.line([(266 + i * 26, 150 - i * 10), (284 + i * 26, 196 - i * 10)], w=1.4)
    k.line([(340, 178), (440, 400)], w=5.0, passes=3)
    for a in range(5):
        k.line([(196 - a * 14, 214 + a * 16), (170 - a * 14, 222 + a * 18)], w=1.5, passes=1)
    k.line([(60, 430), (540, 430)], w=3.0)
    k.line([(60, 430), (60, 456), (540, 456), (540, 430)], w=2.0)
    k.line([(110, 456), (104, 580)], w=2.4)
    k.line([(490, 456), (496, 580)], w=2.4)
    k.line([(258, 432), (276, 446), (262, 452), (284, 470), (274, 486), (296, 520)], w=1.8)
    k.ellipse(236, 418, 46, 9, w=2.0)
    k.text((330, 480), "order", 24)
    k.text((330, 508), "(eventually)", 20)
    return k.mask()


def sketch_braces():
    k = Sketch(seed=71)
    # a method, in a careful hand, with the braces gone over until they would stay
    k.text((120, 60), "bool Locked()", 46)
    k.curve(lambda t: (150 - 26 * math.sin(t * math.pi) + (18 if abs(t - 0.5) < 0.06 else 0) * -1, 150 + 330 * t), 0, 1, w=3.0, passes=3)
    k.line([(124, 315), (104, 315)], w=3.0, passes=3)
    k.curve(lambda t: (450 + 26 * math.sin(t * math.pi), 150 + 330 * t), 0, 1, w=3.0, passes=3)
    k.line([(476, 315), (496, 315)], w=3.0, passes=3)
    k.text((200, 200), "if (it knows)", 34)
    k.text((230, 262), "return true;", 34)
    k.text((200, 340), "return true;", 34)
    k.line([(196, 362), (392, 356)], w=2.0, passes=2)
    k.text((200, 410), "// always", 30)
    k.text((300, 510), ";", 70)
    k.ellipse(312, 552, 30, 40, w=2.0)
    return k.mask()


def _wall_ink(k, S, seed, name):
    rng = np.random.default_rng(seed)
    rub = 0.6 + 0.4 * fbm((S, S), rng, 60, 4)
    grain = 0.72 + 0.28 * rng.random((S, S)).astype(np.float32)
    out = np.zeros((S, S, 4), np.float32)
    out[..., :3] = np.array([0.20, 0.035, 0.025])
    out[..., 3] = np.clip(k.mask() * 1.2, 0, 1) * rub * grain * 0.92
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, name))


def _stick(k, x, y, T, arms="down", badge=True, r=20):
    """A member of staff: head at (x, y), feet 170 below."""
    k.ellipse(x, y, r, r + 2, **T)
    k.line([(x, y + r + 3), (x + 2, y + 104)], **T)
    k.line([(x + 2, y + 104), (x - 18, y + 168)], **T)
    k.line([(x + 2, y + 104), (x + 22, y + 168)], **T)
    if badge:
        k.line([(x + 4, y + 44), (x + 16, y + 44), (x + 16, y + 60), (x + 4, y + 60), (x + 4, y + 44)], w=2.5, passes=1, jit=1.2)
    if arms == "up":
        k.line([(x, y + 40), (x - 30, y - 26)], **T)
        k.line([(x, y + 40), (x + 30, y - 26)], **T)
    elif arms == "out":
        k.line([(x, y + 40), (x - 40, y + 30)], **T)
        k.line([(x, y + 40), (x + 40, y + 30)], **T)
    else:
        k.line([(x, y + 40), (x - 24, y + 80)], **T)
        k.line([(x, y + 40), (x + 24, y + 80)], **T)
    k.ellipse(x - 7, y - 4, 4, 4, w=2.5, passes=1, jit=0.8)
    k.ellipse(x + 7, y - 4, 4, 4, w=2.5, passes=1, jit=0.8)


def make_odd():
    """Level -15: the number by the door, what is painted on the door, and the three pictures in the white room."""
    W = dict(w=5.0, passes=3, jit=2.6)
    T = dict(w=3.6, passes=2, jit=2.0)

    def sayer(k):
        def say(x, y, s, size):
            for dx, dy in ((0, 0), (1.5, 1.0)):
                k.text((x + dx, y + dy), s, size)
        return say

    # ---- 13-14, and an arrow at the door, in case anyone was in doubt
    k = Sketch(seed=53)
    say = sayer(k)
    say(70, 120, "13-14", 170)
    BW = dict(w=7.0, passes=3, jit=3.5)
    k.line([(70, 420), (520, 410)], **BW)
    k.line([(520, 410), (420, 350)], **BW)
    k.line([(520, 410), (424, 478)], **BW)
    say(150, 500, "(the door.  that one.)", 30)
    _wall_ink(k, 600, 53, "drawing_code.png")

    # ---- a dog. with the head of a rabbit. and a dragon's tail.
    S = 1000
    k = Sketch(size=S, seed=57)
    say = sayer(k)
    k.ellipse(480, 580, 200, 96, **W)                                           # the dog of it
    for x, lean in ((330, -14), (392, 10), (580, -10), (640, 16)):
        k.line([(x, 650), (x + lean, 800)], **W)
        k.ellipse(x + lean - 12, 808, 24, 10, **T)
    k.line([(318, 520), (282, 452)], **W)                                       # neck
    k.line([(376, 500), (320, 430)], **W)
    k.ellipse(262, 392, 74, 60, **W)                                            # the rabbit of it
    k.ellipse(236, 242, 24, 96, rot=-0.14, **W)
    k.ellipse(300, 236, 24, 100, rot=0.20, **W)
    k.ellipse(236, 250, 9, 60, rot=-0.14, **T)
    k.ellipse(300, 244, 9, 62, rot=0.20, **T)
    k.ellipse(232, 380, 10, 12, **T)
    k.hatch_ellipse(232, 380, 5, 6, 0.3, n=4)
    k.line([(190, 404), (198, 414), (208, 404)], **T)                           # nose
    k.line([(196, 418), (196, 440), (210, 440), (210, 420)], **T)               # teeth
    for dy in (-10, 0, 12):
        k.line([(190, 412 + dy * 0.4), (120, 404 + dy * 2)], w=2.5, passes=1, jit=1.5)
    k.line([(300, 470), (360, 486)], **T)                                       # collar
    k.ellipse(326, 500, 10, 10, **T)

    def tail(t):
        return (672 + 250 * t + 40 * math.sin(t * 5.2), 560 - 330 * t ** 0.8 + 46 * math.sin(t * 6.0))
    for i in range(24):
        t0, t1 = i / 24, (i + 1) / 24
        k.line([tail(t0), tail(t1)], w=15 - 10 * t0, passes=3, jit=2.2)
        if i % 3 == 1:                                                           # the ridge down its back
            a, b = tail(t0), tail(t1)
            nx, ny = -(b[1] - a[1]), (b[0] - a[0])
            ln = math.hypot(nx, ny) or 1
            s = 34 - 16 * t0
            k.line([a, ((a[0] + b[0]) / 2 - nx / ln * s, (a[1] + b[1]) / 2 - ny / ln * s), b], **T)
    tip = tail(1.0)
    k.line([(tip[0] - 26, tip[1] + 6), (tip[0] + 22, tip[1] - 60), (tip[0] + 40, tip[1] + 14), (tip[0] - 26, tip[1] + 6)], **W)
    for a in range(4):                                                           # it is warm
        k.curve(lambda t, a=a: (tip[0] + 60 + a * 16 + 8 * math.sin(t * 9), tip[1] - 30 - 70 * t), 0, 1, n=14, w=2.5, passes=1, jit=1.5)
    for i in range(4):                                                           # it is wagging
        k.curve(lambda t, i=i: (760 + 30 * i + 26 * math.cos(t), 420 + 24 * i + 60 * math.sin(t)), -0.7, 0.7, n=10, w=2.5, passes=1, jit=1.5)

    say(330, 40, "SPECIMEN 12", 64)
    k.line([(320, 122), (720, 116)], **T)
    say(390, 134, "answers to  BISCUIT", 32)
    say(40, 110, "head:", 30)
    say(40, 144, "rabbit", 34)
    k.line([(120, 190), (190, 250)], **T)
    say(420, 700, "the middle: dog", 30)
    k.line([(500, 700), (490, 660)], **T)
    say(700, 610, "tail:", 30)
    say(700, 644, "a DRAGON'S", 34)
    say(700, 684, "(do not ask whose)", 26)
    k.line([(770, 606), (800, 500)], **T)
    say(60, 870, "good boy.  mostly.  keep the bucket of sand by the door.", 30)
    _wall_ink(k, S, 57, "drawing_chimera.png")

    # ---- a rabbit holding up a police officer
    k = Sketch(size=S, seed=59)
    say = sayer(k)
    k.ellipse(270, 580, 92, 140, **W)
    k.ellipse(270, 380, 66, 60, **W)
    k.ellipse(238, 228, 23, 98, rot=-0.10, **W)
    k.ellipse(304, 232, 23, 94, rot=0.24, **W)
    k.ellipse(210, 738, 62, 20, **W)
    k.ellipse(330, 738, 62, 20, **W)
    k.ellipse(180, 640, 30, 28, **T)                                             # tail
    k.line([(276, 352), (306, 364)], **T)                                        # it means it
    k.line([(232, 366), (258, 352)], **T)
    k.ellipse(292, 378, 7, 7, **T)
    k.ellipse(248, 378, 7, 7, **T)
    k.line([(262, 400), (270, 410), (278, 400)], **T)
    k.line([(266, 414), (266, 432), (278, 432), (278, 414)], **T)
    for dy in (-8, 4):
        k.line([(286, 408 + dy), (350, 400 + dy * 2)], w=2.5, passes=1, jit=1.5)
        k.line([(254, 408 + dy), (190, 400 + dy * 2)], w=2.5, passes=1, jit=1.5)
    k.line([(330, 520), (440, 486)], **W)                                        # the arm, and what is in it
    k.line([(430, 462), (560, 456), (560, 482), (470, 486)], **W)
    k.line([(440, 486), (436, 540), (466, 540), (470, 486)], **W)
    k.curve(lambda t: (486 + 16 * math.cos(t), 488 + 16 * math.sin(t)), 0, math.pi, n=10, **T)
    k.line([(210, 520), (170, 580)], **W)
    for i in range(4):
        k.line([(580 + i * 22, 468), (592 + i * 22, 468)], **T)

    x, y = 780, 350                                                              # the officer
    k.ellipse(x, y, 36, 38, **W)
    k.line([(x - 52, y - 30), (x + 52, y - 30)], **W)
    k.line([(x - 40, y - 30), (x - 30, y - 74), (x + 30, y - 74), (x + 40, y - 30)], **W)
    k.line([(x - 52, y - 30), (x - 76, y - 20)], **T)
    k.ellipse(x, y - 50, 9, 9, **T)
    k.line([(x, y + 40), (x + 2, y + 240)], **W)
    k.line([(x + 2, y + 240), (x - 40, y + 390)], **W)
    k.line([(x + 2, y + 240), (x + 44, y + 390)], **W)
    k.line([(x, y + 90), (x - 70, y + 20), (x - 80, y - 70)], **W)               # hands up
    k.line([(x, y + 90), (x + 70, y + 20), (x + 84, y - 70)], **W)
    k.line([(x + 10, y + 100), (x + 34, y + 100), (x + 38, y + 122), (x + 22, y + 136), (x + 6, y + 122), (x + 10, y + 100)], **T)
    k.line([(x - 40, y + 238), (x + 44, y + 236)], **T)                          # belt
    k.line([(x - 34, y + 240), (x - 38, y + 290), (x - 20, y + 290)], **T)       # and what he did not reach
    k.ellipse(x - 12, y - 4, 5, 5, w=2.5, passes=1, jit=0.8)
    k.ellipse(x + 12, y - 4, 5, 5, w=2.5, passes=1, jit=0.8)
    k.ellipse(x, y + 16, 8, 10, **T)
    for i, dx in enumerate((-110, 110)):
        k.line([(x + dx, y - 20), (x + dx * 1.2, y - 30)], w=2.5, passes=1, jit=1.5)
        k.line([(x + dx, y + 0), (x + dx * 1.22, y + 0)], w=2.5, passes=1, jit=1.5)

    say(90, 60, "licence and registration.", 44)
    k.line([(300, 124), (290, 180)], **T)
    say(680, 150, "yes sir", 40)
    k.line([(750, 200), (770, 250)], **T)
    say(120, 820, "this has now happened TWICE.", 40)
    say(120, 876, "nobody is to give the rabbit anything.", 32)
    _wall_ink(k, S, 59, "drawing_rabbit.png")

    # ---- what to do if shot: a talk for all staff
    k = Sketch(size=S, seed=63)
    say = sayer(k)
    say(250, 24, "If shot, immediately", 58)
    say(250, 92, "do these things:", 58)
    k.line([(240, 170), (840, 162)], **W)
    say(300, 196, "1:  Yell", 52)
    say(300, 262, "2:  Panic", 52)
    say(300, 328, "3:  Run around", 52)
    say(300, 394, "4:  Write a boring book", 52)
    say(390, 456, "about it", 52)
    k.line([(232, 186), (880, 180), (888, 530), (236, 536), (232, 186)], **T)

    # the one giving the talk, on his crate, with his stick
    k.ellipse(120, 560, 27, 29, **W)
    k.line([(121, 590), (124, 720)], **W)
    k.line([(124, 720), (96, 826)], **W)
    k.line([(124, 720), (154, 826)], **W)
    k.line([(56, 828), (200, 824), (204, 892), (58, 896), (56, 828)], **W)
    k.line([(122, 630), (70, 690)], **W)
    k.line([(122, 630), (176, 590)], **W)
    k.line([(176, 590), (290, 420)], **T)
    k.curve(lambda t: (121 + 12 * math.cos(t), 566 + 10 * math.sin(t)), 0.2, math.pi - 0.2, n=8, w=3, passes=1, jit=1)
    k.line([(108, 640), (136, 636), (138, 660), (110, 664), (108, 640)], w=2.5, passes=1, jit=1.2)   # he has a bandage on
    k.line([(112, 646), (134, 656)], w=2.5, passes=1, jit=1.0)
    k.line([(132, 642), (114, 660)], w=2.5, passes=1, jit=1.0)
    say(20, 912, "(he would know)", 26)

    # the staff, practising
    _stick(k, 330, 660, T, arms="up")
    say(296, 560, "AAAA", 40)
    _stick(k, 450, 668, T, arms="out")
    for i in range(3):
        k.line([(404 - i * 6, 640 + i * 14), (388 - i * 6, 636 + i * 14)], w=2.5, passes=1, jit=1.2)
        k.line([(496 + i * 6, 640 + i * 14), (512 + i * 6, 636 + i * 14)], w=2.5, passes=1, jit=1.2)
    say(424, 596, "?!", 40)
    # one of them is on step three
    x, y = 640, 650
    k.ellipse(x, y, 20, 22, **T)
    k.line([(x - 6, y + 22), (x - 30, y + 104)], **T)
    k.line([(x - 30, y + 104), (x - 90, y + 130)], **T)
    k.line([(x - 30, y + 104), (x + 10, y + 168)], **T)
    k.line([(x - 12, y + 40), (x + 40, y + 30)], **T)
    k.line([(x - 12, y + 40), (x - 60, y + 60)], **T)
    k.curve(lambda t: (640 + 110 * math.cos(t), 850 + 26 * math.sin(t)), 0.3, 5.6, n=30, w=2.5, passes=1, jit=1.5)
    for i in range(4):
        k.line([(540 - i * 14, 690 + i * 22), (500 - i * 14, 694 + i * 22)], w=2.5, passes=1, jit=1.2)
    # and one has got as far as four
    x, y = 850, 690
    k.ellipse(x, y, 20, 22, **T)
    k.line([(x, y + 23), (x, y + 100)], **T)
    k.line([(x, y + 100), (x - 60, y + 104), (x - 64, y + 168)], **T)
    k.line([(x, y + 100), (x - 50, y + 116), (x - 46, y + 168)], **T)
    k.line([(x, y + 46), (x - 44, y + 76)], **T)
    k.line([(x - 80, y + 66), (x - 34, y + 62), (x - 30, y + 92), (x - 78, y + 96), (x - 80, y + 66)], **T)
    k.line([(x - 57, y + 64), (x - 55, y + 94)], w=2.5, passes=1, jit=1.0)
    for i in range(3):
        k.line([(x - 76, y + 72 + i * 7), (x - 62, y + 71 + i * 7)], w=2, passes=1, jit=0.8)
    k.line([(x + 18, y + 100), (x + 60, y + 100), (x + 62, y + 168)], **T)       # he found a chair
    k.line([(x + 18, y + 100), (x + 20, y + 168)], **T)
    k.line([(x + 60, y + 100), (x + 64, y + 30)], **T)
    say(740, 600, "chapter one:", 28)
    say(740, 632, "i was shot", 28)
    say(330, 930, "all four.  in order.  no skipping to the book.", 30)
    _wall_ink(k, S, 63, "drawing_ifshot.png")

    # ---- what is painted on the door: DO NOT ENTER, and under the hatch and the pad, the usual face
    Wd, Hd = 512, 1024
    im = Image.new("L", (Wd, Hd), 0)
    d = ImageDraw.Draw(im)
    f = font(STENCIL, 96)
    for i, ln in enumerate(("DO NOT", "ENTER")):
        box = d.textbbox((0, 0), ln, font=f)
        d.text((Wd / 2 - (box[2] - box[0]) / 2 - box[0], 14 + i * 104), ln, fill=255, font=f)
    paint = np.asarray(im).astype(np.float32) / 255.0
    paint[610:990, 66:446] = np.maximum(paint[610:990, 66:446], skull_mask(380))
    rng = np.random.default_rng(65)
    wear = np.clip(0.35 + 1.1 * fbm((Hd, Wd), rng, 40, 4), 0, 1) * (0.8 + 0.2 * rng.random((Hd, Wd)).astype(np.float32))
    out = np.zeros((Hd, Wd, 4), np.float32)
    out[..., :3] = np.array([0.78, 0.74, 0.60])
    out[..., 3] = paint * wear
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, "door_sign.png"))


def sketch_bolt():
    """The cover of On Electricity: the warning sign, and nothing that would help anybody wire anything."""
    k = Sketch(seed=91)
    k.line([(300, 70), (540, 500), (60, 500), (300, 70)], w=6.0, passes=3)
    k.line([(300, 118), (498, 476), (102, 476), (300, 118)], w=2.4, passes=2)
    k.line([(322, 190), (250, 338), (312, 338), (262, 452), (372, 300), (306, 300), (322, 190)], w=4.0, passes=3)
    return k.mask()


def make_seventeen():
    """Level -17: what is on the monitors in the computer room. (The big screen is make_bigscreen.)"""
    mono = ["consola.ttf", "cour.ttf", "lucon.ttf"]
    W, H = 512, 288
    rng = random.Random(1717)

    def blank(tint):
        im = Image.new("RGB", (W, H), tuple(int(c * 14) for c in tint))
        return im, ImageDraw.Draw(im)

    def done(im, name):
        a = np.asarray(im).astype(np.float32) / 255.0
        a = np.clip(a + gaussian_filter(a, (3, 3, 0)) * 0.5, 0, 1)             # the glow round anything lit
        yy = np.arange(H, dtype=np.float32)[:, None, None]
        a *= 0.90 + 0.10 * np.sin(yy * math.pi)                                # the rows of the panel
        Image.fromarray((a * 255).astype(np.uint8)).save(os.path.join(UI, name))

    green, cyan, amber, white, red = (90, 255, 140), (110, 220, 255), (255, 190, 70), (225, 230, 235), (255, 80, 70)
    f12, f14, f22 = font(mono, 12), font(mono, 14), font(mono, 22)

    # 1: a log that has been scrolling for a long time
    im, d = blank((0.2, 1, 0.4))
    lines = ["lift-ctl    phase monitor: NO SUPPLY", "lift-ctl    car at -17, doors closed", "cam-mux     cam01..08  carrier lost",
             "cam-mux     cam19..25  carrier lost", "door-16     Locked() -> see file", "env         -17 air 11.2C  rh 71%",
             "lift-ctl    retry in 600 s", "hvac        fan 3 bearing temp HIGH", "watch       no operator for 6204 d", "lift-ctl    phase monitor: NO SUPPLY",
             "cam-mux     cam17 motion  (slide foot)", "store       /var/log 98% full", "lift-ctl    retry in 600 s", "watch       no operator for 6204 d",
             "env         -17 air 11.2C  rh 72%", "lift-ctl    phase monitor: NO SUPPLY", "cam-mux     cam16 motion", "_"]
    for i, ln in enumerate(lines):
        d.text((10, 8 + i * 15), f"{3 + i // 7:02d}:{(i * 7) % 60:02d}:{(i * 23) % 60:02d}  {ln}", fill=red if "NO SUPPLY" in ln else green, font=f12)
    done(im, "screen_1.png")

    # 2: loads, as bars
    im, d = blank((0.3, 0.8, 1))
    d.text((12, 8), "POWER  BY  LEVEL      kW", fill=cyan, font=f14)
    for i in range(10):
        y = 34 + i * 24
        v = [0.62, 0.55, 0.18, 0.71, 0.40, 0.33, 0.48, 0.52, 0.80, 0.07][i]
        d.text((12, y), f"-{9 + i:02d}", fill=white, font=f14)
        d.rectangle((56, y + 2, 56 + 380, y + 14), outline=(40, 90, 110))
        d.rectangle((56, y + 2, 56 + int(380 * v), y + 14), fill=amber if v > 0.75 else cyan)
        d.text((446, y), f"{v * 96:5.1f}", fill=white, font=f14)
    done(im, "screen_2.png")

    # 3: a plan of a level, with something marked on it
    im, d = blank((0.2, 1, 0.5))
    d.text((12, 8), "LEVEL -17   PLAN", fill=green, font=f14)
    for (a, b, c, e) in ((40, 220, 480, 220), (40, 220, 40, 250), (480, 60, 480, 220), (80, 80, 160, 200), (220, 80, 340, 200), (380, 80, 470, 200)):
        if a == c or b == e:
            d.line((a, b, c, e), fill=green, width=2)
        else:
            d.rectangle((a, b, c, e), outline=green, width=2)
    for x, y, col in ((120, 140, amber), (280, 140, cyan), (425, 140, cyan), (100, 60, red)):
        d.ellipse((x - 5, y - 5, x + 5, y + 5), fill=col)
    d.text((70, 204), "LIFT RM", fill=amber, font=f12)
    d.text((232, 204), "THIS ROOM", fill=cyan, font=f12)
    d.text((388, 204), "SERVERS", fill=cyan, font=f12)
    d.text((112, 52), "LIFT  - NO POWER", fill=red, font=f12)
    done(im, "screen_3.png")

    # 4: three traces; one of them is flat
    im, d = blank((0.3, 0.9, 1))
    d.text((12, 8), "SUPPLY   L1   L2   L3      480 V", fill=cyan, font=f14)
    for j, col in enumerate((amber, cyan, green)):
        y0 = 80 + j * 70
        d.line((10, y0, W - 10, y0), fill=(30, 60, 70))
        pts = [(x, y0 - (0 if j == 2 else 26 * math.sin((x / 40.0) + j * 2.094)) + rng.uniform(-1, 1)) for x in range(10, W - 10, 3)]
        d.line(pts, fill=col, width=2)
    d.text((300, 232), "L3  0 V   OPEN", fill=red, font=f14)
    done(im, "screen_4.png")

    # 5: the doors, as a table
    im, d = blank((0.9, 0.9, 1))
    d.rectangle((0, 0, W, 26), fill=(30, 60, 110))
    d.text((10, 5), "LEVEL   DOORS   SHUT   FORCED   LAST OPENED", fill=white, font=f14)
    for i in range(10):
        y = 34 + i * 24
        if i % 2:
            d.rectangle((0, y - 3, W, y + 19), fill=(16, 18, 24))
        d.text((10, y), f" -{9 + i:02d}     {[41, 37, 12, 29, 22, 15, 9, 14, 5, 3][i]:3d}    {[17, 22, 9, 20, 22, 11, 8, 9, 2, 3][i]:3d}     {[2, 0, 1, 0, 0, 3, 1, 0, 0, 0][i]:2d}       {['today', 'today', '14 d', 'today', '3 d', 'today', 'today', 'today', 'today', 'never'][i]}", fill=amber if i == 9 else white, font=f14)
    done(im, "screen_5.png")

    # 6: nobody is logged in
    im, d = blank((0.5, 0.6, 1))
    d.rectangle((126, 84, 386, 204), outline=(120, 150, 200), width=2)
    d.text((166, 100), "SESSION LOCKED", fill=white, font=f22)
    d.text((150, 140), "user   j.petrov", fill=cyan, font=f14)
    d.text((150, 164), "pass   ________", fill=cyan, font=f14)
    d.text((148, 216), "locked for 6204 days", fill=(120, 130, 150), font=f12)
    done(im, "screen_6.png")


def make_bigscreen():
    """The big screen in the computer room of -17: one camera for the way into each of the twenty-five levels.
    Pictures of the ones that exist are taken in the game (run it with --shots=<...>/art/feeds) and kept in
    art/feeds as feed_NN.png; a level with no picture gets no signal."""
    mono = ["consolab.ttf", "consola.ttf", "courbd.ttf"]
    TW, TH, COLS, ROWS = 400, 250, 7, 4
    out = np.zeros((TH * ROWS, TW * COLS, 3), np.float32)
    rng = np.random.default_rng(2525)
    f20, f16, f40 = font(mono, 20), font(mono, 15), font(mono, 40)
    for n in range(1, 26):
        r, c = divmod(n - 1, COLS)
        path = os.path.join(HERE, "feeds", f"feed_{n:02d}.png")
        live = os.path.exists(path)
        if live:
            im = Image.open(path).convert("L").resize((TW, TH), Image.LANCZOS)
            a = np.asarray(im).astype(np.float32) / 255.0
            a = np.clip((a - 0.02) * 2.4, 0, 1) ** 0.8                           # a camera that sees better in the dark than you do
            a = gaussian_filter(a, 0.7) + rng.normal(0, 0.035, a.shape)
            tile_ = np.stack([a * 0.80, a * 0.95, a * 0.84], -1)
        else:
            a = np.clip(0.10 + rng.normal(0, 0.07, (TH, TW)), 0, 1)
            a = a * (0.7 + 0.3 * np.sin(np.arange(TH)[:, None] * 0.9 + n))
            tile_ = np.stack([a * 0.8, a * 0.85, a], -1)
        yy = np.arange(TH, dtype=np.float32)[:, None, None]
        tile_ = tile_ * (0.86 + 0.14 * np.sin(yy * math.pi * 0.5))
        im = Image.fromarray((np.clip(tile_, 0, 1) * 255).astype(np.uint8))
        d = ImageDraw.Draw(im)
        d.rectangle((0, 0, TW - 1, TH - 1), outline=(8, 10, 9), width=3)
        d.rectangle((8, 8, 118, 34), fill=(0, 0, 0))
        d.text((14, 10), f"LVL -{n:02d}", fill=(235, 240, 235), font=f20)
        d.text((TW - 86, 12), f"CAM {n:02d}", fill=(200, 210, 200), font=f16)
        if live:
            d.ellipse((14, TH - 28, 26, TH - 16), fill=(230, 40, 30))
            d.text((32, TH - 30), "LIVE", fill=(230, 235, 230), font=f16)
            d.text((TW - 150, TH - 30), f"03:{(n * 7) % 60:02d}:{(n * 13) % 60:02d} ENT", fill=(200, 210, 200), font=f16)
        else:
            box = d.textbbox((0, 0), "NO SIGNAL", font=f40)
            d.text(((TW - box[2]) / 2, TH / 2 - 26), "NO SIGNAL", fill=(190, 195, 205), font=f40)
        out[r * TH:(r + 1) * TH, c * TW:(c + 1) * TW] = np.asarray(im).astype(np.float32) / 255.0
    # the last three places in the bottom row: what the board is, and (written on in the game) the state of the lift
    im = Image.fromarray((out * 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    x0, y0 = TW * 4, TH * 3
    d.rectangle((x0, y0, TW * COLS - 1, TH * ROWS - 1), fill=(6, 10, 14), outline=(8, 10, 9), width=3)
    d.text((x0 + 24, y0 + 18), "ENTRANCES   LEVELS -01 TO -25", fill=(140, 220, 255), font=font(mono, 34))
    d.text((x0 + 24, y0 + 64), "ONE CAMERA AT THE WAY IN TO EACH", fill=(120, 150, 170), font=f20)
    d.line((x0 + 24, y0 + 100, TW * COLS - 24, y0 + 100), fill=(40, 70, 90), width=2)
    d.text((x0 + 24, y0 + 116), "LIFT   -09 TO -18", fill=(200, 210, 215), font=font(mono, 30))
    im.save(os.path.join(UI, "bigscreen.png"))


def make_sixteen():
    """Level -16: the sum by the door to the slide, and the one word over each wall of lights."""
    def sayer(k):
        def say(x, y, s, size):
            for dx, dy in ((0, 0), (1.5, 1.0)):
                k.text((x + dx, y + dy), s, size)
        return say

    k = Sketch(seed=81)
    say = sayer(k)
    say(110, 110, "across", 120)
    say(250, 235, "+", 110)
    say(150, 330, "down", 120)
    k.line([(70, 470), (530, 462)], w=6.0, passes=3, jit=3.0)
    say(120, 478, "= code", 104)
    _wall_ink(k, 600, 81, "drawing_sum.png")

    k = Sketch(seed=83)
    say = sayer(k)
    say(60, 200, "across", 150)
    k.line([(70, 380), (530, 372)], w=6.0, passes=3, jit=3.0)
    k.line([(530, 372), (470, 336)], w=6.0, passes=3, jit=3.0)
    k.line([(530, 372), (474, 414)], w=6.0, passes=3, jit=3.0)
    _wall_ink(k, 600, 83, "drawing_across.png")

    k = Sketch(seed=85)
    say = sayer(k)
    say(90, 120, "down", 170)
    k.line([(300, 320), (306, 540)], w=6.0, passes=3, jit=3.0)
    k.line([(306, 540), (262, 480)], w=6.0, passes=3, jit=3.0)
    k.line([(306, 540), (348, 478)], w=6.0, passes=3, jit=3.0)
    _wall_ink(k, 600, 85, "drawing_down.png")


def make_fur():
    """The rabbit on -15: off-white fur that has not been washed in a long time, and the paler fur of its front."""
    S = 512
    rng = np.random.default_rng(77)
    strands = 0.55 * noise((S, S), (11, 0.7), rng) + 0.30 * noise((S, S), (24, 1.5), rng) + 0.15 * noise((S, S), (5, 0.5), rng)
    clump = fbm((S, S), rng, 40, 3)
    h = np.clip(strands * (0.75 + 0.5 * clump), 0, 1)
    grime = np.clip((fbm((S, S), rng, 70, 4) - 0.45) * 2.2, 0, 1)
    for name, base, dirt in (("fur", (0.74, 0.71, 0.64), 0.45), ("fur_belly", (0.90, 0.88, 0.82), 0.25)):
        col = np.array(base, np.float32) * (0.50 + 0.62 * h[..., None])
        col = col * (1 - dirt * grime[..., None]) + np.array([0.20, 0.16, 0.11], np.float32) * dirt * grime[..., None] * 0.6
        save(col, f"{name}_col.jpg", 92)
    flat = np.zeros((S, S, 3), np.float32)
    flat[..., 0] = flat[..., 1] = 0.5
    flat[..., 2] = 1.0
    nx, ny = height_to_normal_xy(h, 5.0)
    save(combine_normal(flat, nx, ny), "fur_nrm.jpg", 92)
    orm = np.zeros((S, S, 3), np.float32)
    orm[..., 0] = 0.6 + 0.4 * h
    orm[..., 1] = 0.92
    save(orm, "fur_orm.jpg")


def sketch_stations():
    """Who Sits Where: the computer room of -17 from above, every desk numbered as game/scripts/Lasers.cs numbers them."""
    k = Sketch(seed=117)
    x0, y0, c = 60, 150, 80            # the room is six cells by four; north is up
    x1, y1 = x0 + 6 * c, y0 + 4 * c
    door = (x0 + 3 * c + 12, x0 + 4 * c - 12)
    k.line([(door[0], y1), (x0, y1), (x0, y0), (x1, y0), (x1, y1), (door[1], y1)], w=3.0, passes=3)
    k.line([(door[0], y1), (door[0] + 40, y1 + 34)], w=2.0, passes=2)          # the door, standing open
    k.text((door[0] + 2, y1 + 40), "door", 20)
    k.line([(x0 + 2 * c + 8, y0 + 9), (x0 + 4 * c - 8, y0 + 9)], w=7.0, passes=3, jit=1.0)   # the big screen
    k.text((x0 + 2 * c + 26, y0 + 20), "big screen", 20)

    def desk(n, x, y, wide):
        w, h = (27, 13) if wide else (13, 27)
        k.line([(x - w, y - h), (x + w, y - h), (x + w, y + h), (x - w, y + h), (x - w, y - h)], w=1.6, passes=2, jit=0.9)
        k.text((x - 12, y - 12), f"{n:02d}", 21)

    north, south = y0 + 22, y1 - 22
    west, east = x0 + 22, x1 - 22
    col = lambda i: x0 + c * i + c // 2
    row = lambda j: y0 + c * j + c // 2
    desk(1, col(0) + 14, north, True)
    desk(2, col(1), north, True)
    desk(3, col(4), north, True)
    desk(4, col(5) - 14, north, True)
    desk(5, east, row(1), False)
    desk(6, east, row(2), False)
    desk(7, col(5) - 14, south, True)
    desk(8, col(4), south, True)
    desk(9, col(2), south, True)
    desk(10, col(1), south, True)
    desk(11, col(0) + 14, south, True)
    desk(12, west, row(2), False)
    desk(13, west, row(1), False)
    for n, i in ((14, 1), (16, 4)):
        desk(n, col(i), row(2) + 15, True)
        desk(n + 1, col(i), row(2) - 15, True)

    k.text((96, 34), "COMPUTER ROOM,  -17", 34)
    k.line([(96, 80), (430, 76)], w=1.8, passes=2)
    k.line([(546, 66), (546, 24)], w=1.6, passes=2)                           # north
    k.line([(546, 24), (538, 38)], w=1.6, passes=1)
    k.line([(546, 24), (554, 38)], w=1.6, passes=1)
    k.text((538, 70), "N", 22)
    # the two that matter, gone round twice
    k.ellipse(col(1), north, 40, 25, w=2.2)
    k.text((col(1) - 62, 96), "control", 24)
    k.arrow((col(1) - 6, 124), (col(1), north - 28))
    k.ellipse(west, row(2), 26, 40, w=2.6, passes=3)
    k.text((30, 506), "LASER BACKEND", 30)
    k.line([(30, 544), (262, 540)], w=2.2, passes=2)
    k.arrow((70, 500), (west - 4, row(2) + 44))
    return k.mask()


SKETCHES = {
    "grey": sketch_grey,
    "doorway": sketch_doorway,
    "radial": sketch_radial,
    "penrose": sketch_penrose,
    "hand": sketch_hand,
    "kennel": sketch_kennel,
    "table": sketch_table,
    "stairs": sketch_stairs,
    "parts": sketch_parts,
    "round": sketch_round,
    "pipes": sketch_pipes,
    "cells": sketch_cells,
    "seventeen": sketch_seventeen,
    "plan": sketch_plan,
    "sprinkler": sketch_sprinkler,
    "tally": sketch_tally,
    "skull": sketch_skull,
    "gavel": sketch_gavel,
    "braces": sketch_braces,
    "bolt": sketch_bolt,
    "stations": sketch_stations,
}

BOOKS = [
    # tag, title lines, leather tint, sketch
    ("liar", ["THE LIAR'S", "LEDGER"], (0.55, 0.16, 0.12), "grey"),
    ("door", ["ON DOORS", "THAT CLOSE", "THEMSELVES"], (0.16, 0.26, 0.20), "doorway"),
    ("catalogue", ["A CATALOGUE", "OF ALL", "CATALOGUES"], (0.50, 0.40, 0.18), "radial"),
    ("zeno", ["THE HALL", "OF ZENO"], (0.14, 0.17, 0.30), "penrose"),
    ("visitors", ["FIELD NOTES", "", "DO NOT", "COUNT THEM"], (0.13, 0.12, 0.12), "hand"),
    ("kennel", ["KENNEL", "REGISTER"], (0.36, 0.24, 0.12), "kennel"),
    ("minutes", ["MINUTES", "OF THE MEETING", "NEXT DOOR"], (0.22, 0.22, 0.25), "table"),
    ("stairs", ["THE STAIR", "BETWEEN"], (0.10, 0.22, 0.26), "stairs"),
    ("ship", ["THE WARDEN'S", "SHIP"], (0.34, 0.10, 0.20), "parts"),
    ("round", ["THE LAST", "ROUND"], (0.20, 0.20, 0.10), "round"),
    ("pipes", ["OF PIPES", "AND THEIR", "WAYS"], (0.10, 0.20, 0.16), "pipes"),
    ("seventeen", ["17 PEOPLE", "LATER"], (0.30, 0.07, 0.06), "seventeen"),
    ("orientation", ["ORIENTATION", "FOR NEW", "STAFF"], (0.34, 0.34, 0.30), "plan"),
    ("containment", ["CONTAINMENT", "REGISTER", "", "WING C"], (0.12, 0.16, 0.24), "cells"),
    ("incident", ["INCIDENT", "SUMMARY"], (0.40, 0.26, 0.08), "plan"),
    ("petrov", ["J. PETROV", "", "WHAT I KNOW"], (0.10, 0.10, 0.10), "cells"),
    ("water", ["OF WATER", "AND WHERE", "IT WOULD", "RATHER GO"], (0.08, 0.16, 0.22), "sprinkler"),
    ("howls", ["HOWLS"], (0.10, 0.10, 0.10), "tally"),
    ("dontread", ["DON'T", "READ ME"], (0.45, 0.05, 0.05), "skull"),
    ("trial", ["THE COURT", "RECORD", "", "JUDGE RATTLES", "PRESIDING"], (0.16, 0.14, 0.26), "gavel"),
    ("csharp", ["C# CODE"], (0.07, 0.20, 0.10), "braces"),
    ("electricity", ["ON", "ELECTRICITY"], (0.42, 0.30, 0.04), "bolt"),
    ("stations", ["WHO SITS", "WHERE"], (0.26, 0.27, 0.29), "stations"),
    ("eight", ["J. PETROV", "", "EIGHT", "DOORS"], (0.36, 0.05, 0.04), "doorway"),
]


def make_drawing():
    """Something scratched on the walls here and there: the tripod, and somebody throwing a bomb at it."""
    k = Sketch(seed=21)
    W = dict(w=5.0, passes=3, jit=3.2)
    # the tripod: a box for a head, one round eye, two barrels, three legs that do not agree
    k.line([(360, 150), (500, 138), (508, 222), (366, 232), (360, 150)], **W)
    k.ellipse(402, 186, 20, 19, w=4.5, passes=3, jit=2.5)
    k.hatch_ellipse(402, 186, 9, 9, 0.3, n=6)
    k.line([(362, 196), (262, 214)], **W)
    k.line([(364, 212), (270, 236)], **W)
    k.line([(430, 232), (428, 268)], **W)
    for foot in ((330, 520), (452, 534), (552, 506)):
        knee = ((foot[0] + 432) / 2 + (foot[0] - 432) * 0.25, 372)
        k.line([(432, 268), knee, foot], **W)
        k.line([(foot[0] - 16, foot[1] + 2), (foot[0] + 16, foot[1] - 2)], w=4.5, passes=2, jit=2.5)
    for a in range(5):   # what comes out of the barrels
        k.line([(250 - a * 9, 220 + a * 5), (226 - a * 9, 226 + a * 7)], w=3.0, passes=1, jit=3)
    # the stick figure, arm back to front, and the bomb already in the air
    k.ellipse(96, 330, 25, 27, w=4.5, passes=3, jit=2.5)
    k.line([(98, 358), (104, 452)], **W)
    k.line([(104, 452), (70, 540)], **W)
    k.line([(104, 452), (140, 538)], **W)
    k.line([(100, 384), (60, 420)], **W)
    k.line([(100, 384), (150, 330), (166, 296)], **W)
    k.ellipse(232, 150, 19, 18, w=5.0, passes=3, jit=2.5)
    k.hatch_ellipse(232, 150, 14, 13, 0.6, n=7)
    k.line([(240, 134), (252, 116), (262, 120)], w=3.5, passes=2, jit=2.5)
    for a in range(5):
        ang = -2.2 + a * 0.75
        k.line([(264 + 5 * math.cos(ang), 118 + 5 * math.sin(ang)), (264 + 17 * math.cos(ang), 118 + 17 * math.sin(ang))], w=2.5, passes=1, jit=2)
    for i in range(4):   # the way it is going
        t0, t1 = 0.12 + i * 0.2, 0.22 + i * 0.2
        f = lambda t: (176 + (350 - 176) * t, 290 - 210 * math.sin(math.pi * (0.2 + 0.55 * t)) + 60)
        k.line([f(t0), f(t1)], w=3.0, passes=1, jit=2.5)
    # counting, the way people count on walls. Too many.
    for i in range(9):
        k.line([(60 + i * 17, 60), (58 + i * 17, 100)], w=3.5, passes=1, jit=2.5)
    k.line([(52, 92), (136, 66)], w=3.5, passes=1, jit=2.5)
    rng = np.random.default_rng(21)
    rub = 0.55 + 0.45 * fbm((600, 600), rng, 40, 4)          # worn where hands have been
    grain = 0.7 + 0.3 * rng.random((600, 600)).astype(np.float32)

    def write(name):
        out = np.zeros((600, 600, 4), np.float32)
        out[..., :3] = np.array([0.20, 0.035, 0.025])        # something dark that dried brown
        out[..., 3] = np.clip(k.mask() * 1.2, 0, 1) * rub * grain * 0.92
        Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, name))

    write("drawing_tripod.png")
    # under some of them, in the same hand, twice over so that it would stay
    for dx, dy in ((0, 0), (1.5, 1.0)):
        k.text((150 + dx, 548 + dy), "Another tally mark for today", 28)
        k.text((420 + dx, 574 + dy), "- Ramesh", 26)
    write("drawing_tripod_signed.png")


def make_books():
    leather = load("brown_leather", "Diffuse")
    leather_n = load("brown_leather", "nor_gl")
    lum = leather.mean(-1, keepdims=True) / leather.mean()
    save(leather_n, "book_nrm.jpg", 92)
    arm = load("brown_leather", "arm")
    arm[..., 2] = 0
    save(arm, "book_orm.jpg")
    rng = np.random.default_rng(5)
    for tag, title, tint, sk in BOOKS:
        mask = SKETCHES[sk]()
        # UI sketch: dark ink with alpha
        ink = np.zeros((600, 600, 4), np.float32)
        ink[..., :3] = np.array([0.10, 0.07, 0.06])
        ink[..., 3] = np.clip(mask * 1.15, 0, 1)
        Image.fromarray((ink * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, f"sketch_{sk}.png"))

        # cover atlas 1024x1024: left half = front (512 wide), right half = back; spine uses back
        S = 1024
        base = np.clip(lum * np.array(tint, np.float32) * 0.62, 0, 1)
        scuff = fbm((S, S), rng, 60, 4)
        base = base * (0.65 + 0.6 * scuff[..., None])
        edge = np.ones((S, S), np.float32)
        xs = np.arange(S, dtype=np.float32)
        fx = np.minimum(xs % 512, 511 - xs % 512) / 26.0
        fy = np.minimum(xs, S - 1 - xs) / 26.0
        edge = np.clip(np.minimum(fx[None, :], fy[:, None]), 0, 1)
        base = base * (0.45 + 0.55 * edge[..., None]) + (1 - edge[..., None]) * 0.05
        im = Image.new("L", (S, S), 0)
        d = ImageDraw.Draw(im)
        d.rectangle((34, 34, 478, 990), outline=200, width=4)
        d.rectangle((48, 48, 464, 976), outline=150, width=2)
        f = font(SERIF, 50)
        y = 96
        for ln in title:
            box = d.textbbox((0, 0), ln, font=f)
            d.text((256 - (box[2] - box[0]) / 2, y), ln, fill=235, font=f)
            y += 62
        sk_im = Image.fromarray((mask * 255).astype(np.uint8)).resize((400, 400), Image.LANCZOS)
        im.paste(sk_im, (56, max(y + 30, 500)))
        gold = np.asarray(im.filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32) / 255.0
        gold *= np.clip(0.2 + 1.3 * fbm((S, S), rng, 24, 3), 0, 1)   # worn foil
        col = base * (1 - gold[..., None]) + np.array([0.62, 0.50, 0.26], np.float32) * gold[..., None]
        save(col, f"book_{tag}_col.jpg")
    # page-edge texture and the reading-view paper
    S = 256
    lines = 0.80 + 0.2 * noise((S, S), (0.6, 30), np.random.default_rng(9), wrap=False)
    pg = np.stack([lines * 0.78, lines * 0.70, lines * 0.52], -1)
    save(pg, "pages_col.jpg")

    W, H = 1100, 760
    r2 = np.random.default_rng(10)
    p = 0.80 + 0.20 * fbm((H, W), r2, 80, 5)
    stain = np.clip((fbm((H, W), r2, 60, 3) - 0.62) * 5, 0, 1)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    vig = np.clip(np.minimum(np.minimum(xx, W - xx), np.minimum(yy, H - yy)) / 120.0, 0, 1) ** 0.6
    gutter = 1 - 0.45 * np.exp(-((xx - W / 2) / 26.0) ** 2)
    paper = np.stack([p * 0.80, p * 0.72, p * 0.55], -1) * (0.55 + 0.45 * vig[..., None]) * gutter[..., None]
    paper = paper * (1 - 0.5 * stain[..., None]) + np.array([0.30, 0.20, 0.08], np.float32) * stain[..., None] * 0.5
    Image.fromarray((np.clip(paper, 0, 1) * 255).astype(np.uint8)).save(os.path.join(UI, "paper.png"))


# ---------------------------------------------------------------- poison can label, ammo box
def skull_mask(size):
    k = 4
    S = size * k
    im = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(im)
    c = S / 2

    def bone(a):
        dx, dy = math.cos(a), math.sin(a)
        L = S * 0.44
        d.line([(c - dx * L, c * 1.08 - dy * L), (c + dx * L, c * 1.08 + dy * L)], fill=255, width=int(S * 0.075))
        for sgn in (-1, 1):
            ex, ey = c + sgn * dx * L, c * 1.08 + sgn * dy * L
            for o in (-1, 1):
                px, py = ex - o * dy * S * 0.045, ey + o * dx * S * 0.045
                r = S * 0.058
                d.ellipse((px - r, py - r, px + r, py + r), fill=255)

    bone(math.radians(32))
    bone(math.radians(148))
    # gap around the skull so it reads over the bones
    d.ellipse((c - S * 0.30, c - S * 0.44, c + S * 0.30, c + S * 0.14), fill=0)
    d.rounded_rectangle((c - S * 0.175, c - S * 0.02, c + S * 0.175, c + S * 0.30), radius=S * 0.05, fill=0)
    d.ellipse((c - S * 0.27, c - S * 0.41, c + S * 0.27, c + S * 0.11), fill=255)
    d.rounded_rectangle((c - S * 0.145, c + S * 0.0, c + S * 0.145, c + S * 0.27), radius=S * 0.04, fill=255)
    for sgn in (-1, 1):
        ex = c + sgn * S * 0.115
        d.ellipse((ex - S * 0.082, c - S * 0.17, ex + S * 0.082, c + S * 0.01), fill=0)
    d.polygon([(c, c + S * 0.02), (c - S * 0.04, c + S * 0.11), (c + S * 0.04, c + S * 0.11)], fill=0)
    for i in range(-2, 3):
        x = c + i * S * 0.052
        d.line([(x, c + S * 0.17), (x, c + S * 0.27)], fill=0, width=int(S * 0.012))
    d.line([(c - S * 0.13, c + S * 0.17), (c + S * 0.13, c + S * 0.17)], fill=0, width=int(S * 0.012))
    return np.asarray(im.resize((size, size), Image.LANCZOS)).astype(np.float32) / 255.0


def make_skull_door():
    """What is stencilled on the fourth door, on -23: the usual face, larger, and the same two words as the other three."""
    Wd, Hd = 512, 1024
    im = Image.new("L", (Wd, Hd), 0)
    d = ImageDraw.Draw(im)
    f = font(STENCIL, 78)
    for i, ln in enumerate(("EMPLOYEES", "ONLY")):
        box = d.textbbox((0, 0), ln, font=f)
        d.text((Wd / 2 - (box[2] - box[0]) / 2 - box[0], 560 + i * 92), ln, fill=255, font=f)
    paint = np.asarray(im).astype(np.float32) / 255.0
    paint[40:500, 26:486] = np.maximum(paint[40:500, 26:486], skull_mask(460))
    rng = np.random.default_rng(2304)
    wear = np.clip(0.45 + 1.0 * fbm((Hd, Wd), rng, 40, 4), 0, 1) * (0.82 + 0.18 * rng.random((Hd, Wd)).astype(np.float32))
    out = np.zeros((Hd, Wd, 4), np.float32)
    out[..., :3] = np.array([0.92, 0.72, 0.10])
    out[..., 3] = paint * wear
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, "door_skull.png"))


def make_grid_scale():
    """The heights painted up the north wall of the test hall on -24: a mark every 10 cm, a number every 50. 1.5 m by 7 m."""
    Wd, Hd, px = 384, 1792, 256.0
    im = Image.new("L", (Wd, Hd), 0)
    d = ImageDraw.Draw(im)
    f = font(STENCIL, 62)
    d.rectangle((20, 0, 30, Hd), fill=255)
    for cm in range(10, 700, 10):
        y = Hd - cm / 100.0 * px
        long = cm % 50 == 0
        d.rectangle((30, y - (4 if long else 2), 150 if long else (96 if cm % 50 != 0 and cm % 10 == 0 else 80), y + (4 if long else 2)), fill=255)
        if long:
            d.text((170, y - 34), str(cm), fill=255, font=f)
    paint = np.asarray(im).astype(np.float32) / 255.0
    rng = np.random.default_rng(2401)
    wear = np.clip(0.50 + 0.9 * fbm((Hd, Wd), rng, 40, 4), 0, 1) * (0.82 + 0.18 * rng.random((Hd, Wd)).astype(np.float32))
    out = np.zeros((Hd, Wd, 4), np.float32)
    out[..., :3] = np.array([0.90, 0.86, 0.72])
    out[..., 3] = paint * wear
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, "grid_scale.png"))


def make_can():
    rng = np.random.default_rng(21)
    W, H = 1024, 512
    rust = np.tile(load("rust_coarse_01", "Diffuse", 512), (1, 2, 1)) * 0.8
    rust_n = np.tile(load("rust_coarse_01", "nor_gl", 512), (1, 2, 1))
    arm = np.tile(load("rust_coarse_01", "arm", 512), (1, 2, 1))
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    n1 = fbm((H, W), rng, 40, 4)
    n2 = fbm((H, W), rng, 12, 3)
    # paper label band, torn and eaten by rust
    band = np.clip((yy - 70) / 3, 0, 1) * np.clip((H - 70 - yy) / 3, 0, 1)
    label = band * np.clip((n1 - 0.36) * 7, 0, 1) * np.clip((n2 - 0.22) * 9, 0, 1)
    paper = np.stack([0.66 + 0 * n1, 0.56 + 0 * n1, 0.30 + 0 * n1], -1) * (0.55 + 0.6 * n1[..., None])
    sk = skull_mask(300)
    ink = np.zeros((H, W), np.float32)
    for x0 in (106, 618):   # printed twice around the can
        ink[106:406, x0:x0 + 300] = sk
    im = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(im)
    f = font(STENCIL, 40)
    for x0 in (430, 942):
        d.text((x0 % W - 8, 150), "N°", fill=255, font=f)
        d.text((x0 % W - 8, 300), "9", fill=255, font=font(STENCIL, 90))
    ink = np.maximum(ink, np.asarray(im).astype(np.float32) / 255.0 * 0.9)
    ink *= np.clip(0.35 + n2 * 1.1, 0, 1)
    paper = paper * (1 - ink[..., None] * 0.93)
    col = rust * (1 - label[..., None]) + paper * label[..., None]
    drip = np.clip((noise((H, W), (60, 5), rng) - 0.55) * 4, 0, 1)
    col = col * (1 - 0.5 * drip[..., None]) + np.array([0.25, 0.12, 0.04], np.float32) * drip[..., None] * 0.3
    arm[..., 1] = np.clip(arm[..., 1] * (1 - label) + 0.85 * label, 0, 1)
    arm[..., 2] = 0.55 * (1 - label)
    save(col, "can_col.jpg")
    save(rust_n, "can_nrm.jpg", 92)
    save(arm, "can_orm.jpg")


def make_ammo_box():
    rng = np.random.default_rng(31)
    S = 512
    n = fbm((S, S), rng, 50, 5)
    fib = noise((S, S), (0.7, 14), rng)
    card = np.stack([0.44 + 0 * n, 0.33 + 0 * n, 0.20 + 0 * n], -1) * (0.6 + 0.5 * n[..., None]) * (0.85 + 0.3 * fib[..., None])
    im = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(im)
    d.rectangle((24, 24, S - 24, S - 24), outline=255, width=6)
    d.text((48, 48), "50", fill=255, font=font(STENCIL, 120))
    d.text((230, 70), "CARTRIDGES", fill=255, font=font(SERIF, 34))
    d.text((230, 112), "9 mm  BALL", fill=255, font=font(SERIF, 34))
    d.line((48, 200, S - 48, 200), fill=255, width=4)
    d.text((48, 222), "LOT 0-0-0-0", fill=255, font=font(STENCIL, 54))
    d.text((48, 300), "ISSUED TO: NO ONE", fill=255, font=font(SERIF, 34))
    d.text((48, 350), "RETURN TO: LEVEL -9", fill=255, font=font(SERIF, 34))
    d.text((48, 420), "DO NOT FIRE AT THE DOORS", fill=255, font=font(SERIF, 26))
    ink = np.asarray(im.filter(ImageFilter.GaussianBlur(0.7))).astype(np.float32) / 255.0
    ink *= np.clip(0.3 + 1.2 * fbm((S, S), rng, 18, 3), 0, 1)
    col = card * (1 - 0.88 * ink[..., None])
    stain = np.clip((n - 0.6) * 5, 0, 1)
    col *= (1 - 0.5 * stain[..., None])
    save(col, "ammobox_col.jpg")


def make_paper_litter():
    rng = np.random.default_rng(41)
    S = 512
    n = fbm((S, S), rng, 60, 4)
    p = np.stack([0.62 + 0 * n, 0.57 + 0 * n, 0.44 + 0 * n], -1) * (0.55 + 0.6 * n[..., None])
    im = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(im)
    r = random.Random(3)
    y = 50
    while y < S - 50:
        x = 44
        while x < S - 60:
            w = r.randint(14, 70)
            if r.random() < 0.12:
                d.rectangle((x, y - 2, x + w, y + 10), fill=255)   # redaction
            else:
                d.line((x, y + 4, x + w, y + 4), fill=150, width=3)
            x += w + 10
        y += 22
    ink = np.asarray(im).astype(np.float32) / 255.0
    p = p * (1 - 0.85 * ink[..., None])
    save(p, "paper_col.jpg")


def make_torch_cookie():
    S = 256
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    r = np.sqrt((xx - S / 2 + 0.5) ** 2 + (yy - S / 2 + 0.5) ** 2) / (S / 2)
    ang = np.arctan2(yy - S / 2, xx - S / 2)
    beam = np.interp(r, [0, 0.20, 0.29, 0.38, 0.75, 0.97, 1.0], [1.0, 0.90, 0.62, 0.76, 0.40, 0.0, 0.0])
    beam *= 1 + 0.06 * np.sin(ang * 3 + 1.0) * (r > 0.3)       # a slightly lopsided reflector
    beam *= 0.93 + 0.14 * noise((S, S), 6, np.random.default_rng(77))
    beam = np.clip(beam, 0, 1) * (r < 0.985)
    im = (np.stack([beam] * 3, -1) * 255).astype(np.uint8)
    Image.fromarray(im).save(os.path.join(UI, "torch_cookie.png"))


# ---------------------------------------------------------------- spider hide, and effects for the pistol
def make_spider():
    rng = np.random.default_rng(31)
    S = 512
    bristle = noise((S, S), (1.0, 9.0), rng)
    fine = noise((S, S), 0.8, rng)
    blot = np.clip((fbm((S, S), rng, 40, 3) - 0.5) * 5, 0, 1)
    base = np.array([0.050, 0.036, 0.028], np.float32) * (0.5 + 1.0 * bristle[..., None])
    tan = np.array([0.20, 0.13, 0.07], np.float32)
    col = base * (1 - 0.5 * blot[..., None]) + tan * blot[..., None] * 0.5 * (0.5 + fine[..., None])
    save(col, "spider_col.jpg")
    ax, ay = height_to_normal_xy(bristle * 3 + fine, 2.2)
    flat = np.zeros((S, S, 3), np.float32) + np.array([0.5, 0.5, 1.0], np.float32)
    save(combine_normal(flat, ax, ay), "spider_nrm.jpg", 92)
    rough = 0.42 + 0.3 * fine
    save(np.stack([np.ones_like(rough), rough, np.zeros_like(rough)], -1), "spider_orm.jpg")


def make_fx():
    rng = np.random.default_rng(41)
    # bullet strike decal: black hole, pale chipped crater, soot (RGBA)
    S = 128
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    dx, dy = xx - S / 2, yy - S / 2
    dist = np.sqrt(dx * dx + dy * dy)
    ang = np.arctan2(dy, dx)
    lobes = np.ones_like(dist)
    for h in (2, 3, 5, 7, 11):
        lobes += rng.uniform(0.03, 0.12) * np.sin(h * ang + rng.uniform(0, 6.28))
    pix = noise((S, S), 1.2, rng)
    crater = np.clip((19 * lobes - dist + (pix - 0.5) * 10) / 3.0, 0, 1)
    hole = np.clip((9 * (0.8 + 0.2 * lobes) - dist) / 1.6, 0, 1)
    soot = np.clip(1 - dist / 58, 0, 1) ** 2 * 0.5
    depth = np.clip(1 - dist / (19 * lobes + 1e-3), 0, 1)
    rgb = np.array([0.40, 0.38, 0.35], np.float32) * (0.55 + 0.6 * pix[..., None]) * (1 - 0.5 * depth[..., None])
    rgb = rgb * crater[..., None] * (1 - hole[..., None] * 0.97)
    a = np.clip(np.maximum(crater, soot), 0, 1)
    img = np.concatenate([rgb, a[..., None]], -1)
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, "bullet_hole.png"))

    # dust puff sprite
    S = 64
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    r = np.sqrt((xx - S / 2) ** 2 + (yy - S / 2) ** 2) / (S / 2)
    a = np.clip(1 - r, 0, 1) ** 1.5 * (0.6 + 0.4 * noise((S, S), 3, rng))
    img = np.concatenate([np.ones((S, S, 3), np.float32) * 0.6, a[..., None]], -1)
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, "puff.png"))

    # muzzle flash: a hot core with a few uneven tongues (additive, so black = nothing)
    S = 256
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    dx, dy = xx - S / 2, yy - S / 2
    dist = np.sqrt(dx * dx + dy * dy) / (S / 2)
    ang = np.arctan2(dy, dx)
    star = np.zeros_like(dist)
    for _ in range(7):
        a0 = rng.uniform(0, 6.28)
        w = rng.uniform(0.10, 0.28)
        ln = rng.uniform(0.45, 0.95)
        d = np.abs(np.angle(np.exp(1j * (ang - a0))))
        star = np.maximum(star, np.clip(1 - d / w, 0, 1) * np.clip(1 - dist / ln, 0, 1))
    core = np.clip(1 - dist / 0.33, 0, 1) ** 1.4
    v = np.clip(star * 0.8 + core * 1.3, 0, 1) * (0.8 + 0.3 * noise((S, S), 2, rng))
    v = gaussian_filter(v, 1.2)
    rgb = np.stack([v, v ** 1.25 * 0.86, v ** 2.2 * 0.55], -1)
    Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8)).save(os.path.join(UI, "muzzle.png"))


def make_fire():
    """What the burning hall is made of: one tongue of flame (additive), and soot for the walls (RGBA)."""
    rng = np.random.default_rng(53)
    S = 128
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    u = (xx - S / 2) / (S / 2)
    v = (S - 1 - yy) / (S - 1)
    width = 0.62 * (1 - v) ** 0.75 + 0.03
    lean = 0.10 * np.sin(v * 5.0)
    body = np.clip(1 - np.abs(u - lean) / width, 0, 1) * np.clip(v / 0.10, 0, 1) * np.clip((1 - v) / 0.55, 0, 1) ** 0.8
    body = np.clip(body * (0.55 + 0.9 * noise((S, S), 5, rng)), 0, 1)
    body = gaussian_filter(body, 1.6)
    rgb = np.stack([body, body ** 1.7 * 0.78, body ** 3.2 * 0.45], -1)
    Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8)).save(os.path.join(UI, "flame.png"))

    S = 256
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    r = np.sqrt((xx - S / 2) ** 2 + (yy - S / 2) ** 2) / (S / 2)
    f = fbm((S, S), rng, 48, 4)
    a = np.clip(1.05 - r - 0.9 * (f - 0.5), 0, 1) ** 1.2 * np.clip((1 - r) / 0.12, 0, 1)
    a = np.clip(a * 1.5, 0, 1) * (0.78 + 0.22 * noise((S, S), 1.5, rng))
    ash = np.clip(1 - r / 0.32, 0, 1) * (0.5 + 0.5 * f)
    rgb = np.array([0.020, 0.018, 0.016], np.float32)[None, None, :] + ash[..., None] * np.array([0.10, 0.095, 0.09], np.float32)
    img = np.concatenate([rgb, (a * 0.93)[..., None]], -1)
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, "burn.png"))


# ---------------------------------------------------------------- the other prisoner: jumpsuit cloth and skin
def make_person():
    rng = np.random.default_rng(51)
    S = 1024
    flat = np.zeros((S, S, 3), np.float32) + np.array([0.5, 0.5, 1.0], np.float32)
    # jumpsuit: a fine twill, broad soft folds, grime in wide patches
    weave = 0.5 + 0.5 * np.sin(np.arange(S) * 2 * np.pi / 4.0)
    weave = (weave[None, :] * 0.5 + weave[:, None] * 0.5) * (0.8 + 0.4 * noise((S, S), 1.0, rng))
    folds = fbm((S, S), rng, 160, 3)
    wrinkle = fbm((S, S), rng, 44, 3)
    grime = np.clip((fbm((S, S), rng, 140, 4) - 0.48) * 2.2, 0, 1)
    base = np.array([0.50, 0.19, 0.045], np.float32)
    col = base * (0.70 + 0.12 * weave[..., None] + 0.24 * folds[..., None] + 0.22 * wrinkle[..., None])
    col = col * (1 - 0.6 * grime[..., None]) + np.array([0.07, 0.06, 0.05], np.float32) * grime[..., None] * 0.6
    save(col, "jumpsuit_col.jpg")
    ax, ay = height_to_normal_xy(weave * 0.35 + folds * 30 + wrinkle * 14, 3.2)
    save(combine_normal(flat, ax, ay), "jumpsuit_nrm.jpg", 92)
    rough = np.clip(0.86 + 0.1 * weave - 0.08 * grime, 0, 1)
    save(np.stack([np.ones_like(rough), rough, np.zeros_like(rough)], -1), "jumpsuit_orm.jpg")

    # ski mask: dark rib-knit wool, ribs running up the texture, a little fuzz and lint
    x = np.arange(S)
    rib = 0.5 + 0.5 * np.sin(x * 2 * np.pi / 32.0)                       # 32 ribs across
    stitch = 0.5 + 0.5 * np.sin(np.arange(S)[:, None] * 2 * np.pi / 12.0 + np.sign(np.sin(x * 2 * np.pi / 32.0))[None, :] * 1.2)
    h = rib[None, :] ** 0.7 * (0.75 + 0.25 * stitch)
    fuzz = noise((S, S), 0.8, rng)
    wool = np.array([0.055, 0.058, 0.066], np.float32) * (0.45 + 0.75 * h[..., None] + 0.35 * fuzz[..., None])
    wool = wool * (0.85 + 0.3 * fbm((S, S), rng, 120, 3)[..., None])
    save(wool, "knit_col.jpg")
    ax, ay = height_to_normal_xy(h * 5 + fuzz * 0.6, 1.5)
    save(combine_normal(flat, ax, ay), "knit_nrm.jpg", 92)
    rough = np.clip(0.93 + 0.05 * fuzz, 0, 1)
    save(np.stack([np.ones_like(rough), rough, np.zeros_like(rough)], -1), "knit_orm.jpg")

    S = 512
    flat = flat[:S, :S]
    pores = noise((S, S), 0.9, rng)
    blotch = fbm((S, S), rng, 90, 4)
    dirt = np.clip((fbm((S, S), rng, 110, 3) - 0.5) * 1.6, 0, 1)
    skin = np.array([0.47, 0.33, 0.26], np.float32) * (0.86 + 0.08 * pores[..., None] + 0.16 * blotch[..., None])
    skin = skin * (1 - 0.30 * dirt[..., None])
    save(skin, "skin_col.jpg")
    ax, ay = height_to_normal_xy(pores * 1.5 + blotch * 3, 1.2)
    save(combine_normal(flat, ax, ay), "skin_nrm.jpg", 92)
    rough = 0.50 + 0.2 * pores
    save(np.stack([np.ones_like(rough), rough, np.zeros_like(rough)], -1), "skin_orm.jpg")


# ---------------------------------------------------------------- level -25 and what is above it
def make_last():
    """The picture on the seventeenth desk (the owner's own photograph, art/textures_cc0/ramesh.jpg), the ground
    above the building, and the line of trees round it."""
    im = Image.open(os.path.join(SRC, "ramesh.jpg")).convert("RGB").resize((384, 512), Image.LANCZOS)
    a = np.asarray(im).astype(np.float32) / 255.0
    rng = np.random.default_rng(2501)
    # a print that has stood on a desk under a tube for years: a little faded, a little yellow
    a = a * 0.90 + 0.06
    a *= np.array([1.0, 0.97, 0.88], np.float32)
    a *= (0.96 + 0.08 * fbm((512, 384), rng, 60, 3))[..., None]
    save(a, "ramesh_col.jpg", 92)

    # the lot: packed gravel and dirt, darker where the water stands
    S = 1024
    stones = noise((S, S), 1.6, rng)
    small = noise((S, S), 0.7, rng)
    patch = fbm((S, S), rng, 150, 4)
    wet = np.clip((fbm((S, S), rng, 110, 3) - 0.55) * 4, 0, 1)
    h = np.clip((stones - 0.42) * 3.0, 0, 1) * 0.8 + small * 0.2
    col = np.array([0.30, 0.28, 0.25], np.float32) * (0.55 + 0.55 * h[..., None]) * (0.75 + 0.5 * patch[..., None])
    col = col * (1 - 0.55 * wet[..., None])
    Image.fromarray((np.clip(col, 0, 1) * 255).astype(np.uint8)).save(os.path.join(UI, "ground_col.jpg"), quality=90)
    ax, ay = height_to_normal_xy(h * (1 - 0.8 * wet), 5.0)
    flat = np.zeros((S, S, 3), np.float32) + np.array([0.5, 0.5, 1.0], np.float32)
    Image.fromarray((np.clip(combine_normal(flat, ax, ay), 0, 1) * 255).astype(np.uint8)).save(os.path.join(UI, "ground_nrm.jpg"), quality=92)

    # the trees: a strip that wraps round the horizon. Firs, mostly, of every height, three ranks deep.
    Wd, Hd = 4096, 512
    out = np.zeros((Hd, Wd, 4), np.float32)
    r = random.Random(2502)
    for rank, (shade, lo, hi) in enumerate(((0.050, 0.45, 0.80), (0.032, 0.35, 0.70), (0.016, 0.25, 0.62))):
        layer = Image.new("L", (Wd, Hd), 0)
        d = ImageDraw.Draw(layer)
        x = -20.0
        while x < Wd + 20:
            ht = r.uniform(lo, hi) * Hd
            wd = ht * r.uniform(0.16, 0.26)
            tiers = r.randint(6, 10)
            for k in range(tiers):
                f0 = k / tiers
                y0 = Hd - ht * (1 - f0)
                y1 = y0 + ht / tiers * 1.9
                half = wd * (0.18 + 0.82 * (f0 + 1 / tiers)) * r.uniform(0.85, 1.1)
                lean = r.uniform(-3, 3)
                for xx in (x, x - Wd, x + Wd):      # so that the strip meets itself
                    d.polygon([(xx + lean, y0), (xx - half, y1), (xx + half, y1)], fill=255)
            for xx in (x, x - Wd, x + Wd):
                d.rectangle((xx - 3, Hd - ht * 0.5, xx + 3, Hd), fill=255)
            x += wd * r.uniform(0.35, 0.9)
        # under the tops it is one dark wall of them
        d.rectangle((0, Hd - Hd * (0.30 - 0.06 * rank), Wd, Hd), fill=255)
        m = np.asarray(layer.filter(ImageFilter.GaussianBlur(1.2 + rank * 0.3))).astype(np.float32) / 255.0
        tint = np.array([shade * 0.9, shade * 1.1, shade], np.float32)
        out[..., :3] = out[..., :3] * (1 - m[..., None]) + tint * m[..., None]
        out[..., 3] = np.maximum(out[..., 3], m)
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(UI, "treeline.png"))


if __name__ == "__main__":
    import sys
    only = set(sys.argv[1:])

    def want(name):
        return not only or name in only

    if want("cookie"):
        make_torch_cookie()
    if want("walls"):
        make_wall("a", 101)
        make_wall("b", 102, heavy_stain=True, singles=2)
        make_wall("c", 103, bursts=1, singles=5)
        make_wall("d", 104, bursts=3, singles=9, heavy_stain=True, stencil=("LEVEL -9", 0.5, 2.05))
    if want("walls") or want("wall_e"):
        make_wall("e", 105, bursts=2, singles=6, heavy_stain=True, stencil=("LEVEL -10", 0.5, 2.05))
    if want("surfaces"):
        make_floor()
        make_ceiling()
        make_metals()
    if want("books"):
        make_books()
    if want("drawing"):
        make_drawing()
        make_arrow()
    if want("person") or want("fur"):
        make_fur()
    if want("drawing") or want("odd"):
        make_odd()
    if want("drawing") or want("sixteen"):
        make_sixteen()
    if want("seventeen"):
        make_seventeen()
    if want("seventeen") or want("bigscreen"):
        make_bigscreen()
    if want("drawing") or want("funny"):
        make_funny_gun()
    if want("small"):
        make_can()
        make_ammo_box()
        make_paper_litter()
    if want("fx"):
        make_spider()
        make_fx()
    if want("fire"):
        make_fire()
    if want("drawing") or want("skull"):
        make_skull_door()
    if want("scale"):
        make_grid_scale()
    if want("person"):
        make_person()
    if want("last"):
        make_last()
    print("done ->", OUT)
