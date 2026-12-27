"""Synthesizes the game music into Assets/Music. Original compositions; requires numpy and ffmpeg.

Usage (from the project root): python tools/make_music.py [name ...]     (only those files; all without names)
"""
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets" / "Music"
rng = np.random.default_rng(7)

NAMES = {"C": 0, "C#": 1, "D": 2, "D#": 3, "E": 4, "F": 5, "F#": 6,
         "G": 7, "G#": 8, "A": 9, "A#": 10, "B": 11}


def hz(note):
    midi = 12 * (int(note[-1]) + 1) + NAMES[note[:-1]]
    return 440.0 * 2 ** ((midi - 69) / 12)


def t_axis(seconds):
    return np.arange(int(seconds * SR)) / SR


def fade(x, attack=0.002, release=0.03):
    a, r = int(attack * SR), int(release * SR)
    x[:a] *= np.linspace(0, 1, a)
    x[-r:] *= np.linspace(1, 0, r)
    return x


# ---------- instruments ----------

def string(freq, seconds, decay=0.996):
    """Karplus-Strong plucked string with fractional-delay tuning."""
    period = SR / freq - 0.5
    size = int(period)
    frac = period - size
    coef = (1 - frac) / (1 + frac)
    burst = rng.uniform(-1, 1, size)
    burst = 0.6 * burst + 0.4 * np.roll(burst, 1)
    n = int(seconds * SR)
    line = burst.tolist()
    out = [0.0] * n
    prev_in = prev_out = last = 0.0
    for i in range(n):
        s = line[i % size]
        out[i] = s
        low = decay * 0.5 * (s + last)
        last = s
        y = coef * low + prev_in - coef * prev_out
        prev_in, prev_out = low, y
        line[i % size] = y
    return fade(np.array(out), release=0.08)


def viola(note, seconds):
    """Double course, slightly detuned, like a viola caipira."""
    f = hz(note)
    second = f * 2 if f < 220 else f * 1.004
    a = string(f, seconds)
    b = string(second, seconds, 0.995)
    delay = int(0.012 * SR)
    a[delay:] += 0.6 * b[:-delay]
    return a * 0.6


def pife(note, seconds):
    t = t_axis(seconds)
    vib = 1 + 0.007 * np.sin(2 * np.pi * 5.2 * t) * np.clip((t - 0.15) * 4, 0, 1)
    scoop = 1 - 0.02 * np.exp(-t * 40)
    phase = 2 * np.pi * np.cumsum(hz(note) * vib * scoop) / SR
    tone = np.sin(phase) + 0.28 * np.sin(2 * phase) + 0.10 * np.sin(3 * phase)
    noise = np.convolve(rng.normal(0, 1, len(t)), np.ones(6) / 6, "same")
    breath = noise * (0.07 + 0.25 * np.exp(-t * 35))
    return fade(tone * 0.7 + breath, 0.03, 0.06) * 0.5


def rabeca(note, seconds):
    t = t_axis(seconds)
    vib = 1 + 0.006 * np.sin(2 * np.pi * 5.8 * t) * np.clip((t - 0.1) * 3, 0, 1)
    f = hz(note)
    phase = 2 * np.pi * np.cumsum(f * vib) / SR
    tone = np.zeros_like(t)
    for k in range(1, 16):
        if k * f > 6000:
            break
        body = 1 + 1.5 * np.exp(-((k * f - 1100) / 400) ** 2)
        tone += np.sin(k * phase) * body / k ** 1.3
    return fade(tone, 0.07, 0.09) * 0.28


def zabumba(strength=1.0):
    t = t_axis(0.5)
    phase = 2 * np.pi * np.cumsum(62 + 45 * np.exp(-t * 30)) / SR
    hit = np.sin(phase) * np.exp(-t * 9)
    hit += rng.normal(0, 0.25, len(t)) * np.exp(-t * 180)
    return fade(hit) * strength


def bacalhau():
    t = t_axis(0.1)
    noise = np.diff(rng.normal(0, 1, len(t) + 1))
    return fade(noise * np.exp(-t * 70), release=0.01) * 0.35


