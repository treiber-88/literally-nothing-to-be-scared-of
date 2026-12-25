"""Synthesizes every sound in the game from scratch (no recordings).

Run with system Python (needs numpy, scipy):
    python art/make_sounds.py
Outputs 16-bit mono WAVs to game/assets/audio/.
"""
import os
import wave

import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "assets", "audio")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)


def write(name, x, peak=0.9):
    x = np.asarray(x, np.float64)
    m = np.abs(x).max()
    if m > 0:
        x = x / m * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def t(dur):
    return np.arange(int(dur * SR)) / SR


def filt(x, kind, freq, order=2):
    sos = butter(order, np.asarray(freq) / (SR / 2), btype=kind, output="sos")
    return sosfilt(sos, x)


def lp(x, f, order=2):
    return filt(x, "low", f, order)


def hp(x, f, order=2):
    return filt(x, "high", f, order)


def bp(x, f0, f1, order=2):
    return filt(x, "band", [f0, f1], order)


def env(n, attack, decay):
    i = np.arange(n) / SR
    return np.minimum(i / max(attack, 1e-5), 1.0) * np.exp(-i / decay)


def place(buf, x, at):
    i = int(at * SR)
    n = min(len(x), len(buf) - i)
    if n > 0:
        buf[i:i + n] += x[:n]


def reverb_ir(rt60, brightness=2500.0, pre=0.012):
    n = int(rt60 * 1.2 * SR)
    ir = rng.standard_normal(n) * np.exp(-6.9 * np.arange(n) / SR / rt60)
    ir = lp(ir, brightness)
    # damp the highs faster than the lows, like a concrete corridor
    ir = 0.6 * ir + 0.4 * lp(ir, 500) * 2
    out = np.zeros(n + int(pre * SR))
    out[int(pre * SR):] = ir
    return out / np.sqrt((out ** 2).sum())


IR_HALL = reverb_ir(3.2, 2200)
IR_ROOM = reverb_ir(1.1, 3500, 0.006)
IR_FAR = reverb_ir(4.5, 900, 0.03)


def wet(x, ir, mix, tail=None):
    tail = len(ir) if tail is None else int(tail * SR)
    dry = np.concatenate([x, np.zeros(tail)])
    w = fftconvolve(x, ir)[:len(dry)]
    w = np.concatenate([w, np.zeros(len(dry) - len(w))])
    w = w / (np.abs(w).max() + 1e-9) * np.abs(x).max()
    out = dry * (1 - mix) + w * mix
    fade = int(0.05 * SR)
    out[-fade:] *= np.linspace(1, 0, fade)
    return out


def modes(freqs, decays, amps, dur):
    tt = t(dur)
    out = np.zeros_like(tt)
    for f, d, a in zip(freqs, decays, amps):
        out += a * np.sin(2 * np.pi * f * tt + rng.uniform(0, 6.28)) * np.exp(-tt / d)
    return out


# ---------------------------------------------------------------- doors
def slam_dry(seed):
    """A heavy steel door thrown into a steel frame set in concrete.

    What makes it read as a door and not a drum or a gong: one very hard broadband bang, a dead
    low thud from the wall, almost no sustained pitch, and the leaf bouncing against the stop a
    couple of times in the first tenth of a second.
    """
    r = np.random.default_rng(seed)
    dur = 1.2
    n = int(dur * SR)
    out = np.zeros(n)

    def hit(strength, bright):
        m = int(0.5 * SR)
        tt = np.arange(m) / SR
        noise = r.standard_normal(m)
        bang = bp(noise, 90, 2600 * bright + 500) * env(m, 0.0004, 0.030)             # leaf meeting frame
        snap = bp(noise, 2000, 6500) * env(m, 0.0002, 0.005) * 0.30 * bright                 # steel on steel
        low = lp(r.standard_normal(m), 240) * env(m, 0.0015, 0.055) * 0.5              # the wall taking it
        thud = np.zeros(m)
        for f, d, a in ((r.uniform(58, 70), 0.085, 1.0), (r.uniform(96, 118), 0.060, 0.7), (r.uniform(150, 185), 0.040, 0.45)):
            thud += a * np.sin(2 * np.pi * f * tt) * np.exp(-tt / d)
        # the door skin: many inharmonic partials, each gone within a tenth of a second
        panel = np.zeros(m)
        for _ in range(14):
            f = r.uniform(210, 1900)
            panel += r.uniform(0.3, 1.0) / (f / 400) ** 0.7 * np.sin(2 * np.pi * f * tt + r.uniform(0, 6.28)) * np.exp(-tt / r.uniform(0.025, 0.085))
        return strength * (bang * 2.4 + snap + low + thud * 0.22 + panel * 0.16 * bright)

    # a breath of air pushed ahead of the leaf
    m = int(0.16 * SR)
    whoosh = lp(r.standard_normal(m), 700) * np.linspace(0, 1, m) ** 3 * 0.10
    t0 = 0.16
    place(out, whoosh, 0.0)
    place(out, hit(1.0, 1.0), t0)
    # latch bolt striking the keep, a hair before and after
    for at, f, a in ((t0 - 0.004, 3100, 0.5), (t0 + 0.019, 2300, 0.35)):
        c = bp(r.standard_normal(int(0.03 * SR)), f * 0.6, f * 1.9) * env(int(0.03 * SR), 0.0003, 0.004)
        place(out, c * a, at)
    # bounce against the stop
    at, a = t0, 1.0
    for k in range(int(r.integers(2, 4))):
        at += r.uniform(0.038, 0.062) * (0.8 ** k)
        a *= r.uniform(0.28, 0.42)
        place(out, hit(a, 0.6), at)
    # frame and hinge pins settling
    for k in range(int(r.integers(2, 5))):
        c = bp(r.standard_normal(int(0.04 * SR)), 900, 4200) * env(int(0.04 * SR), 0.0005, 0.006)
        place(out, c * 0.12 / (k + 1), t0 + 0.11 + k * r.uniform(0.03, 0.06))
    out = np.tanh(out / np.abs(out).max() * 1.5)    # the bang saturates, like anything that loud
    return lp(out, 5500, 1)


def make_doors():
    for i in range(3):
        dry = slam_dry(50 + i)
        write(f"slam_near_{i + 1}", wet(dry, IR_HALL, 0.24, 3.0))
        far = lp(dry, 1100 - i * 120, 1)
        write(f"slam_far_{i + 1}", wet(far, IR_FAR, 0.70, 4.5), 0.8)

    # creak: stick-slip squeal of dry hinges
    for i, (dur, lo, hi) in enumerate([(1.5, 240, 520), (1.1, 300, 700)]):
        tt = t(dur)
        n = len(tt)
        wander = lp(rng.standard_normal(n), 3.0, 1)
        wander = wander / np.abs(wander).max()
        f = lo + (hi - lo) * (0.5 + 0.5 * wander) * np.linspace(0.7, 1.0, n)
        ph = 2 * np.pi * np.cumsum(f) / SR
        saw = sum(np.sin(ph * k) / k for k in range(1, 9))
        grit = lp(np.abs(rng.standard_normal(n)), 30, 1)
        grit = grit / grit.max()
        gate = np.clip((grit - 0.35) * 3, 0, 1)
        x = bp(saw, 400, 4200) * gate * np.sin(np.pi * tt / dur) ** 0.5
        x += bp(rng.standard_normal(n), 300, 900) * 0.04 * gate
        write(f"creak_{i + 1}", wet(x, IR_HALL, 0.22, 1.5), 0.55)

    # latch: handle + bolt
    n = int(0.3 * SR)
    x = np.zeros(n)
    for at, f in ((0.0, 1400), (0.07, 900)):
        c = bp(rng.standard_normal(int(0.08 * SR)), f * 0.6, f * 2.4) * env(int(0.08 * SR), 0.0005, 0.012)
        place(x, c, at)
    place(x, modes([210, 520, 1340], [0.05, 0.03, 0.02], [1, 0.5, 0.3], 0.2) * 0.3, 0.07)
    write("latch", wet(x, IR_HALL, 0.2, 1.2), 0.6)

    # cell gate rattle (trying a locked gate)
    n = int(0.6 * SR)
    x = np.zeros(n)
    for k in range(4):
        at = k * 0.09 + rng.uniform(0, 0.02)
        c = modes([310, 742, 1260, 2380, 3900], [0.12, 0.09, 0.06, 0.04, 0.03], [1, 0.8, 0.6, 0.5, 0.3], 0.3)
        c += bp(rng.standard_normal(len(c)), 800, 5000) * env(len(c), 0.0005, 0.01)
        place(x, c * (1.0 - 0.18 * k), at)
    write("gate_rattle", wet(x, IR_HALL, 0.3, 2.0), 0.7)


# ---------------------------------------------------------------- footsteps
def step_dry(seed, heavy=1.0):
    r = np.random.default_rng(seed)
    n = int(0.32 * SR)
    tt = t(0.32)
    heel = lp(r.standard_normal(n), r.uniform(160, 240)) * env(n, 0.002, 0.030) * 3.0
    body = np.sin(2 * np.pi * r.uniform(70, 95) * tt) * np.exp(-tt / 0.035) * 0.9 * heavy
    scuff = bp(r.standard_normal(n), r.uniform(900, 1500), r.uniform(3500, 6000)) * env(n, 0.006, r.uniform(0.02, 0.045)) * 0.35
    toe = np.zeros(n)
    place(toe, lp(r.standard_normal(int(0.1 * SR)), 700) * env(int(0.1 * SR), 0.002, 0.018) * 1.1, r.uniform(0.06, 0.10))
    return heel + body + scuff + toe


def make_steps():
    for i in range(6):
        write(f"step_{i + 1}", wet(step_dry(100 + i), IR_ROOM, 0.16, 0.7), 0.55)
    # someone else's boots, heard through concrete: all thud, no detail
    for i in range(6):
        d = step_dry(200 + i, heavy=2.2)
        through = lp(d, 260, 3) * 2 + lp(d, 90, 2) * 2
        write(f"step_muffled_{i + 1}", wet(through, IR_FAR, 0.35, 1.5), 0.8)
    # the same boots in an open hallway around the corner
    for i in range(6):
        d = step_dry(300 + i, heavy=1.5)
        write(f"step_hall_{i + 1}", wet(lp(d, 2200), IR_HALL, 0.62, 2.6), 0.7)


# ---------------------------------------------------------------- loops
def shaped_noise(n, shape_fn, seed):
    """Periodic noise with a given spectrum: loops seamlessly."""
    r = np.random.default_rng(seed)
    spec = np.fft.rfft(r.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / SR)
    spec *= shape_fn(np.maximum(f, 1e-3))
    x = np.fft.irfft(spec, n)
    return x / np.abs(x).max()


def circular_wet(x, ir, mix):
    n = len(x)
    irp = np.zeros(n)
    m = min(n, len(ir))
    irp[:m] = ir[:m]
    w = np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(irp), n)
    w = w / (np.abs(w).max() + 1e-9) * np.abs(x).max()
    return x * (1 - mix) + w * mix


def make_ambience():
    dur = 48.0
    n = int(dur * SR)
    tt = np.arange(n) / SR
    rumble = shaped_noise(n, lambda f: 1 / (1 + (f / 45) ** 3) * (f > 18), 1)
    air = shaped_noise(n, lambda f: np.exp(-((np.log(f / 420)) ** 2) / 1.1), 2) * 0.10
    slow = 0.6 + 0.4 * np.sin(2 * np.pi * tt * 3 / dur) * np.sin(2 * np.pi * tt * 1 / dur + 1.0)
    # mains hum from failing ballasts, beating slowly (integer cycles so the loop closes)
    hum = np.zeros(n)
    for f, a in ((50, 1.0), (100, 0.5), (150, 0.22), (100 + 5 / dur, 0.4)):
        hum += a * np.sin(2 * np.pi * round(f * dur) / dur * tt)
    hum *= 0.035
    # a very low tone that swells and fades: the building breathing
    drone = np.sin(2 * np.pi * round(36.7 * dur) / dur * tt) * (0.5 + 0.5 * np.sin(2 * np.pi * 2 / dur * tt)) ** 2 * 0.22
    events = np.zeros(n)
    r = np.random.default_rng(3)
    for at in (5.1, 13.7, 14.9, 27.3, 36.0, 41.2):   # drips
        f = r.uniform(1400, 2600)
        d = t(0.12)
        place(events, np.sin(2 * np.pi * (f + 900 * d / 0.12) * d) * np.exp(-d / 0.018) * r.uniform(0.05, 0.12), at)
    for at in (9.0, 31.5):   # distant metal groan
        d = t(2.6)
        f = 82 + 9 * np.sin(2 * np.pi * 0.31 * d + r.uniform(0, 6))
        ph = 2 * np.pi * np.cumsum(f) / SR
        g = sum(np.sin(ph * k) / k ** 1.3 for k in (1, 2.02, 3.01, 4.6, 5.9))
        place(events, g * np.sin(np.pi * d / 2.6) ** 2 * 0.05, at)
    for at in (20.5,):   # something small rolling
        d = t(0.9)
        place(events, bp(r.standard_normal(len(d)), 500, 1800) * np.abs(np.sin(2 * np.pi * 11 * d)) * np.exp(-d / 0.3) * 0.03, at)
    events = circular_wet(events, IR_FAR, 0.8)
    x = rumble * 0.55 * slow + air * slow + hum + drone + events * 2.2
    write("ambience_loop", x, 0.8)

    # fluorescent ballast buzz, 2 s loop of whole cycles
    dur = 2.0
    tt = t(dur)
    b = sum(np.sin(2 * np.pi * 100 * k * tt + k) / k ** 0.9 for k in range(1, 28))
    b = bp(b, 90, 5200) * (0.8 + 0.2 * np.sin(2 * np.pi * 3 * tt))
    b += shaped_noise(len(tt), lambda f: (f > 2500) * (f < 9000) * 1.0, 5) * 0.05 * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 100 * tt)))
    write("buzz_loop", b, 0.35)


