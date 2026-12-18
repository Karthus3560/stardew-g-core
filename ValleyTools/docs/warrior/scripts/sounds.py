"""The Onionlings' own sounds, made by code: a voice each, a talk blip each, footsteps, a yawn and small accents.

Nothing is sampled and no AI is used: every sound is built here from sine waves, shaped noise and a small
"vowel" voice (a pitch with a few harmonics, weighted like a mouth shape).

    python sounds.py OUT_DIR

Writes 44.1 kHz mono 16-bit WAV files and sounds.json (what each file is for).
"""
import json, os, sys, wave
import numpy as np

SR = 44100
rng = np.random.default_rng(7)

def T(dur):
    return np.arange(int(SR * dur)) / SR

def line(points, dur):
    """Piecewise-linear curve through [(time 0..1, value)] over dur seconds."""
    t = np.linspace(0, 1, int(SR * dur))
    return np.interp(t, [p[0] for p in points], [p[1] for p in points])

def env(dur, attack=0.01, release=0.05, hold=1.0, curve=1.0):
    n = int(SR * dur)
    e = np.full(n, hold)
    a, r = max(1, int(SR * attack)), max(1, int(SR * release))
    e[:a] *= np.linspace(0, 1, a)
    e[-r:] *= np.linspace(1, 0, r) ** curve
    return e

def decay(dur, half, attack=0.003):
    t = T(dur)
    e = 0.5 ** (t / half)
    a = max(1, int(SR * attack))
    e[:a] *= np.linspace(0, 1, a)
    e[-64:] *= np.linspace(1, 0, 64)
    return e

def sine(freq, dur=None):
    f = np.full(int(SR * dur), float(freq)) if np.isscalar(freq) else freq
    return np.sin(2 * np.pi * np.cumsum(f) / SR)

def noise(dur, lo, hi):
    """Noise that only has sound between lo and hi Hz."""
    n = int(SR * dur)
    spec = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / SR)
    gain = 1 / (1 + (lo / np.maximum(f, 1)) ** 6) / (1 + (f / hi) ** 6)
    x = np.fft.irfft(spec * gain, n)
    return x / (np.abs(x).max() + 1e-9)

VOWELS = {  # mouth shapes: (first, second resonance in Hz, how strong the second is)
    "mm": (300, 1100, 0.10), "oo": (400, 950, 0.35), "oh": (600, 1100, 0.5), "ah": (950, 1600, 0.6),
    "uh": (700, 1350, 0.45), "eh": (650, 2300, 0.5), "ee": (380, 3000, 0.55),
}

def voice(pitch, vowels, dur, breath=0.03, rough=0.0, vibrato=0.0):
    """pitch: [(time, Hz)]; vowels: [(time, name)]. A small round voice."""
    f0 = line(pitch, dur)
    n = len(f0)
    t = np.arange(n) / SR
    if vibrato:
        f0 = f0 * (1 + vibrato * np.sin(2 * np.pi * 5.5 * t) * np.linspace(0, 1, n))
    tt = np.linspace(0, 1, n)
    F1 = np.interp(tt, [v[0] for v in vowels], [VOWELS[v[1]][0] for v in vowels])
    F2 = np.interp(tt, [v[0] for v in vowels], [VOWELS[v[1]][1] for v in vowels])
    G2 = np.interp(tt, [v[0] for v in vowels], [VOWELS[v[1]][2] for v in vowels])
    phase = 2 * np.pi * np.cumsum(f0) / SR
    out = np.zeros(n)
    for k in range(1, 24):
        fk = k * f0
        if fk.min() > 9000:
            break
        g = np.exp(-0.5 * ((fk - F1) / (120 + 0.25 * F1)) ** 2) + G2 * np.exp(-0.5 * ((fk - F2) / (180 + 0.12 * F2)) ** 2) + 0.03
        g = g * (fk < 9000) / k ** 0.6
        out += g * np.sin(k * phase)
    out /= np.abs(out).max() + 1e-9
    if rough:
        out *= 1 - rough * (0.5 + 0.5 * np.sin(2 * np.pi * 68 * t))
    if breath:
        out += breath * noise(dur, 1500, 6000)[:n]
    return out

def bloop(f_from, f_to, dur, half):
    """A water-drop note: the pitch slides while it fades."""
    f = f_from + (f_to - f_from) * (np.linspace(0, 1, int(SR * dur)) ** 0.6)
    return sine(f) * decay(dur, half)