def triangle(open_hit):
    t = t_axis(0.45 if open_hit else 0.08)
    tone = sum(a * np.sin(2 * np.pi * f * t)
               for f, a in ((2637, 0.5), (4310, 1.0), (6120, 0.6), (8350, 0.35)))
    return fade(tone * np.exp(-t * (7 if open_hit else 45)), release=0.02) * 0.07


# ---------- sequencing ----------

class Song:
    def __init__(self, bpm, beats_per_bar, bars):
        self.beat = 60 / bpm
        self.bar_len = beats_per_bar
        self.n = int(round(bars * beats_per_bar * self.beat * SR))
        self.mix = np.zeros((self.n, 2))

    def add(self, sound, bar, beat, gain=1.0, pan=0.0):
        """Tails wrap around to the start, so the file loops seamlessly."""
        start = int(round((bar * self.bar_len + beat) * self.beat * SR))
        start += int(rng.integers(-150, 150))
        idx = (start + np.arange(len(sound))) % self.n
        g = gain * rng.uniform(0.92, 1.05)
        self.mix[idx, 0] += sound * g * np.sqrt((1 - pan) / 2)
        self.mix[idx, 1] += sound * g * np.sqrt((1 + pan) / 2)

    def melody(self, inst, bar, text, gain=1.0, pan=0.0):
        """text is 'NOTE:beats' tokens; '-' is a rest."""
        beat = 0.0
        for token in text.split():
            note, length = token.split(":")
            length = float(length)
            if note != "-":
                self.add(inst(note, length * self.beat * 0.96), bar, beat, gain, pan)
            beat += length

    def save(self, name, wet=0.18, peak=0.89):
        t = t_axis(1.6)
        dry = self.mix
        out = dry.copy()
        for ch in range(2):
            ir = np.convolve(rng.normal(0, 1, len(t)), np.ones(5) / 5, "same")
            ir *= np.exp(-t * 4.2)
            ir /= np.sqrt(np.sum(ir ** 2))
            tail = np.fft.irfft(np.fft.rfft(dry[:, ch]) * np.fft.rfft(ir, self.n), self.n)
            out[:, ch] += wet * tail
        out *= peak / np.max(np.abs(out))
        wav = OUT / f"{name}.wav"
        with wave.open(str(wav), "wb") as f:
            f.setnchannels(2)
            f.setsampwidth(2)
            f.setframerate(SR)
            f.writeframes((out * 32767).astype("<i2").tobytes())
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(wav),
                        "-c:a", "libvorbis", "-q:a", "5", str(OUT / f"{name}.ogg")], check=True)
        wav.unlink()
        rms = 20 * np.log10(np.sqrt(np.mean(out ** 2)))
        print(f"{name}: {self.n / SR:.1f}s  rms {rms:.1f} dBFS")


# ---------- menu: a baiao, pife and rabeca answering each other ----------