# ---------------------------------------------------------------- small UI / handling sounds
def make_small():
    # flashlight switch
    n = int(0.12 * SR)
    x = np.zeros(n)
    place(x, bp(rng.standard_normal(600), 1800, 7000) * env(600, 0.0003, 0.003), 0.0)
    place(x, bp(rng.standard_normal(600), 1200, 5000) * env(600, 0.0003, 0.004) * 0.6, 0.035)
    write("click", x, 0.5)

    # picking something up off concrete: scrape + small knock
    n = int(0.45 * SR)
    x = bp(rng.standard_normal(n), 700, 4500) * env(n, 0.03, 0.07) * 0.5
    place(x, modes([420, 990, 2100], [0.04, 0.03, 0.015], [1, 0.6, 0.4], 0.15) * 0.8, 0.02)
    write("pickup", wet(x, IR_ROOM, 0.2, 0.6), 0.5)

    # metal item (pistol, can, magazine)
    n = int(0.5 * SR)
    x = bp(rng.standard_normal(n), 900, 6000) * env(n, 0.02, 0.05) * 0.35
    place(x, modes([760, 1830, 2950, 4720, 6100], [0.12, 0.09, 0.07, 0.04, 0.03], [1, 0.8, 0.6, 0.4, 0.3], 0.4), 0.03)
    write("pickup_metal", wet(x, IR_ROOM, 0.25, 0.8), 0.5)

    # page turn
    n = int(0.5 * SR)
    tt = t(0.5)
    sweep = shaped_noise(n, lambda f: (f > 800) * (f < 9000) * (f / 3000) ** 0.3, 8)
    x = sweep * np.sin(np.pi * tt / 0.5) ** 2 * (0.6 + 0.4 * np.sin(2 * np.pi * 23 * tt))
    place(x, bp(rng.standard_normal(2000), 1500, 6000) * env(2000, 0.001, 0.008) * 0.6, 0.38)
    write("page", x, 0.4)

    # inventory: cloth / bag rustle
    n = int(0.4 * SR)
    tt = t(0.4)
    x = bp(rng.standard_normal(n), 400, 3000) * np.sin(np.pi * tt / 0.4) * (0.5 + 0.5 * lp(np.abs(rng.standard_normal(n)), 40, 1) * 8)
    write("rustle", x, 0.35)


# ---------------------------------------------------------------- the pistol
def make_gun():
    r = np.random.default_rng(61)
    for i in range(3):
        n = int(0.9 * SR)
        tt = np.arange(n) / SR
        crack = r.standard_normal(n) * env(n, 0.0002, 0.012)
        crack = bp(crack, 500, 6000) * 1.2 + bp(r.standard_normal(n), 180, 1400) * env(n, 0.0004, 0.045) * 2.2
        boom = np.sin(2 * np.pi * (r.uniform(62, 74) + 70 * np.exp(-tt / 0.012)) * tt) * np.exp(-tt / 0.075) * 0.22
        action = np.zeros(n)   # slide cycling
        place(action, bp(r.standard_normal(1500), 1500, 6500) * env(1500, 0.0003, 0.006) * 0.25, 0.045)
        place(action, bp(r.standard_normal(1500), 1100, 5000) * env(1500, 0.0003, 0.007) * 0.22, 0.085)
        x = lp(np.tanh((crack + boom + action) * 2.0), 7000, 1)
        write(f"shot_{i + 1}", wet(x, IR_HALL, 0.30, 3.4), 0.95)

    # reload: magazine out, magazine in, slide racked
    n = int(1.7 * SR)
    x = np.zeros(n)

    def clack(at, f, a, d=0.008, ring=None):
        m = int(0.12 * SR)
        c = bp(r.standard_normal(m), f * 0.5, f * 2.2) * env(m, 0.0004, d)
        if ring:
            c += modes(ring, [0.03] * len(ring), [0.5 / (k + 1) for k in range(len(ring))], 0.12)[:m] * 0.4
        place(x, c * a, at)

    clack(0.05, 1700, 0.5)
    m = int(0.16 * SR)
    place(x, bp(r.standard_normal(m), 700, 3000) * np.sin(np.pi * np.arange(m) / m) * 0.10, 0.08)    # magazine sliding out
    place(x, bp(r.standard_normal(m), 800, 3500) * np.sin(np.pi * np.arange(m) / m) * 0.12, 0.66)    # and the fresh one in
    clack(0.82, 1300, 0.9, 0.010, [640, 1510, 2890])
    place(x, bp(r.standard_normal(m), 1200, 5000) * np.linspace(0.2, 1, m) * 0.16, 1.18)             # slide back
    clack(1.34, 2100, 0.7, 0.006)
    clack(1.43, 1500, 1.0, 0.010, [820, 1930, 3400])
    write("reload", wet(x, IR_ROOM, 0.15, 0.6), 0.6)

    # dry fire: hammer on an empty chamber
    n = int(0.15 * SR)
    x = np.zeros(n)
    place(x, bp(r.standard_normal(900), 1400, 6000) * env(900, 0.0003, 0.004), 0.0)
    place(x, modes([1900, 3300, 5200], [0.012, 0.01, 0.008], [1, 0.6, 0.4], 0.06) * 0.5, 0.001)
    write("dryfire", x, 0.45)

    # bullet into concrete: crack, then grit falling
    for i in range(3):
        n = int(0.7 * SR)
        x = hp(r.standard_normal(n), 900) * env(n, 0.0003, 0.010) + bp(r.standard_normal(n), 250, 1800) * env(n, 0.0005, 0.03)
        grit = np.zeros(n)
        for _ in range(int(r.integers(9, 16))):
            c = bp(r.standard_normal(500), 1800, 7000) * env(500, 0.0005, 0.004)
            place(grit, c * r.uniform(0.03, 0.12), r.uniform(0.06, 0.5))
        write(f"impact_{i + 1}", wet(x + grit, IR_ROOM, 0.25, 1.0), 0.7)

    # a spent case on the floor: two or three bright bounces
    for i in range(2):
        n = int(0.9 * SR)
        x = np.zeros(n)
        at, a = 0.0, 1.0
        base = r.uniform(3900, 4500)
        for k in range(5):
            c = modes([base, base * 1.48, base * 2.31, base * 2.9], [0.035, 0.03, 0.02, 0.012], [1, 0.7, 0.5, 0.3], 0.16)
            place(x, c * a, at)
            at += r.uniform(0.16, 0.24) * (0.62 ** k)
            a *= 0.5
        write(f"casing_{i + 1}", wet(x, IR_ROOM, 0.2, 0.6), 0.3)


# ---------------------------------------------------------------- things that are alive, or nearly
def make_creatures():
    r = np.random.default_rng(71)
    # spider: eight hard feet on concrete, very fast, in bursts
    for i in range(2):
        n = int(0.9 * SR)
        x = np.zeros(n)
        at = 0.0
        while at < 0.8:
            f = r.uniform(2600, 5200)
            c = bp(r.standard_normal(260), f * 0.6, min(f * 1.9, 15000)) * env(260, 0.0003, 0.0022)
            place(x, c * r.uniform(0.4, 1.0), at)
            at += r.uniform(0.008, 0.02) if not (0.33 < at < 0.42) else 0.03
        x *= np.interp(np.arange(n) / SR, [0, 0.05, 0.33, 0.37, 0.43, 0.8, 0.9], [0.4, 1, 0.9, 0.05, 1, 0.5, 0])
        x += bp(r.standard_normal(n), 300, 900) * 0.02 * np.abs(x) / (np.abs(x).max() + 1e-9)
        write(f"skitter_{i + 1}", wet(x, IR_ROOM, 0.12, 0.5), 0.5)

    # what a spider that size sounds like when it is hit
    n = int(0.5 * SR)
    tt = np.arange(n) / SR
    hiss = bp(r.standard_normal(n), 2500, 9000) * env(n, 0.01, 0.12) * (0.6 + 0.4 * np.sin(2 * np.pi * 47 * tt))
    sq = np.sin(2 * np.pi * np.cumsum(2400 - 1500 * tt / 0.5 + 200 * np.sin(2 * np.pi * 31 * tt)) / SR) * env(n, 0.005, 0.07) * 0.3
    write("spider_hit", wet(hiss + sq, IR_ROOM, 0.15, 0.5), 0.45)

    # howl: one long rising note that holds, wavers, and falls. Not quite a wolf: a second voice
    # joins a fifth above for the hold, and nothing with one throat does that.
    for i, (f_lo, f_hi, dur) in enumerate(((240, 430, 4.6), (200, 372, 5.6))):
        n = int(dur * SR)
        tt = np.arange(n) / SR
        u = tt / dur
        f = np.interp(u, [0, 0.16, 0.26, 0.74, 0.90, 1.0], [f_lo, f_hi * 0.93, f_hi, f_hi * 0.985, f_hi * 0.80, f_lo * 0.9])
        f = f * (1 + 0.010 * np.sin(2 * np.pi * 5.3 * tt) * np.clip((u - 0.3) * 3, 0, 1)) * (1 + 0.004 * lp(r.standard_normal(n), 6, 1) * 40)
        ph = 2 * np.pi * np.cumsum(f) / SR
        voice = sum(np.sin(ph * k + 0.3 * k) / k ** 1.5 for k in range(1, 12))
        second = sum(np.sin(ph * 1.498 * k) / k ** 1.8 for k in range(1, 7)) * np.interp(u, [0, 0.34, 0.45, 0.78, 0.86, 1], [0, 0, 0.5, 0.5, 0, 0])
        a = np.interp(u, [0, 0.07, 0.25, 0.75, 1.0], [0, 0.45, 1.0, 0.85, 0.0])
        breath = bp(r.standard_normal(n), 500, 2600) * 0.05 * a
        x = (voice + second) * a
        x = bp(x, 260, 1500) * 1.0 + bp(x, 700, 1250) * 1.3 + breath     # an open throat
        x = lp(x, 1600)
        write(f"howl_{i + 1}", wet(x, IR_FAR, 0.72, 5.0), 0.8)


def babble(seed, dur, f0, speed):
    """One voice saying nothing in particular: a pitched buzz pushed through moving vowel formants."""
    r = np.random.default_rng(seed)
    n = int(dur * SR)
    tt = np.arange(n) / SR
    f = np.zeros(n)
    amp = np.zeros(n)
    vow = np.zeros((n, 2))
    vowels = [(700, 1150), (420, 1900), (320, 870), (540, 1650), (300, 2100), (620, 1000)]
    at = r.uniform(0.0, 0.3)
    while at < dur - 0.4:
        words = int(r.integers(3, 9))            # a phrase
        pitch = f0 * r.uniform(0.92, 1.12)
        for w in range(words):
            syl = r.uniform(0.11, 0.24) / speed
            i0, i1 = int(at * SR), min(n, int((at + syl) * SR))
            if i1 <= i0:
                break
            k = np.linspace(0, 1, i1 - i0)
            f[i0:i1] = pitch * (1 - 0.10 * w / words) * (1 + 0.05 * np.sin(np.pi * k) * r.uniform(-1, 1.5))
            amp[i0:i1] = np.sin(np.pi * k) ** 0.6 * r.uniform(0.5, 1.0)
            vow[i0:i1] = vowels[int(r.integers(len(vowels)))]
            at += syl + r.uniform(0.0, 0.05)
        at += r.uniform(0.35, 1.3)               # a pause; the other one answers
    f = np.where(f > 0, f, f0)
    ph = 2 * np.pi * np.cumsum(f) / SR
    buzz = sum(np.sin(ph * k) / k for k in range(1, 30))
    amp = lp(amp, 30, 1)
    vow = np.stack([lp(vow[:, 0], 14, 1), lp(vow[:, 1], 14, 1)], 1)
    out = np.zeros(n)
    # time-varying formants, done in short overlapping blocks
    hop = 1024
    win = np.hanning(hop * 2)
    for s0 in range(0, n - hop * 2, hop):
        seg = buzz[s0:s0 + hop * 2] * win
        f1, f2 = vow[s0 + hop]
        if f1 < 100:
            continue
        y = bp(seg, f1 * 0.8, f1 * 1.25) * 1.0 + bp(seg, f2 * 0.88, f2 * 1.14) * 0.5
        out[s0:s0 + hop * 2] += y * win
    return out * amp


def make_voices():
    # two or three people talking in the next room. Through concrete only the vowels and the
    # rhythm survive: you can tell it is speech, and that it is about something, and nothing else.
    specs = [
        (81, 9.0, ((105, 1.0), (128, 1.1))),
        (82, 11.0, ((96, 0.9), (150, 1.15), (118, 1.0))),
        (83, 7.5, ((88, 0.85), (112, 1.0))),
    ]
    for i, (seed, dur, people) in enumerate(specs):
        x = np.zeros(int(dur * SR))
        for j, (f0, speed) in enumerate(people):
            x += babble(seed * 10 + j, dur, f0, speed) * (1.0 - 0.15 * j)
        x = lp(x, 520, 3) + lp(x, 1400, 1) * 0.12
        fade = int(0.4 * SR)
        x[:fade] *= np.linspace(0, 1, fade)
        if i != 2:
            x[-fade:] *= np.linspace(1, 0, fade)   # the third one stops dead, mid-word
        write(f"voices_{i + 1}", wet(x, IR_ROOM, 0.45, 1.5), 0.7)


