"""Synthesizes the sound effects and ambience into Assets/Sfx. Requires numpy and ffmpeg.

Usage (from the project root): python tools/make_sfx.py [name ...]     (only those files; all without names)
"""
import subprocess
import sys
import tempfile
import wave
from pathlib import Path

import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets" / "Sfx"
rng = np.random.default_rng(11)


def t_axis(seconds):
    return np.arange(int(seconds * SR)) / SR


def fade(x, attack=0.003, release=0.04):
    a, r = int(attack * SR), int(release * SR)
    x[:a] *= np.linspace(0, 1, a)
    x[-r:] *= np.linspace(1, 0, r)
    return x


def band(x, low, high):
    """Soft-edged band-pass in the frequency domain (circular, so loops stay seamless)."""
    f = np.fft.rfftfreq(len(x), 1 / SR)
    gain = 1 / (1 + (low / np.maximum(f, 1)) ** 4) / (1 + (f / high) ** 4)
    y = np.fft.irfft(np.fft.rfft(x) * gain, len(x))
    return y / (np.max(np.abs(y)) + 1e-9)


def noise(seconds, low, high):
    return band(rng.normal(0, 1, int(seconds * SR)), low, high)


def place(mix, sound, at, gain=1.0):
    idx = (int(at * SR) + np.arange(len(sound))) % len(mix)
    mix[idx] += sound * gain


def bell(freq, seconds, decay=5.0):
    """Wooden-bright partials, closer to a kalimba than to a synth chime."""
    t = t_axis(seconds)
    tone = sum(a * np.sin(2 * np.pi * freq * k * t) * np.exp(-t * decay * d)
               for k, a, d in ((1, 1, 1), (2.76, 0.35, 2.2), (5.4, 0.12, 4)))
    return fade(tone, 0.002)


def notes(freqs, gap, seconds, decay):
    mix = np.zeros(int((gap * len(freqs) + seconds) * SR))
    for i, f in enumerate(freqs):
        place(mix, bell(f, seconds, decay), i * gap)
    return mix


def creak(seconds, f0, f1, rate):
    """Stick-slip friction: irregular pulses ringing a woody resonance."""
    mix = np.zeros(int(seconds * SR))
    at = 0.0
    while at < seconds - 0.06:
        t = t_axis(0.05)
        f = np.interp(at, [0, seconds], [f0, f1]) * rng.uniform(0.9, 1.1)
        pulse = np.sin(2 * np.pi * f * t) * np.exp(-t * 110) + 0.3 * rng.normal(0, 1, len(t)) * np.exp(-t * 400)
        place(mix, fade(pulse, 0.001, 0.01), at, rng.uniform(0.4, 1))
        at += rng.uniform(0.6, 1.4) / rate
    return fade(mix * np.sin(np.linspace(0, np.pi, len(mix))) ** 0.5)


def thump(freq, seconds, decay):
    t = t_axis(seconds)
    phase = 2 * np.pi * np.cumsum(freq * (1 + 0.8 * np.exp(-t * 35))) / SR
    return fade(np.sin(phase) * np.exp(-t * decay) + 0.25 * noise(seconds, 80, 900) * np.exp(-t * 45))


def door():
    x = 0.55 * noise(0.95, 50, 450) * np.sin(np.linspace(0, np.pi, int(0.95 * SR))) ** 0.7
    place(x, creak(0.8, 260, 180, 28), 0.05, 0.6)
    place(x, thump(70, 0.25, 16), 0.7, 0.9)
    return fade(x)


def plate():
    x = np.zeros(int(0.35 * SR))
    place(x, thump(140, 0.2, 28), 0)
    place(x, 0.5 * noise(0.14, 700, 3500) * np.exp(-t_axis(0.14) * 35), 0.02)
    return fade(x)


def jar():
    x = np.zeros(int(0.9 * SR))
    place(x, noise(0.25, 900, 7000) * np.exp(-t_axis(0.25) * 28), 0)
    place(x, thump(190, 0.2, 30), 0, 0.7)
    for _ in range(14):
        at = rng.exponential(0.13) + 0.03
        if at < 0.75:
            place(x, bell(rng.uniform(1400, 4200), 0.1, 45), at, rng.uniform(0.15, 0.5) * np.exp(-at * 3))
    return fade(x)