def menu():
    song = Song(bpm=92, beats_per_bar=4, bars=40)
    chords = {"D": ("D3", "A3", "D4", "F#4"), "C": ("C3", "G3", "C4", "E4"),
              "G": ("G2", "D3", "G3", "B3"), "Am": ("A2", "E3", "A3", "C4"),
              "Em": ("E2", "B2", "E3", "G3")}
    prog = ("D D C D "                      # intro
            "D D C D  D D C D "             # A
            "G D C D  G D C D "             # B
            "Em Am C D  Em Am C D "         # C (new, quieter)
            "D D C D  G D C D "             # A + B together
            "D C D D").split()              # way back to the intro
    for bar, name in enumerate(prog):
        root, fifth, octave, third = chords[name]
        quiet = 20 <= bar < 28
        if quiet:
            pattern = [(0, root), (0.5, fifth), (1, octave), (1.5, third), (2, fifth), (3, octave)]
        else:
            pattern = [(0, root), (0.75, fifth), (1.5, octave), (2, third), (2.5, fifth), (3, octave), (3.5, third)]
        for beat, note in pattern:
            song.add(viola(note, 1.4), bar, beat, 0.55, -0.2)
        if bar < 2 or bar >= 38:
            continue
        for half in (0, 2):
            song.add(zabumba(), bar, half, 0.3 if quiet else 0.55)
            if not quiet:
                song.add(zabumba(0.7), bar, half + 0.75, 0.55)
                song.add(bacalhau(), bar, half + 1.5, 0.6, 0.1)
        if quiet:
            for beat in (1, 3):
                song.add(triangle(True), bar, beat, 0.45, 0.45)
        else:
            for i in range(16):
                song.add(triangle(i % 4 == 2), bar, i * 0.25, 0.8 if i % 4 == 2 else 0.5, 0.45)

    def call(bar, line):
        song.melody(pife, bar, line, 0.55, 0.35)

    def answer(bar, line, gain=0.7):
        song.melody(rabeca, bar, line, gain, -0.35)

    # A: two bars each, then the answer
    call(4, "A4:0.75 A4:0.75 B4:0.5 C5:1 B4:0.5 A4:0.5")
    call(5, "F#4:1.5 A4:0.5 D5:1.5 -:0.5")
    answer(6, "E4:0.75 D4:0.75 C4:0.5 G3:1 A3:0.5 C4:0.5")
    answer(7, "A3:2.5 -:1.5")
    call(8, "A4:0.75 B4:0.75 C5:0.5 D5:1 C5:0.5 B4:0.5")
    call(9, "A4:1.5 F#4:0.5 A4:1.5 -:0.5")
    answer(10, "C4:0.75 E4:0.75 G4:0.5 E4:1 D4:0.5 C4:0.5")
    answer(11, "D4:2.5 -:1.5")
    # B: closer answers, one bar each
    call(12, "B4:0.75 D5:0.75 G5:0.5 F#5:0.5 E5:0.5 D5:1")
    answer(13, "F#4:1.5 E4:0.5 D4:1 A3:1")
    call(14, "C5:0.75 E5:0.75 D5:0.5 C5:1 B4:0.5 C5:0.5")
    answer(15, "D4:2.5 -:1.5")
    call(16, "D5:0.75 B4:0.75 D5:0.5 G5:1.5 -:0.5")
    answer(17, "A3:0.75 D4:0.75 F#4:0.5 A4:1.5 -:0.5")
    call(18, "E5:0.75 C5:0.75 E5:0.5 D5:0.5 C5:0.5 B4:0.5 C5:0.5")
    answer(19, "D4:0.75 F#4:0.75 A4:0.5 D4:1.5 -:0.5")
    # C: the rabeca leads, the pife echoes
    answer(20, "B3:2 E4:1 G4:1", 0.65)
    answer(21, "E4:3 C4:1", 0.65)
    call(22, "G4:1 C5:1 E5:2")
    call(23, "D5:3 -:1")
    answer(24, "G4:2 F#4:1 E4:1", 0.65)
    answer(25, "A4:2 E4:2", 0.65)
    call(26, "E5:1 D5:1 C5:1 G4:1")
    call(27, "A4:1.5 B4:0.5 C5:1 C#5:1")
    # A + B together: both players at once, in harmony
    both = [("A4:0.75 A4:0.75 B4:0.5 C5:1 B4:0.5 A4:0.5", "F#4:0.75 F#4:0.75 G4:0.5 A4:1 G4:0.5 F#4:0.5"),
            ("F#4:1.5 A4:0.5 D5:2", "D4:1.5 F#4:0.5 A4:2"),
            ("E5:0.75 D5:0.75 C5:0.5 G4:1 A4:0.5 C5:0.5", "C4:0.75 B3:0.75 A3:0.5 E4:1 F#4:0.5 E4:0.5"),
            ("A4:3 -:1", "F#4:3 -:1"),
            ("B4:0.75 D5:0.75 G5:0.5 F#5:0.5 E5:0.5 D5:1", "G4:0.75 B4:0.75 D5:0.5 D5:0.5 C5:0.5 B4:1"),
            ("F#5:1.5 E5:0.5 D5:1 A4:1", "D5:1.5 C5:0.5 A4:1 F#4:1"),
            ("C5:0.75 E5:0.75 D5:0.5 C5:1 B4:0.5 C5:0.5", "E4:0.75 G4:0.75 G4:0.5 E4:1 D4:0.5 E4:0.5"),
            ("D5:3 -:1", "F#4:3 -:1")]
    for i, (high, low) in enumerate(both):
        call(28 + i, high)
        answer(28 + i, low, 0.6)
    # tail: a last wink from each before the loop restarts
    call(36, "A4:0.5 D5:0.5 -:3")
    answer(37, "D4:0.5 A3:0.5 -:3")
    song.save("menu")


