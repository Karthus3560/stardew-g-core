"""Synthesizes Fear and Hunger's sounds from scratch (no samples, so no licences to worry about).
Writes 22 kHz mono 16-bit WAVs to FearAndHunger/assets/sounds.

  fh_rise      a low swell and a wet crackle as a shadow rises from its pool
  fh_screech   the dash: a detuned, falling shriek
  fh_hit       a thud, a crunch and a breathy tail when a shadow hits you and bursts
  fh_vanish    a reversed whoosh as a shadow sinks or is gone
  fh_growl     the Gore Crawler's low wet growl
  fh_whisper   unintelligible whispering (for chat threats)
  fh_heart     a single heavy heartbeat
  fh_rats      a skittering rat swarm with squeaks

python tools/fh_sounds.py
"""
import wave
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / 'FearAndHunger' / 'assets' / 'sounds'
SR = 22050
rng = np.random.default_rng(13)


def t(sec):
    return np.arange(int(SR * sec)) / SR


def env(n, attack, release, curve=2.0):
    e = np.ones(n)
    a, r = int(attack * SR), int(release * SR)
    if a:
        e[:a] = np.linspace(0, 1, a) ** curve
    if r:
        e[-r:] *= np.linspace(1, 0, r) ** curve
    return e


def lowpass(x, cutoff):
    """One-pole low-pass; cutoff may be an array (moving filter)."""
    cutoff = np.broadcast_to(cutoff, x.shape)
    a = 1 - np.exp(-2 * np.pi * cutoff / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc)
        y[i] = acc
    return y


def bandpass(x, lo, hi):
    return lowpass(x, hi) - lowpass(x, lo)


def noise(sec):
    return rng.uniform(-1, 1, int(SR * sec))


def reverb(x, sec=0.8, mix=0.35):
    """A cheap room: a few decaying echoes at prime-ish delays."""
    taps = ((0.031, 0.5), (0.047, 0.42), (0.067, 0.35), (0.089, 0.3), (0.113, 0.25), (0.149, 0.2))
    out = np.concatenate([x, np.zeros(int(SR * (sec + 0.149 * 5)) + 1)])
    for delay, gain in taps:
        d = int(delay * SR)
        for k in range(1, 6):
            out[d * k: d * k + len(x)] += x * (gain ** k) * mix
    return out[: len(x) + int(SR * sec)]


def drive(x, k):
    return np.tanh(x * k) / np.tanh(k)


def save(name, x, gain=0.9):
    x = x / (np.max(np.abs(x)) + 1e-9) * gain
    pcm = (x * 32767).astype(np.int16)
    OUT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT / f'{name}.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def rise():
    s = t(1.3)
    sub = np.sin(2 * np.pi * (38 + 14 * s) * s) * env(len(s), 0.9, 0.3)
    swell = lowpass(noise(1.3), 120 + 900 * (s / s[-1]) ** 2) * env(len(s), 1.0, 0.25) * 2.5
    crackle = (rng.random(len(s)) < 0.004 * (s / s[-1]) ** 2) * rng.uniform(-1, 1, len(s))
    crackle = lowpass(crackle, 3000) * 6
    return reverb(sub * 0.9 + swell + crackle, 0.6, 0.3)


def screech():
    s = t(0.75)
    f = 1450 - 900 * (s / s[-1]) ** 0.7                      # falling pitch
    x = sum(np.sin(2 * np.pi * np.cumsum(f * m) / SR + 3 * np.sin(2 * np.pi * 37 * s)) for m in (1, 1.06, 1.48, 2.02))
    x += bandpass(noise(0.75), 1500, 5000) * 1.5
    x = drive(x * env(len(s), 0.02, 0.35, 1.5), 3)
    return reverb(x, 0.7, 0.3)


def hit():
    s = t(0.55)
    thud = np.sin(2 * np.pi * (90 * np.exp(-s * 9) + 40) * s) * np.exp(-s * 10) * 1.6
    crunch = lowpass(noise(0.55), 2500) * np.exp(-s * 18) * 1.4
    breath = bandpass(noise(0.55), 300, 1600) * env(len(s), 0.05, 0.4) * 0.7
    return reverb(drive(thud + crunch, 2) + breath, 0.9, 0.35)