def bell(freq, dur, half, partials=((1, 1.0), (2.76, 0.45), (5.4, 0.25), (8.93, 0.12))):
    out = np.zeros(int(SR * dur))
    for ratio, amp in partials:
        if freq * ratio < 16000:
            out += amp * sine(freq * ratio, dur) * decay(dur, half / ratio ** 0.7)
    return out

def mix(dur, *parts):
    """parts: (start seconds, samples, gain)."""
    out = np.zeros(int(SR * dur) + 1)
    for start, x, gain in parts:
        i = int(SR * start)
        x = x[:len(out) - i]
        out[i:i + len(x)] += gain * x
    return out

def soft(x, drive=1.4):
    return np.tanh(x * drive) / np.tanh(drive)

# ---------------- the ten voices ----------------

def v_pumpkin():
    a = voice([(0, 190), (1, 196)], [(0, "mm"), (1, "mm")], 0.30, breath=0.02) * env(0.30, 0.04, 0.10)
    b = voice([(0, 240), (0.3, 250), (1, 238)], [(0, "mm"), (1, "oo")], 0.46, breath=0.02, vibrato=0.012) * env(0.46, 0.05, 0.22)
    return mix(0.84, (0, a, 0.9), (0.34, b, 1.0))

def v_chive():
    c = lambda lo, hi: voice([(0, lo), (0.7, hi), (1, hi * 0.97)], [(0, "eh"), (1, "ee")], 0.085) * env(0.085, 0.006, 0.03)
    return mix(0.26, (0, c(720, 1040), 0.9), (0.12, c(820, 1180), 1.0))

def v_bluebell():
    v = voice([(0, 400), (0.5, 600), (1, 640)], [(0, "oo"), (1, "oh")], 0.22, breath=0.015) * env(0.22, 0.012, 0.12)
    return mix(0.36, (0, v, 0.8), (0.0, bloop(520, 980, 0.20, 0.05), 0.55), (0.17, bloop(900, 1500, 0.14, 0.035), 0.25))

def v_honey():
    t = T(0.52)
    v = voice([(0, 330), (0.45, 336), (0.55, 392), (1, 396)], [(0, "ah"), (0.5, "oh"), (1, "mm")], 0.52, breath=0.02, vibrato=0.01)
    v *= 1 - 0.22 * (0.5 + 0.5 * np.sin(2 * np.pi * 27 * t))          # a little buzz, for the bees
    return v * env(0.52, 0.03, 0.2)

def v_radish():
    v = voice([(0, 215), (0.25, 205), (1, 150)], [(0, "mm"), (0.3, "uh"), (1, "mm")], 0.19, breath=0.05, rough=0.35) * env(0.19, 0.008, 0.07)
    puff = noise(0.12, 600, 3000) * decay(0.12, 0.025)
    return mix(0.24, (0, v, 1.0), (0.05, puff, 0.22))

def v_juniper():
    dur = 0.62
    f = line([(0, 392), (0.5, 396), (0.62, 440), (1, 438)], dur)
    tone = sine(f) + 0.22 * sine(3 * f) + 0.06 * sine(5 * f)             # hollow, like a wooden flute
    air = noise(dur, 900, 4500) * 0.10
    return (tone / 1.3 + air) * env(dur, 0.07, 0.25) * (1 + 0.04 * np.sin(2 * np.pi * 5 * T(dur))[:len(f)])

def v_amethyst():
    sigh = voice([(0, 390), (0.2, 400), (1, 255)], [(0, "ah"), (0.5, "oh"), (1, "mm")], 0.60, breath=0.10) * env(0.60, 0.06, 0.35, curve=1.5)
    return mix(1.5, (0, sigh, 0.8), (0.42, bell(1568, 1.0, 0.16), 0.30), (0.50, bell(2093, 0.9, 0.12), 0.16))

def v_coral():
    pops = [(0.00, 560, 1050), (0.10, 700, 1320), (0.19, 880, 1650)]
    v = voice([(0, 620), (1, 760)], [(0, "oh"), (1, "ah")], 0.10) * env(0.10, 0.008, 0.05)
    return mix(0.42, (0.02, v, 0.45), (0.21, v, 0.35), *[(s, bloop(a, b, 0.11, 0.028), 0.8) for s, a, b in pops])

def v_tide():
    v = voice([(0, 147), (1, 139)], [(0, "oo"), (1, "mm")], 0.34, breath=0.01) * env(0.34, 0.04, 0.2)
    return mix(0.5, (0, bloop(170, 250, 0.42, 0.10), 0.9), (0.02, v, 0.5))