# ---------- hub: the menu theme, thinned out to sit behind gameplay ----------

def hub():
    song = Song(bpm=80, beats_per_bar=4, bars=40)
    chords = {"D": ("D3", "A3", "D4", "F#4"), "C": ("C3", "G3", "C4", "E4"),
              "G": ("G2", "D3", "G3", "B3")}
    prog = ("D D C D  D D C D  D D C D  G D C D  G D C D  "
            "D D C D  G D C D  G D C D  D D C D  D D C D").split()
    for bar, name in enumerate(prog):
        root, fifth, octave, third = chords[name]
        for beat, note in ((0, root), (1, fifth), (1.5, octave), (2.5, third), (3, fifth)):
            song.add(viola(note, 2.4), bar, beat, 0.5 if beat == 0 else 0.35, -0.15)
        # a soft heartbeat only in some stretches
        if 8 <= bar < 20 or 24 <= bar < 32:
            song.add(zabumba(), bar, 0, 0.16)
            for beat in (1.5, 3.5):
                song.add(triangle(False), bar, beat, 0.3, 0.45)

    # short fragments of the menu melody with long gaps between them
    for bar, inst, line, gain in (
            (4, pife, "A4:0.75 A4:0.75 B4:0.5 C5:2", 0.24),
            (5, pife, "F#4:1.5 A4:0.5 D5:2", 0.22),
            (10, rabeca, "E4:2 C4:2", 0.28),
            (11, rabeca, "A3:3 -:1", 0.28),
            (16, pife, "B4:0.75 D5:0.75 G5:0.5 D5:2", 0.2),
            (17, pife, "A4:3 -:1", 0.2),
            (26, rabeca, "C4:1 E4:1 G4:2", 0.26),
            (27, rabeca, "F#4:3 -:1", 0.26),
            (32, pife, "A4:0.75 A4:0.75 B4:0.5 C5:2", 0.22),
            (33, rabeca, "F#4:1.5 E4:0.5 D4:2", 0.26)):
        song.melody(inst, bar, line, gain, 0.3 if inst is pife else -0.3)
    song.save("hub", wet=0.24, peak=0.6)


# ---------- healed: where the caatinga lives again ----------