def vanish():
    s = t(0.8)
    x = bandpass(noise(0.8), 200, 400 + 3000 * (1 - s / s[-1])) * env(len(s), 0.5, 0.05, 3)
    return reverb(x[::-1] * 2, 0.5, 0.3)


def growl():
    s = t(1.2)
    f = 62 + 10 * np.sin(2 * np.pi * 3.3 * s) + 6 * rng.standard_normal(len(s)).cumsum() / 300
    saw = 2 * ((np.cumsum(f) / SR) % 1) - 1
    am = 0.6 + 0.4 * np.abs(np.sin(2 * np.pi * 7.5 * s + rng.uniform(0, 6)))
    wet = bandpass(noise(1.2), 400, 1400) * (rng.random(len(s)) < 0.02) * 4
    x = lowpass(drive(saw * am, 4), 900) * env(len(s), 0.15, 0.35) + lowpass(wet, 1500)
    return reverb(x, 0.6, 0.3)


def whisper():
    s = t(1.8)
    x = np.zeros(len(s))
    pos = 0.05
    while pos < 1.6:                                          # syllable-like bursts of shaped breath
        ln = rng.uniform(0.07, 0.22)
        a, b = int(pos * SR), int((pos + ln) * SR)
        burst = bandpass(noise(ln), rng.uniform(900, 1800), rng.uniform(2500, 5500))[: b - a]
        x[a:a + len(burst)] += burst * env(len(burst), 0.02, ln * 0.6) * rng.uniform(0.5, 1)
        if rng.random() < 0.4:                                # a hissed "s"
            sl = int(0.08 * SR)
            x[b:b + sl] += bandpass(noise(0.08), 4500, 9000)[: len(x[b:b + sl])] * 0.6
        pos += ln + rng.uniform(0.03, 0.12)
    return reverb(x, 1.0, 0.45)


def heart():
    s = t(0.7)
    beat = lambda at, amp: np.where(s >= at, np.sin(2 * np.pi * 52 * (s - at)) * np.exp(-(s - at) * 22) * amp, 0)
    return lowpass(beat(0.0, 1.0) + beat(0.22, 0.7), 300)


def rats():
    s = t(1.6)
    x = lowpass(noise(1.6) * (rng.random(len(s)) < 0.03), 6000) * 2       # claws skittering
    for _ in range(9):                                                    # squeaks
        at = rng.uniform(0, 1.35); ln = rng.uniform(0.05, 0.12)
        a = int(at * SR); n = int(ln * SR); ss = np.arange(n) / SR
        f0 = rng.uniform(2600, 4200)
        sq = np.sin(2 * np.pi * np.cumsum(f0 + 900 * np.sin(2 * np.pi * 30 * ss)) / SR) * env(n, 0.01, ln * 0.7)
        x[a:a + n] += sq * 0.6
    return reverb(x * env(len(s), 0.1, 0.3), 0.3, 0.2)


# ---------------------------------------------------------------- voices (additive formant synthesis)

VOWELS = {'a': (800, 1200, 2500), 'e': (400, 2300, 2900), 'i': (280, 2600, 3200), 'o': (450, 800, 2600), 'u': (325, 700, 2500)}


def voice(f0, vowels, n, breath=0.15, harmonics=48):
    """f0: array of pitch per sample; vowels: array (n,3) of formants per sample."""
    out = np.zeros(n)
    phase = 2 * np.pi * np.cumsum(f0) / SR
    for k in range(1, harmonics + 1):
        fk = f0 * k
        amp = np.zeros(n)
        for j, bw in enumerate((90, 120, 180)):
            amp += np.exp(-((fk - vowels[:, j]) / bw) ** 2) * (1.0, 0.6, 0.35)[j]
        amp *= (fk < SR / 2 - 500) / k ** 0.6
        out += amp * np.sin(k * phase + rng.uniform(0, 6))
    out += bandpass(rng.uniform(-1, 1, n), 1500, 6000) * breath
    return out


def vowel_path(seq, n):
    pts = np.array([VOWELS[v] for v in seq], float)
    idx = np.linspace(0, len(seq) - 1, n)
    return np.stack([np.interp(idx, np.arange(len(seq)), pts[:, j]) for j in range(3)], axis=1)