def v_prism():
    notes = [1047, 1319, 1568, 2093]
    v = voice([(0, 660), (1, 880)], [(0, "eh"), (1, "ee")], 0.20) * env(0.20, 0.015, 0.12)
    return mix(1.1, (0, v, 0.45), *[(0.05 + 0.055 * i, bell(f, 0.8, 0.11, ((1, 1.0), (2, 0.3), (3.01, 0.12))), 0.42) for i, f in enumerate(notes)])

# one short syllable each, for speech bubbles: the mod plays a few in a row at slightly different pitches
def blip(pitch, vowel_a, vowel_b, dur=0.075, **k):
    return voice([(0, pitch), (0.6, pitch * 1.07), (1, pitch * 1.02)], [(0, vowel_a), (1, vowel_b)], dur, **k) * env(dur, 0.006, 0.03)

BLIPS = {
    "pumpkin": lambda: blip(215, "mm", "oh", 0.11), "chive": lambda: blip(900, "eh", "ee", 0.055),
    "bluebell": lambda: blip(560, "oo", "oh", 0.075), "honey": lambda: blip(370, "ah", "oh", 0.085),
    "radish": lambda: blip(185, "uh", "mm", 0.08, rough=0.3, breath=0.05), "juniper": lambda: blip(410, "oh", "oo", 0.10),
    "amethyst": lambda: blip(320, "ah", "mm", 0.12, breath=0.08), "coral": lambda: blip(700, "ah", "eh", 0.06),
    "tide": lambda: blip(150, "oo", "mm", 0.13), "prism": lambda: blip(780, "ee", "eh", 0.065),
}

# ---------------- footsteps, yawn, accents ----------------

def step(bright=1.0):
    """A soft pat on grass: a leafy rustle with a tiny thump under it."""
    leaf = noise(0.07, 1300 * bright, 5200 * bright) * decay(0.07, 0.012)
    thump = sine(line([(0, 170), (1, 95)], 0.06)) * decay(0.06, 0.014)
    return mix(0.08, (0, leaf, 0.7), (0, thump, 0.5))

def step_heavy():
    thump = sine(line([(0, 120), (1, 58)], 0.13)) * decay(0.13, 0.03)
    grit = noise(0.09, 300, 2200) * decay(0.09, 0.016)
    return soft(mix(0.14, (0, thump, 1.0), (0, grit, 0.45)))

def yawn():
    v = voice([(0, 290), (0.3, 420), (0.45, 410), (1, 215)], [(0, "mm"), (0.3, "ah"), (0.7, "oh"), (1, "mm")], 0.95, breath=0.09)
    return v * env(0.95, 0.10, 0.45, curve=1.4)

def a_plink():        # Bluebell: a droplet
    return mix(0.42, (0, bloop(1250, 2100, 0.16, 0.035), 0.9), (0.14, bloop(900, 1500, 0.18, 0.04), 0.35))

def a_chime():        # Amethyst: a crystal
    return mix(1.3, (0, bell(1760, 1.2, 0.20), 0.6), (0.07, bell(2637, 1.0, 0.14), 0.3))

def a_stomp():        # Radish: both feet
    return mix(0.36, (0, step_heavy(), 1.0), (0.17, step_heavy(), 0.85))

def a_lantern():      # Pumpkin: the lantern glows
    glow = lambda f: (sine(f, 0.9) + 0.3 * sine(2 * f, 0.9)) * env(0.9, 0.18, 0.5, curve=1.6)
    return mix(1.2, (0, glow(659), 0.5), (0.22, glow(880), 0.45), (0, noise(1.1, 3000, 9000) * env(1.1, 0.3, 0.6), 0.03))

def a_tada():         # Chive: found something
    tri = lambda f, d: (sine(f, d) + sine(3 * f, d) / 9 + sine(5 * f, d) / 25) * decay(d, 0.07)
    return mix(0.6, (0, tri(784, 0.14), 0.6), (0.08, tri(1047, 0.14), 0.6), (0.16, tri(1319, 0.40), 0.7))

def a_bee():          # Honey: a bee comes by
    dur = 0.7
    t = T(dur)
    f = 205 * (1 + 0.06 * np.sin(2 * np.pi * 3.1 * t) + 0.02 * np.sin(2 * np.pi * 11 * t))
    ph = 2 * np.pi * np.cumsum(f) / SR
    buzz = sum(np.sin(k * ph) / k for k in range(1, 14)) * (0.6 + 0.4 * np.sin(2 * np.pi * 31 * t))
    spec = np.fft.rfft(buzz)
    fr = np.fft.rfftfreq(len(buzz), 1 / SR)
    buzz = np.fft.irfft(spec / (1 + (fr / 2600) ** 4), len(buzz))
    return buzz / np.abs(buzz).max() * env(dur, 0.22, 0.3) * np.linspace(0.6, 1, len(t))

