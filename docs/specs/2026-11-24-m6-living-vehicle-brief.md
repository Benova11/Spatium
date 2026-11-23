# Spatium — M6 "Living vehicle": Systems Brief (power, life support, comms, RCS propellant, save)

- **Date:** 2026-11-24 · **Status:** v1 by the `astrodynamicist`, advisory, for the M6 engineers. Builds on the
  [reference mission](2026-11-21-reference-mission-and-catalogue.md) (RM §n) and the [M5 brief](2026-11-23-m5-flight-dynamics-brief.md).
  Conventions as M5: SI; **ECI/MCI** = Earth-/Moon-centred inertial (J2000 ecliptic axes); ŝ = unit vector vehicle → Sun (ECI);
  MET = time from lift-off; **(U)** = uncertain; **Fact** = sourced or derived here; **Rec.** = recommendation.
- **Method:** closed forms (cited) plus the author's scratch scripts (eclipse/occultation, penumbra, battery and cabin balances,
  3-site coverage at 10 s over 3 d, limit cycles). Flown timeline: `LunarMissionEndToEndTests` (landed T+3 d 20 h 28 m; splashdown
  T+6 d 21 h 38 m); other leg times are reconstructed from leg lengths **(U, ±1 h)**: TLI ≈ T+1.5 h, LOI ≈ T+3 d 01 h, lunar
  lift-off ≈ T+3 d 22 h 30 m, TEI ≈ T+4 d 04 h, EI ≈ T+6 d 21 h 24 m. Crew **2** (`capsule_2m5` `crewSeats: 2`, RM §2.1).

## Findings on the build (what M6 starts from)

| # | Finding | Grade |
|---|---|---|
| 1 | **A rails jump runs no phase** (`SimulationCoordinator.AdvanceOnRails` → `IRailsPolicy.Jump` only), so a resource phase would consume nothing at 10⁶×. Rec.: each M6 rule is one closed form `Advance(vehicle, t, Δt)` called by the fixed-step phase and by `RailsPolicy.Jump`; resource events (empty, bus dead, crew thresholds, warnings) become `NextJump` boundaries that drop warp, as the floor does | **Blocker** |
| 2 | **Free torque.** The capsule's `ReactionTorque` stand-in and `AttitudeThrusterModuleDefinition` burn nothing. Stage RCS on `mount_9m_7` (4 × 2 kN) and `tank_3m7_l6_upper` (4 × 220 N) has no MMH/NTO in its host, so it goes inert once charged: add 300 kg (S2) and 150 kg (S3, RM #9) **(U)**. Replace the capsule stand-in with its 12 × 220 N thrusters on the geometry rule | **Blocker** |
| 3 | `solar_wing`, `antenna_hga`: `_modules: []`; no deploy state in Core. Service RCS 400 kg, consumables 176 kg and the capsule's 75 kg sit in dry mass (RM §9): make them resources, mass unchanged | Note (data) |
| 4 | `AntennaModuleDefinition(range, power)` is a range threshold: replace with frequency, RF and DC power, gain (dBi), field of regard. Solar panel: add tracking axis, deploy limits. Life support: add CO₂/LiOH. Battery: fine (efficiencies, floor in settings) | Note |
| 5 | On rails attitude is torque-free (`ReferenceFrameHandoff.cs:97-122`) and a drifting orbit-relative hold leaves rails (`RailsHandoff.Turning`): within a jump the attitude is inertial, so Sun incidence is constant. Holds cost propellant via the analytic limit cycle (§5), charged the same at 1× | Note |
| 6 | LiOH is sized to exactly 12 d (38.4 kg of 38), none in the capsule | Note (data) |
| 7 | Outside `UniverseState`: coordinator `_accumulator`/`_stepBeforeRails`, `ControlInputBuffer`, caches. Save hazard (§7) | Note |

---

## 1. Electrical power