def grow():
    x = creak(1.1, 210, 520, 22)
    x += 0.35 * noise(1.1, 2500, 8000) * np.sin(np.linspace(0, np.pi, len(x))) ** 2
    return fade(x)


def lantern():
    t = t_axis(0.9)
    hum = np.sin(2 * np.pi * 330 * t) + 0.5 * np.sin(2 * np.pi * 495 * t)
    x = hum * np.sin(np.pi * t / 0.9) ** 2 * 0.35 + 0.25 * noise(0.9, 3000, 9000) * np.exp(-t * 5)
    return fade(x)


def lift():
    x = np.zeros(int(0.5 * SR))
    place(x, 0.8 * noise(0.4, 120, 1400) * np.sin(np.linspace(0, np.pi, int(0.4 * SR))) ** 2, 0)
    place(x, creak(0.35, 140, 210, 35), 0.05, 0.5)
    return fade(x)


def drop():
    x = np.zeros(int(0.5 * SR))
    place(x, thump(58, 0.45, 11), 0)
    place(x, 0.35 * noise(0.3, 400, 2500) * np.exp(-t_axis(0.3) * 16), 0.03)
    return fade(x)


def croak():
    x = np.zeros(int(0.7 * SR))
    for i, f in enumerate((150, 135)):
        t = t_axis(0.26)
        pulses = (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 32 * t))) * np.sin(np.pi * t / 0.26)
        tone = np.sin(2 * np.pi * f * t) + 0.5 * np.sin(2 * np.pi * f * 2.02 * t) + 0.25 * np.sin(2 * np.pi * f * 3.1 * t)
        place(x, fade(tone * pulses), i * 0.32, 1 - i * 0.2)
    return fade(x)


def splash():
    x = np.zeros(int(1.2 * SR))
    place(x, noise(0.7, 400, 6000) * np.exp(-t_axis(0.7) * 6), 0)
    for _ in range(26):
        at = rng.uniform(0.05, 0.9)
        place(x, bell(rng.uniform(900, 2600), 0.06, 70), at, rng.uniform(0.05, 0.25))
    return fade(x)


def tongue():
    t = t_axis(0.3)
    sweep = np.sin(2 * np.pi * np.cumsum(300 + 1400 * t / 0.3) / SR) * np.exp(-t * 9)
    return fade(0.5 * sweep + 0.6 * noise(0.3, 1500, 7000) * np.exp(-t * 14))


def ambience():
    """40 s of dry afternoon: gusting wind, cicadas swelling in and out, a few far birds. Loops."""
    seconds = 40
    t = t_axis(seconds)
    w = 2 * np.pi / seconds  # every modulator fits a whole number of cycles in the loop
    gust = 0.55 + 0.25 * np.sin(3 * w * t) + 0.2 * np.sin(7 * w * t + 1.3)
    stereo = np.zeros((len(t), 2))
    for ch in range(2):
        stereo[:, ch] = 0.5 * noise(seconds, 90, 650) * gust
        for cycles, f, phase in ((4, 4700, 0.0), (5, 5600, 2.1)):
            swell = np.clip(np.sin(cycles * w * t + phase + ch * 0.5), 0, 1) ** 2
            pulse = 0.6 + 0.4 * np.sin(2 * np.pi * (41 if f < 5000 else 53) * t)
            stereo[:, ch] += 0.07 * noise(seconds, f * 0.9, f * 1.1) * swell * pulse
    for start, base, count in ((6.2, 2300, 3), (17.8, 1750, 2), (29.1, 2600, 4)):
        pan = rng.uniform(0.2, 0.8)
        for i in range(count):
            u = t_axis(0.22)
            f = base * (1 + 0.18 * np.sin(np.pi * u / 0.22))
            chirp = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.sin(np.pi * u / 0.22) ** 2
            for ch, g in enumerate((1 - pan, pan)):
                place(stereo[:, ch], chirp, start + i * 0.38, 0.1 * g)
    return stereo