def healed():
    """The menu theme's call, now in a clear major, over a rocking viola: it wakes up, sings, and rests."""
    song = Song(bpm=88, beats_per_bar=4, bars=32)
    chords = {"D": ("D3", "A3", "D4", "F#4"), "G": ("G2", "D3", "B3", "D4"), "A": ("A2", "E3", "A3", "C#4"),
              "Bm": ("B2", "F#3", "B3", "D4"), "Em": ("E3", "B3", "E4", "G4")}
    prog = ("D G D A  D G D A  Bm G D A  G A D D "
            "Bm G D A  Em G A A  D G D A  G A D D").split()
    for bar, name in enumerate(prog):
        root, fifth, octave, third = chords[name]
        full = bar >= 4
        for beat, note in ((0, root), (0.5, fifth), (1, octave), (1.5, third), (2, fifth), (2.5, octave), (3, third), (3.5, octave)):
            song.add(viola(note, 2.0), bar, beat, 0.46 if beat in (0, 2) else 0.3, -0.2)
        if full and bar < 30:
            song.add(zabumba(), bar, 0, 0.3)
            song.add(zabumba(0.7), bar, 1.5, 0.26)
            song.add(zabumba(0.8), bar, 2.5, 0.22)
        if 8 <= bar < 30:
            for i in range(8):
                song.add(triangle(i % 4 == 2), bar, i * 0.5, 0.42 if i % 4 == 2 else 0.26, 0.45)

    def pipe(bar, line, gain=0.42):
        song.melody(pife, bar, line, gain, 0.3)

    def bow(bar, line, gain=0.5):
        song.melody(rabeca, bar, line, gain, -0.35)

    # waking: one voice, then the other
    pipe(0, "A4:0.75 A4:0.75 B4:0.5 D5:2", 0.36)
    pipe(1, "B4:1 D5:1 G5:2", 0.36)
    bow(2, "F#4:1.5 E4:0.5 D4:2", 0.42)
    bow(3, "E4:1 F#4:1 E4:2", 0.42)
    # the call and its answer
    pipe(4, "A4:0.75 A4:0.75 B4:0.5 C#5:0.5 D5:1.5")
    pipe(5, "D5:0.75 B4:0.75 D5:0.5 G5:2")
    bow(6, "F#4:0.75 E4:0.75 D4:0.5 A4:2")
    bow(7, "C#4:1 E4:1 A4:2")
    pipe(8, "F#5:1.5 E5:0.5 D5:1 B4:1")
    pipe(9, "D5:1.5 B4:0.5 G4:1 B4:1")
    bow(10, "A4:0.75 F#4:0.75 A4:0.5 D5:2")
    bow(11, "C#5:1 B4:1 A4:2")
    pipe(12, "G4:0.75 B4:0.75 D5:0.5 G5:1 F#5:1")
    pipe(13, "E5:1 C#5:1 A4:1 C#5:1")
    pipe(14, "D5:4")
    bow(14, "F#4:3 A4:1")
    bow(15, "D4:3 -:1")
    # both together, wider
    bow(16, "D4:2 F#4:2")
    pipe(16, "F#5:3 E5:1")
    bow(17, "G4:2 B4:2")
    pipe(17, "D5:3 B4:1")
    bow(18, "A4:3 F#4:1")
    pipe(18, "A4:1 D5:1 F#5:2")
    bow(19, "E4:4")
    pipe(19, "E5:3 -:1")
    bow(20, "G4:2 B4:2")
    pipe(20, "G5:1.5 F#5:0.5 E5:2")
    bow(21, "D4:2 G4:2")
    pipe(21, "D5:1.5 E5:0.5 D5:1 B4:1")
    bow(22, "C#4:2 E4:2")
    pipe(22, "C#5:2 E5:2")
    bow(23, "A4:4")
    pipe(23, "A5:2 -:2", 0.34)
    pipe(24, "A4:0.75 A4:0.75 B4:0.5 C#5:0.5 D5:1.5")
    bow(24, "F#4:0.75 F#4:0.75 G4:0.5 A4:2")
    pipe(25, "D5:0.75 B4:0.75 D5:0.5 G5:2")
    bow(25, "B4:0.75 G4:0.75 B4:0.5 D5:2")
    pipe(26, "F#5:1.5 E5:0.5 D5:2")
    bow(26, "D5:1.5 C#5:0.5 A4:2")
    pipe(27, "C#5:1 D5:1 E5:2")
    bow(27, "A4:1 B4:1 C#5:2")
    pipe(28, "B4:1 D5:1 G5:1 F#5:1")
    bow(28, "G4:2 B4:2")
    pipe(29, "E5:1.5 D5:0.5 C#5:2")
    bow(29, "C#5:2 A4:2")
    pipe(30, "D5:4", 0.34)
    bow(30, "F#4:4", 0.42)
    song.save("healed", wet=0.26, peak=0.75)


for theme in (menu, hub, healed):
    if not sys.argv[1:] or theme.__name__ in sys.argv[1:]:
        theme()