def scream(base, seq, sec):
    s = t(sec); n = len(s); u = s / s[-1]
    f0 = base * (0.8 + 0.5 * np.sin(np.pi * u ** 0.6)) * (1 + 0.05 * np.sin(2 * np.pi * 6.5 * s)) * (1 + 0.02 * rng.standard_normal(n).cumsum() / 80)
    x = voice(f0, vowel_path(seq, n), n, 0.5)
    x = drive(x * env(n, 0.05, sec * 0.45, 1.2), 2.5)
    return reverb(x, 1.2, 0.45)


def moan(base, seq, sec):
    s = t(sec); n = len(s); u = s / s[-1]
    f0 = base * (1.1 - 0.35 * u) * (1 + 0.03 * np.sin(2 * np.pi * 4 * s))
    x = voice(f0, vowel_path(seq, n), n, 0.25) * env(n, 0.5, sec * 0.5, 1.5)
    return reverb(lowpass(x, 2500), 1.4, 0.5)


def laugh(base, count):
    parts = []
    for i in range(count):
        ln = rng.uniform(0.09, 0.14); n = int(ln * SR)
        f0 = np.full(n, base * (1.15 - i * 0.05) * rng.uniform(0.95, 1.05)) * (1 - 0.15 * np.linspace(0, 1, n))
        syl = voice(f0, vowel_path('aa', n), n, 0.35) * env(n, 0.01, ln * 0.6)
        h = bandpass(noise(0.05), 1200, 5000) * env(int(0.05 * SR), 0.005, 0.04) * 0.6
        parts += [h, syl, np.zeros(int(rng.uniform(0.04, 0.09) * SR))]
    return reverb(np.concatenate(parts), 1.6, 0.55)


def babble(base, sec, reverse=False):
    """Muffled voices talking behind a wall; you almost catch the words."""
    s = t(sec); n = len(s)
    syll = max(3, int(sec * 5))
    seq = ''.join(rng.choice(list('aeiou'), syll))
    f0 = base * (1 + 0.15 * np.sin(2 * np.pi * rng.uniform(0.5, 1.5) * s) + 0.08 * np.sin(2 * np.pi * 5 * s))
    gate = np.repeat(rng.uniform(0.2, 1, syll), int(np.ceil(n / syll)))[:n]
    x = voice(f0, vowel_path(seq, n), n, 0.2) * lowpass(gate, 18)
    x = lowpass(x, 1100) * env(n, 0.2, 0.4)
    if reverse:
        x = x[::-1]
    return reverb(x, 1.0, 0.5)


def variants():
    global rng
    out = {}
    def make(name, fns, gain):
        for i, fn in enumerate(fns, 1):
            out[f'{name}_{i}'] = (fn, gain)
    make('fh_scream', [lambda: scream(650, 'aae', 1.6), lambda: scream(380, 'aao', 1.4), lambda: scream(900, 'eia', 1.2)], 0.8)
    make('fh_moan', [lambda: moan(120, 'oou', 2.6), lambda: moan(95, 'aou', 2.2)], 0.8)
    make('fh_laugh', [lambda: laugh(420, 7), lambda: laugh(560, 5)], 0.7)
    make('fh_voices', [lambda: babble(140, 2.4), lambda: babble(190, 2.0, True), lambda: babble(115, 2.8), lambda: babble(230, 1.8, True)], 0.7)
    make('fh_whisper', [whisper, whisper, whisper], 0.6)
    make('fh_screech', [screech, lambda: drive(scream(1100, 'iie', 0.8), 3), lambda: scream(500, 'aea', 0.9)], 0.75)
    make('fh_hit', [hit, hit, lambda: np.concatenate([hit()[: int(0.3 * SR)], scream(700, 'ae', 0.5)])], 0.9)
    make('fh_rise', [rise, lambda: np.concatenate([rise()[: int(0.9 * SR)] , moan(80, 'ou', 1.0)])], 0.8)
    make('fh_vanish', [vanish, vanish], 0.7)
    make('fh_growl', [growl, growl], 0.85)
    make('fh_heart', [heart], 0.9)
    make('fh_rats', [rats, rats], 0.6)
    return out


def main():
    for f in OUT.glob('*.wav'):
        f.unlink()
    for name, (fn, gain) in variants().items():
        save(name, fn(), gain)
    print('wrote', len(list(OUT.glob('*.wav'))), 'sounds to', OUT)


if __name__ == '__main__':
    main()
