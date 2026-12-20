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


if __name__ == "__main__":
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
    print("done ->", os.path.abspath(OUT), len(os.listdir(OUT)), "files")