def save(name, x, peak):
    if sys.argv[1:] and name not in sys.argv[1:]:
        return  # still made, so the random draws of the others stay the same
    x = x * peak / np.max(np.abs(x))
    with tempfile.TemporaryDirectory() as tmp:
        wav = Path(tmp) / f"{name}.wav"
        with wave.open(str(wav), "wb") as f:
            f.setnchannels(1 if x.ndim == 1 else 2)
            f.setsampwidth(2)
            f.setframerate(SR)
            f.writeframes((x * 32767).astype("<i2").tobytes())
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(wav),
                        "-c:a", "libvorbis", "-q:a", "4", str(OUT / f"{name}.ogg")], check=True)
    print(f"{name}: {len(x) / SR:.1f}s")


def sweep(f0, f1, seconds, decay):
    """A pitch glide, for hops and whooshes."""
    t = t_axis(seconds)
    return fade(np.sin(2 * np.pi * np.cumsum(np.linspace(f0, f1, len(t))) / SR) * np.exp(-t * decay), 0.004)


def flutter(seconds, low, high, rate):
    """Noise chopped at <rate> Hz: wings."""
    t = t_axis(seconds)
    chop = 0.55 + 0.45 * np.sin(2 * np.pi * rate * t)
    return fade(noise(seconds, low, high) * chop * np.sin(np.pi * t / seconds) ** 0.6)


# Movement sounds, one timbre per fairy: Jaru dull and heavy, Sumare tiny and bright, Ipe airy and quick,
# Irupe soft chimes. Each fairy has a jump, a landing and the start of a flight. They are appended after the
# older sounds so the random draws of those (and so their files) stay the same.
def jump_heavy():
    x = np.zeros(int(0.35 * SR))
    place(x, thump(95, 0.3, 18), 0, 0.8)
    place(x, 0.4 * noise(0.2, 300, 2200) * np.exp(-t_axis(0.2) * 18), 0)
    return fade(x)


def land_heavy():
    x = np.zeros(int(0.6 * SR))
    place(x, thump(52, 0.55, 10), 0)
    place(x, 0.5 * noise(0.35, 150, 1800) * np.exp(-t_axis(0.35) * 13), 0.01)
    for _ in range(7):  # seeds and spines rattling
        place(x, bell(rng.uniform(2200, 4200), 0.05, 80), rng.uniform(0.02, 0.25), rng.uniform(0.1, 0.3))
    return fade(x)


def fly_heavy():
    return flutter(0.45, 200, 900, 9)


def jump_small():
    x = np.zeros(int(0.3 * SR))
    place(x, bell(1568, 0.18, 26), 0, 0.6)
    place(x, sweep(900, 1700, 0.12, 14), 0, 0.5)
    return fade(x)


def fly_small():
    return flutter(0.35, 2500, 9000, 36)


def jump_swift():
    x = np.zeros(int(0.4 * SR))
    place(x, 0.7 * noise(0.3, 800, 6000) * np.sin(np.pi * t_axis(0.3) / 0.3) ** 1.5, 0)
    place(x, sweep(600, 2300, 0.25, 9), 0, 0.5)
    return fade(x)


def land_swift():
    x = np.zeros(int(0.25 * SR))
    place(x, thump(180, 0.16, 40), 0, 0.6)
    place(x, 0.4 * noise(0.1, 1500, 6000) * np.exp(-t_axis(0.1) * 40), 0)
    return fade(x)


def fly_swift():
    x = np.zeros(int(0.6 * SR))
    place(x, 0.8 * noise(0.5, 1000, 8000) * np.sin(np.pi * t_axis(0.5) / 0.5) ** 2, 0)
    place(x, sweep(500, 1800, 0.45, 5), 0, 0.4)
    return fade(x)


def jump_lantern():
    x = np.zeros(int(0.6 * SR))
    place(x, bell(659, 0.5, 5), 0, 0.5)
    place(x, bell(988, 0.5, 6), 0.04, 0.3)
    place(x, sweep(500, 900, 0.3, 8), 0, 0.25)
    return fade(x)


def fly_lantern():
    return fade(notes((784, 988, 1319), 0.07, 0.6, 7) * 0.6)