def a_knock():        # Juniper: a thank-you knock on the trunk
    k = lambda f: (sine(f, 0.09) * 0.8 + noise(0.09, f * 0.8, f * 2.4) * 0.5) * decay(0.09, 0.012)
    return mix(0.36, (0, k(620), 0.9), (0.15, k(540), 0.75))

def a_shell():        # Coral: the sea in a shell
    dur = 1.4
    parts = [noise(dur, lo, hi) * env(dur, a, r, curve=1.3) for lo, hi, a, r in ((250, 900, 0.5, 0.7), (700, 2400, 0.7, 0.5), (1800, 5000, 0.85, 0.4))]
    return (parts[0] * 0.8 + parts[1] * 0.5 + parts[2] * 0.2) * (1 + 0.15 * np.sin(2 * np.pi * 0.9 * T(dur)))

def a_splash():       # Tide: the catch
    sp = noise(0.35, 1500, 9000) * decay(0.35, 0.06)
    return mix(0.55, (0, sp, 0.6), (0.05, bloop(420, 760, 0.16, 0.04), 0.5), (0.18, bloop(700, 1200, 0.13, 0.03), 0.3), (0.27, bloop(950, 1700, 0.11, 0.025), 0.2))

def a_sparkle():      # Prism: the rainbow burst
    parts = [(float(s), bell(float(f), 0.5, 0.07, ((1, 1.0), (2.01, 0.25))), float(g))
             for s, f, g in zip(np.sort(rng.uniform(0, 0.5, 11)), rng.choice([1568, 1760, 2093, 2349, 2637, 3136, 3520], 11), rng.uniform(0.2, 0.42, 11))]
    return mix(1.1, *parts)

WHO = ["pumpkin", "chive", "bluebell", "honey", "radish", "juniper", "amethyst", "coral", "tide", "prism"]
VOICES = dict(zip(WHO, [v_pumpkin, v_chive, v_bluebell, v_honey, v_radish, v_juniper, v_amethyst, v_coral, v_tide, v_prism]))
ACCENTS = {"pumpkin": ("lantern", a_lantern, "The lantern glows"), "chive": ("tada", a_tada, "Found something"),
           "bluebell": ("plink", a_plink, "A droplet"), "honey": ("bee", a_bee, "A bee comes by"),
           "radish": ("stomp", a_stomp, "Stomp"), "juniper": ("knock", a_knock, "A thank-you knock on the trunk"),
           "amethyst": ("chime", a_chime, "A crystal"), "coral": ("shell", a_shell, "The sea in a shell"),
           "tide": ("splash", a_splash, "The catch"), "prism": ("sparkle", a_sparkle, "Rainbow burst")}

def save(path, x, peak, loud=0.19):
    """Scaled so neither the peak nor the average loudness goes over its limit: a steady hum is as loud as a short chirp."""
    x = np.asarray(x, dtype=float)
    x = x * min(peak / (np.abs(x).max() + 1e-9), loud / (np.sqrt((x ** 2).mean()) + 1e-9))
    fade = min(len(x) // 4, 220)
    x[-fade:] *= np.linspace(1, 0, fade)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    return round(len(x) / SR, 2)

if __name__ == "__main__":
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    files = {}
    def add(name, x, peak, what):
        files[name] = {"file": name + ".wav", "seconds": save(os.path.join(out, name + ".wav"), x, peak), "for": what}
    for who in WHO:
        add("voice_" + who, VOICES[who](), 0.70, f"{who}: its call, in place of the Junimo meep")
        add("blip_" + who, BLIPS[who](), 0.55, f"{who}: one syllable; a few in a row while a speech bubble shows")
        name, fn, what = ACCENTS[who]
        add(name, fn(), 0.60, f"{who}: {what}")
    add("step1", step(1.0), 0.30, "footstep on grass")
    add("step2", step(0.8), 0.30, "footstep on grass, a little duller")
    add("step_heavy", step_heavy(), 0.42, "Radish's footstep")
    add("yawn", yawn(), 0.60, "bedtime and wake-up; pitched per Onionling in the mod")
    json.dump(files, open(os.path.join(out, "sounds.json"), "w", encoding="utf-8", newline="\n"), indent=1)
    print(len(files), "sounds,", round(sum(f["seconds"] for f in files.values()), 1), "seconds in all")