# ---------------------------------------------------------------- turrets, being hit, heavy things landing
def make_combat():
    r = np.random.default_rng(97)
    # the turret's gun: drier, higher and more mechanical than the pistol
    for i in range(2):
        n = int(0.7 * SR)
        tt = np.arange(n) / SR
        crack = bp(r.standard_normal(n), 900, 7500) * env(n, 0.0002, 0.008) * 1.4
        body = bp(r.standard_normal(n), 250, 1800) * env(n, 0.0004, 0.030) * 1.6
        ring = modes([1240 + 60 * i, 2110, 3370], [0.05, 0.035, 0.02], [0.30, 0.2, 0.12], 0.7)
        bolt = np.zeros(n)
        place(bolt, bp(r.standard_normal(1200), 1800, 7000) * env(1200, 0.0003, 0.005) * 0.3, 0.05)
        x = lp(np.tanh((crack + body + ring + bolt) * 2.2), 8000, 1)
        write(f"turret_shot_{i + 1}", wet(x, IR_HALL, 0.26, 2.6), 0.9)

    # it has seen you: two rising electronic chirps and the motor snapping round
    n = int(0.55 * SR)
    tt = np.arange(n) / SR
    x = np.zeros(n)
    for at, f0, f1 in ((0.0, 1350, 1750), (0.16, 1750, 2500)):
        m = int(0.11 * SR)
        k = np.arange(m) / SR
        f = np.linspace(f0, f1, m)
        ph = 2 * np.pi * np.cumsum(f) / SR
        chirp = np.tanh(np.sin(ph) * 3) * np.minimum(k / 0.004, 1) * np.minimum((m / SR - k) / 0.012, 1)
        place(x, chirp * 0.6, at)
    m = int(0.22 * SR)
    k = np.arange(m) / SR
    whir = np.sin(2 * np.pi * np.cumsum(np.linspace(140, 420, m)) / SR) * 0.5 + bp(r.standard_normal(m), 600, 3000) * 0.25
    place(x, whir * np.minimum(k / 0.02, 1) * np.exp(-k / 0.09) * 0.7, 0.30)
    write("turret_alert", wet(lp(x, 6000), IR_ROOM, 0.18, 0.8), 0.7)

    # the motor, sweeping: a loop with a whole number of cycles of everything in it
    dur = 2.0
    tt = t(dur)
    x = np.zeros_like(tt)
    for h, a in ((1, 1.0), (2, 0.5), (3, 0.35), (5, 0.2), (8, 0.1)):
        x += a * np.sin(2 * np.pi * 96 * h * tt + r.uniform(0, 6.28))
    x *= 0.75 + 0.25 * np.sin(2 * np.pi * 1.0 * tt)
    grit = bp(np.tile(r.standard_normal(int(0.25 * SR)), 8), 900, 3600) * (0.5 + 0.5 * np.sin(2 * np.pi * 8 * tt))
    write("servo_loop", lp(x * 0.5 + grit * 0.22, 3500), 0.5)

    # shot dead: an electrical pop, a whine running down, something heavy letting go
    n = int(1.5 * SR)
    tt = np.arange(n) / SR
    zap = bp(r.standard_normal(n), 700, 8000) * np.sign(np.sin(2 * np.pi * 100 * tt)) * env(n, 0.0005, 0.10) * 1.2
    whine = np.sin(2 * np.pi * np.cumsum(900 * np.exp(-tt / 0.28) + 40) / SR) * np.exp(-tt / 0.40) * 0.4
    clunk = np.zeros(n)
    place(clunk, modes([170, 410, 780, 1320], [0.12, 0.07, 0.04, 0.03], [1, 0.6, 0.4, 0.25], 0.5) + bp(r.standard_normal(int(0.5 * SR)), 200, 2500) * env(int(0.5 * SR), 0.001, 0.03), 0.42)
    write("turret_die", wet(np.tanh(zap + whine + clunk * 0.9), IR_HALL, 0.28, 2.8), 0.9)

    # being hit: a dull blow to the body, no voice
    for i in range(2):
        n = int(0.4 * SR)
        tt = np.arange(n) / SR
        thump = np.sin(2 * np.pi * (78 + 8 * i + 60 * np.exp(-tt / 0.02)) * tt) * np.exp(-tt / 0.07)
        slap = lp(bp(r.standard_normal(n), 300, 2200) * env(n, 0.0006, 0.016), 2500) * 0.9
        cloth = bp(r.standard_normal(n), 1500, 5000) * env(n, 0.004, 0.04) * 0.12
        write(f"hurt_{i + 1}", lp(np.tanh((thump * 1.2 + slap + cloth) * 1.6), 4500), 0.85)

    # a lump of concrete hitting concrete
    for i in range(2):
        n = int(0.6 * SR)
        knock = modes([132 + 20 * i, 305, 540, 910 + 70 * i, 1480], [0.06, 0.035, 0.022, 0.014, 0.009], [1, 0.8, 0.55, 0.4, 0.25], 0.6)
        grit = bp(r.standard_normal(n), 500, 5200) * env(n, 0.0005, 0.02) * 0.9
        scatter = np.zeros(n)
        for k in range(5):
            place(scatter, bp(r.standard_normal(700), 1800, 7000) * env(700, 0.0003, 0.004) * r.uniform(0.08, 0.2), r.uniform(0.05, 0.3))
        write(f"thud_{i + 1}", wet(np.tanh((knock + grit + scatter) * 1.5), IR_HALL, 0.20, 1.8), 0.9)


# ---------------------------------------------------------------- the lasers and the breaker box
def make_power():
    r = np.random.default_rng(113)
    # the beams: mains hum underneath, a thin whine on top. A loop: whole cycles of everything.
    dur = 2.0
    tt = t(dur)
    x = np.zeros_like(tt)
    for h, a in ((1, 1.0), (2, 0.7), (3, 0.5), (5, 0.3), (7, 0.2), (9, 0.12)):
        x += a * np.sin(2 * np.pi * 100 * h * tt + r.uniform(0, 6.28))
    whine = np.sin(2 * np.pi * 3150 * tt) * 0.10 + np.sin(2 * np.pi * 4725 * tt) * 0.05
    crackle = bp(np.tile(r.standard_normal(int(0.5 * SR)), 4), 2500, 9000) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 100 * tt))) * 0.05
    write("laser_loop", lp(x * 0.35, 1500) + whine * (0.8 + 0.2 * np.sin(2 * np.pi * 3 * tt)) + crackle, 0.5)

    # touching one
    for i in range(2):
        n = int(0.45 * SR)
        tt = np.arange(n) / SR
        arc = bp(r.standard_normal(n), 900, 9000) * np.sign(np.sin(2 * np.pi * (100 + 20 * i) * tt)) * env(n, 0.0005, 0.09)
        snap = bp(r.standard_normal(n), 2000, 10000) * env(n, 0.0002, 0.006) * 1.5
        sizzle = bp(r.standard_normal(n), 4000, 11000) * env(n, 0.03, 0.12) * 0.25
        write(f"zap_{i + 1}", wet(np.tanh((arc + snap + sizzle) * 1.8), IR_ROOM, 0.15, 0.6), 0.85)

    # a big breaker thrown: the spring, the contacts, the cabinet ringing
    n = int(0.6 * SR)
    x = np.zeros(n)
    place(x, bp(r.standard_normal(2500), 700, 5500) * env(2500, 0.0003, 0.007) * 0.6, 0.0)
    place(x, bp(r.standard_normal(4000), 250, 4500) * env(4000, 0.0003, 0.014) * 1.2, 0.035)
    place(x, modes([212, 468, 905, 1710, 2630], [0.12, 0.09, 0.06, 0.035, 0.02], [0.9, 0.7, 0.45, 0.3, 0.2], 0.5), 0.036)
    place(x, np.sin(2 * np.pi * 95 * t(0.2)) * np.exp(-t(0.2) / 0.03) * 0.7, 0.035)
    write("breaker", wet(np.tanh(x * 1.6), IR_ROOM, 0.22, 0.9), 0.9)

    # something large losing its power
    n = int(2.4 * SR)
    tt = np.arange(n) / SR
    f = 30 + 95 * np.exp(-tt / 0.55)
    ph = 2 * np.pi * np.cumsum(f) / SR
    hum = (np.sin(ph) + 0.5 * np.sin(2 * ph) + 0.3 * np.sin(3 * ph)) * np.exp(-tt / 0.9)
    wind = bp(r.standard_normal(n), 200, 1600) * np.exp(-tt / 0.5) * 0.25
    x = hum * 0.7 + wind
    for at in (0.02, 0.31, 0.72):
        place(x, bp(r.standard_normal(900), 1500, 6000) * env(900, 0.0003, 0.004) * 0.5, at)
    write("powerdown", wet(lp(np.tanh(x), 3000), IR_HALL, 0.35, 3.0), 0.8)


def make_water():
    r = np.random.default_rng(131)
    # a handwheel that has not been turned in years: stick, slip, squeal, and the stop at the end
    n = int(1.5 * SR)
    tt = np.arange(n) / SR
    rate = 19 + 9 * np.sin(2 * np.pi * 0.9 * tt)
    saw = (np.cumsum(rate) / SR) % 1.0
    f = 880 + 420 * np.sin(2 * np.pi * 1.3 * tt + 1.0) + 160 * saw
    ph = 2 * np.pi * np.cumsum(f) / SR
    squeal = np.tanh(np.sin(ph) * 2.5) * (0.35 + 0.65 * saw) * 0.5
    grit = bp(r.standard_normal(n), 1500, 6000) * (saw < 0.15) * 0.8 + bp(r.standard_normal(n), 300, 1500) * 0.15
    shape = np.minimum(tt / 0.05, 1) * np.minimum((1.25 - tt) / 0.08, 1).clip(0, 1)
    x = (bp(squeal, 500, 5000) + grit) * shape
    place(x, modes([180, 410, 930, 1650], [0.10, 0.07, 0.04, 0.02], [1.0, 0.7, 0.4, 0.25], 0.25) * 1.4, 1.24)
    write("valve_turn", wet(np.tanh(x * 1.4), IR_ROOM, 0.2, 0.8), 0.8)

    # water hammer: the pipe knocks, three times, further away each time
    n = int(1.6 * SR)
    x = np.zeros(n)
    for at, a in ((0.0, 1.0), (0.34, 0.6), (0.61, 0.33)):
        place(x, (modes([96, 232, 517, 1130, 1890], [0.20, 0.13, 0.07, 0.04, 0.02], [1.0, 0.8, 0.5, 0.3, 0.15], 0.6)
                  + np.pad(bp(r.standard_normal(2000), 200, 3000) * env(2000, 0.0004, 0.01), (0, int(0.6 * SR) - 2000))) * a, at)
    write("pipe_knock", wet(np.tanh(x * 1.5), IR_HALL, 0.35, 2.5), 0.85)

    # a great deal of water going down a pipe: a loop
    dur = 4.0
    n = int(dur * SR)
    tt = np.arange(n) / SR
    rush = shaped_noise(n, lambda f: np.exp(-((np.log(f / 900)) ** 2) / 2.2), 41)
    low = shaped_noise(n, lambda f: 1 / (1 + (f / 110) ** 2) * (f > 25), 42) * 0.9
    gurgle = shaped_noise(n, lambda f: np.exp(-((np.log(f / 330)) ** 2) / 0.25), 43)
    mod = 0.55 + 0.45 * np.sin(2 * np.pi * 7 / dur * tt) * np.sin(2 * np.pi * 23 / dur * tt + 0.7)
    x = rush * 0.6 * (0.85 + 0.15 * np.sin(2 * np.pi * 3 / dur * tt)) + low + gurgle * mod * 0.7
    write("drain_loop", circular_wet(x, IR_ROOM, 0.3), 0.7)

    # the last of it going: the sump sucks air
    n = int(2.6 * SR)
    tt = np.arange(n) / SR
    x = bp(r.standard_normal(n), 250, 2500) * np.exp(-tt / 0.9) * 0.4
    at = 0.0
    while at < 2.2:
        m = int(r.uniform(0.05, 0.11) * SR)
        k = np.arange(m) / SR
        f0 = r.uniform(180, 420)
        blip = np.sin(2 * np.pi * (f0 * k + f0 * 1.6 * k * k / (m / SR))) * np.sin(np.pi * k / (m / SR)) ** 2
        place(x, blip * r.uniform(0.4, 1.0) * np.exp(-at / 1.6), at)
        at += r.uniform(0.05, 0.22)
    place(x, lp(r.standard_normal(int(0.9 * SR)), 500) * env(int(0.9 * SR), 0.25, 0.25) * 1.5, 1.5)
    write("drain_end", wet(np.tanh(x * 1.3), IR_HALL, 0.4, 3.0), 0.8)

    # the tripod's guns: the ceiling guns' bigger brother
    for i in range(2):
        n = int(0.9 * SR)
        tt = np.arange(n) / SR
        crack = bp(r.standard_normal(n), 500, 6000) * env(n, 0.0002, 0.011) * 1.4
        body = bp(r.standard_normal(n), 70, 900) * env(n, 0.0005, 0.07) * 2.2
        sub = np.sin(2 * np.pi * (52 + 4 * i) * tt + 0.4) * np.exp(-tt / 0.10) * 1.6
        ring = modes([640 + 40 * i, 1180, 2050], [0.08, 0.05, 0.03], [0.30, 0.2, 0.12], 0.9)
        bolt = np.zeros(n)
        place(bolt, bp(r.standard_normal(1600), 1200, 5000) * env(1600, 0.0003, 0.007) * 0.4, 0.06)
        x = lp(np.tanh((crack + body + sub + ring + bolt) * 2.4), 7000, 1)
        write(f"cannon_{i + 1}", wet(x, IR_HALL, 0.32, 3.2), 0.95)

    # a bomb in a concrete corridor: the crack, the body of it, and the building taking a while to stop
    n = int(1.6 * SR)
    tt = np.arange(n) / SR
    crack = bp(r.standard_normal(n), 400, 9000) * env(n, 0.0002, 0.014) * 2.0
    body = lp(r.standard_normal(n), 420) * env(n, 0.001, 0.22) * 3.0
    sub = np.sin(2 * np.pi * np.cumsum(34 + 60 * np.exp(-tt / 0.05)) / SR) * np.exp(-tt / 0.28) * 2.2
    x = crack + body + sub
    for at in np.linspace(0.12, 1.1, 14):   # what was on the ceiling
        place(x, bp(r.standard_normal(900), 900, 6000) * env(900, 0.0004, 0.006) * r.uniform(0.05, 0.25), at + r.uniform(0, 0.06))
    write("explosion", wet(np.tanh(x * 1.6), IR_HALL, 0.42, 3.6), 0.97)

    # the keypad: a key, a refusal, and the bolts of a heavy door going back
    n = int(0.12 * SR)
    tt = np.arange(n) / SR
    key = (np.sin(2 * np.pi * 1480 * tt) + 0.5 * np.sin(2 * np.pi * 2960 * tt)) * np.minimum(tt / 0.002, 1) * np.exp(-tt / 0.03)
    click = bp(r.standard_normal(n), 1500, 7000) * env(n, 0.0003, 0.004) * 0.6
    write("key_beep", key * 0.6 + click, 0.5)
    n = int(0.7 * SR)
    tt = np.arange(n) / SR
    buzz = np.sign(np.sin(2 * np.pi * 138 * tt)) * (0.6 + 0.4 * np.sin(2 * np.pi * 276 * tt)) * np.minimum(tt / 0.005, 1) * (tt < 0.5) * np.minimum((0.5 - tt).clip(0) / 0.02, 1)
    write("key_wrong", wet(lp(buzz, 2500), IR_ROOM, 0.15, 0.6), 0.6)
    n = int(2.2 * SR)
    x = np.zeros(n)
    for at, f in ((0.0, 1480), (0.14, 1860), (0.28, 2220)):
        m = int(0.1 * SR)
        k = np.arange(m) / SR
        place(x, np.sin(2 * np.pi * f * k) * np.minimum(k / 0.003, 1) * np.exp(-k / 0.04) * 0.4, at)
    for at, a in ((0.55, 1.0), (0.80, 0.9), (1.05, 1.0)):
        place(x, (modes([88, 210, 470, 990, 1730], [0.16, 0.10, 0.06, 0.03, 0.02], [1.0, 0.8, 0.5, 0.3, 0.2], 0.5)
                  + np.pad(bp(r.standard_normal(3000), 200, 4000) * env(3000, 0.0004, 0.012), (0, int(0.5 * SR) - 3000))) * a, at)
    m = int(0.8 * SR)
    k = np.arange(m) / SR
    place(x, bp(r.standard_normal(m), 150, 900) * np.sin(np.pi * k / 0.8) ** 2 * 0.35, 1.2)   # air moving through, from below
    write("key_open", wet(np.tanh(x * 1.4), IR_HALL, 0.3, 2.8), 0.9)


