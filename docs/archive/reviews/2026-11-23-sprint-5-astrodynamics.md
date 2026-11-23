# Astrodynamics review — M5 as built (advisory). Physics sound; reproduced independently to ~1 %.

Independent reference values (planar 3-DOF, US76, β 611 kg/m², L/D 0.327, R_n 3 m, Sutton–Graves):
- Unguided 65° bank, γ −6.5°, 10.99 km/s air-relative: 7.99 g at 49.4 km, 2.78 MW/m², 27.1 kJ/cm², 2,532 km.
- −6.0° unguided skips; −7.0° at 65°: 11.9 g; L/D 0 at α 0 (β 512): 14.6 g; L/D 0 with β 611: 14.1 g; L/D 0 at −7.0°: 19.8 g.
- Guided: 7.6 g (−6.5°), 9.1 g (−7.0°); −6.0° banks that hit 2,500 km give 6.1–6.6 g.
- TEI (100 km LLO, γ_EI −6.50°): 996.42 m/s at 2.52 d, 945.4 at 2.70 d, 894.57 at 2.94 d (the brief's 1,000/900 table was 4–5 m/s high; the planner is right). Moon at 405,800 km: 983.9 at 2.7 d, 932.1 at 2.9 d.
- Lunar ascent optimiser: 1,828 m/s prograde (as built 1,834: fine).
- Chute terminal speed 8.66 m/s (as built 8.62).

## Findings
A1 (must fix, test). `Tests/EditMode/Sim/GuidedEntryTests.cs:89` asserts 17.0 ± 1 g = the code's own output. Replace with the L/D-0 floor 14.6 ± 0.7 g after A2.
A2 (should fix). BALLISTIC ≈ 17 g: the 10°/s spin (36 s period) is too slow against a ~60 s deceleration pulse, so lift does not average out; the slip comes from tracking a bank angle about v_rel, not from thruster authority (0.5 kN·m on I_roll ≈ 1.5–3e3 kg·m² gives 10–19°/s²). Even a perfect spin is > 12 g at lunar return (14.1–14.6 g at −6.5°). Do: (a) SPIN = a body-axis roll RATE command at 20°/s (expect 14.6 ± 0.7 g), labelled honestly as above the 12 g crew limit; (b) the survivable backup = a constant-bank EMS-procedure mode: lift-up to pull-out, hold 65°, lift-up above 8 g, lift-down on ḣ > 0 while V > 7.8 km/s (constant 65° gives 8.0 g at −6.5°, 11.9 g at −7.0°).
A3 (should fix). Reversal dead-band: six reversals come from the 1° floor; 140 km cross-range under 2° + 6° was inside the band (2,000 km · sin 6° ≈ 210 km), not a bug. Floor the band at 2° (e.g. 2° + 4°) for 3–4 reversals, or an Apollo-style cross-range band ∝ V².
A4 (should fix, cheap). Radiative heating is not negligible at β 611: Tauber–Sutton (exponent a capped at 0.5 for R_n 2–3 m) gives 5.0 MW/m² peak / 14.8 kJ/cm² for the north-heading nominal and 3.0 MW/m² / 7.7 kJ/cm² for the e2e-like prograde entry, and is known to be conservative at lunar return. Add q_rad = 0.5 × Tauber–Sutton to the read-out, heat load and ablation — NOT to the overload rule until that rule becomes a material limit (A5). Expect +1.5–2.5 MW/m² at peak, +4–7 kJ/cm², +4–8 kg ablator.
A5 (should fix; brief's error). The 5.7 MW/m² overload rule (εσT⁴ at 3,300 K) is wrong: ablators run above radiative-equilibrium flux. Make it a qualified-flux datum per shield material (Avcoat-class ≈ 10 MW/m²) on the heat-shield module data. The −12° lift-down case still fails (5.70 MW/m² at 86 g; the joint breaks first).
A6 (state it). "SHIELD 87 %" overstates margin: the binding limit (char depth, bondline temperature) is not modelled; ablator mass used has Q* uncertainty ×0.5–1.5. Side factor 0.1, flat face as 3·r nose, 40° wake with zero afterbody heating: acceptable simplifications — state them. 18.4 g at an 8.5 m/s land impact is structure g (0.20 m stop), not crew g — state it.
A7 (should fix tests):
 - `EntryMissionTests.cs:62` 7.6 ± 0.5 g uses the β 728 row → 8.0 ± 0.3.
 - `EntryMissionTests.cs:64` heat load 30 ± 10 % → 27.1 ± 5 % (convective only; adjust for A4 with the radiative part asserted separately against the T–S value).
 - `EntryMissionTests.cs:101` ballistic 14.1 ± 0.7 uses β 611 but the test flies α 0 (β 512) → 14.6 ± 0.5.
 - `ReturnPlannerTests.cs:25-37` 1,000/900 ± 6 → 996.4 / 894.6 ± 0.5.
 - Any corridor-edge test still on β 728 values (−5.19/−7.46°) → β 611 row (−5.15/−7.36°).
A8 (check). TEI's 0.9 m/s vector residual is inconsistent with the 5–25 mm/s that v_go steering gives on TLI/LOI (40–180× larger): find out why (numbers predating the steering merge? energy cut-off on a different measure? the node frame = body of the coast patch?) and fix or explain.
A9 (should fix, small). Descent engine relights ~0.3 s at lunar lift-off while attached: wrong causality. Throttle/enable engines per stage so only the return engine lights.
A10 (state it; M6). Attitude thrusters burn no propellant, so reversals and ORIENT cost nothing (brief §C expects 5–20 kg of the capsule's 60 kg). Deferred to M6 with the other consumables — state in design §8.
A11 (fine). TEI budget 950 is right as a Δv budget with flight time free (2.5–2.9 d), not as "2.7 d" — word the catalogue/brief that way. Guided flux 10 % lower than unguided is the entry condition (prograde v_rel 10.55 km/s), not an error. Ascent, chutes, attitude limits, EXEC steering: fine. Optional for M6: PEG/IGM-style targeting of the post-burn conic for long burns (cuts MCC-1 from ~14 to ≲ 2 m/s).