def jump_frog():
    """A big animal pushes off: a taut, falling-then-rising spring in the legs, a grunt, air after it."""
    x = np.zeros(int(0.6 * SR))
    t = t_axis(0.34)
    glide = 95 + 150 * (t / 0.34) ** 1.6
    spring = np.sin(2 * np.pi * np.cumsum(glide) / SR + 1.6 * np.sin(2 * np.pi * 21 * t) * np.exp(-t * 7))
    place(x, fade(spring * np.exp(-t * 7), 0.006), 0, 0.8)
    place(x, thump(95, 0.16, 26), 0, 0.5)
    u = t_axis(0.13)
    grunt = (np.sin(2 * np.pi * 142 * u) + 0.5 * np.sin(2 * np.pi * 288 * u)) * (0.6 + 0.4 * np.sign(np.sin(2 * np.pi * 34 * u)))
    place(x, fade(grunt * np.sin(np.pi * u / 0.13), 0.01, 0.03), 0.02, 0.35)
    place(x, 0.22 * noise(0.4, 300, 1800) * np.sin(np.pi * t_axis(0.4) / 0.4) ** 1.5, 0.1)
    return fade(x)


def land_frog():
    """Its weight on dry ground, two broad wet feet just apart, and scattered grit."""
    x = np.zeros(int(0.55 * SR))
    place(x, thump(78, 0.3, 16), 0, 1.0)
    for at, gain in ((0.0, 0.5), (0.045, 0.38)):
        place(x, noise(0.09, 250, 1500) * np.exp(-t_axis(0.09) * 45), at, gain)
    for _ in range(9):
        place(x, noise(0.03, 1200, 4500) * np.exp(-t_axis(0.03) * 120), rng.uniform(0.06, 0.32), rng.uniform(0.04, 0.12))
    return fade(x)


def step_down(low, high, body, weight):
    """Light feet on dry earth: a soft tap and a brush of leaves, no bell."""
    x = np.zeros(int(0.24 * SR))
    place(x, thump(body, 0.12, 42), 0, weight)
    place(x, noise(0.12, low, high) * np.exp(-t_axis(0.12) * 38), 0, 0.45)
    place(x, noise(0.1, low * 1.5, high) * np.exp(-t_axis(0.1) * 50), 0.05, 0.16)
    return fade(x)


OUT.mkdir(parents=True, exist_ok=True)
save("door", door(), 0.7)
save("plate", plate(), 0.6)
save("jar", jar(), 0.75)
save("rope", creak(0.9, 330, 190, 17), 0.6)
save("grow", grow(), 0.55)
save("lantern", lantern(), 0.4)
save("reveal", notes((784, 988, 1175), 0.09, 0.8, 6), 0.45)
save("chest", notes((587, 740, 880, 1175), 0.11, 1.0, 5), 0.5)
save("checkpoint", notes((587, 880), 0.16, 1.2, 4), 0.45)
save("sprout", notes((587, 740, 880, 1047, 1175), 0.14, 1.6, 3.2), 0.6)
save("bloom", notes((294, 440, 587, 740, 880, 1175), 0.22, 2.4, 2), 0.65)
save("lift", lift(), 0.5)
save("drop", drop(), 0.65)
save("croak", croak(), 0.55)
save("splash", splash(), 0.6)
save("tongue", tongue(), 0.45)
save("ambience_caatinga", ambience(), 0.3)
for fairy, peak in (("heavy", 0.65), ("small", 0.5), ("swift", 0.5), ("lantern", 0.45)):
    save(f"jump_{fairy}", globals()[f"jump_{fairy}"](), peak * 0.8)
    if f"land_{fairy}" in globals():
        save(f"land_{fairy}", globals()[f"land_{fairy}"](), peak)
    save(f"fly_{fairy}", globals()[f"fly_{fairy}"](), peak * 0.7)
# New ones go last, so that the random draws of those above stay as they are
save("jump_frog", jump_frog(), 0.6)
save("land_frog", land_frog(), 0.7)
save("land_small", step_down(900, 5000, 210, 0.5), 0.35)
save("land_lantern", step_down(500, 3200, 160, 0.6), 0.35)