### Recommendation
- **One bus per vehicle**: batteries in parallel at a common state of charge (SoC); parts that separate take their own energy. Loads are per-part data.
- **Per wing:** P = S(r)·A·η·sin ψ·L, with S = 1,361 W/m² × (1 AU/r)² (Kopp & Lean 2011; +1 % in March), ψ = angle(ŝ, boom axis) (a 1-axis tracker nulls all but the along-axis component), L = 0 in shadow. `solar_wing` 6.0 m² × 0.255 (30 % × 0.85 packing) → **2,082 W** at ψ 90°. Nothing while stowed, retracting (30 s) or unpowered. No degradation, temperature or self-shadowing (state it).
- **Shadow: cylindrical, sharp, Earth and Moon (Rec.).** Fact: penumbra crossings last **7.9 s** (LEO 200 km) and **10.5 s** (LLO 100 km) at β 0; the cylinder edge sits mid-penumbra, error < 0.2 % of orbit energy. A cone buys nothing. No refraction.
- **Battery (Li-ion class):** η_c = η_d = 0.95; bus drops at the **10 % SoC floor**, restarts at 20 %; surplus shunted; max power service 5 kW, capsule 3 kW. Ground power until lift-off.

### Loads (Rec., per part; sum = RM §4.4: cruise 1.6, surface 1.8, burns 2.6 kW) **(U ±30 %)**
| Part | Load (W) | When |
|---|---|---|
| `capsule_2m5` avionics, guidance, displays | 450 (150 after landing on Earth) | bus up |
| `capsule_2m5` life support (fans, LiOH blower, pump) | 250 (100 after landing) | crewed |
| `capsule_2m5` heaters, RCS valve drivers | 200 (+200 in entry; 140 after landing: lights, beacon) | always |
| `capsule_2m5` omni transceiver (5 W RF, 0 dBi) | 60 | bus up |
| `service_3m7` power distribution, avionics | 150 | always |
| `service_3m7` thermal control (line heaters, pumps): a constant, no thermal model | 290 | always |
| `antenna_hga` S-band 20 W RF + gimbal | 120 | deployed |
| `lander_descent_3m7` standby, valves | 80 (+150 landing radar in DESCENT) | attached |
| any `engine_lander` firing: gimbal actuators, valves | 800 | burning |
| surface operations (cameras, science) | 200 | landed on the Moon |
| **Sums** | cruise **1,600**; surface **1,800**; burn 2,400 (descent 2,550); capsule alone **960** (entry 1,160; after splashdown 450) | |

