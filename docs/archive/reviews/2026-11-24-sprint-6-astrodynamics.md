# Sprint 6 — astrodynamics review (T4 living vehicle, T11 landing pass), ba7d5f09

Reviewer: astrodynamicist, 2026-11-24. Values recomputed independently. (U) = uncertain, from memory.

## Wrong

- **W1 A landed vehicle below the lunar datum reads as occulted by the Moon.** `Core/Comms/LinkModel.cs:122-144`: the
  segment's closest point clamps to the vehicle itself, which sits at |r| < R on a mare (Apollo 11 site −1.9 km). False
  loss of signal for the whole surface stay (~2 h, 1.2 % of MET). Fix: for the vehicle's own body use
  R_eff = min(R, |r_v − c|·(1 − 1e-9)).
- **W2 Cabin free volume 8 m³ exceeds the capsule's envelope (6.87 m³).** `capsule_2m5.asset:177`. Plausible free volume
  ≈ 3 m³ (U ±30 %): CO₂ 1.61 kPa/h (not 0.60), 0.4 → 8 kPa in 4.72 h (not 12.6 h), O₂ 21 → 10 kPa in 6.30 h; the
  wings-stowed failure loses the crew at ≈ T+10.4 h, not T+18.25 h.

## Questionable

- Q1 Attitude frozen along a surface rails jump (`RailsPolicy.cs:98-115`, `PowerModel.cs:47`): ≤ 2 % of rated output per
  jump on a heading not square to the Sun; zero on the T11 heading.
- Q2 Limit cycle uses start-of-segment inertia (`AttitudeHoldRule.cs:99`): 0.5–1 % on time-to-empty.
- Q3 No gravity-gradient torque (`LimitCycle.cs:6-8`): the 373 t stack in 200 km LEO would pay ≈ 14 kg/h (U ±50 %),
  ≈ 10 kg on the reference mission's 0.74 h coast. State in design §8; model later.
- Q4 O₂ "lost" at 10 kPa is conservative (8 kPa defensible). CO₂ levels are defensible.
- Q5 `LifeSupportModuleDefinition.cs:13`: 0.84 kg/d is BVAD's low nominal, not "+10 % leak".
- Q6 RCS impulse bit 6.6 N·s is pessimistic (R-4D class ≈ 2.7 N·s); absolute kg/day carries ×2–4; the 1/θ law stands.
- Q7 An eclipse shorter than the sample step is missed in a jump (≤ 33 Wh per orbit).

## Fine

Wing law and solar constant; cylindrical shadow (mid-penumbra, net error ≈ 0); battery bookkeeping across warp; bus dead
T+5.666 h as built; capsule alone 960 W → 4.01 h; eclipse fractions; ideal-gas arithmetic; consumables at jettison;
LiOH utilisation; link budget and light time; coverage 89.8 % plausible; limit-cycle and slew formulas (θ is the
half-width — show "±2°"); T11 lighting geometry, PDI Sun ≈ 27°, landing azimuth handedness.

## Reference values

R = 8.314462618, M_CO₂ 0.0440095, M_O₂ 0.0319988, T 295 K, 2 crew, g₀ 9.80665.

| Quantity | Value | Tol. |
|---|---|---|
| Eclipse fraction LEO 200 km, β 0 | 0.421307 (37.283 of 88.4941 min) | 1e-4 |
| Eclipse fraction LLO 100 km, β 0 | 0.394500 (46.4685 of 117.7910 min) | 1e-4 |
| β* no eclipse, LEO / LLO | 75.835° / 71.03° | 1e-3° |
| Wing at 90°, 1 AU | 2,082.33 W | 1e-9 rel |
| Bus dead 1.6 kW, 10.5 kWh, floor 10 %, η 0.95 | 20,199.4 s | 1 s |
| Bus dead, wings stowed, flown loads | T+5.6664 h | 60 s |
| Capsule alone to floor | 4.0078 h | 1 s |
| CO₂ rise, V 8 / 3 m³ | 0.60377 / 1.61005 kPa/h | 1e-9 rel |
| CO₂ 0.4 → 8 kPa, V 8 / 3 m³ | 45,315.2 / 16,993.2 s | 1e-9 rel |
| O₂ fall, V 8 m³ | 0.65473 kPa/h; 21 → 10 kPa 16.8007 h | 1e-9 rel |
| O₂ pool 27 kg | 16.071 d | 1 s |
| LiOH 45.2 kg | 14.125 d | 1e-6 rel |
| Light time 384,748 km | 1.283381 s | 1e-9 rel |
| FSL 2.2 GHz, 384,748 km | 211.00 dB | 0.01 dB |
| Gains HGA 0.9 m / DSN 34 m | 23.74 / 55.67 dBi | 0.01 dB |
| Limit cycle (n 2, 220 N, 30 ms, ℓ 1.14 m, I 3,000 kg·m², 2°, 200 s) | 20.889 kg/d per axis | 1e-9 rel |
| Slew, same, 2°/s, 285 s | 0.06567 kg | 1e-9 rel |
| Terminator rate | 0.50795°/h × cos φ | 5 % |
| Gravity-gradient torque, LEO 200 km, ΔI 3.4e8 kg·m² | 714 N·m | (U ±50 %) |

## GM questions (producer's default in bold)

1. Cabin volume: **3 m³**, or keep 8 m³ with a stated habitable module.
2. O₂ lost threshold: **keep 10 kPa, labelled conservative**, or 8 kPa.
3. Gravity gradient: **state in design §8, model later**, or model now.
