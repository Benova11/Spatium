#!/usr/bin/env python3
"""Procedural sound synthesis v0 — our own output, licence-clean (provenance: this script + seed).
Writes 48 kHz 16-bit mono WAVs. Loops are generated in the frequency domain, so they are seamless by construction.
Usage: python3 tools/audio/synth.py <out-dir>      (never plays anything)"""
import sys, os, wave
import numpy as np

SR = 48000

def shaped_noise(seconds, shape, seed):
    """Periodic noise: random phases, magnitude = shape(frequency in Hz)."""
    n = int(seconds * SR)
    rng = np.random.default_rng(seed)
    f = np.fft.rfftfreq(n, 1 / SR)
    spec = shape(np.maximum(f, 1e-3)) * np.exp(1j * rng.uniform(0, 2 * np.pi, f.size))
    spec[0] = 0
    return np.fft.irfft(spec, n)

def periodic_env(seconds, rate_hz, depth, seed):
    """Slow periodic amplitude wobble (seamless)."""
    n = int(seconds * SR)
    env = shaped_noise(seconds, lambda f: np.where(f < rate_hz, 1.0, 0.0), seed)
    env /= np.max(np.abs(env)) + 1e-9
    return 1.0 + depth * env

def band(f, lo, hi, slope=2.0):
    return 1.0 / (1.0 + (lo / f) ** (2 * slope)) / (1.0 + (f / hi) ** (2 * slope))

def norm(x, peak=0.89):
    return x * (peak / (np.max(np.abs(x)) + 1e-9))

def write(path, x):
    with wave.open(path, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())
    print(f'{os.path.basename(path)}: {len(x)/SR:.2f} s')

def engine_booster(seconds=12.0):
    low = shaped_noise(seconds, lambda f: band(f, 18, 110, 1.5) / f ** 0.5, 1)            # body rumble
    mid = shaped_noise(seconds, lambda f: band(f, 150, 1400, 1.0) / f ** 0.35, 2)          # roar
    crackle_src = shaped_noise(seconds, lambda f: band(f, 600, 6000, 1.0), 3)
    gate = shaped_noise(seconds, lambda f: band(f, 8, 45, 1.0), 4)
    gate = np.clip(gate / np.std(gate) - 0.9, 0, None) ** 2                                # sparse bursts
    crackle = crackle_src * gate
    x = norm(low) * 1.0 + norm(mid) * 0.55 + norm(crackle) * 0.35
    return norm(x * periodic_env(seconds, 3.0, 0.12, 5))

def engine_vacuum(seconds=10.0):
    # Structure-borne: what the crew hears through the vehicle. Low, muffled, steady.
    low = shaped_noise(seconds, lambda f: band(f, 22, 140, 2.0) / f ** 0.6, 11)
    hum = shaped_noise(seconds, lambda f: np.exp(-((f - 96) / 5) ** 2) + 0.5 * np.exp(-((f - 192) / 7) ** 2), 12)
    return norm((norm(low) + 0.25 * norm(hum)) * periodic_env(seconds, 1.5, 0.06, 13), 0.8)

def wind(seconds=10.0):
    x = shaped_noise(seconds, lambda f: band(f, 120, 2600, 1.0) / f ** 0.5, 21)
    return norm(x * periodic_env(seconds, 1.2, 0.35, 22), 0.8)

def cabin(seconds=14.0):
    fans = shaped_noise(seconds, lambda f: np.exp(-((f - 118) / 3) ** 2) + 0.6 * np.exp(-((f - 236) / 4) ** 2)
                        + 0.3 * np.exp(-((f - 354) / 6) ** 2), 31)
    air = shaped_noise(seconds, lambda f: band(f, 300, 5000, 1.0) / f ** 0.8, 32)
    return norm(norm(fans) * 0.5 + norm(air) * 0.7, 0.5)

def rcs(seconds=6.0):
    x = shaped_noise(seconds, lambda f: band(f, 900, 9000, 1.0) / f ** 0.2, 41)
    return norm(x, 0.7)

def one_shot(seconds, build):
    t = np.arange(int(seconds * SR)) / SR
    return build(t)

def stage_sep():
    rng = np.random.default_rng(51)
    def build(t):
        thump = np.sin(2 * np.pi * (70 * t - 55 * t ** 2 * 0.5)) * np.exp(-t * 9)
        bang = rng.normal(size=t.size) * np.exp(-t * 28)
        ring = sum(a * np.sin(2 * np.pi * fr * t) * np.exp(-t * d)
                   for fr, a, d in ((412, 0.35, 5), (733, 0.22, 7), (1190, 0.15, 9), (2210, 0.08, 12)))
        return norm(thump * 1.0 + bang * 0.5 + ring * 0.6)
    return one_shot(1.6, build)

def ignition():
    rng = np.random.default_rng(61)
    def build(t):
        whoosh = rng.normal(size=t.size)
        k = np.exp(-((t - 0.25) / 0.18) ** 2)
        low = np.cumsum(whoosh); low -= np.linspace(low[0], low[-1], low.size); low /= np.max(np.abs(low))
        return norm((whoosh * 0.25 + low) * k)
    return one_shot(0.9, build)

def ui_tick():
    def build(t):
        return norm(np.sin(2 * np.pi * 1850 * t) * np.exp(-t * 90), 0.35)
    return one_shot(0.08, build)

def ui_alert():
    def build(t):
        e = np.exp(-((t % 0.22) * 14))
        return norm((np.sin(2 * np.pi * 880 * t) + 0.4 * np.sin(2 * np.pi * 1320 * t)) * e * (t < 0.44), 0.4)
    return one_shot(0.6, build)

def main():
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    for name, fn in (('engine_booster_loop', engine_booster), ('engine_vacuum_loop', engine_vacuum), ('wind_loop', wind),
                     ('cabin_loop', cabin), ('rcs_loop', rcs), ('stage_separation', stage_sep), ('ignition', ignition),
                     ('ui_tick', ui_tick), ('ui_alert', ui_alert)):
        write(os.path.join(out, name + '.wav'), fn())

main()
