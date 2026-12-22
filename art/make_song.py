"""A song for the game, not used by it yet: "The Stairs Only Go Down".

Synthesized from scratch with the instruments the title music uses. Its own notes throughout; what it shares with
the piece it was asked to resemble is only the outline: slow, over one held bass note, growing to a loud middle
and going away again.

    python art/make_song.py             the song, with its second and third parts as one
    python art/make_song.py original    the first version, three parts
Writes art/songs/the_stairs_only_go_down.wav or ..._original.wav (stereo, 16-bit).
"""
import os
import sys
import wave

import numpy as np
from scipy.signal import fftconvolve

import make_sounds as ms
from make_sounds import SR, bowed, far_voice, hp, hz, lp, old_piano, place, skin_drum, slam_dry, struck_iron, t, tape

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "songs")
os.makedirs(OUT, exist_ok=True)

BEAT = 60.0 / 66
BAR = BEAT * 4
EIGHTH = BEAT / 2

# B minor, with the C natural that keeps pulling it down a step
CHORDS = {
    "Bm": ("B2", "F#3", "B3", "D4"), "G/B": ("B2", "G3", "B3", "D4"), "Em/B": ("B2", "G3", "B3", "E4"),
    "C/B": ("B2", "G3", "C4", "E4"), "G": ("G2", "D3", "G3", "B3"), "Em": ("E2", "E3", "G3", "B3"),
    "F#m": ("F#2", "F#3", "A3", "C#4"), "C": ("C3", "G3", "C4", "E4"), "F#": ("F#2", "F#3", "A#3", "C#4"),
    "D": ("D3", "A3", "D4", "F#4"),
}
A = ["Bm", "Bm", "G/B", "Bm", "Em/B", "Bm", "C/B", "Bm"]
B = ["Bm", "G", "Em", "F#m", "Bm", "G", "C", "F#"]
C = ["Em", "G", "D", "F#m", "Em", "G", "C", "F#", "Bm", "C/B", "Bm", "C/B"]
OUTRO = ["Bm", "C/B", "Bm", "Bm", "G/B", "Bm", "C/B", "Bm"]
# "original": three parts, the third with chords and a tune of its own. Otherwise the second and third are one part:
# the second's chords and tune twice over, the second time with everything the third had (drums, open strings, the octave).
ORIGINAL = "original" in sys.argv[1:]
if ORIGINAL:
    FORM = ["Bm"] * 4 + A + A + B + B + C + OUTRO
    I_A, I_B, I_C, I_OUT = 4, 20, 36, 48      # the bar each part begins on
else:
    FORM = ["Bm"] * 4 + A + A + B + B + C[8:] + OUTRO
    I_A, I_B, I_C, I_OUT = 4, 20, 28, 40

# the tune: (bar, beat, note, beats held)
TUNE_B = [
    (0, 0, "F#5", 3), (0, 3, "E5", 1), (1, 0, "D5", 2), (1, 2, "B4", 2), (2, 0, "E5", 3), (2, 3, "G5", 1), (3, 0, "F#5", 4),
    (4, 0, "F#5", 2), (4, 2, "A5", 1), (4, 3, "G5", 1), (5, 0, "D5", 3), (5, 3, "E5", 1), (6, 0, "C5", 3), (6, 3, "E5", 1), (7, 0, "C#5", 4),
]
TUNE_C = [
    (0, 0, "B5", 2), (0, 2, "G5", 2), (1, 0, "D5", 2), (1, 2, "B5", 2), (2, 0, "A5", 3), (2, 3, "F#5", 1), (3, 0, "C#5", 2), (3, 2, "A5", 2),
    (4, 0, "B5", 2), (4, 2, "E6", 2), (5, 0, "D6", 3), (5, 3, "B5", 1), (6, 0, "C6", 2), (6, 2, "G5", 2), (7, 0, "F#5", 4),
    (8, 0, "D5", 4), (9, 0, "C5", 4), (10, 0, "B4", 8),
]