def make_deep():
    r = np.random.default_rng(171)
    # a hall on fire: the roar under it, and things in it giving way one at a time
    dur = 4.0
    n = int(dur * SR)
    tt = np.arange(n) / SR
    roar = shaped_noise(n, lambda f: 1 / (1 + (f / 180) ** 2) * (f > 30), 51) * 1.1
    flutter = shaped_noise(n, lambda f: np.exp(-((np.log(f / 600)) ** 2) / 1.2), 52) * (0.6 + 0.4 * np.sin(2 * np.pi * 9 / dur * tt) * np.sin(2 * np.pi * 31 / dur * tt + 1.1))
    x = roar + flutter * 0.45
    for _ in range(150):
        m = int(r.uniform(0.002, 0.012) * SR)
        c = bp(r.standard_normal(m + 400), 900, 8000)[200:200 + m] * np.exp(-np.arange(m) / (m / 4))
        at = r.uniform(0, dur - 0.05)
        place(x, c * r.uniform(0.3, 1.6) * (r.random() ** 2 * 2 + 0.3), at)
    write("fire_loop", circular_wet(np.tanh(x * 0.9), IR_ROOM, 0.25), 0.75)

    # the sprinklers: a hiss from the heads and the rain of it on the floor
    dur = 3.0
    n = int(dur * SR)
    tt = np.arange(n) / SR
    hiss = shaped_noise(n, lambda f: np.exp(-((np.log(f / 5200)) ** 2) / 0.9), 53)
    rain = shaped_noise(n, lambda f: np.exp(-((np.log(f / 1700)) ** 2) / 1.6), 54) * (0.8 + 0.2 * np.sin(2 * np.pi * 5 / dur * tt))
    write("spray_loop", circular_wet(hiss * 0.5 + rain * 0.8, IR_ROOM, 0.3), 0.6)

    # water on something very hot
    n = int(2.2 * SR)
    tt = np.arange(n) / SR
    x = bp(r.standard_normal(n), 1800, 9500) * np.minimum(tt / 0.04, 1) * np.exp(-tt / 0.7) + bp(r.standard_normal(n), 300, 1500) * np.exp(-tt / 0.25) * 0.4
    write("steam", wet(x, IR_HALL, 0.3, 2.4), 0.8)

    # the rifle: a harder crack than the pistol, more behind it, and the spring in the stock
    for i in range(2):
        n = int(0.9 * SR)
        tt = np.arange(n) / SR
        crack = bp(r.standard_normal(n), 700, 9500) * env(n, 0.00015, 0.009) * 1.9
        body = bp(r.standard_normal(n), 120, 1300) * env(n, 0.0004, 0.055) * 2.6
        boom = np.sin(2 * np.pi * (54 + 3 * i + 90 * np.exp(-tt / 0.010)) * tt) * np.exp(-tt / 0.09) * 0.5
        spring = modes([410 + 25 * i, 880, 1330], [0.14, 0.09, 0.05], [0.10, 0.07, 0.04], 0.9)
        bolt = np.zeros(n)
        place(bolt, bp(r.standard_normal(1500), 1800, 7000) * env(1500, 0.0003, 0.005) * 0.3, 0.038)
        place(bolt, bp(r.standard_normal(1500), 1300, 5500) * env(1500, 0.0003, 0.006) * 0.3, 0.070)
        x = lp(np.tanh((crack + body + boom + spring + bolt) * 2.3), 8500, 1)
        write(f"rifle_{i + 1}", wet(x, IR_HALL, 0.34, 3.6), 0.97)


def make_odd():
    """Level -15: somebody being hit, hard, on the other side of a door."""
    r = np.random.default_rng(191)
    for i in range(3):
        n = int(0.5 * SR)
        tt = np.arange(n) / SR
        thud = np.sin(2 * np.pi * (62 + 8 * i + 70 * np.exp(-tt / 0.018)) * tt) * np.exp(-tt / 0.075) * 1.3
        slap = bp(r.standard_normal(n), 300, 2600 - 300 * i) * env(n, 0.0005, 0.016) * 1.3
        cloth = bp(r.standard_normal(n), 140, 700) * env(n, 0.002, 0.05) * 0.5
        x = np.tanh((thud + slap + cloth) * 1.8)
        write(f"punch_{i + 1}", wet(x, IR_ROOM, 0.25, 1.2), 0.92)


# ---------------------------------------------------------------- title music
def write_stereo(name, left, right, peak=0.9):
    x = np.stack([left, right], axis=1).astype(np.float64)
    x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def hz(note):
    """'D4', 'Eb5', 'C#3' -> frequency."""
    names = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
    semi = names[note[0]] + note.count("#") - note.count("b")
    octave = int(note[-1])
    return 440.0 * 2 ** ((semi - 9) / 12 + octave - 4)


def old_piano(f, dur, r, hard=1.0):
    """An upright nobody has tuned in decades: stiff strings, two per note, not agreeing."""
    tt = t(dur)
    out = np.zeros_like(tt)
    B = 0.0004 * (f / 220) ** 0.8
    for cents, amp in ((-r.uniform(3, 9), 1.0), (r.uniform(2, 8), 0.8)):
        fs = f * 2 ** (cents / 1200)
        for k in range(1, 15):
            fk = k * fs * np.sqrt(1 + B * k * k)
            if fk > 9000:
                break
            a = amp / k ** (1.9 - 0.5 * hard) * (0.35 if k == 7 else 1.0)
            decay = (3.4 if f < 200 else 2.4) / (1 + 0.32 * (k - 1)) * (260 / max(f, 130)) ** 0.35
            out += a * np.sin(2 * np.pi * fk * tt + r.uniform(0, 6.28)) * (0.75 * np.exp(-tt / decay) + 0.25 * np.exp(-tt / (decay * 3.5)))
    out *= np.minimum(tt / 0.004, 1.0)
    knock = bp(r.standard_normal(len(tt)), 200, 2400) * np.exp(-tt / 0.012) * 0.25 * hard
    out = out / np.abs(out).max() + knock
    fade = int(0.3 * SR)
    out[-fade:] *= np.linspace(1, 0, fade)
    return out


def bowed(f, dur, r, voices=5, spread=9.0, cutoff=1100.0, attack=3.0, release=4.0):
    """A handful of players holding one note, none quite together."""
    tt = t(dur)
    out = np.zeros_like(tt)
    for _ in range(voices):
        fv = f * 2 ** (r.uniform(-spread, spread) / 1200)
        vib = 1 + 0.0035 * np.sin(2 * np.pi * r.uniform(4.3, 5.6) * tt + r.uniform(0, 6.28)) * np.minimum(tt / 2.5, 1)
        drift = 1 + 0.002 * np.sin(2 * np.pi * r.uniform(0.05, 0.17) * tt + r.uniform(0, 6.28))
        ph = 2 * np.pi * np.cumsum(fv * vib * drift) / SR + r.uniform(0, 6.28)
        v = np.zeros_like(tt)
        for k in range(1, int(min(24, 5000 / f)) + 1):
            v += np.sin(k * ph) / k
        out += v * (0.8 + 0.2 * np.sin(2 * np.pi * r.uniform(0.2, 0.6) * tt + r.uniform(0, 6.28)))
    out = lp(out, cutoff, 2)
    e = np.minimum(tt / attack, 1.0) ** 1.5 * np.minimum((dur - tt) / release, 1.0) ** 1.5
    return out / np.abs(out).max() * e


def far_voice(notes, r):
    """Somebody a long way off singing one vowel. notes: (start, glide seconds, frequency)."""
    dur = notes[-1][0] + 7.0
    tt = t(dur)
    f = np.full_like(tt, notes[0][2])
    for at, glide, target in notes[1:]:
        prev = f[int(at * SR) - 1]
        k = np.clip((tt - at) / glide, 0, 1)
        k = k * k * (3 - 2 * k)
        f = np.where(tt >= at, prev + (target - prev) * k, f)
    vib = 1 + 0.008 * np.sin(2 * np.pi * 5.1 * tt + 0.6 * np.sin(2 * np.pi * 0.31 * tt)) * np.minimum(tt / 1.5, 1)
    ph = 2 * np.pi * np.cumsum(f * vib) / SR
    src = sum(np.sin(k * ph) / k ** 1.2 for k in range(1, 9))
    src += lp(r.standard_normal(len(tt)), 3000) * 0.12       # breath
    v = bp(src, 300, 520) * 1.0 + bp(src, 800, 1150) * 0.45 + bp(src, 2500, 3100) * 0.06
    e = np.minimum(tt / 3.0, 1.0) * np.minimum((dur - tt) / 6.0, 1.0) ** 2
    e *= 0.75 + 0.25 * np.sin(2 * np.pi * 0.11 * tt)
    return v / np.abs(v).max() * e


def struck_iron(f, dur, r):
    ratios = (1.0, 2.76, 5.40, 8.93, 11.34, 13.1)
    return modes([f * q * r.uniform(0.995, 1.005) for q in ratios],
                 [dur * 0.5 / (1 + 0.6 * i) for i in range(len(ratios))],
                 [1.0, 0.55, 0.3, 0.16, 0.1, 0.06], dur) * np.minimum(t(dur) / 0.003, 1)


def tape(x, r, depth=0.0016):
    """Slow wow, as if the only copy of this had been left somewhere damp."""
    n = len(x)
    tt = np.arange(n) / SR
    wob = depth * (np.sin(2 * np.pi * 0.43 * tt + r.uniform(0, 6)) + 0.5 * np.sin(2 * np.pi * 1.9 * tt + r.uniform(0, 6)))
    pos = np.arange(n) + np.cumsum(wob)
    return np.interp(pos, np.arange(n), x, right=0.0)