### Energy balance (fact; P_L 1.6 kW; both wings at ψ = 90° give 4.16 kW)
| Situation | Eclipse | From the battery per eclipse | Generation needed to balance |
|---|---|---|---|
| LEO 200 km, i 28.5°: \|β\| ≤ 28.5 + 23.44 = 51.9°, so no full-sun orbits (β* = 75.8°) | **37.3 min of 88.49** at β 0 (f 0.4213); 36.2 (β 30°), 33.3 (β 50°) | 1.05 kWh | 2.89 kW (sin ψ ≥ 0.69) |
| LLO 100 km, β ≤ ~20° for the ≤ 15° LLO planes (β* = 71.0°) | **46.5 min of 117.79** at β 0 (f 0.3945); 45.6 (β 20°) | 1.30 kWh (12 % of 10.5 kWh) | 2.76 kW (sin ψ ≥ 0.66) |
| Translunar / trans-Earth coast | none in the waxing window (the Earth's shadow is anti-Sun; the TLI point is ~100° from it). Computed by the same rule | — | 1.6 kW (sin ψ ≥ 0.39) |
| Lunar surface, Sun 11° rising (+1° over the 2 h stay; +12.2°/d) | none: no lunar night inside the window (RM §4.4) | — | Booms horizontal: sin ψ = √(1 − cos²e·cos²Δaz) = **0.19** with the boom along the Sun's azimuth (0.79 kW, a deficit), 0.53 at 30°, **1.0** across it (4.16 kW). DESCENT lands across it (S6 T11, `DescentSettings.LandingBoomFromSun`) |

Eclipse fraction, circular orbit: f = (1/π)·acos(√(h² + 2Rh) / ((R + h)·cos β)), and 0 for \|β\| ≥ asin(R/(R + h)) (Wertz, *SMAD* 3rd ed. §5.1). β = asin(ŝ·ĥ).

### Bus dead: what is lost (Rec.; Apollo practice where cited)
No RCS (torque-free tumble); programs halted (plans kept, re-engage after restart); a running engine shuts down, none ignites; displays dark; no comms; wing tracking frozen and **a stowed wing cannot deploy**; fans and LiOH blower stop, so **CO₂ removal stops** while O₂ and water still flow (mechanical regulators, Apollo ECS). Parachutes keep their own pyro batteries (Apollo CM pyro batteries were separate: fact). The bus restarts at 20 % SoC if the wings see the Sun.

### Warp-safe integration (closed form, Rec.)
1. Split [t, t + Δt] at shadow entry/exit, deploy/stow, mode changes and clamp hits. Within a segment attitude (Finding 5), loads and ŝ (≤ 0.04°/h, midpoint) are constant, so P_net is constant.
2. E' = η_c·P_net (P_net > 0) or P_net/η_d; clamp at full (shunt) and the floor (bus dead → new loads, new segment).
3. At 10⁶× a 60 Hz frame is 16,667 s ≈ 3.1 LEO orbits ≈ 7 segments: walk them. For prediction past 30 d use E(k) = E₀ + k·ΔE_orbit while no clamp is hit.
4. Shadow events: shadow function (Escobal 1965; Vallado 4th ed. §5.3 SHADOW/SIGHT) on the patch, 72 samples per revolution + bisection to 1 ms, cached per patch. Contract: take a **trajectory sampler r(t)**, not Kepler elements, so n-body (ADR-0013) needs no consumer branching. Comms occultation reuses it.

---

## 2. Life support

### Recommendation
- **Aggregate pools per vehicle** (design §8) plus a **two-number cabin buffer** (cabin O₂ and CO₂ mass, free volume 8 m³, 295 K **(U)**): without it "O₂ empty" is instant death, which is false. Both are linear, exact across warp. No pressure, humidity, leak or temperature model: word design §8 so.
- **CO₂ removal: LiOH** (Apollo); needs only fan power. Regenerable amine beds (Orion): out.
- **Draw order:** service first; the capsule's reserves and RCS are **sealed until separation** (Apollo CM RCS was inactive until CM/SM separation: fact), opening if no other source remains.
- **Mass:** consumed mass stays on board as waste (no venting), < 0.1 % of R's Δv (state it).

### Rates (NASA BVAD, NASA/TP-2015-218570/REV1 2018, nominal, rounded, as RM §4.5) **(U ±15 %)**. Rev2 (2022) gives metabolic O₂ 0.84–1.08 kg/CM-d.
| Item | per crew-day | per crew-second (data) | Loaded (service + capsule) | Flown 6.9 d, 2 crew: used / left | Design 12 d |
|---|---|---|---|---|---|
| O₂ (metabolic 0.82 + 10 % leak allowance) | 0.84 kg | 9.72e-6 kg/s | 22 + 5 | 11.6 / 15.4 | 20.2 / 6.8 |
| Water (drink, food preparation, hygiene) | 3.0 kg | 3.47e-5 | 72 + 10 | 41.4 / 40.6 | 72.0 / 10.0 |
| Food incl. packaging | 1.8 kg | 2.08e-5 | 44 + 0 | 24.8 / 19.2 | 43.2 / 0.8 |
| CO₂ produced | 1.04 kg | 1.20e-5 | — | — | — |
| LiOH incl. canister (stoichiometric 1.09 kg/kg CO₂, ~75 % utilisation (U)) | 1.6 kg | 1.85e-5 | 38 + **0 → Rec. 42 + 3.2** | 22.1 / 15.9 | 38.4 / **−0.4** |

Rec. data change: LiOH 42 kg in the service and 3.2 kg (1 d) in the capsule (+7.2 kg total). Power for life support is the 250 W in §1.

### Consequences (fact: ideal gas, V 8 m³, 295 K, 2 crew; thresholds per NASA-STD-3001 Vol. 2 and the OCHMO CO₂ brief; times **(U)**)
| Supply lost | Clock | Times from the event | Outcome (Rec.) |
|---|---|---|---|
| CO₂ removal (bus dead or LiOH out) | ppCO₂ rises **0.604 kPa/h** (0.0867 kg/h over 0.1435 kg/kPa) | 0.4 → 1.0 kPa (7.5 mmHg, symptoms; standard limit 3 mmHg 1-h average): **1.0 h**. → 2.0 kPa (Apollo 13 reached ~15 mmHg (U)): **2.6 h**. → 4.0 kPa (30 mmHg, severe): **6.0 h**. → **8.0 kPa (60 mmHg): 12.6 h, incapacitation** | warnings at 1 / 2 / 4 kPa; **crew lost** at 8 kPa |
| O₂ supply (tanks empty) | ppO₂ falls **0.65 kPa/h** (0.068 kg/h over 0.104 kg/kPa) | 21 → 15 kPa (≈ 2.7 km equivalent): **9.2 h**, impaired. → **10 kPa (≈ 6 km): 16.8 h, incapacitation** | **crew lost** at 10 kPa. CO₂ kills first when both stop: teach it |
| Water | — | impaired after 1 d, **3 d** to incapacitation **(U, 2–5 d)** | crew lost at 3 d |
| Food | none | weeks | warning only, within any slice mission |

**At 10⁶× warp:** every pool is linear. The read-out shows time to empty and time to the next consequence ("O₂ 15.4 kg · empty in 4 d 14 h"; "CO₂ 2.0 kPa in 2 h 36 m"). Warp drops at 24 h, 1 h and at each event (Finding 1).

---

## 3. Communications

### Recommendation
- **Link budget:** C/N₀ = P_t + G_t + G_r − L_fs − 3 dB − 10 log₁₀(k·T_sys), T_sys 100 K (U). Ground 34 m, η 0.6: **55.7 dBi**; HGA 0.9 m, η 0.55: **23.7 dBi**, beamwidth **10.6°**; L_fs **211.0 dB** at the mean range. C/N₀: HGA **87.0 dB-Hz** (≈ 125 Mbit/s at E_b/N₀ 6 dB), service omni 20 W **63.3** (≈ 0.5 Mbit/s), capsule omni 5 W **57.2**. Tiers only: **HIGH** ≥ 1 Mbit/s, **LOW** ≥ 1 kbit/s (C/N₀ ≥ 40 dB-Hz), **NONE**. Fact: an omni closes at lunar range (Apollo flew voice on omnis), so the HGA buys rate, not contact: gate nothing on HIGH.
- **Ground network: 3 stations, 10° mask (Rec.)**, DSN-like (35.4° N 116.9° W; 40.4° N 4.3° W; 35.4° S 149.0° E) or fictional at 120° (GM). "Earth in line of sight" gives a continuous LEO link, which is false. Fact (author's run): LEO 200 km **0.1–1 %** of the time (passes ≤ 3.6 min); 10,000 km 66 %; 30,000 km 89 %; lunar range **97–100 %** (δ −21…+21°).
- **Occultation:** line of sight vs Earth (station elevation) and Moon (sphere, no terrain), same sampler as §1. **LLO 100 km: LOS 46.5 min of every 117.8 min** (Earth near the plane; the station offset moves AOS/LOS ≤ 20 s). LOI and retrograde TEI are in LOS. Entry blackout 3–4 min: not in Core; Rec. q̇ > 0.5 MW/m² ⇒ no link (U).
- **HGA:** 2-axis gimbal, **hemispheric field of regard** about its mount normal, no body blockage (state it), lock 30 s after Earth enters (U); else omni. Programs never steer for comms: no attitude conflict, honestly, since the omni backs it up.
- **Signal delay** (fact: range/c = **1.213–1.354 s**, 1.283 s at 384,748 km). Rec.: delay **commands to an uncrewed active vehicle** (executed at t_send + τ, shown state τ old: ≈ 2.6 s round trip, a real penalty for remote landing; saved as a queue). **Crewed: no control delay** (the crew is on board; anything else falsifies); the comms display shows "LIGHT TIME 1.28 s". Fallback: informational only. **GM question.**

## 4. What comms gates (keep it small)

| Function | Rec. default | Why |
|---|---|---|
| Crewed flight, programs, planning | **nothing gated** | The onboard computer can plan return burns (Apollo P37 return-to-Earth: fact). Gating it would be a gimmick |
| Uncrewed vehicle control | needs ≥ LOW. With no link, the vehicle keeps its last mode and program | ground-commanded (design §8) |
| Map "state source" label | TRACKED (ground) with a link, ONBOARD without. **No accuracy change** (no covariance: too deep for M6, state it) | honest label, zero cost |
| Mission record | telemetry gaps marked in the flight record | design §8 "telemetry" |

---

## 5. RCS / attitude propellant

### Recommendation
- MMH/NTO, **I_sp 285 s** steady state (220 N class; the catalogue value). Pulsed I_sp **200 s** for minimum-impulse limit cycles **(U: 150–230 s at 20–50 ms pulses)**.
- **Active control and slews:** ṁ = Σᵢ |τᵢ|·(Nᵢ·F/τ_max,i)/(I_sp·g₀), Nᵢ = nozzles contributing to τ_max,i (both from `TorqueAbout`'s columns: arm from geometry). Bang-coast-bang slew: m = 2·I·ω_c/(ℓ·I_sp·g₀).
- **Settled dead-band hold** (same at 1× and on rails): ṁ = (n·F·t_min)²·ℓ/(4·I·θ_db·I_sp,p·g₀) per axis, from ω_lc = n·F·ℓ·t_min/(2I), firings at ω_lc/(2θ_db), n·F·t_min/(I_sp,p·g₀) each; n = 2, t_min 30 ms **(U)**. Goes as 1/θ_db and 1/I. No disturbance torques (gravity gradient, solar pressure): state it.
- **Defaults:** dead-band **2°** coasting, 0.5° in ORIENT/EXEC (U), one setting. **Depletion:** that host gives no torque, holds fail; warnings at 25 % and 10 %. **Translation still not modelled** (separation and ullage impulses only, which draw propellant).

### Expected use, reference mission (I from geometry, **(U ±50 %)**; the test asserts formulas, not these inertias)
| Stage / host (loaded) | Phase | Basis | kg |
|---|---|---|---|
| S2 `mount_9m_7` (Rec. 300) | ORIENT for TLI, 373 t stack | 2Iω/(ℓ·I_sp·g₀), I 3.5e8, ω 0.5°/s, ℓ ≈ 40 m | ≈ 55 |
| S3 `tank_3m7_l6_upper` (Rec. 150) | ullage before 2 restarts (4 × 220 N, 30 s) + disposal | 9.4 kg per settling | ≈ 25–40 |
| R `service_3m7` (400) | translunar hold at 2° (68 t: 1.2 kg/d × 3 d) + ~10 slews × 2 kg | formulas | ≈ 25 |
| R | LLO holds, descent roll and trim, ascent, TEI orient | (U) | ≈ 30–50 |
| R | return coast at 2° (R + C, 11 t: **10.6 kg/d** × 2.7 d) + 3 MCC slews | formulas | ≈ 30 |
| **R total** | | | **≈ 85–105 used, ≥ 290 left at jettison** |
| Capsule (60, sealed until separation) | 15 min hold at 2° (**3.3 kg/h**) + entry: bank reversals 0.42 kg each × 3–4, bank modulation, rate damping | M5 §C | **5–20 used, ≥ 35 left at splashdown** |

| Hold, dead-band θ_db | 0.1° | 0.5° | 2° | 5° |
|---|---|---|---|---|
| Translunar stack 68 t (kg/d) | 24.5 | 4.9 | 1.2 | 0.5 |
| Return R + C 11 t (kg/d) | **212** | 42 | 10.6 | 4.2 |
| Capsule alone 3.9 t (kg/h) | **65** | 13 | 3.3 | 1.3 |

---

## 6. Crew and equipment thermal environment: **OUT of M6 (Rec.)**
An honest cabin temperature needs attitude-dependent sunlight, radiators and load heat; "temperature from power" alone is false. PTC roll leaves rails today (`RailsHandoff.Turning`) and means nothing without a heat balance. Keep the constant heater lines; state in design §8: "no thermal balance; heaters are a constant load; PTC not required".

---

## 7. Save / load (quicksave)

**New state per vehicle:** battery energy per part, bus up/dead and restart latch; pools (O₂, water, food, LiOH, MMH/NTO per host) and seal flags; cabin O₂/CO₂ masses; crew state and event times; deploy states and progress, wing and HGA gimbal angles; dead-bands; the delayed-command queue; latched warnings. **Not saved (derived):** link state, shadow/occultation caches, predicted events.

**Invariants (Rec.):**
1. Every double round-trips **bit-exact**: write G17 or the raw `DoubleToInt64Bits`, not Newtonsoft's default formatting. Disallow NaN; −0.0 is allowed.
2. Time is saved as (`TimeBase`, `FixedStepsSinceBase`, `FixedStepSinceBase`) plus `StepCount` and `Seed` with the RNG stream state, never as `Time`.
3. Saves happen only between steps. The coordinator's accumulator (< 0.02 s) is dropped and `_stepBeforeRails` is saved; state both.
4. Everything the `StateCopier` walks is in the schema. Guard test: field set from reflection equals the schema's field set.
5. Parts are saved by catalogue id plus a definition hash. On load an unknown id is refused, and a changed definition warns.
6. Format version with forward-only migrations; never load a newer save.
7. Persistent inputs (`VehicleCommands`, program memory, flight plan) are already in `VehicleState`; the per-frame `ControlInputBuffer` is not saved.
8. Bit-exact replay is required **on the same build and platform only**. Mono, IL2CPP, x64 and ARM64 `Math` may differ; state it.

**Round-trip test:** save, load, continue at 12 points; final and leg hashes equal the uninterrupted run: (1) pad hold; (2) max-Q; (3) LEO on rails in eclipse; (4) mid-TLI burn; (5) translunar coast in a dead-band hold; (6) 1 s before the SOI change; (7) LLO in far-side LOS and eclipse; (8) mid-PDI; (9) landed; (10) mid-lunar ascent; (11) capsule alone at peak heating; (12) under the mains.

---

## 8. Acceptance: stock LV-9, reference mission, nominal procedure

Procedure (Rec.): wings and HGA stowed from lift-off to TLI cut-off (TLI ends at 0.88 g, over the 0.5 g wing limit). Deploy after TLI. Stow for PDI → touchdown (≈ 1.6 g contact peak), lunar ascent → circularisation and TEI (1.35 g). Run MCCs at ≤ 35 % throttle, or stow.

| Milestone | Battery SoC (10.5 kWh; floor 10 %) | Consumables / RCS | Comms |
|---|---|---|---|
| TLI cut-off (≈ T+1.5–2 h, stowed throughout) | **min ≥ 65 %** (calc. 68 % at 2 h) | — | LEO 0.1–1 %; TLI likely out of contact |
| Translunar coast | 100 % within 2 h of deploy | R hold ≤ 2 kg/d | ≥ 97 % |
| LLO, ~9 + ~3 orbits | per-orbit min **≥ 85 %** at sin ψ ≥ 0.8 | — | **LOS 46.5 min per orbit**, ~12 windows, LOI in LOS |
| Descent → surface 2 h | ≥ 75 % after descent; surface 80–100 % (heading) | — | 97–100 % |
| Ascent → after TEI | ≥ 80 % | — | — |
| R jettison (EI − 15 min, T+6 d 21 h 09 m) | 100 % | O₂ 15.4, water 40.6, food 19.2, LiOH 15.9 (19.9 with the Rec. 42) kg left in total; R RCS **≥ 290 kg** | ≥ 97 % |
| Splashdown | capsule **≥ 85 %** (calc. 88 %); **≥ 40 % after 4 h of recovery** (calc. 45 %) | capsule O₂ 5.0, water 10, LiOH 3.2 kg; RCS **≥ 35 kg** | blackout 3–4 min |
| Whole mission | never below 65 % | crew nominal throughout | **≈ 90 % of MET in contact** |

**Failure cases a player can hit (scenario tests):**
1. **Wings left stowed or edge-on** (Sun along the booms) after TLI: bus dead at 9.45 kWh × 0.95/1.6 kW = **5.61 h** → ≈ **T+5 h 33 m**; the wings can no longer deploy; CO₂ hits 8 kPa **12.6 h** later (≈ T+18 h): crew lost.
2. **Separating too early:** the capsule alone draws 0.96 kW from 3.85 kWh deliverable. Before **EI − 1 h 50 m**: no 4 h recovery margin. Before **EI − 4 h 00 m**: bus dead before EI, no bank control; the frozen lift vector skips out (lift-up) or flies > 10 g (lift-down).
3. **Tight dead-band at warp:** 0.1° on the return coast draws **212 kg/d**, emptying R's ≈ 340 kg ≈ 1.6 d into the 2.7 d coast (MCC-2/3 cannot be oriented). On the capsule alone 0.1° burns **65 kg/h**: 60 kg gone in ≈ 55 min, no RCS for entry.

---

## 9. Tests and reference values (essential only; asserted against these numbers)

| Area | Test | Reference | Tol. | Kind |
|---|---|---|---|---|
| 1 | Eclipse fraction, circular, cylindrical shadow | LEO 200 km: β 0 → **0.4213** (37.28 min of 88.494); β 50° → 0.3757; β ≥ 75.835° → 0. LLO 100 km: β 0 → **0.3945** (46.47 of 117.791 min) | 1e-4 | unit |
| 1 | Wing output, 1-axis | 1,361 × 6.0 × 0.255 = **2,082.3 W** at ψ 90°, 1 AU; × sin ψ | 1e-9 rel | unit |
| 1 | Bus-dead time, no generation, 1.6 kW, 10.5 kWh, floor 10 %, η_d 0.95 | **20,199 s** (5.611 h) | 1 s | unit |
| 1 | Rails parity: 10 LEO orbits in one jump vs 0.02 s steps (P_g 3,330, P_L 1,600 W) | per orbit −1.046 kWh in eclipse, +1.402 kWh in sun (unclamped) | 1e-6 rel | unit |
| 2 | Pools linear: O₂ 27 kg, 2 crew | empty at **16.07 d** (1.389e6 s) | 1 s | unit |
| 2 | CO₂ buffer 0.4 → 8.0 kPa, V 8 m³, 295 K, 2 crew | **12.59 h** (Δp·V·M/(R·T·ṁ)) | 1e-9 rel | unit |
| 3 | Light time, path loss, HGA gain | 1.28338 s at 384,748 km; L_fs **211.00 dB** at 2.2 GHz; 23.74 dBi | 1e-9 rel; 0.01 dB | unit |
| 3 | Moon occultation, LLO 100 km, Earth in plane | LOS **46.47 min** per orbit | 30 s | unit |
| 5 | Slew propellant, capsule I 3,000 kg·m², ω 2°/s, ℓ 1.14 m, I_sp 285 s | **0.0657 kg** | 5 % (profile) | unit |
| 5 | Limit-cycle formula, the same capsule at 2°, I_sp,p 200 s | **20.9 kg/d** pitch | 1e-9 rel | unit |
| 5 | Empty RCS host gives zero torque; a sealed capsule draws nothing while attached | exact | — | unit |
| 7 | 12-point save → load → continue | final and leg hashes equal | bit-exact | **LongRun** |
| 7 | Schema covers `StateCopier`'s field set; doubles bit-exact (edge values) | exact | — | guard |
| 8 | Reference mission margins (§8 table); failures 1–3 | §8 | as stated | **LongRun** |

**Numerics:**
- Every M6 rule is piecewise-constant-rate, so `MaxStep` = ∞: no step limit at any warp.
- Events are found by root-finding on the patch's conic (shadow, occultation) or solved exactly (linear pools, battery clamps). Bisect to 1 ms.
- Parity between rails and fixed steps is a tolerance (1e-6 relative), not bit-exact: summation order differs. Save/load replay is bit-exact.

**Cut order (if M6 runs long):**
1. Station network → "Earth not occulted" plus a fixed LEO gap rule.
2. Signal delay → informational only.
3. HGA field of regard → locked whenever deployed.
4. Water and food consequences → warnings.
5. Periodic shortcut in event prediction → horizon of 14 d.

**Never cut:** closed forms on rails with resource jump boundaries (Finding 1); Earth and Moon shadow; the bus-dead consequences; the CO₂ clock; RCS propellant from torque; Moon occultation; save round-trip hashes.

## As built (S6 T4, `sprint6/t4-living-vehicle-core`)
Rules in `Core/VehicleSystems` (`IVehicleSystems.Advance` walking segments of the rule table — power, life support, attitude hold, comms — from the
fixed-step phase and the rails jump alike; transitions split by sampling + bisection to 0.1 ms; warp stops forecast on a captured copy). Flux and
ŝ from the reference body's centre at each segment's midpoint (parity 9e-7 over 10 LEO orbits). Mission as flown: TLI cut-off T+0.74 h (not 1.5 h);
case 1 bus dead T+5.66 h, crew lost T+18.25 h; case 3 R empty 1.52 d at 206 kg/d. Differences: capsule hold 1.6 kg/h (not 3.3: ring geometry's
arm); R uses ≈ 126 kg (S2 ORIENT shares with the quads); surface SoC falls with the landed heading (sin ψ ≈ 0.2). Cut: command delay (informational
only), HGA lock-on time, ullage draws, thermal cooling under warp.

## Open questions (GM) — Rec. default in bold
1. Signal delay: **delays commands to uncrewed vehicles, informational for crewed**, or informational only?
2. Comms gating for crewed flight: **nothing**, or ground-planner proposals need a link?
3. Ground network: **3 DSN-like sites, 10° mask** (real coordinates or fictional at 120°?), or "Earth in line of sight"?
4. Crew incapacitation (CO₂ 8 kPa, O₂ 10 kPa, water 3 d): **mission ends, crew lost**, or warnings only (forgiving sandbox)?
5. Thermal environment: **OUT of M6**, stated in design §8?
6. Default dead-bands: **2° coasting, 0.5° pointing**?
7. Capsule RCS and consumables **sealed until separation** (Apollo practice)?
8. Data changes: **LiOH 42 + 3.2 kg capsule; MMH/NTO 300 kg S2, 150 kg S3**?
9. Save determinism: **bit-exact on the same build and platform only**?
