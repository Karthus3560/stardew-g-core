"""Sir Shallot's sounds, synthesised the same way as the Onionlings' (sounds.py): no samples, no AI audio.

    python warrior_sounds.py OUT_DIR      -> *.ogg (needs ffmpeg) and sounds.json
"""
import json, os, subprocess, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sounds as Z
from sounds import SR, voice, env, decay, noise, sine, mix, soft, line

def v_voice():       # a short, chesty "HA!"
    v = voice([(0, 235), (0.2, 300), (1, 190)], [(0, "uh"), (0.25, "ah"), (1, "uh")], 0.21, breath=0.05, rough=0.28) * env(0.21, 0.006, 0.08)
    return mix(0.25, (0, v, 1.0), (0, noise(0.06, 500, 2500) * decay(0.06, 0.012), 0.25))

def v_blip():
    return Z.blip(225, "ah", "uh", 0.085, rough=0.25, breath=0.04)

def v_laugh():       # five falling "ha"s, the last one longest
    parts = []
    for i, (hz, dur) in enumerate(((320, 0.085), (300, 0.085), (275, 0.085), (250, 0.09), (215, 0.16))):
        ha = voice([(0, hz * 1.08), (1, hz * 0.9)], [(0, "ah"), (1, "uh")], dur, breath=0.06, rough=0.25) * env(dur, 0.005, dur * 0.5)
        parts.append((i * 0.135, ha, 1.0 - 0.07 * i))
    return mix(0.75, *parts)

def a_shing():       # a cloth along the blade, then the ring
    dur = 0.62
    glide = line([(0, 0.93), (0.1, 1.0), (1, 1.0)], dur)
    ring = sum(amp * sine(2150 * ratio * glide) * decay(dur, 0.11 / ratio ** 0.5)
               for ratio, amp in ((1, 1.0), (1.48, 0.6), (2.11, 0.45), (2.93, 0.3), (3.7, 0.18)))
    scrape = noise(0.2, 3500, 11000) * line([(0, 0.0), (0.7, 1.0), (1, 0.0)], 0.2)
    return mix(dur, (0, scrape, 0.35), (0.14, ring[:int(SR * (dur - 0.14))], 0.9))

def v_cast():        # a tiny, very serious war cry: "hup... HYAAAH!", with a small ring as the spell goes off
    hup = voice([(0, 520), (1, 560)], [(0, "uh"), (1, "uh")], 0.07, breath=0.05, rough=0.15) * env(0.07, 0.005, 0.03)
    cry = voice([(0, 600), (0.18, 840), (0.7, 800), (1, 690)], [(0, "ee"), (0.2, "ah"), (1, "ah")], 0.52, breath=0.04, rough=0.22, vibrato=0.035) \
        * env(0.52, 0.012, 0.16)
    ting = Z.bell(1975, 0.4, 0.08) + 0.5 * Z.bell(2960, 0.4, 0.06)
    return mix(0.86, (0, hup, 0.7), (0.13, cry, 1.0), (0.24, ting, 0.22))

def thump(hz=92.0, dur=0.3):
    f = hz * (0.6 + 0.4 * 0.5 ** (np.arange(int(SR * dur)) / SR / 0.03))
    return mix(dur, (0, sine(f) * decay(dur, 0.06), 1.0), (0, noise(0.05, 80, 900) * decay(0.05, 0.01), 0.5))

def horn_note(hz, dur):
    scoop = line([(0, 0.95), (0.12, 1.0), (1, 1.0)], dur)
    swell = env(dur, 0.09, 0.18)
    out = sum((1.0 / k) * (swell ** (1 + 0.25 * k)) * sine(hz * k * scoop) for k in range(1, 11))
    return soft(out * 0.9, 1.6) + noise(dur, 300, 1800) * swell * 0.03

def a_horn():        # a drum, then a two-note war horn: down they go
    return mix(1.55, (0, thump(), 0.9), (0.08, horn_note(146.8, 0.5), 0.8), (0.52, horn_note(220.0, 0.95), 1.0), (0.5, thump(80), 0.5))

def a_drum():        # the plain version: three drum beats
    return mix(0.75, (0, thump(), 1.0), (0.2, thump(), 0.8), (0.4, thump(74, 0.34), 1.0))

SOUNDS = [("voice", v_voice, 0.70, "Its call, in place of a Junimo meep: when it notices the player, and with the salute."),
          ("blip", v_blip, 0.55, "One syllable; a few in a row while its speech shows (4 to 7, about 95 ms apart, pitch spread 2 semitones)."),
          ("laugh", v_laugh, 0.65, "With the laugh pose, for the friendly insults."),
          ("shing", a_shing, 0.50, "With fidget1 (polishing), on the frame where the blade glints."),
          ("cast", v_cast, 0.65, "The spell: start it with the cast pose. The cry peaks about 0.25 s in; the pose's castHit step is about 0.8 s in, so start the sound about 0.5 s after the pose starts, or at the start if you prefer the cry to lead."),
          ("horn", a_horn, 0.70, "Optional, older departure sound: a drum and a two-note war horn."),
          ("drum", a_drum, 0.70, "Optional: three drum beats.")]

if __name__ == "__main__":
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    files = {}
    for name, fn, peak, what in SOUNDS:
        wav = os.path.join(out, name + ".wav")
        x = np.asarray(fn(), dtype=float)
        secs = Z.save(wav, x.copy(), peak)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", wav, "-c:a", "libvorbis", "-q:a", "5", os.path.join(out, name + ".ogg")], check=True)
        os.remove(wav)
        assert np.isfinite(x).all()
        files[name] = {"file": name + ".ogg", "seconds": secs, "for": what}
        print(name, secs, "s")
    rules = {"note": "The Junimo way: no footsteps, no working sounds, text is silent apart from the talk syllables. One voice timer for it: 400 ticks (about 7 s) between voice or laugh; shing at most once per 720 ticks (12 s); the horn only on departure.",
             "voiceGapTicks": 400, "accentGapTicks": 720,
             "talk": {"syllablesFrom": 4, "syllablesTo": 7, "gapMs": 95, "spreadSemitones": 2}, "files": files}
    json.dump(rules, open(os.path.join(out, "sounds.json"), "w", encoding="utf-8", newline="\n"), indent=1)