def make_intro():
    """Title music: about a minute and a half, D minor that keeps leaning the wrong way."""
    r = np.random.default_rng(1517)
    dur = 92.0
    n = int(dur * SR)
    tt = np.arange(n) / SR
    L = np.zeros(n)
    R = np.zeros(n)

    def put(x, at, gain, pan=0.0):
        place(L, x * gain * np.sqrt(0.5 * (1 - pan)), at)
        place(R, x * gain * np.sqrt(0.5 * (1 + pan)), at)

    # --- the floor: a low D that beats against itself, and the air of a big empty place
    drone = np.zeros(n)
    for f, a in ((36.71, 1.0), (36.95, 0.8), (73.42, 0.45), (73.90, 0.35), (110.3, 0.12)):
        drone += a * np.sin(2 * np.pi * f * tt + r.uniform(0, 6.28))
    drone *= 0.55 + 0.45 * np.sin(2 * np.pi * tt / 23.0 - 1.2) ** 2
    air = shaped_noise(n, lambda f: np.exp(-((np.log(f / 300)) ** 2) / 1.4), 77)
    air *= 0.5 + 0.5 * np.sin(2 * np.pi * tt / 31.0) ** 2
    whole = np.minimum(tt / 7.0, 1.0) ** 2 * np.minimum((dur - tt) / 12.0, 1.0) ** 2
    put(drone * whole, 0, 0.11)
    put(air * whole, 0, 0.035, -0.3)
    put(np.roll(air, n // 3) * whole, 0, 0.035, 0.3)

    # --- strings: each chord is the last one with a note pushed a semitone off
    strings_l = np.zeros(n)
    strings_r = np.zeros(n)
    chords = (
        (10.0, 15.0, ("D3", "A3", "F4", "A4")),             # D minor, plainly
        (22.0, 13.0, ("D3", "Bb3", "Eb4", "G4")),           # E flat over the D: the floor tilts
        (33.0, 15.0, ("D3", "A3", "C#4", "F4", "E5")),      # minor with a major seventh
        (46.0, 12.5, ("D3", "Ab3", "D4", "F4", "B4")),      # the tritone
        (54.0, 5.2, ("D3", "Eb3", "A3", "Bb3", "F#4", "C#5", "G5")),   # everything at once, swelling
        (62.0, 22.0, ("D3", "A3", "D4", "F4")),             # and back, with nothing resolved
    )
    for ci, (at, length, notes) in enumerate(chords):
        swell = ci == 4
        for ni, nm in enumerate(notes):
            v = bowed(hz(nm), length, r, cutoff=2600.0 if swell else 900.0 + 500.0 * (ci % 2),
                      attack=4.6 if swell else 4.0, release=0.5 if swell else 5.0)
            pan = (ni / (len(notes) - 1) - 0.5) * 1.3
            g = (2.2 if swell else 0.6) / len(notes) ** 0.5
            place(strings_l, v * g * np.sqrt(0.5 * (1 - pan)), at)
            place(strings_r, v * g * np.sqrt(0.5 * (1 + pan)), at)
    # one very high note that slides, slowly, the wrong way
    hi = t(20.0)
    fh = hz("A6") * 2 ** (-0.9 * (hi / 20.0) ** 2 / 12)
    ph = 2 * np.pi * np.cumsum(fh * (1 + 0.004 * np.sin(2 * np.pi * 5.6 * hi))) / SR
    glass = (np.sin(ph) + 0.3 * np.sin(2 * ph)) * np.sin(np.pi * hi / 20.0) ** 2
    place(strings_l, glass * 0.035, 36.0)
    place(strings_r, np.roll(glass, 700) * 0.035, 36.0)

    # --- the piano: a four-note figure that will not finish properly
    piano = np.zeros(n)
    tune = (
        (7.0, "A4", 0.7), (9.3, "D5", 0.8), (11.6, "F5", 0.85), (13.9, "E5", 1.0),
        (19.0, "A4", 0.7), (21.3, "D5", 0.8), (23.6, "F5", 0.85), (25.9, "Eb5", 1.0),
        (26.0, "D2", 0.9),
        (33.0, "F5", 0.8), (35.3, "E5", 0.75), (37.6, "D5", 0.75), (39.9, "C#5", 1.0),
        (40.0, "D2", 0.8), (40.05, "A2", 0.5),
        (45.0, "Bb4", 0.7), (47.3, "A4", 0.7), (49.6, "Ab4", 1.0),
        # after the hit: the same figure from the top of the keyboard, slower, like a music box running down
        (64.0, "A5", 0.55), (67.2, "D6", 0.6), (70.6, "F6", 0.6), (74.4, "E6", 0.7),
        (79.0, "D2", 1.0), (79.04, "D1", 0.8),
    )
    for at, nm, vel in tune:
        place(piano, old_piano(hz(nm), 9.0, r, hard=vel) * vel, at + r.uniform(-0.03, 0.03))
    piano = tape(piano, r)
    # each held note is answered by itself, backwards, arriving just before the next phrase
    ghost = np.zeros(n)
    for at, nm in ((17.2, "E5"), (31.2, "Eb5"), (43.4, "C#5")):
        g = old_piano(hz(nm), 3.2, r, hard=0.4)[::-1] * np.linspace(0, 1, int(3.2 * SR)) ** 2
        place(ghost, g, at - 1.6)

    # --- a voice, far away, on the fifth, sagging to the tritone
    voice = far_voice(((0.0, 0, hz("A5")), (6.5, 1.8, hz("Bb5")), (11.0, 2.2, hz("A5")), (16.0, 5.0, hz("Ab5"))), r)

    # --- iron: something struck in another part of the building
    iron = np.zeros(n)
    for at, f, g in ((28.6, 98.0, 0.8), (52.0, 87.3, 0.6), (84.0, 73.4, 0.5)):
        place(iron, struck_iron(f, 9.0, r) * g, at)

    # --- the hit: the swell is cut off by a door, a long way down
    boom = t(5.0)
    hit = np.sin(2 * np.pi * (34 + 46 * np.exp(-boom / 0.05)) * boom) * np.exp(-boom / 0.9)
    hit += lp(r.standard_normal(len(boom)), 220) * np.exp(-boom / 0.25) * 0.8
    slam = lp(slam_dry(905), 1500, 1)

    ir_l = reverb_ir(6.5, 1900, 0.035)
    ir_r = reverb_ir(6.5, 1900, 0.041)

    def room(x, mix):
        a = fftconvolve(x, ir_l)[:n]
        b = fftconvolve(x, ir_r)[:n]
        k = np.abs(x).max() / (max(np.abs(a).max(), np.abs(b).max()) + 1e-9)
        return x * (1 - mix) + a * k * mix, x * (1 - mix) + b * k * mix

    for src, mix, gain, at in ((piano, 0.55, 0.50, 0), (ghost, 0.8, 0.16, 0), (iron, 0.85, 0.20, 0)):
        a, b = room(src, mix)
        L[:] += a * gain
        R[:] += b * gain
    vbuf = np.zeros(n)
    place(vbuf, voice, 34.0)
    a, b = room(vbuf, 0.9)
    L += a * 0.18
    R += b * 0.13
    a, b = room(strings_l, 0.45)
    L += a * 0.55
    R += b * 0.18
    a, b = room(strings_r, 0.45)
    L += a * 0.18
    R += b * 0.55
    hbuf = np.zeros(n)
    place(hbuf, hit, 59.2)
    place(hbuf, slam * 0.7, 59.2)
    a, b = room(hbuf, 0.6)
    L += a * 0.6
    R += b * 0.6
    # the last thing heard: a door closing, further off still
    dbuf = np.zeros(n)
    place(dbuf, lp(slam_dry(906), 700, 1), 86.5)
    a, b = room(dbuf, 0.92)
    L += a * 0.16
    R += b * 0.12

    fade = np.minimum((dur - tt) / 4.0, 1.0)
    L = np.tanh(hp(L, 22) * fade / np.abs(L).max() * 1.6)
    R = np.tanh(hp(R, 22) * fade / np.abs(R).max() * 1.6)
    write_stereo("intro_music", L, R, 0.85)


# ---------------------------------------------------------------- the two scores played in the game
def ir_of(r, rt60, brightness, pre):
    """A room of its own, so these come out the same whatever else was made first."""
    n = int(rt60 * 1.2 * SR)
    ir = lp(r.standard_normal(n) * np.exp(-6.9 * np.arange(n) / SR / rt60), brightness)
    out = np.zeros(n + int(pre * SR))
    out[int(pre * SR):] = ir
    return out / np.sqrt((out ** 2).sum())


def skin_drum(f, dur, r, drop=0.7, snap=0.35, body=0.18):
    """A big drum: the pitch falls as it is hit, with the slap of the stick on top."""
    tt = t(dur)
    ph = 2 * np.pi * np.cumsum(f * (1 + drop * np.exp(-tt / 0.03))) / SR
    x = np.sin(ph) * np.exp(-tt / body) + 0.4 * np.sin(1.59 * ph + 1) * np.exp(-tt / (body * 0.5))
    x += bp(r.standard_normal(len(tt)), 150, 1800) * np.exp(-tt / 0.02) * snap
    return x * np.minimum(tt / 0.001, 1)


def heartbeat(gap, r):
    """Lub, and `gap` seconds later, dub."""
    tt = t(0.25)

    def thump(f, d):
        return np.sin(2 * np.pi * np.cumsum(f * (1 + 0.9 * np.exp(-tt / 0.02))) / SR) * np.exp(-tt / d)
    out = np.zeros(int((gap + 0.3) * SR))
    place(out, thump(48, 0.075), 0)
    place(out, thump(60, 0.055) * 0.7, gap)
    return 0.6 * out + 0.4 * np.tanh(out * 4)       # overtones, so it is still a heart on small speakers


def tick(r, bright=6000.0, decay=0.012):
    n = int(0.08 * SR)
    return hp(r.standard_normal(n), bright) * env(n, 0.0005, decay)


def rim(r):
    n = int(0.16 * SR)
    tt = np.arange(n) / SR
    return bp(r.standard_normal(n), 900, 4200) * env(n, 0.0005, 0.03) + 0.6 * np.sin(2 * np.pi * 430 * tt) * np.exp(-tt / 0.02)


_saws = {}


def saw_note(f, dur, r, top=4200.0, voices=3, detune=7.0):
    key = (round(f, 2), round(dur, 3), top, voices)
    if key not in _saws:
        tt = t(dur)
        out = np.zeros_like(tt)
        for _ in range(voices):
            ph = 2 * np.pi * f * 2 ** (r.uniform(-detune, detune) / 1200) * tt + r.uniform(0, 6.28)
            for k in range(1, int(min(28, top / f)) + 1):
                out += np.sin(k * ph) / k
        _saws[key] = out / np.abs(out).max()
    return _saws[key]


def spiccato(f, r, dur=0.13):
    """A short hard bow stroke."""
    x = saw_note(f, dur, r)
    n = len(x)
    scrape = bp(r.standard_normal(n), 1200, 5200) * env(n, 0.001, 0.012) * 0.3
    return (x * env(n, 0.004, 0.045) + scrape) * np.minimum((n - np.arange(n)) / (0.01 * SR), 1)


def low_stab(freqs, dur, r):
    """Low brass, all at once and too loud."""
    x = sum(saw_note(f, dur, r, top=2200.0, voices=4, detune=11.0) for f in freqs)
    n = len(x)
    tt = np.arange(n) / SR
    x = 0.55 * lp(x, 700) + 0.45 * lp(x, 2400) * np.exp(-tt / 0.22)
    return np.tanh(x * 1.4) * np.minimum(tt / 0.012, 1) * np.exp(-tt / (dur * 0.45)) * np.minimum((dur - tt) / 0.05, 1)


def tremolo(notes, dur, r, rate=13.0, attack=2.0, release=0.4):
    tt = t(dur)
    x = sum(bowed(hz(nm), dur, r, voices=4, spread=14.0, cutoff=4200.0, attack=attack, release=release) for nm in notes)
    return x / len(notes) * (0.45 + 0.55 * np.abs(np.sin(np.pi * rate * tt + 0.6 * np.sin(2 * np.pi * 0.7 * tt))))


def big_hit(r, low=34.0):
    boom = t(4.0)
    x = np.sin(2 * np.pi * (low + 50 * np.exp(-boom / 0.05)) * boom) * np.exp(-boom / 0.7)
    x += lp(r.standard_normal(len(boom)), 260) * np.exp(-boom / 0.2) * 0.8
    x += bp(r.standard_normal(len(boom)), 400, 3000) * np.exp(-boom / 0.035) * 0.5
    return x


def make_battle():
    """The tripod: 32 bars at 152, drums and a heart going at the same speed. Loops without a seam."""
    r = np.random.default_rng(2203)
    beat = 60.0 / 152
    s16 = beat / 4
    bar = beat * 4
    bars = 32
    n = int(round(bars * bar * SR))
    drums = [np.zeros(n), np.zeros(n)]
    dry = [np.zeros(n), np.zeros(n)]
    strings = [np.zeros(n), np.zeros(n)]

    def put(bus, x, at, gain, pan=0.0):
        i = int(round(at * SR)) % n
        for ch, g in ((0, np.sqrt(0.5 * (1 - pan))), (1, np.sqrt(0.5 * (1 + pan)))):
            m = min(len(x), n - i)
            bus[ch][i:i + m] += x[:m] * gain * g
            if m < len(x):
                rest = x[m:m + n]
                bus[ch][:len(rest)] += rest * gain * g      # what runs past the end comes round to the beginning

    lows = [skin_drum(60 + 2 * i, 0.7, r) for i in range(3)]
    mids = [skin_drum(96 + 3 * i, 0.45, r, body=0.11) for i in range(3)]
    highs = [skin_drum(142 + 6 * i, 0.32, r, body=0.075, snap=0.5) for i in range(4)]
    ticks = [tick(r) for _ in range(6)]
    rims = [rim(r) for _ in range(3)]
    lub = heartbeat(beat * 0.34, r)
    roots = ("D", "D", "D", "D", "F", "F", "Eb", "Eb")
    figure = ("D4", "A4", "D4", "F4", "D4", "A4", "D4", "E4", "D4", "Bb4", "D4", "A4", "D4", "G4", "F4", "E4")
    tilted = {"A4": "Bb4", "E4": "Eb4"}

    for b in range(bars):
        part = b // 8                    # 0 bare, 1 strings come in, 2 the high notes, 3 everything
        at = b * bar
        root = roots[b % 8]
        # the heart, on every beat, the whole way through
        for q in range(4):
            put(dry, lub, at + q * beat, 0.50)
        # the big drums: three, three and two
        for step, vel in ((0, 1.0), (3, 0.7), (6, 0.75), (8, 0.95), (11, 0.7), (14, 0.8)):
            put(drums, lows[(b + step) % 3], at + step * s16 + r.uniform(-0.004, 0.004), vel * 0.62)
        if part >= 1 or b % 2 == 1:
            for step in (2, 5, 10, 13):
                put(drums, mids[(b + step) % 3], at + step * s16 + r.uniform(-0.004, 0.004), 0.42 if part < 2 else 0.6, -0.45)
        if part >= 2:
            for step in (7, 15):
                put(drums, mids[step % 3], at + step * s16, 0.5, -0.45)
        if b % 4 == 3:
            for i, step in enumerate((12, 13, 14, 15)):
                put(drums, highs[i], at + step * s16, 0.45 + 0.15 * i, 0.5)
        if b % 8 == 7:
            for i, step in enumerate((8, 9, 10, 11)):
                put(drums, highs[3 - i], at + step * s16, 0.4 + 0.1 * i, 0.5)
        # the hands: every eighth to begin with, then every sixteenth
        for step in range(16):
            if part == 0 and step % 2:
                continue
            put(dry, ticks[(b * 16 + step) % 6], at + step * s16, (0.50 if step % 4 == 2 else 0.30) * (1.0 + 0.2 * part), 0.35 if step % 2 else -0.35)
        if part >= 1:
            for step in (4, 12):
                put(drums, rims[(b + step) % 3], at + step * s16, 0.95, 0.2)
        # the bass, in eighths
        for e in range(8):
            x = saw_note(hz(root + "2"), 0.2, r, top=900.0, voices=2)
            x = lp(x, 900) * env(len(x), 0.004, 0.07) + 0.5 * np.sin(2 * np.pi * hz(root + "1") * t(0.2)) * env(len(x), 0.004, 0.09)
            put(dry, x, at + e * 2 * s16, 0.22 if e % 4 == 0 else 0.15)
        # the strings: sixteenths that do not let up
        if part >= 1:
            for step, nm in enumerate(figure):
                if root == "Eb":
                    nm = tilted.get(nm, nm)
                vel = 0.80 if step % 4 == 0 else 0.55
                put(strings, spiccato(hz(nm), r), at + step * s16, vel, -0.3)
                if part == 3:
                    put(strings, spiccato(hz(nm) * 2, r), at + step * s16, vel * 0.7, 0.4)
        # brass on the corners
        if (part >= 1 and b % 4 == 0) or (part == 3 and b % 2 == 0):
            fifth = "Ab2" if root == "Eb" else {"D": "A2", "F": "C3"}[root]
            put(strings, low_stab([hz(root + "2"), hz(fifth), hz(root + "3")], 1.3, r), at, 1.0)
        # iron
        if part >= 2 and b % 2 == 0:
            put(drums, struck_iron(410.0, 0.9, r), at, 0.45, -0.6)
        if part == 3:
            put(drums, struck_iron(547.0, 0.6, r), at + 10 * s16, 0.34, 0.6)

    # the high notes: two a semitone apart, shaking, getting louder for sixteen bars
    for start, notes, gain in ((16, ("A5", "Bb5"), 0.55), (24, ("A5", "Bb5", "C#6"), 0.85)):
        x = tremolo(notes, 8 * bar, r, attack=8 * bar * 0.8, release=0.25)
        put(strings, x, start * bar, gain, 0.25)
    # the last bar runs at the wall: a roll, and the air going out of the room
    for i in range(16):
        put(drums, rims[i % 3], (bars - 1) * bar + i * s16 / 2 + 2 * beat, 0.3 + 0.06 * i, 0.2)
    rise = t(bar)
    wind = bp(r.standard_normal(len(rise)), 500, 6000) * (rise / bar) ** 3
    put(dry, wind, (bars - 1) * bar, 0.4)

    ir_a = ir_of(r, 1.5, 3200, 0.010)
    ir_b = ir_of(r, 1.5, 3200, 0.014)
    out = []
    for ch, ir in ((0, ir_a), (1, ir_b)):
        d = np.tanh(drums[ch] * 0.9)
        x = circular_wet(d, ir, 0.22) * 1.0 + dry[ch] * 0.9 + circular_wet(strings[ch], ir, 0.32) * 0.9
        out.append(np.tanh(x / np.abs(x).max() * 2.2))
    write_stereo("battle_music", out[0], out[1], 0.88)


def make_chase():
    """Something is running for the door. A few seconds of low drums going as fast as they can, and dread under them."""
    r = np.random.default_rng(4117)
    dur = 8.0
    n = int(dur * SR)
    tt = np.arange(n) / SR
    s16 = 60.0 / 176 / 4
    drums = [np.zeros(n), np.zeros(n)]
    under = [np.zeros(n), np.zeros(n)]

    def put(bus, x, at, gain, pan=0.0):
        place(bus[0], x * gain * np.sqrt(0.5 * (1 - pan)), at)
        place(bus[1], x * gain * np.sqrt(0.5 * (1 + pan)), at)

    deep = [skin_drum(44 + 3 * i, 0.5, r, snap=0.12, body=0.16) for i in range(4)]
    mid = [skin_drum(72 + 4 * i, 0.35, r, snap=0.15, body=0.10) for i in range(3)]
    put(drums, big_hit(r, 30.0), 0, 0.8)
    steps = int((dur - 1.2) / s16)
    for i in range(steps):
        k = 0.55 + 0.45 * i / steps                       # it gets closer
        accent = i % 16 in (0, 3, 6, 8, 11, 14)
        if accent:
            put(drums, deep[i % 4], i * s16 + r.uniform(0, 0.005), 0.85 * k)
        else:
            put(drums, mid[i % 3], i * s16 + r.uniform(0, 0.005), 0.34 * k, -0.35 if i % 2 else 0.35)

    # underneath: low strings shaking on notes that do not belong together, and a low note bending upwards
    grow = np.minimum(tt / (dur * 0.8), 1.0)
    low = tremolo(("D2", "Eb2", "Ab2"), dur, r, rate=12.0, attack=0.6, release=1.0)
    put(under, lp(low, 700) * (0.5 + 0.5 * grow), 0, 0.9, -0.2)
    mid_str = tremolo(("D3", "Ab3"), dur, r, rate=13.5, attack=3.0, release=1.0)
    put(under, lp(mid_str, 900) * grow, 0, 0.5, 0.3)
    fb = hz("D1") * 2 ** (2.0 * (tt / dur) ** 2 / 12)
    ph = 2 * np.pi * np.cumsum(fb) / SR
    bend = (np.sin(ph) + 0.5 * np.sin(2 * ph) + 0.3 * np.sin(3 * ph)) * np.minimum(tt / 0.3, 1)
    put(under, bend, 0, 0.55)
    for at in (0.0, 2 * 16 * s16, 4 * 16 * s16):
        put(under, low_stab([hz("D2"), hz("Ab2")], 1.4, r), at, 0.6)

    ir_a = ir_of(r, 2.2, 1400, 0.018)
    ir_b = ir_of(r, 2.2, 1400, 0.024)
    fade = np.minimum((dur - tt) / 1.2, 1.0) ** 2
    out = []
    for ch, ir in ((0, ir_a), (1, ir_b)):
        def room(x, mix):
            w = fftconvolve(x, ir)[:n]
            return x * (1 - mix) + w * (np.abs(x).max() / (np.abs(w).max() + 1e-9)) * mix
        x = room(np.tanh(drums[ch] * 0.9), 0.25) + room(under[ch], 0.35) * 0.8
        x = hp(x, 22)
        x = lp(x + 4.0 * hp(x, 150), 1600, 2)              # the body of the drums brought forward, and nothing bright in it at all
        out.append(np.tanh(x / np.abs(x).max() * 2.0) * fade)
    write_stereo("chase_music", out[0], out[1], 0.88)


def make_slide():
    """The slide under -16: sheet steel under you going by, the joints in it, and what is fired at you on the way down."""
    r = np.random.default_rng(1616)
    # the ride: a loop of rumble, the ring of the sheet, and air
    n = int(4.0 * SR)
    low = shaped_noise(n, lambda f: np.exp(-((np.log(f / 110)) ** 2) / 0.9), 311)
    ring = sum(shaped_noise(n, lambda f, c=c: np.exp(-((f - c) / (c * 0.035)) ** 2), 320 + i) * a
               for i, (c, a) in enumerate(((412.0, 1.0), (655.0, 0.7), (1130.0, 0.5), (1790.0, 0.3))))
    air = shaped_noise(n, lambda f: np.exp(-((np.log(f / 1900)) ** 2) / 1.6), 333)
    tt = np.arange(n) / SR
    wob = 0.8 + 0.2 * np.sin(2 * np.pi * tt / 4.0 * 3)          # whole cycles, so it still loops
    write("slide_loop", low * 0.9 + ring * 0.5 * wob + air * 0.35, 0.8)
    # a joint between two lengths of it
    for i in range(2):
        m = int(0.35 * SR)
        x = modes([300 + 40 * i, 540 + 30 * i, 910, 1480, 2300], [0.07, 0.05, 0.04, 0.025, 0.015], [1, 0.7, 0.5, 0.35, 0.2], 0.35)
        x += bp(r.standard_normal(m), 500, 5000) * env(m, 0.0005, 0.01) * 0.8
        x += np.sin(2 * np.pi * (70 + 40 * np.exp(-np.arange(m) / SR / 0.02)) * np.arange(m) / SR) * np.exp(-np.arange(m) / SR / 0.05) * 0.9
        write(f"slide_clack_{i + 1}", x * np.minimum(np.arange(m) / (0.0008 * SR), 1), 0.85)
    # a round going past your head
    for i in range(2):
        m = int(0.32 * SR)
        k = np.arange(m) / m
        centre = 4200 - 3000 * k ** (0.7 + 0.2 * i)
        ph = 2 * np.pi * np.cumsum(centre) / SR
        x = bp(r.standard_normal(m), 900, 7000) * (0.5 + 0.5 * np.sin(ph)) * np.sin(np.pi * k) ** 1.5
        crack = hp(r.standard_normal(m), 2500) * np.exp(-np.arange(m) / SR / 0.004) * 1.5
        write(f"whizz_{i + 1}", x + crack, 0.85)
    # and one that comes off the steel
    for i in range(2):
        m = int(0.9 * SR)
        tm = np.arange(m) / SR
        f = (2900 - 500 * i) * (1 - 0.35 * (1 - np.exp(-tm / 0.25)))
        ph = 2 * np.pi * np.cumsum(f) / SR
        x = (np.sin(ph) + 0.4 * np.sin(2.7 * ph)) * np.exp(-tm / 0.22) * (1 + 0.3 * np.sin(2 * np.pi * 31 * tm))
        x += bp(r.standard_normal(m), 1500, 8000) * np.exp(-tm / 0.012) * 1.2
        write(f"ricochet_{i + 1}", wet(x, IR_ROOM, 0.3, 0.6), 0.85)


def make_lift():
    """Level -17: the elevator (its doors, its motor, the chime), the disconnect in its box, and the room full of computers."""
    r = np.random.default_rng(1717)
    # the chime when it arrives: two notes, the second lower
    n = int(1.6 * SR)
    tt = np.arange(n) / SR
    x = np.zeros(n)
    for at, f in ((0.0, 880.0), (0.42, 698.5)):
        m = n - int(at * SR)
        tm = np.arange(m) / SR
        note = (np.sin(2 * np.pi * f * tm) + 0.35 * np.sin(2 * np.pi * f * 2.76 * tm) * np.exp(-tm / 0.12) + 0.15 * np.sin(2 * np.pi * f * 5.4 * tm) * np.exp(-tm / 0.05)) * np.exp(-tm / 0.45)
        x[int(at * SR):] += note * np.minimum(tm / 0.002, 1)
    write("lift_ding", wet(x, IR_ROOM, 0.25, 0.8), 0.7)
    # the doors: a motor, rollers on a track, and the leaves meeting
    n = int(1.5 * SR)
    tt = np.arange(n) / SR
    k = tt / tt[-1]
    motor = np.sin(2 * np.pi * np.cumsum(90 + 60 * np.sin(np.pi * k) ** 0.5) / SR) * 0.25 * np.sin(np.pi * k) ** 0.3
    roll = bp(r.standard_normal(n), 300, 2600) * 0.5 * np.sin(np.pi * np.clip(k / 0.92, 0, 1)) ** 0.4 * (0.7 + 0.3 * np.sin(2 * np.pi * 23 * tt))
    thump = np.zeros(n)
    m = int(0.25 * SR)
    th = modes([82, 140, 310, 620], [0.09, 0.06, 0.03, 0.02], [1, 0.7, 0.4, 0.2], 0.25) + lp(r.standard_normal(m), 900) * env(m, 0.0005, 0.02) * 0.6
    place(thump, th, int(1.22 * SR))
    write("lift_door", wet(motor + roll + thump * 1.1, IR_ROOM, 0.2, 0.5), 0.8)
    # the ride: a loop of motor hum, rope and guide shoes
    n = int(4.0 * SR)
    tt = np.arange(n) / SR
    hum = sum(np.sin(2 * np.pi * f * tt + ph) * a for f, a, ph in ((60, 1.0, 0), (120, 0.7, 1.0), (180, 0.35, 2.0), (240, 0.2, 0.5), (360, 0.1, 1.2)))
    rumble = shaped_noise(n, lambda f: np.exp(-((np.log(f / 70)) ** 2) / 0.7), 1701)
    shoes = shaped_noise(n, lambda f: np.exp(-((np.log(f / 1400)) ** 2) / 1.0), 1702) * (0.6 + 0.4 * np.sin(2 * np.pi * tt * 1.5))
    write("lift_hum", hum * 0.5 + rumble * 0.9 + shoes * 0.16, 0.8)
    # the big disconnect going over, and then coming back by itself with a bang
    n = int(0.5 * SR)
    x = modes([140, 260, 480, 950, 1900], [0.06, 0.05, 0.03, 0.02, 0.012], [1, 0.8, 0.6, 0.4, 0.25], 0.5)
    x += bp(r.standard_normal(n), 400, 6000) * env(n, 0.0004, 0.012) * 1.2
    write("disconnect", wet(x, IR_ROOM, 0.2, 0.4), 0.85)
    n = int(1.1 * SR)
    tm = np.arange(n) / SR
    arc = hp(r.standard_normal(n), 1200) * np.exp(-tm / 0.05) * (0.6 + 0.4 * np.sign(np.sin(2 * np.pi * 120 * tm))) * 1.6
    bang = lp(r.standard_normal(n), 500) * np.exp(-tm / 0.07) * 1.8 + np.sin(2 * np.pi * (60 + 80 * np.exp(-tm / 0.03)) * tm) * np.exp(-tm / 0.09) * 1.4
    clack = np.zeros(n)
    place(clack, x * 0.8, int(0.05 * SR))
    write("trip", wet(arc + bang + clack, IR_ROOM, 0.35, 0.9), 0.95)
    # the contactor pulling in and the motor running up
    n = int(3.2 * SR)
    tm = np.arange(n) / SR
    f = 20 + 100 * (1 - np.exp(-tm / 0.7))
    ph = 2 * np.pi * np.cumsum(f) / SR
    up = (np.sin(ph) + 0.5 * np.sin(2 * ph) + 0.25 * np.sin(3 * ph)) * np.minimum(tm / 0.4, 1) * np.minimum((tm[-1] - tm) / 0.8, 1) * 0.6
    whine = np.sin(2 * np.pi * np.cumsum(f * 9) / SR) * 0.08 * np.minimum(tm / 0.8, 1) * np.minimum((tm[-1] - tm) / 0.8, 1)
    thunk = np.zeros(n)
    place(thunk, modes([95, 180, 420], [0.08, 0.05, 0.03], [1, 0.7, 0.4], 0.3), 0)
    write("motor_up", wet(up + whine + thunk * 1.2, IR_ROOM, 0.3, 1.0), 0.8)
    # a room full of fans and disks
    n = int(5.0 * SR)
    tt = np.arange(n) / SR
    fans = shaped_noise(n, lambda f: np.exp(-((np.log(f / 600)) ** 2) / 1.8), 1711)
    blades = sum(np.sin(2 * np.pi * f * tt) * a for f, a in ((118.0, 0.20), (236.0, 0.12), (291.0, 0.10), (582.0, 0.05)))
    whine = sum(np.sin(2 * np.pi * f * tt) * a for f, a in ((4200.0, 0.012), (6900.0, 0.006)))
    write("server_hum", fans * 0.8 + blades + whine, 0.7)


def make_below():
    """Levels -18 to -20: the feet of the turrets that walk, the carriage the beams ride on, and the horn when it is sent."""
    r = np.random.default_rng(1820)
    # a foot: iron on concrete. The toes land, then the spur, and every loose plate on the leg says so after them.
    for i, (f0, hard) in enumerate(((1.0, 1.0), (0.91, 0.9), (1.09, 1.1))):
        n = int(0.75 * SR)
        tm = np.arange(n) / SR
        x = np.zeros(n)
        def strike(at, gain, pitch):
            m = n - int(at * SR)
            t2 = np.arange(m) / SR
            ring = np.zeros(m)
            # a slab of plate has no tune: its partials are nowhere near each other's multiples
            for f, d, a in ((418, 0.11, 1.0), (733, 0.14, 0.9), (1187, 0.16, 0.85), (1650, 0.12, 0.7), (2390, 0.10, 0.6), (3310, 0.07, 0.45), (4720, 0.05, 0.3), (6100, 0.035, 0.2)):
                ff = f * f0 * pitch * (1 + 0.004 * r.standard_normal())
                ring += a * np.sin(2 * np.pi * ff * t2 + r.uniform(0, 6.28)) * np.exp(-t2 / d)
            click = hp(r.standard_normal(m), 1800) * np.exp(-t2 / 0.004) * 2.2
            x[int(at * SR):] += (ring + click) * gain * np.minimum(t2 / 0.0006, 1)
        strike(0.0, 1.0 * hard, 1.0)
        strike(0.05 + 0.01 * i, 0.5 * hard, 1.31)                   # the spur, a moment after the toes
        # the iron is heard through the weight on it: muffled, and well under the thump
        plate = lp(x, 900) * 0.10
        # the thump: a great deal of weight put down on a concrete floor, and the floor answering low
        f = f0 * (46 + 70 * np.exp(-tm / 0.018))
        weight = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tm / 0.11) * np.minimum(tm / 0.002, 1)
        floor = sum(a * np.sin(2 * np.pi * ff * f0 * tm + r.uniform(0, 6.28)) * np.exp(-tm / d)
                    for ff, d, a in ((38, 0.16, 0.5), (71, 0.10, 0.45), (112, 0.06, 0.3), (163, 0.04, 0.2)))
        knock = lp(r.standard_normal(n), 520, 2) * np.exp(-tm / 0.03) * 3.2     # the dull slap of the sole
        grit = bp(r.standard_normal(n), 400, 1400) * np.exp(-tm / 0.025) * 0.5
        body = (weight * 1.2 + floor + knock) * hard + grit + plate
        write(f"walker_step_{i + 1}", wet(body, IR_HALL, 0.18, 0.7), 0.9)
    # the carriage: a motor, and iron wheels on a rail that has not been oiled. A loop.
    n = int(3.0 * SR)
    tt = np.arange(n) / SR
    motor = sum(np.sin(2 * np.pi * f * tt + ph) * a for f, a, ph in ((50, 1.0, 0), (100, 0.6, 0.7), (150, 0.4, 1.9), (300, 0.12, 0.3)))
    wheels = shaped_noise(n, lambda f: np.exp(-((np.log(f / 420)) ** 2) / 1.1), 1821) * (0.7 + 0.3 * np.sin(2 * np.pi * tt * 4))
    squeal = np.sin(2 * np.pi * (2300 * tt + 14 * np.sin(2 * np.pi * tt * 2 / 3))) * (0.5 + 0.5 * np.sin(2 * np.pi * tt * 4 / 3 + 1.0)) ** 3 * 0.045
    joints = np.zeros(n)
    for at in (0.0, 0.75, 1.5, 2.25):
        j = modes([180, 340, 900], [0.04, 0.03, 0.015], [1, 0.6, 0.3], 0.2)
        place(joints, j * 0.5, at)
    write("carriage_loop", motor * 0.35 + wheels * 0.9 + squeal + joints, 0.8)
    # the horn: two reeds a little apart, on and off three times
    n = int(2.6 * SR)
    tt = np.arange(n) / SR
    reed = np.zeros(n)
    for f in (311.0, 317.0, 466.0):
        ph = 2 * np.pi * f * tt
        reed += sum(np.sin(k * ph) / k ** 0.8 for k in range(1, 12))
    gate = np.zeros(n)
    for at in (0.0, 0.8, 1.6):
        a, b = int(at * SR), int((at + 0.55) * SR)
        m = b - a
        gate[a:b] = np.minimum(np.arange(m) / (0.02 * SR), 1) * np.minimum((m - np.arange(m)) / (0.06 * SR), 1)
    write("klaxon", wet(lp(reed, 3800) * gate, IR_HALL, 0.35, 1.2), 0.8)
    # the alarm on -22: a horn that climbs twice a second and never gets where it is going, over a buzzer. A loop.
    n = int(2.0 * SR)
    tt = np.arange(n) / SR
    f = 500 + 600 * ((tt / 0.5) % 1.0)
    ph = 2 * np.pi * np.cumsum(f) / SR
    horn = sum(np.sin(k * ph) / k ** 0.7 for k in range(1, 14))
    horn *= 0.75 + 0.25 * np.sign(np.sin(2 * np.pi * 32 * tt))                # the reed, tearing
    buzz = np.sign(np.sin(2 * np.pi * 110 * tt)) * (np.sin(2 * np.pi * 2 * tt) > 0) * 0.5
    second = sum(np.sin(k * ph * 1.5) / k for k in range(1, 8)) * 0.35         # another, a fifth up and not quite with it
    write("alarm_loop", lp(horn + second, 5200) * 0.6 + lp(buzz, 2400), 0.9)


def make_robot():
    """-23: the laboratory's assistant. Its feet, its gun, the moment it wakes, and the moment it stops."""
    r = np.random.default_rng(2323)
    # a foot: a narrow steel sole put down fast, with a rubber pad that has mostly worn away. Light, quick, and hard.
    for i, f0 in enumerate((1.0, 0.93, 1.08)):
        n = int(0.30 * SR)
        tm = np.arange(n) / SR
        tap = hp(r.standard_normal(n), 900) * np.exp(-tm / 0.006) * 1.6
        ring = sum(a * np.sin(2 * np.pi * f * f0 * tm + r.uniform(0, 6.28)) * np.exp(-tm / d)
                   for f, d, a in ((610, 0.030, 1.0), (1340, 0.022, 0.7), (2270, 0.016, 0.5), (3900, 0.010, 0.3)))
        thud = np.sin(2 * np.pi * (70 + 60 * np.exp(-tm / 0.012)) * f0 * tm) * np.exp(-tm / 0.045) * 1.3
        servo = np.sin(2 * np.pi * np.cumsum(900 + 500 * np.exp(-tm / 0.05)) / SR) * np.exp(-tm / 0.06) * np.minimum(tm / 0.01, 1) * 0.10
        write(f"robot_step_{i + 1}", wet((tap + ring * 0.5 + thud + servo) * np.minimum(tm / 0.0005, 1), IR_HALL, 0.22, 0.6), 0.85)
    # its gun: shorter and harder than a pistol, with the action heard closing after it
    for i in range(2):
        n = int(0.7 * SR)
        tt = np.arange(n) / SR
        crack = bp(r.standard_normal(n), 900, 7500) * env(n, 0.0002, 0.008) * 1.5
        body = bp(r.standard_normal(n), 250, 1800) * env(n, 0.0003, 0.030) * 1.8
        boom = np.sin(2 * np.pi * (r.uniform(88, 100) + 90 * np.exp(-tt / 0.008)) * tt) * np.exp(-tt / 0.05) * 0.2
        action = np.zeros(n)
        place(action, bp(r.standard_normal(1200), 2200, 7000) * env(1200, 0.0003, 0.004) * 0.3, 0.035)
        x = lp(np.tanh((crack + body + boom + action) * 2.2), 8000, 1)
        write(f"robot_shot_{i + 1}", wet(x, IR_HALL, 0.28, 2.6), 0.95)
    # waking: something inside it spins up, and every joint is tried once
    n = int(1.9 * SR)
    tt = np.arange(n) / SR
    f = 60 + 520 * (1 - np.exp(-tt / 0.55))
    ph = 2 * np.pi * np.cumsum(f) / SR
    spin = sum(np.sin(k * ph) / k for k in range(1, 9)) * np.minimum(tt / 0.15, 1) * np.exp(-np.maximum(tt - 1.3, 0) / 0.25)
    whine = np.sin(2 * np.pi * np.cumsum(1800 + 2600 * (1 - np.exp(-tt / 0.5))) / SR) * 0.10 * np.minimum(tt / 0.3, 1) * np.exp(-np.maximum(tt - 1.3, 0) / 0.2)
    x = lp(spin, 2600) * 0.5 + whine
    for at, fz in ((0.35, 900), (0.62, 1250), (0.86, 760), (1.08, 1500), (1.30, 1050)):
        m = int(0.09 * SR)
        tk = np.arange(m) / SR
        place(x, np.sin(2 * np.pi * np.cumsum(fz * (1 + 0.5 * tk / 0.09)) / SR) * np.sin(np.pi * tk / 0.09) ** 2 * 0.35, at)
        place(x, bp(r.standard_normal(600), 1500, 6000) * env(600, 0.0003, 0.004) * 0.5, at + 0.09)
    write("robot_wake", wet(x, IR_HALL, 0.30, 1.6), 0.8)
    # stopping: the same thing running down, and then all of it meeting the floor
    n = int(2.4 * SR)
    tt = np.arange(n) / SR
    f = 30 + 560 * np.exp(-tt / 0.45)
    ph = 2 * np.pi * np.cumsum(f) / SR
    down = sum(np.sin(k * ph) / k for k in range(1, 9)) * np.exp(-tt / 0.7) * (1 + 0.5 * np.sign(np.sin(2 * np.pi * 23 * tt)) * np.exp(-tt / 0.3))
    x = lp(down, 2400) * 0.5
    def crash(at, gain, pitch):
        m = int(0.6 * SR)
        tk = np.arange(m) / SR
        c = sum(a * np.sin(2 * np.pi * fz * pitch * tk + r.uniform(0, 6.28)) * np.exp(-tk / d)
                for fz, d, a in ((240, 0.10, 1.0), (530, 0.12, 0.8), (1120, 0.09, 0.7), (1900, 0.07, 0.5), (3300, 0.05, 0.35), (5200, 0.03, 0.2)))
        c += hp(r.standard_normal(m), 1200) * np.exp(-tk / 0.006) * 2.0
        c += np.sin(2 * np.pi * (48 + 50 * np.exp(-tk / 0.02)) * tk) * np.exp(-tk / 0.10) * 1.6
        place(x, c * gain, at)
    crash(0.95, 0.9, 1.0)       # the knees
    crash(1.28, 1.2, 0.8)       # the rest of it
    crash(1.46, 0.5, 1.4)       # the gun, a moment later
    crash(1.70, 0.25, 1.7)
    write("robot_die", wet(x, IR_HALL, 0.30, 2.4), 0.95)


def make_run():
    """Level -25, the eight doors: something is coming and there is a hall to get down. Fast drums, toms going all the
    time under them, and two overdriven guitars. Sixteen bars that go round without a seam."""
    from scipy.signal import lfilter
    r = np.random.default_rng(2588)
    bpm = 172.0
    s16 = 60.0 / bpm / 4
    bar = s16 * 16
    bars = 16
    n = int(round(bars * bar * SR))
    L = {k: np.zeros(n) for k in ("drums", "gtr", "lead", "bass")}
    Rr = {k: np.zeros(n) for k in L}

    def put(bus, x, at, gain=1.0, pan=0.0):
        """Round the end and back to the beginning: the loop has no edge."""
        i = int(round(at * SR)) % n
        idx = (i + np.arange(len(x))) % n
        np.add.at(L[bus], idx, x * gain * np.sqrt(0.5 * (1 - pan)))
        np.add.at(Rr[bus], idx, x * gain * np.sqrt(0.5 * (1 + pan)))

    # ---- a string: a burst of noise going round a delay that loses a little each time (and more when the hand is on it)
    def string(f, dur, muted, rr):
        d = SR / f - 0.5
        N = int(d)
        fr = d - N
        g = 0.965 if muted else 0.9965
        a = np.zeros(N + 2)
        a[0] = 1.0
        a[N] = -g * (1 - fr) * 0.5 - (0 if N > 1 else 0)
        a[N + 1] = -g * (fr * 0.5 + 0.5 * (1 - fr))
        a = np.append(a, -g * fr * 0.5)
        m = int(dur * SR)
        x = np.zeros(m)
        burst = rr.standard_normal(N)
        burst = lp(burst, 1400 if muted else 3800) - burst.mean()
        x[:N] = burst
        y = lfilter([1.0], a, x)
        tt = np.arange(m) / SR
        return y * np.minimum((dur - tt) / 0.012, 1).clip(0, 1)

    def amp(x, gain):
        """The amplifier: far too much of it, and then a speaker that has no top and no bottom."""
        x = hp(x, 110)
        x = x / (np.abs(x).max() + 1e-9)
        y = np.tanh(x * gain) + 0.25 * np.tanh(x * gain * 3 + 0.3)
        y = lp(hp(y, 85), 4600, 4)
        return y + 0.6 * bp(y, 1800, 3200, 1)

    def chord(root, dur, muted, rr):
        f = hz(root)
        m = int(dur * SR)
        x = np.zeros(m)
        for mult, lag in ((1.0, 0.0), (1.4983, 0.004), (2.0, 0.008)):      # root, fifth, octave: the pick crosses them one at a time
            y = string(f * mult, dur - lag, muted, rr)
            x[int(lag * SR):int(lag * SR) + len(y)] += y[:m - int(lag * SR)]
        return x

    # the rhythm guitar is played twice, once for each ear; each take is driven on its own
    ROOTS = ["E2", "E2", "G2", "A2", "E2", "E2", "C3", "B2", "E2", "E2", "G2", "A2", "C3", "C3", "D3", "B2"]
    OPEN = {0, 3, 6, 10, 12}             # the sixteenths that ring; the rest are chugged with the hand on the bridge
    for take, pan in ((0, -0.85), (1, 0.85)):
        rr = np.random.default_rng(900 + take)
        dry = np.zeros(n + SR)
        for b in range(bars):
            for i in range(16):
                at = b * bar + i * s16 + rr.uniform(0, 0.004)
                ring = i in OPEN
                root = ROOTS[b] if (i < 12 or b % 4 != 3) else ROOTS[(b + 1) % bars]
                x = chord(root, s16 * (2.6 if ring else 0.95), not ring, rr) * (1.0 if ring else 0.75)
                j = int(at * SR)
                dry[j:j + len(x)] += x
        wet_ = amp(dry, 9.0)
        wet_[:SR] += wet_[n:n + SR]
        put("gtr", wet_[:n], 0, 1.0, pan)

    # the other guitar, from the ninth bar: one string at a time, bent a little, and held where it can be
    LEAD = [("E4", 0, 3), ("G4", 3, 3), ("A4", 6, 2), ("B4", 8, 6), ("A4", 14, 2),
            ("G4", 16, 3), ("E4", 19, 3), ("D4", 22, 2), ("E4", 24, 8),
            ("B4", 32, 3), ("D5", 35, 3), ("E5", 38, 2), ("G5", 40, 6), ("E5", 46, 2),
            ("D5", 48, 2), ("B4", 50, 2), ("A4", 52, 2), ("G4", 54, 2), ("F#4", 56, 4), ("B4", 60, 4)]
    rr = np.random.default_rng(950)
    dry = np.zeros(n + SR)
    for rep in range(1):
        for note, at16, len16 in LEAD:
            dur = len16 * s16 * 1.05
            f = hz(note)
            m = int(dur * SR)
            tt = np.arange(m) / SR
            y = string(f, dur, False, rr)
            # the bend and the shake are put on afterwards, by reading the note back a little unevenly
            warp = tt + 0.0009 * np.sin(2 * np.pi * 5.6 * tt) * np.clip((tt - 0.12) / 0.15, 0, 1) / (f / 330)
            y = np.interp(warp, tt, y)
            j = int((8 * bar + rep * 0 + at16 * s16) * SR) if rep == 0 else int((8 * bar + at16 * s16) * SR + 0.011 * SR)
            dry[j:j + m] += y * (1.0 if rep == 0 else 0.0)
    lead = amp(dry, 14.0)
    lead[:SR] += lead[n:n + SR]
    lead = lead[:n]
    echo = np.roll(lead, int(s16 * 3 * SR)) * 0.28
    put("lead", lead, 0, 1.0, 0.15)
    put("lead", echo, 0, 1.0, -0.5)

    # ---- the bass: the root in eighths, with some of the amplifier's dirt
    for b in range(bars):
        for i in range(8):
            f = hz(ROOTS[b]) / 2
            m = int(s16 * 1.9 * SR)
            tt = np.arange(m) / SR
            x = (np.sin(2 * np.pi * f * tt) + 0.5 * np.sin(4 * np.pi * f * tt) + 0.25 * np.sin(6 * np.pi * f * tt)) * env(m, 0.004, 0.16)
            put("bass", np.tanh(x * 2.0), b * bar + i * 2 * s16, 0.9 if i % 2 == 0 else 0.7)

    # ---- the drums
    def kick():
        tt = t(0.32)
        return np.sin(2 * np.pi * np.cumsum(46 + 130 * np.exp(-tt / 0.018)) / SR) * np.exp(-tt / 0.11) + bp(r.standard_normal(len(tt)), 1500, 5000) * np.exp(-tt / 0.004) * 0.35

    def snare():
        tt = t(0.3)
        body = (np.sin(2 * np.pi * 196 * tt) + 0.6 * np.sin(2 * np.pi * 331 * tt)) * np.exp(-tt / 0.05)
        wires = bp(r.standard_normal(len(tt)), 1200, 9000) * np.exp(-tt / 0.075)
        return body * 0.7 + wires * 0.9

    def hat(open_=False):
        m = int((0.22 if open_ else 0.05) * SR)
        return hp(r.standard_normal(m), 7000) * env(m, 0.0005, 0.07 if open_ else 0.012)

    def crash():
        tt = t(1.6)
        return hp(r.standard_normal(len(tt)), 3500) * np.exp(-tt / 0.45) * (1 + 0.3 * np.sin(2 * np.pi * 410 * tt))

    toms = [skin_drum(f, 0.3, r, drop=0.5, snap=0.25, body=0.09) for f in (74, 92, 118, 150)]
    floor = [skin_drum(f, 0.4, r, drop=0.6, snap=0.2, body=0.13) for f in (52, 58)]
    KICK = {0, 3, 6, 8, 10, 11, 14}
    for b in range(bars):
        late = b >= 8
        fill = b % 8 == 7
        if b % 8 == 0:
            put("drums", crash(), b * bar, 0.5, 0.3)
        for i in range(16):
            at = b * bar + i * s16 + r.uniform(0, 0.003)
            if fill and i >= 8:
                # down the toms and off the end of the bar
                put("drums", toms[3 - (i - 8) // 2], at, 0.95, -0.6 + 0.4 * ((i - 8) // 2))
                if i % 2 == 0:
                    put("drums", kick(), at, 0.8)
                if i >= 14:
                    put("drums", snare(), at, 0.9)
                continue
            if i in KICK or (late and i % 2 == 0 and i not in (4, 12)):
                put("drums", kick(), at, 1.0)
            if i in (4, 12):
                put("drums", snare(), at, 1.0, 0.1)
            elif late and i in (7, 15):
                put("drums", snare(), at, 0.35, 0.1)                      # the stroke that is hardly played
            if i % 2 == 0:
                put("drums", hat(i == 14 and b % 2 == 1), at, 0.30 if i % 4 == 0 else 0.20, 0.45)
            elif late:
                put("drums", hat(), at, 0.12, 0.45)
            # the toms never stop: low ones leaning on the same beats as the guitars, the rest filling in between
            if i in OPEN:
                put("drums", floor[i % 2], at, 0.62, -0.5)
            elif i not in (4, 12):
                put("drums", toms[(i * 5 + b) % 3], at, 0.26 if not late else 0.36, 0.55 if i % 2 else -0.3)

    out = []
    for ch in (L, Rr):
        d = ch["drums"]
        d = np.tanh(d * 1.1)
        d = d + 0.35 * hp(d, 5000)
        x = d * 1.0 + ch["gtr"] * 0.42 + ch["lead"] * 0.36 + lp(ch["bass"], 700) * 0.55
        out.append(np.tanh(hp(x, 30) / np.abs(x).max() * 1.9))
    write_stereo("run_music", out[0], out[1], 0.9)


def loopable(x, fade=0.5):
    """Fold the end of a sound over its beginning, so that it runs round without a seam."""
    k = int(fade * SR)
    w = np.linspace(0, 1, k)
    out = x[:-k].copy()
    out[:k] = out[:k] * w + x[-k:] * (1 - w)
    return out


def make_last():
    """Level -25 and above it: the cage going up, and a wind, a car and a blow on the head."""
    r = np.random.default_rng(2525)
    # the cage on its way up: a winding motor somewhere above, the guides rubbing, and the lattice ringing as it goes
    n = int(8.0 * SR)
    tt = np.arange(n) / SR
    motor = sum(np.sin(2 * np.pi * 48.5 * k * tt + r.uniform(0, 6)) / k ** 1.3 for k in range(1, 9)) * (1 + 0.08 * np.sin(2 * np.pi * 3.1 * tt))
    rub = bp(r.standard_normal(n), 180, 900) * (0.5 + 0.5 * lp(r.standard_normal(n), 2.5, 1) * 60).clip(0, 1.5) * 0.35
    x = lp(motor, 500) * 0.5 + rub
    at = 0.0
    while at < 7.9:
        m = int(0.25 * SR)
        f0 = r.uniform(900, 2600)
        c = modes([f0, f0 * 1.47, f0 * 2.3], [0.03, 0.02, 0.012], [1, 0.6, 0.4], 0.25) * r.uniform(0.05, 0.22)
        c += bp(r.standard_normal(m), 600, 4000) * env(m, 0.001, 0.012) * 0.2
        place(x, c, at)
        at += r.uniform(0.11, 0.55)
    write("cage_loop", loopable(wet(x, IR_ROOM, 0.2, 0.0)[:n]), 0.6)

    # wind over open ground, the first in a long time
    n = int(12.0 * SR)
    gust = 0.45 + 0.55 * (lp(r.standard_normal(n), 0.35, 1) * 900).clip(-1, 1) * 0.5 + 0.25
    lo = bp(r.standard_normal(n), 90, 480) * gust
    hi = bp(r.standard_normal(n), 500, 1900) * gust ** 2 * 0.35
    whistle = bp(r.standard_normal(n), 950, 1150, 1) * (lp(r.standard_normal(n), 0.5, 1) * 600).clip(0, 1) * 0.25
    write("wind_loop", loopable(lo + hi + whistle, 1.5), 0.6)

    # a big engine ticking over
    n = int(4.0 * SR)
    tt = np.arange(n) / SR
    rate = 13.0 * (1 + 0.012 * np.sin(2 * np.pi * 0.5 * tt))          # firings a second, over two
    phs = np.cumsum(rate) / SR
    pulse = np.exp(-((phs % 1.0) / 0.10)) * (1 + 0.25 * np.sin(2 * np.pi * phs / 4))
    x = lp(pulse * r.standard_normal(n), 420) * 1.2 + np.sin(2 * np.pi * np.cumsum(rate * 2) / SR) * 0.5 + np.sin(2 * np.pi * np.cumsum(rate * 4) / SR) * 0.25
    x += bp(r.standard_normal(n), 1500, 5000) * 0.02
    write("car_idle", loopable(bp(x, 28, 1800), 0.3), 0.6)

    # a heavy door of that car: the latch, and then the door going shut on its rubber
    n = int(0.7 * SR)
    x = np.zeros(n)
    place(x, bp(r.standard_normal(1500), 1200, 6000) * env(1500, 0.0005, 0.006), 0.0)
    place(x, modes([240, 610, 1150], [0.04, 0.02, 0.012], [1, 0.5, 0.3], 0.3) * 0.6, 0.004)
    m = int(0.4 * SR)
    place(x, lp(r.standard_normal(m), 260) * env(m, 0.002, 0.05) * 3.0 + modes([78, 132, 205], [0.09, 0.06, 0.04], [1, 0.7, 0.4], 0.4) * 1.5, 0.25)
    place(x, bp(r.standard_normal(900), 900, 4000) * env(900, 0.0005, 0.005) * 0.6, 0.25)
    write("car_door", x, 0.8)

    # something heavy, to the side of the head. Mostly it is heard from the inside.
    n = int(2.4 * SR)
    tt = np.arange(n) / SR
    x = np.zeros(n)
    m = int(0.3 * SR)
    place(x, lp(r.standard_normal(m), 300) * env(m, 0.001, 0.035) * 3 + np.sin(2 * np.pi * np.cumsum(120 * np.exp(-np.arange(m) / SR / 0.05) + 42) / SR) * env(m, 0.001, 0.09) * 2.5, 0.0)
    place(x, bp(r.standard_normal(700), 1500, 5000) * env(700, 0.0003, 0.004) * 0.8, 0.0)
    ring = np.sin(2 * np.pi * 3150 * tt) * 0.10 * np.interp(tt, [0, 0.05, 0.4, 2.4], [0, 1, 0.8, 0]) + np.sin(2 * np.pi * 3163 * tt) * 0.06 * np.exp(-tt / 0.9)
    write("knockout", x + ring, 0.95)


if __name__ == "__main__":
    import sys
    if "run" in sys.argv[1:]:
        make_run()
        print("run done")
        sys.exit()
    if "last" in sys.argv[1:]:
        make_last()
        print("last done")
        sys.exit()
    if "robot" in sys.argv[1:]:
        make_robot()
        print("robot done")
        sys.exit()
    if "below" in sys.argv[1:]:
        make_below()
        print("below done")
        sys.exit()
    if "lift" in sys.argv[1:]:
        make_lift()
        print("lift done")
        sys.exit()
    if "slide" in sys.argv[1:]:
        make_slide()
        print("slide done")
        sys.exit()
    if "music" in sys.argv[1:]:
        make_battle()
        make_chase()
        print("music done")
        sys.exit()

    make_doors()
    make_steps()
    make_ambience()
    make_small()
    make_gun()
    make_creatures()
    make_voices()
    make_combat()
    make_water()
    make_deep()
    make_odd()
    make_intro()
    make_battle()
    make_chase()
    make_slide()
    make_lift()
    make_below()
    make_robot()
    make_last()
    make_run()
    print("done ->", os.path.abspath(OUT), len(os.listdir(OUT)), "files")