def main():
    r = np.random.default_rng(6606)
    bars = len(FORM)
    dur = bars * BAR + 9.0
    n = int(dur * SR)
    tt = np.arange(n) / SR
    L = np.zeros(n)
    R = np.zeros(n)
    bus = {k: [np.zeros(n), np.zeros(n)] for k in ("piano", "strings", "lead", "drums", "far")}

    def put(name, x, at, gain, pan=0.0):
        place(bus[name][0], x * gain * np.sqrt(0.5 * (1 - pan)), at)
        place(bus[name][1], x * gain * np.sqrt(0.5 * (1 + pan)), at)

    def part(b):
        return "intro" if b < I_A else "a" if b < I_B else "b" if b < I_C else "c" if b < I_OUT else "out"

    # --- the floor: one B that never moves, beating against itself, and the air of the place
    drone = sum(a * np.sin(2 * np.pi * f * tt + r.uniform(0, 6.28)) for f, a in ((30.87, 1.0), (31.05, 0.8), (61.74, 0.5), (62.0, 0.35), (92.7, 0.12)))
    swell = 0.55 + 0.45 * np.clip((tt - I_B * BAR) / (16 * BAR), 0, 1) - 0.3 * np.clip((tt - I_OUT * BAR) / (8 * BAR), 0, 1)
    whole = np.minimum(tt / 8.0, 1.0) ** 2 * np.minimum((dur - tt) / 12.0, 1.0) ** 2
    air = ms.shaped_noise(n, lambda f: np.exp(-((np.log(f / 280)) ** 2) / 1.3), 41)
    L += drone * swell * whole * 0.10 + air * whole * 0.030
    R += drone * swell * whole * 0.10 + np.roll(air, n // 3) * whole * 0.030

    piano = np.zeros(n)
    piano_hi = np.zeros(n)
    pattern = (0, 2, 1, 2, 3, 2, 1, 2)
    for b, name in enumerate(FORM):
        at = b * BAR
        notes = CHORDS[name]
        p = part(b)
        # the piano: the same turning figure all the way through, an old upright, never quite even
        if p != "intro":
            soft = 0.5 if p == "a" and b < I_A + 8 else 0.62 if p in ("a", "out") else 0.8
            for e, idx in enumerate(pattern):
                if p == "out" and b >= bars - 3 and e > (bars - b) * 2:
                    continue                                    # it runs down
                nm = notes[idx]
                up = nm[:-1] + str(int(nm[-1]) + 1)
                vel = soft * (1.0 if e in (0, 4) else 0.75) * r.uniform(0.9, 1.05)
                place(piano, old_piano(hz(up), 5.0, r, hard=vel) * vel, at + e * EIGHTH + r.uniform(0, 0.025))
                if p == "c":
                    top = nm[:-1] + str(int(nm[-1]) + 2)
                    place(piano_hi, old_piano(hz(top), 3.5, r, hard=vel) * vel * 0.6, at + e * EIGHTH + r.uniform(0, 0.02))
            place(piano, old_piano(hz(notes[0]) / 2, 7.0, r, hard=soft) * soft * 0.8, at)
        # the strings: in on the second part, wide open in the third
        if p in ("b", "c") or (p == "out" and b < I_OUT + 5):
            loud = p == "c"
            for i, nm in enumerate(notes):
                v = bowed(hz(nm), BAR + 2.2, r, cutoff=2300.0 if loud else 950.0, attack=1.4 if loud else 2.0, release=2.0)
                put("strings", v, at - 0.5, (0.50 if loud else 0.30 if p == "b" else 0.2) / 2, (i / 3 - 0.5) * 1.3)
            if loud:
                v = bowed(hz(notes[3]) * 2, BAR + 2.2, r, cutoff=3200.0, attack=1.6, release=2.0)
                put("strings", v, at - 0.5, 0.16, 0.5)
        # the bass under it, walking in eighths once things are moving
        if p in ("b", "c"):
            f = hz(notes[0]) / 2
            for e in range(8):
                x = t(0.5)
                note = (np.sin(2 * np.pi * f * x) + 0.35 * np.sin(4 * np.pi * f * x) + 0.15 * np.sin(6 * np.pi * f * x)) * np.minimum(x / 0.01, 1) * np.exp(-x / 0.16)
                put("drums", note, at + e * EIGHTH, (0.30 if e % 4 == 0 else 0.18) * (1.3 if p == "c" else 1.0))
        # a heart, slow, from the start; and in the third part the drums it has been promising
        if p in ("a", "b"):
            for q in (0, 2):
                put("drums", ms.heartbeat(0.26, r), at + q * BEAT, 0.16 if p == "a" else 0.22)
        if p == "b" and not ORIGINAL:
            # the drums are already there the first time round, further off
            k = 0.35 + 0.25 * (b - I_B) / 8
            put("drums", skin_drum(46, 1.2, r, snap=0.15, body=0.32), at, 0.95 * k)
            put("drums", skin_drum(50, 1.0, r, snap=0.15, body=0.26), at + 2.5 * BEAT, 0.7 * k)
        if p == "c":
            k = 0.75 + 0.25 * min(1.0, (b - I_C) / 6)
            put("drums", skin_drum(46, 1.2, r, snap=0.2, body=0.32), at, 0.95 * k)
            put("drums", skin_drum(50, 1.0, r, snap=0.2, body=0.26), at + 2.5 * BEAT, 0.7 * k)
            put("drums", skin_drum(78, 0.6, r, snap=0.25, body=0.14), at + 3 * BEAT, 0.45 * k, -0.4)
            put("drums", skin_drum(84, 0.6, r, snap=0.25, body=0.14), at + 3.5 * BEAT, 0.5 * k, 0.4)
            if b % 4 == 3:
                for i in range(6):
                    put("drums", skin_drum(70 + 8 * i, 0.5, r, snap=0.3, body=0.11), at + 2 * BEAT + i * EIGHTH / 1.5, 0.3 + 0.06 * i, (i - 2.5) / 4)

    # --- the tune: a far-off voice the first time, the top of the piano the second; strings and piano together at the height of it
    for rep, base in enumerate((I_B, I_B + 8)):
        for bar, beat, nm, held in TUNE_B:
            at = (base + bar) * BAR + beat * BEAT
            if rep == 1 and not ORIGINAL:
                # the same tune an octave up, strings and piano together, over the drums
                v = bowed(hz(nm) * 2, held * BEAT + 1.4, r, voices=5, spread=10.0, cutoff=3400.0, attack=0.35, release=1.4)
                put("lead", v, at, 0.34, 0.1)
                put("piano", old_piano(hz(nm) * 2, 6.0, r, hard=1.0), at + r.uniform(0, 0.02), 0.6, -0.2)
                put("piano", old_piano(hz(nm), 6.0, r, hard=0.85), at + r.uniform(0, 0.02), 0.4, 0.2)
            elif rep == 0:
                v = bowed(hz(nm), held * BEAT + 1.6, r, voices=3, spread=6.0, cutoff=1700.0, attack=0.5, release=1.6)
                put("lead", v, at, 0.20, -0.15)
            else:
                put("piano", old_piano(hz(nm), 6.0, r, hard=0.85), at + r.uniform(0, 0.02), 0.55, 0.2)
                put("piano", old_piano(hz(nm) * 2, 4.0, r, hard=0.6), at + r.uniform(0, 0.02), 0.22, 0.3)
    for bar, beat, nm, held in TUNE_C if ORIGINAL else [(bar, beat, nm, held) for bar, beat, nm, held in TUNE_C if bar >= 8]:
        at = (I_C + bar) * BAR + beat * BEAT
        v = bowed(hz(nm), held * BEAT + 1.4, r, voices=5, spread=10.0, cutoff=3400.0, attack=0.35, release=1.4)
        put("lead", v, at, 0.34, 0.1)
        put("piano", old_piano(hz(nm), 6.0, r, hard=1.0), at + r.uniform(0, 0.02), 0.6, -0.2)
    # the voice: somebody a long way off, on the fifth, joining for the second half of the second part and sagging at the end of the third
    v1 = far_voice(((0.0, 0, hz("F#5")), (2 * BAR, 1.5, hz("G5")), (4 * BAR, 2.0, hz("F#5")), (6 * BAR, 2.5, hz("E5"))), r)
    put("far", v1, (I_B + 8 if ORIGINAL else I_B) * BAR, 0.5, -0.4)
    v2 = far_voice(((0.0, 0, hz("B5")), (4 * BAR, 2.0, hz("C6")), (7 * BAR, 3.0, hz("A#5")), (9 * BAR, 4.0, hz("B5"))), r)
    put("far", v2, I_C * BAR, 0.6, 0.4)

    # --- before anything: one high thin note, and iron somewhere; iron again at each turn, and a door at the very end
    hi = t(4 * BAR + 4)
    glass = (np.sin(2 * np.pi * hz("F#6") * hi * (1 + 0.0006 * np.sin(2 * np.pi * 0.2 * hi))) + 0.3 * np.sin(2 * np.pi * hz("F#7") * hi)) * np.sin(np.pi * hi / hi[-1]) ** 2
    put("far", glass, 0.5, 0.10, 0.3)
    for at, f, g in ((2.0, 92.5, 0.5), (I_B * BAR - 0.1, 123.5, 0.5), (I_C * BAR, 61.7, 0.9), (I_OUT * BAR, 82.4, 0.6), (bars * BAR + 0.5, 61.7, 0.5)):
        put("far", struck_iron(f, 9.0, r), at, g, r.uniform(-0.5, 0.5))
    put("drums", ms.big_hit(r, 31.0), I_C * BAR, 0.8)
    put("far", lp(slam_dry(4410), 700, 1), bars * BAR + 3.5, 0.6, -0.3)

    piano = tape(piano, r)
    bus["piano"][0] += piano * 0.75 + piano_hi * 0.45
    bus["piano"][1] += piano * 0.68 + piano_hi * 0.62

    ir = (ms.reverb_ir(5.5, 2100, 0.030), ms.reverb_ir(5.5, 2100, 0.037))
    mix = {"piano": (0.45, 0.50), "strings": (0.45, 0.55), "lead": (0.55, 0.55), "drums": (0.22, 0.60), "far": (0.88, 0.22)}
    for name, (wet, gain) in mix.items():
        for ch, out in ((0, L), (1, R)):
            x = bus[name][ch]
            w = fftconvolve(x, ir[ch])[:n]
            k = np.abs(x).max() / (np.abs(w).max() + 1e-9)
            out += (x * (1 - wet) + w * k * wet) * gain

    fade = np.minimum((dur - tt) / 5.0, 1.0)
    peak = max(np.abs(L).max(), np.abs(R).max())
    L = np.tanh(hp(L, 22) / peak * 1.7) * fade
    R = np.tanh(hp(R, 22) / peak * 1.7) * fade
    x = np.stack([L, R], axis=1)
    x = x / np.abs(x).max() * 0.88
    path = os.path.join(OUT, "the_stairs_only_go_down_original.wav" if ORIGINAL else "the_stairs_only_go_down.wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
    print("done ->", os.path.abspath(path), "%.0f s" % dur)


if __name__ == "__main__":
    main()
