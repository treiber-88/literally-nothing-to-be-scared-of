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
    r = np.random.default_rng(seed)
    dur = 1.6
    n = int(dur * SR)
    tt = t(dur)
    f0 = r.uniform(48, 62)
    thump = np.sin(2 * np.pi * (f0 + 40 * np.exp(-tt / 0.02)) * tt) * np.exp(-tt / 0.16)
    impact = lp(r.standard_normal(n), 900) * env(n, 0.001, 0.045) * 2.5
    crack = hp(r.standard_normal(n), 1800) * env(n, 0.0005, 0.012) * 0.7
    base = r.uniform(95, 130)
    ratios = np.array([1.0, 1.59, 2.14, 2.83, 3.71, 4.9, 6.3, 8.1, 11.2])
    fr = base * ratios * r.uniform(0.97, 1.03, len(ratios))
    ring = modes(fr, 0.55 / ratios ** 0.8, 1.0 / ratios ** 0.6, dur) * 0.55
    # the latch and the frame rattling a few milliseconds later
    rattle = np.zeros(n)
    for k in range(int(r.integers(2, 5))):
        at = 0.035 + k * r.uniform(0.03, 0.07)
        c = bp(r.standard_normal(int(0.05 * SR)), 1200, 5200) * env(int(0.05 * SR), 0.0005, 0.008)
        place(rattle, c * 0.5 / (k + 1), at)
    return thump * 1.3 + impact + crack + ring + rattle


def make_doors():
    for i in range(3):
        dry = slam_dry(50 + i)
        write(f"slam_near_{i + 1}", wet(dry, IR_HALL, 0.38, 3.0))
        far = lp(dry, 520 - i * 60, 2)
        write(f"slam_far_{i + 1}", wet(far, IR_FAR, 0.78, 4.5), 0.8)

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


if __name__ == "__main__":
    make_doors()
    make_steps()
    make_ambience()
    make_small()
    print("done ->", os.path.abspath(OUT), len(os.listdir(OUT)), "files")
