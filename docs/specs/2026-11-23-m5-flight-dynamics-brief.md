# Spatium — M5 "And back": Flight-Dynamics Brief

- **Date:** 2026-11-23 · **Status:** v1 by the `astrodynamicist`, for the M5 engineers. Builds on the
  [reference mission](2026-11-21-reference-mission-and-catalogue.md) (RM §n) and the [M4 brief](2026-11-22-m4-flight-dynamics-brief.md)
  (M4 §n). Same conventions: SI; **ECI/MCI** = Earth-/Moon-centred inertial (J2000 ecliptic axes); **ECEF** = Earth-fixed;
  v_rel = v − ω_E × r (the air co-rotates); epochs are simulation time; **(U)** = uncertain; **Fact** = sourced or derived here;
  **Rec.** = recommendation.
- **Method:** closed forms (cited) plus the author's own numerical checks (scripts in the session scratchpad, not in the repo):
  a planar point-mass lunar descent/ascent optimiser (linear-tangent steering, RK4 0.5–1 s); a planar patched-conic TEI solver
  (Moon circular at 384,748 km, SOI 66,243 km, γ at 121.9 km); a 3-DOF planar entry over US76 with the game's 86–140 km tail
  nodes (RK4 0.1 s), Sutton–Graves and Tauber–Sutton heating; a numerical predictor–corrector (NPC) entry guidance; a 1-DOF
  parachute drop. Telemetry: `LunarMissionEndToEndTests` and an LV-9 kick sweep 4.0–4.5° with per-second structure loads.

## Findings on the M4 build (Part 1)

| # | Finding | Grade |
|---|---|---|
| 1 | **LV-9 breakup at kicks 4.1–4.3° is an attitude-command transient at the closed-loop hand-over, not aerodynamics.** It happens the step q falls below 1 kPa (T+157.9/161.3/165.2 s; q 1.0 kPa, α 0.4°, Mach 7) while S1 still burns. The breaking joint is not recorded (the break removes it), but it is the S3 3.7 m stack in **bending** by inference: at 4.0° the same step peaks `Upper-stage tank → adapter_9m_3m7` at **95.4 %** (10.1 MN·m) and `Propellant tank 16 m → Upper-stage tank` at 94.8 %; the nominal 3.8° flies at **87 %** (e2e), i.e. past the design limit (1/1.4 = 71 %). Cause: `GravityTurnGuidance.cs:127-148` bounds the command only by a 3° *position* lead; `AttitudeController.cs:32-38` then runs ω_n = √(α_max/0.2 rad) with S1's 34 gimbals (~8.6 MN side force, α_max ≈ 0.05 rad/s²). The damping term −2ω_n·ω at the end of the turn asks for near-full angular acceleration; the 250 t above S2 reacts it in bending (≈ 0.05 rad/s² × 250 t × ~20 m × ~40 m ≈ 10 MN·m). **Non-monotonic** because at ≤ 4.0° the jump is smaller, and at ≥ 4.4° q < 1 kPa comes after S1 burnout, so the hand-over runs on S2 (18 MN, ~⅕ the authority). **Fix (guidance, not structure or q·α):** rate-limit every program's attitude *command* (launchers 1°/s, Rec.) and cap the controller's angular acceleration (setting, launchers 0.5°/s²). Re-run the 2.5–4.5° sweep: the peak should fall to the axial 66 % (interstage compression) | **Blocker** (nominal flight over the design limit) |
| 2 | Lunar lift-off as the catalogue states it ("separate first, then ignite", RM §3.1) drops R onto D: `engine_lander` spools 1.0 s and there is no vehicle–vehicle contact. Use the pad rule instead: ignite with D attached, release the decoupler at thrust ≥ 1.2 × R's local weight (`ReleaseThrustToWeight`) (§A) | **Blocker** for M5 |
| 3 | `EncounterAnalysis.FillReturn` (`Planning/EncounterAnalysis.cs:187-216`) runs only after an `Encounter` patch, so a TEI plan (Moon patch → Earth patch) gets no γ_EI or corridor read-out. The corridor is body data for lunar return only (`Bodies/EntryCorridor.cs`, −7.4…−5.2° at 10.98 km/s). A LEO return enters at γ ≈ −0.5…−2° and cannot skip, yet the fit would call it `TooShallow`. Fix: an entry read-out for **any** patch about a body with a corridor, with the overshoot test applied only when v_EI exceeds local circular speed (§B) | **Blocker** for M5 planning |
| 4 | Capsule aero as built: `AerodynamicsPhase.cs:99` axial q·cos²α and `:134-140` Newtonian cap normal force, k = I₂/I₁ = 0.0951 at R_s = 1.2 D. That gives L/D(20°) = 0.325 ✓, but the hypersonic C_D at trim is C_A·0.840 = **1.09**, so β = **728 kg/m²** against RM's 611. Set `HeatShieldFace` hypersonic C_A to **1.55** (≈ Newtonian 1.68 for this cap at C_p,max 1.84) for C_D(20°) ≈ 1.30 (U ±10 %). The trim needs a lateral CoM offset (§D). `PartDefinition.CentreOfMassOffset` already exists; the asset exposes only `_centreOfMassZ` (= 0, so x_cg ≈ 1.34 m = 0.54 D from the shield, too far aft) | Note (data) |
| 5 | Braking (`Flight/BrakingGuidance.cs`) is right and near-optimal. Constant 0.90 throttle, linear-tangent, free downrange, PDI by predicted cut-off. Optimum PDI → high gate (2 km, 50, −30 m/s), m₀ 51.8 t, 135 kN: **1,739–1,742 m/s**; flown **1,723** (the trim raises θ above 0.90). Optimum PDI → rest at the surface: **1,815–1,818** at 0.90, **1,796** at full throttle (site 0 / −1.9 km). Flown PDI → touchdown 2,034–2,046, so approach + terminal (311 m/s) cost **≈ 236 m/s** over the optimum: ≈ g·t over 118 s of approach and 44 s of terminal. A tighter visibility profile saves ≈ 100–120 m/s and lands at ≈ 1,920–1,940: high gate 1,500 m, 3 km out, 65 m/s, −30 m/s (approach ≈ 70 s); terminal from 30 m at −2 m/s, −1 m/s below 10 m. Optional: 2,100 is met | Note |
| 6 | EXEC residual through a mid-burn staging (26.9 mm/s vs 1.8 mm/s) is **cross-track**. The CoM jumps and the new stage's thrust line settles while it thrusts, with û held fixed (`NodeExecutionProgram.cs:247-287`). It is not cut-off error (the along-track measure is exact). Matters little: 0.03 m/s at TLI is ≈ 15 km of periselene, inside MCC. Optional fix: for vector cut-offs steer along Δv_go, not û, after a staging | Note |
| 7 | TLI budget line: the non-planar free return costs 3,160–3,170 (date-dependent), and the fixed-vector loss with S2's last 106 m/s at 4 g plus S3 is **66** (Robbins 62 for S3 alone). Line = planned + `INodeBurnCalculator`'s Robbins loss + 10 → **3,240 m/s** for the stock mission; S3 keeps 25.5 t. Deorbit line from the 112 km orbit: **22 m/s** | Note |
| 8 | ORIENT 1,071 s on the 373 t stack. The only torque is the capsule's 3/3/1.5 kN·m (`TestLv9.cs:51`, `capsule_2m5.asset`); I ≈ 3–4e8 kg·m² gives α ≈ 1e-5 rad/s². Real upper stages carry their own attitude control: the S-IVB APS gave ~0.3–1°/s (U). Rec.: stage RCS as data, S2 (9 m) 4 × 2 kN at the aft skirt (≈ 160 kN·m at ~40 m arm), S3 the catalogue's 4 × 220 N (#9). Target a 90° slew in ≤ 3.5 min (α ≥ 2e-4 rad/s², rate cap 0.5°/s). The capsule's 3 kN·m is ≈ 3× its 12 × 220 N RCS (pairs ~1 m arm ⇒ ~1 kN·m pitch/yaw, ~0.5 kN·m roll): harmless in vacuum, but it fights the aero trim in entry (§C) | Note |
| 9 | Launch window (`Planning/LaunchWindowCalculator.cs:78-82`) is correct for a due-east launch: the plane normal is local north at lift-off, the plane is inertial and the ascent holds it. Omits: the day's **second** opportunity (it returns the first root only); no fallback when \|δ_target\| > latitude (no root, silent); lighting; and J2 nodal regression, which is absent from the sim (consistent, but real parking orbits regress **−7.85°/day** at 200 km, 28.5°; state it in the glossary) | Note |
| 10 | E2E numbers check out: Δv 3,424 = 3,481.4·ln(19.53/7.31); LOI flown 902 against the 898 plan; MCC 13.7 m/s mostly radial (−13.4), as the fixed-vector TLI's ω shift predicts (M4 §B: 15). TLI "vector residual 146 mm/s" is the deliberate energy cut-off, not an error: label it so | Note |

---

## A. Lunar ascent (site → 15 × 100 km → 100 km circular)

### Recommendation
- **ASCENT on an airless body** reuses `PoweredExplicitGuidance`, as LM ascent guidance did after its vertical rise (Bennett, NASA TN D-6846, 1972).
  1. **Lift-off.** Ignite R's engine with D attached. Release the R/D decoupler at R thrust ≥ 1.2 × R's local weight (Finding 2). D stays `Landed` as its own vehicle. Plume and blast on D are not modelled (state it).
  2. **Vertical rise** 10 s. Fact: T/W 4.73 lunar g gives +305 m and 61 m/s. D's top (4.9 m) is cleared in ~1.3 s.
  3. **Pitch-over** to the PEG thrust direction at ≤ 10°/s. PEG converges during the rise; never steer on an unconverged solution (M4 §A step 8).
  4. **PEG Direct** to the insertion state: r = R_M + 15 km above datum, γ = 0, v = **1,692.3 m/s** inertial (periapsis of 15 × 100 km), downrange free, plane î_h from the rule below.
  5. Terminal freeze 4 s; in-step cut-off.
  6. **Circularise** at apoapsis by an EXEC node, which the program plants: **19.5 m/s**.
- No atmosphere phase, no q-bucket, no g-limit: the burnout acceleration is 1.35 Earth g. Gate on the deployables: wings and HGA stowed (wing limit 0.5 g) or a refusal.
- **Terrain:** insertion at 15 km above datum keeps ≥ 3.5 km of clearance 5 km downrange for a mare site (trace below). Refuse or raise h_ins when `MaxHeightInBand` under the first 150 km of track exceeds h_ins − 5 km.
- **Do not** insert directly into the 100 km circle: it costs **2,508 m/s**.

### The plane rule (fact + Rec.)
R does not rendezvous (no LOR), so the 173.3° arrival orbit does not matter. Choose the plane for TEI:
- **n̂ = ±unit(r̂_site(t_L) × v̂∞(t_TEI))**, with v̂∞ the outgoing asymptote from the return planner (§B). − for retrograde (westward), + for prograde (eastward).
- The launch azimuth follows from the downrange direction n̂ × r̂_site in the site's east/north frame. The rotation correction is 0.16° (4.6 m/s on 1,692).
- **Why the window is always open:** the Moon is tidally locked, and v̂∞ for a return lies near the Moon's orbit plane, opposite its motion, so it is nearly fixed in the Moon-fixed frame (± optical libration, ~8°). The plane through the site and v̂∞ is therefore nearly fixed in MCF: lift-off at any time; phase by revolution.
- **Drift before TEI:** inertially v̂∞ turns at n_M = 13.18°/d about the Moon's orbit pole. The out-of-plane drift is n_M·Δt·sin(i_rel), with i_rel ≤ ~7°: 0.4° over 6 h, i.e. +6 m/s at TEI (cosine rule). Negligible.
- **Prograde vs retrograde:** prograde saves 2 × 4.6 m/s (surface rotation) and puts TEI on the **near side** (in contact). Retrograde (Apollo, as arrived) puts it on the far side. Rec.: default retrograde for heritage, with the player's choice; the Δv difference is 9 m/s.

### Values (fact; author's optimiser, m₀ 19.53 t, F 150 kN, Isp 355 s, site −1.9 km, 10 s vertical rise)
| Insertion (km above datum) | Burn (s) | Δv ascent + circ (m/s) retro / pro | Mass after circ (t) |
|---|---|---|---|
| **15 × 100** | 184 | **1,837** / 1,828 | 11.52 |
| 18 × 100 (Apollo-like 17 × 83) | 185 | 1,847 / 1,839 | 11.49 |
| 25 × 100 | 188 | 1,879 / 1,871 | 11.38 |
| 100 circular, direct | 233 | 2,508 / 2,503 | 9.50 |
- Apollo LM ascent: 1,845 m/s to 17 × 83 km (RM §1.2 row 8). Budget **1,890** leaves 53 m/s.
- Trace (15 × 100, retro): +3.6 km at 5 km downrange (T+48 s), +7.8 km at 20 km, +12.7 km at 50 km. Insertion 133 km downrange at T+184 s.

### Acceptance
- **LongRun** from the e2e landed state: 15 × 100 km ± 0.5 km and γ ± 0.05° at cut-off, i.e. ±0.3 m/s; plane ± 0.05° of n̂.
- Δv ascent + circ **1,840 ± 25 m/s** (U), mass after circularisation 11.5 ± 0.1 t.
- D stays on the surface and R never touches it after release (separation ≥ 5 m by T+3 s).
- Wings stowed throughout.

---

## B. TEI and the return

### Recommendation
- **Via orbit, not direct from the surface.** Direct ascent onto the escape hyperbola needs the site θ∞ ≈ 130–135° from v̂∞ along the track. The site is ~60° from it, so a direct ascent needs a powered arc or a coast. The Δv is a wash (≈ 2.75–2.85 km/s both ways) and the burns are not shown separately.
- **TEI is one EXEC burn with the fixed vector and energy cut-off.** R is ~11.5 t at 150 kN: t_b ≈ 67 s, n_LLO·t_b = 0.059, Robbins loss **0.15 m/s**. Then 2–3 MCCs.

### TEI Δv vs return time (fact; planar patched conics, 100 km circular LLO, γ_EI −6.5° at 121.9 km, minimum-Δv family)
| TEI → EI (d) | 2.38 | **2.52** | 2.70 | **2.94** | 3.10 | 3.30 | 3.58 | 4.09 |
|---|---|---|---|---|---|---|---|---|
| TEI Δv (m/s) | 1,050 | **1,000** | 950 | **900** | 875 | 850 | 825 | 800 |
| v∞ (m/s) | 1,365 | 1,264 | 1,157 | 1,040 | 978 | 912 | 841 | 765 |
| v_EI inertial (m/s) | 11,041 | 11,029 | 11,018 | 11,007 | 11,001 | 10,996 | 10,991 | 10,986 |
- Check: Apollo 11 flew TEI 1,001 m/s with TEI → EI 59.6 h = 2.48 d (Orloff, NASA SP-2000-4029). ✓
- Out of plane by Δi at the burn: Δv = √(v_c² + v_p² − 2v_c·v_p·cos Δi): **+17 m/s at 5°, +67 at 10°** (3.0 d case). The plane rule (§A) makes Δi ≈ 0.
- **Where to burn:** at the departure hyperbola's periapsis on the LLO, θ∞ = acos(−1/e) *before* the outgoing asymptote along the motion, with e = 1 + r_p·v∞²/μ_M. That is 135.4° at v∞ 1,040 and 128.7° at 1,264. One opportunity per 117.8 min revolution.
- **Steering the landing longitude:** each revolution later moves the landing ≈ 29.5° west (Earth turns 15°/h). Fine-tune with the return time: ±0.25 d ≈ ±50 m/s, ≈ ±90° of longitude.
- **Sensitivities at γ_EI −6.5° (fact):**

  | Return | ∂h_perigee/∂Δv_TEI | ∂h_perigee/∂t_ign (late) |
  |---|---|---|
  | 2.5 d | **−155 km per m/s** | +64 km per s |
  | 2.9 d | −186 km per m/s | +47 km per s |

  - Near the corridor, dγ_EI/dh_p ≈ 0.04°/km (−7.4° ↔ 14 km, −6.5° ↔ 39 km, −5.2° ↔ 68 km of vacuum perigee). So 0.1 m/s of TEI error moves γ by ≈ 0.6°.
  - EXEC's in-step cut-off (≤ 0.02 m/s) and 1-step timing (0.02 s → ≤ 1.3 km) leave ≈ 3–4 km (0.15°) for the MCC.
  - The fixed-vector apse rotation scales as (n·t_b)²: ≈ 0.003° here, against −0.40° on TLI.
- **MCC sensitivity on the return conic:** ∂h_p/∂v_t = 2r_p/v_t, with v_t = h/r and h = √(2μ_E·r_p). That is **54 / 36 / 18 / 9 km per m/s** at r = 300 / 200 / 100 / 50 Mm.
  - Plan MCC-1 at TEI + 15 h (≤ 3 m/s, absorbs TEI pointing: 0.1° on 1,000 m/s = 1.7 m/s, mostly out of plane), MCC-2 at EI − 15 h (≤ 1 m/s), MCC-3 at EI − 3 h (≤ 0.5 m/s).
  - Apollo 11 flew one return MCC of 1.5 m/s (U). Budget 30 (RM) stands.

### Read-outs the map needs (all from the predictor; ECI for γ, ECEF for the ground)
- **Return perigee** altitude.
- **γ_EI** (inertial at 121.9 km, as TN D-6725 defines the corridor) on a corridor bar: −7.4 (10 g with full lift-up) … −5.2 (skip even with full lift-down), target −6.5, plus the TooSteep / InCorridor / TooShallow word.
- **v_EI** and **EI time** (and TEI → EI).
- **Predicted landing point:** rotate the EI state to ECEF at t_EI. Fly the ground track along v_rel's azimuth for the entry program's target range (default 2,500 km, §D); doing this in ECEF with v_rel includes the Earth's ~2° of rotation during the 8-min entry. Show latitude/longitude, `SurfaceKind` (ocean/land, §G) and local solar time, plus a footprint line from full lift-up to full lift-down (≈ 1,400–3,500 km).
- **Contract (Finding 3):** a `ReturnReadout`/entry read-out per patch about any body with an `EntryCorridor`, not only after an encounter. Apply the overshoot limit only when v_EI > √(μ/r_EI) (super-circular). Below it the fit is "captures" whenever the perigee is under the interface. Under n-body the same read-out comes from the predicted state at r_EI (model-agnostic).

### Acceptance
- **unit:** TEI Δv/TOF pairs from the table on the planar test catalogue: ±2 m/s, ±0.02 d.
- **LongRun:** from LLO, a planned 2.5–3.0 d return flown by EXEC + MCCs reaches EI with γ = −6.5 ± 0.1°. TEI Δv within 15 m/s of the table (non-planar, date (U)). MCC total ≤ 5 m/s.

---

## C. Separation before entry and the capsule's attitude control

### Recommendation
- **Jettison R at EI − 15 min** (Apollo CM/SM separation at EI − 15 min (U)) through the heat shield's lower separation plane.
  - The decoupler impulse is ≈ 1.2 kN·s, i.e. 0.31 m/s on 3.9 t. At that point ∂h_p/∂v ≈ 2–3 km per m/s, so ≤ 1 km and **≤ 0.05°**.
  - R then enters too and burns up (§E part heating); its debris footprint is not modelled.
  - EXEC's payload/stage rules apply: the player stages.
- **Orient:** heat shield forward at the trim attitude, lift up (bank 0), before q reaches 50 Pa (~95 km).
- **Entry attitude mode (new `AttitudeMode.Entry`, Blocker for honest trim):**
  - The controller commands **roll about v_rel only** (the bank angle σ) and **damps** pitch/yaw rates. It never holds an inertial pitch/yaw attitude once q > 50 Pa.
  - Why: the capsule's static moment near peak q is M_α ≈ q·S·C_A·k·(R_s − x_cg) ≈ 90 kN·m/rad, and the wheels must not drag it off trim. A 3 kN·m stand-in can hold ≈ 2° off trim there and anything at all above 80 km.
- **RCS for M5 (Rec., minimal):** keep the torque stand-in but make it honest.
  - Limits from the thruster data: τ = n·F·L, i.e. pitch/yaw ≈ 1.0 kN·m and roll ≈ 0.5 kN·m with 220 N pairs at ~1 m (U). That is ≥ 15°/s² roll acceleration on I_roll ≈ 1.5e3 kg·m², ample for 15–20°/s bank rates.
  - Propellant: draw MMH/NTO from the host as ṁ = |τ|/(L·I_sp·g₀), with I_sp 285 s.
  - Translation only for separation and ullage (pure force at the CoM). No pulse modelling.
  - Expected use in entry: 5–20 kg (U) of the capsule's 60 kg.

---

## D. Entry dynamics and guidance

### Trim from a lateral CoM offset (fact for this aero model)
- Newtonian spherical cap of radius R_s = 1.2 D, half-angle θ_c = asin(0.5/1.2) = 24.6°: k = sin⁴θ_c/(1 − cos⁴θ_c) = **0.0951**.
- At angle of attack α: axial A = q·S·C_A·cos²α along the axis; normal N = k·tan α·A, acting through the sphere's centre C, a distance R_s behind the shield face.
- **Trim** (the resultant through the CoM): **z_cg = (R_s − x_cg)·k·tan α_t**. The lift points to the side of the offset (checked by sign).
  - **L/D = tan(α − atan(k·tan α))**: 0.300 at α 18.5°, 0.325 at 20°.
  - **C_D(α_t) = C_A·cos²α·(cos α + k·tan α·sin α)** = 0.840·C_A at 20°.
- Values for our capsule. Set the capsule's CoM toward the shield, `_centreOfMassZ` ≈ −0.70 m, so x_cg ≈ **0.74 m (0.30 D**, Apollo 0.26–0.3 D (U)).
  - **z_cg = 0.078 m for L/D 0.325**, or **0.072 m for 0.30** (z/D ≈ 0.03; Apollo ≈ 0.035 (U)).
  - On the capsule part alone (3,325 of 3,895 kg) the part offset is 0.092 m.
  - The aero model needs **no new force term**: add `_centreOfMassX/Y` to the part asset. Bank-angle steering moves the lift.
  - Stability: x_cg < R_s ✓ (static margin 2.26 m).
  - Not modelled (state it): dynamic instability below Mach 2, the moving trim α with Mach, ablator shift of the CoM.

### Corridor (fact; author's 3-DOF; capsule 3.9 t, A 4.909 m²; corridor at relative speed 11.0 km/s, as RM)
| Vehicle | Overshoot (full lift-down still captures) | Undershoot, full lift-up, 8 / **10** / 12 g | Ballistic at −6.5° |
|---|---|---|---|
| RM (β 611, L/D 0.30) | −5.15° | −6.99 / **−7.36** / −7.70° | 14.1 g at 40 km |
| As built (β 728, L/D 0.325) | −5.19° | −7.09 / **−7.46** / −7.79° | 13.6 g at 39 km, range 1,375 km |
| As built at 10.7 km/s relative | −5.01° | −7.03 / −7.41 / −7.76° | 15.1 g |
- This confirms −7.4…−5.2 (TN D-6725's Apollo corridor ≈ −7.4…−5.3).
- **Crew limit: 10 g peak** for the undershoot and **8 g** as a guidance limiter (Rec.). Apollo's design limit was 10 g (U).
- **Skip-out:** an exit through 121.9 km with γ > 0. A skip at v > 7.8 km/s returns on a long ellipse: the capsule's 3 kWh and the life support (M6) end the flight, which is honest.

### Guidance (Rec.): FNPEG-style numerical predictor–corrector on bank magnitude, plus bank reversals
Source: Lu, "Entry Guidance: A Unified Method", *JGCD* 37(3), 2014. Apollo used a reference-trajectory law (Graves & Harpold, TN D-6725); the NPC is simpler to make robust over the whole corridor and needs no tables.

**State** (one value struct on the program memory):
- target lat/lon (ECEF);
- phase {PreEntry, Steer, Terminal};
- σ₀ (last solution);
- bank sign;
- next-solve time;
- reversal count;
- estimated (L/D)ₑ and density ratio ρ_m/ρ_model, filtered τ = 5 s.

**Cycle 1 Hz** (each step flies the commanded bank, rate-limited to 15°/s):
1. **PreEntry:** lift up (σ = 0) until the drag acceleration reaches 0.05 g (≈ 90 km, Apollo's 0.05 g).
2. **Predictor:** a planar point mass in (r, V_rel, γ_rel, s) over the game's atmosphere and the vehicle's β, L/D, scaled by the estimates. RK4 at 1 s. The bank profile is linear in energy e = μ/r − V²/2: σ(e) = σ₀ + (σ_f − σ₀)(e − e_now)/(e_f − e_now), with **σ_f = 70°** and e_f at V = 1,000 m/s.
   - The prediction stops at V = 1,000 m/s, or on exit above the interface (counts as +5,000 km).
3. **Corrector:** secant on σ₀ for z(σ₀) = s_pred − s_go = 0. At most 4 iterations, warm-started, σ₀ clamped to [0°, 170°]; no root → the bound.
   - s_go = the great-circle distance from the subpoint to the target in ECEF, less the ~20–30 km flown after V = 1 km/s (predicted by the same integrator to drogue).
4. **g-limiter:** while n > 8 g, |σ| moves toward 0 at the roll-rate limit.
5. **Lateral:** heading error Δψ to the target. Reverse the sign of σ when |Δψ| > Δψ_max(V) = 2° + 6°·(V − 2 km/s)/(9 km/s) (8° at EI, 2° late) (U: tune). Reversals roll through lift-up.
6. **Terminal:** below V = 1,000 m/s hold the last |σ|. Below Mach 0.9 and h < 10 km, hand to the chute sequence (§F).

**Cost:** ≈ 470 RK4 steps × ≤ 5 predictions per second, < 0.5 ms/s.

**Expected profile** (fact; the NPC above, as-built β 728 and L/D 0.325, target 2,500 km, entry −6.5° at 11.0 km/s):

| Case | Miss at V = 1 km/s | Peak g | q_conv peak | Q_conv (kJ/cm²) |
|---|---|---|---|---|
| Nominal | ≤ 1 km | **7.6 g** at 50 km | **2.96 MW/m²** at EI + 84 s, 51 km, 9.9 km/s | **30** |
| γ −6.0° | ≤ 1 km | **5.2 g** | — | — |
| γ −7.0° | ≤ 1 km | **9.1 g** | — | — |
| γ −7.3° | ≤ 1 km | 10.2 g | — | — |
| γ −5.4° | ≤ 1 km | 8.0 g | — | — |
| L/D −10 % | ≤ 1 km | 7.7 g | — | — |
| ρ ± 20 % | ≤ 1 km | 7.4–7.8 g | — | — |
| β + 10 % | ≤ 1 km | 7.4 g | — | — |
| Target 1,800 km | — | 8.8 g | — | — |
| Target 3,500 km | — | 6.8 g | — | — |
| RM data (β 611, L/D 0.30) | — | 7.6 g | 2.75 MW/m² | 27.5 |

- Nominal timeline: EI → 8 km takes 465 s; 177 m/s at 8 km.
- Blackout is not modelled (comms M6; ≈ EI + 1 to + 4 min (U)).

**Ballistic fallback (σ spun or L/D 0):** **13.6 g** at −6.5°, 1,375 km, q 3.25 MW/m²; 23.7 g at −7.4°; a skip at −5.2°.
- Constant 65° bank, unguided: **−6.0° skips**, −6.5° 7.6 g at 2,700 km, −7.0° 11.7 g at 1,850 km. This is why the game must not let a lunar return fly unguided.

**Manual alternative (Apollo EMS-like):**
- **Instruments:**
  - g-meter with 8 g caution and 10 g warning;
  - lift-vector/bank indicator (up/down marked);
  - ḣ;
  - range-to-go vs predicted range at the current bank, with a footprint bar from full lift-up to full lift-down;
  - SKIP cue (ḣ > 0 with V > 7.8 km/s);
  - shield and heat read-outs (§E);
  - crossrange.
- **Procedure:**
  1. Lift up until ~4 g at pull-out.
  2. Roll to 60–70° and keep the g level steady.
  3. Lift down on the SKIP cue; lift up above 8 g.
  4. Steer the range bar onto the target.

### Numerics
- At 11 km/s the step moves 220 m.
  - ρ changes ≤ 0.3 % per 0.02 s step.
  - Peak deceleration gives Δv 1.5 m/s per step.
  - Pitch mode at peak q: ω ≈ √(M_α/I) ≈ 6 rad/s, so ω·dt ≈ 0.12 at 0.02 s. **The 50 Hz step is valid**; physics warp ≤ ×4 (same steps).
- The atmosphere ends at 140 km (ρ 3.8e-9, drag 3e-4 m/s²: the cut is harmless). Off rails at 140 km, about 20 s before EI.
- Aero damping with ω already exists (`AddCrossFlowDamping`).

### Acceptance
- **LongRun** e2e: EI at −6.5 ± 0.2°; peak g **7.6 ± 0.5**; splashdown within **5 km** of the target.
- **unit**, γ −6.0 / −7.0: miss ≤ 2 km and peak g ≤ 9.5.
- **unit**, ballistic −6.5: 13.6 ± 0.7 g.
- **unit**: L/D(20°) = 0.325 ± 0.002 and trim α within 0.3° of the z_cg formula.

---

## E. Aerothermal model

### Recommendation (convective, per design §8)
**Stagnation:**
- Sutton–Graves q̇ = k·√(ρ/R_n)·V_rel³, with **k = 1.7415e-4 kg^½·m⁻¹** for Earth air (Sutton & Graves, NASA TR R-376, 1971).
- **R_n = R_s = 3.0 m.** Derive it from the shield's aero `ShieldSphereDepth` × D: one home, never a copy. (U): the shield shoulder raises the stagnation velocity gradient; an effective radius below R_s raises q by up to ~20 %.

**Radiative (fact + Rec.):**
- The Tauber–Sutton correlation (*J. Spacecraft* 28(1), 1991; q = 4.736e4·R_n^a·ρ^1.22·f(V) W/cm², a = 1.072e6·V^−1.88·ρ^−0.325 capped at 1) gives **5–6 MW/m²** at our peak and 15–18 kJ/cm², i.e. as much as the convective.
- It is fitted for R_n 0.3–3 m and is known to be conservative at lunar-return conditions; Apollo 4 flight data are reviewed by Park, AIAA 2001-3070 (U).
- **Rec.:** keep design §8's "no radiative model" for M5 and say "radiative heating at lunar return, an estimated 20–50 % more (U), is not modelled". The shield closes either way (below).

**Heat load:** Q = ∫q̇ dt at the stagnation point. The shield's mean over its wetted cap (5.1 m²) is **0.5 × stagnation** (U ±0.15; the windward shoulder runs hotter at α 20°).

### Ablation and shield failure (game model)
- `HeatShieldModuleDefinition(ablator, 3300, 3e7)` reads as:
  - **MaxTemperature 3,300 K** = surface limit. With ε 0.85 that is a radiative-equilibrium flux limit **q̇_max = εσT⁴ = 5.7 MW/m²**.
  - **AblationHeat 3e7 J/kg** = effective heat of ablation Q* (RM: 30 MJ/kg, U 20–60). It includes re-radiation and blowing by definition, so the model uses the cold-wall flux.
- **Add to the definition:**
  - emissivity 0.85;
  - mean/stagnation factor 0.5;
  - wetted area (or 1.04 × the base area);
  - minimum ablator (failure) 0 kg.
  - R_n comes from the aero data.
- **Mass loss per step:** dm = 0.5·q̇_stag·A_wet·dt/Q* (U), taken from the ablator resource. The vehicle mass and CoM update through the existing resource path.
- **Surface temperature read-out:** T_s = min(T_max, (q̇/εσ)^¼). Fact: 2,740 K at 2.7 MW/m², 2,840 K at 3.0.
- **Failure rules:**
  - (i) ablator ≤ 0 → burn-through: the shield part is destroyed; the capsule follows by the part-heating rule.
  - (ii) q̇_stag > q̇_max for > 1 s → shield failure (spallation).
  - Not modelled (state it): bondline temperature (560 K, RM), recession geometry, a thermal soak after landing.
- **Off-nominal attitude:**
  - The cone afterbody is in the shield's wake while the total angle of attack is ≤ **40°** (U; the Apollo cone half-angle is 33°). Beyond that, `StackShadowing` exposes the capsule's side and part heating (below) acts. No scripted failure.
  - Tumbling or an attitude error therefore burns the backshell honestly.
  - A steep entry fails by rule (ii) only below ≈ −10° (lift-down at −6.5° peaks at 4.3 MW/m²). The crew limit (§D) bites first.

### Heating on other parts (Rec.: lumped capacitance; uses the existing shadowing)
- Per part, temperature T: m·c·dT/dt = q̇_part·A_exposed − εσ(T⁴ − T_amb⁴)·A_wet, with c ≈ 900 J/kg/K (U).
  - q̇_part = k·√(ρ/R_eff)·V³ on windward end faces, with R_eff ≈ 3·r_part (flat face, U), and 0.1 × that on exposed sides (U).
- **Limits:** structure 700 K, engines and nozzles 1,500 K (U). Above the limit the part fails: `PartBroken`, which splits the vehicle as now.
  - Check: the service stage (3.4 t, ~12 m² windward) at 1 MW/m² heats ≈ 4 K/s, so it fails ~100 s after EI. ✓ (it burns up)
- **HUD:**
  - "SHIELD" = ablator left, %;
  - "HEAT" = max over parts of T/T_limit, %;
  - stagnation flux in MW/m² in the detail view;
  - surface T for the shield.

### Acceptance (stagnation; as-built entry at −6.5°, NPC)
| Quantity | Value | Tolerance |
|---|---|---|
| Peak convective flux | 2.96 MW/m² at 51 km | ±5 % |
| Convective heat load | 30 kJ/cm² | ±10 % |
| Ablator used | **≈ 25 kg** (0.5 × 3.0e8 J/m² × 5.1 m² / 3e7 J/kg) of 170 | 20–35 kg |
| Shield failure | none | exact |
| R (service stage) | destroyed by part heating before 60 km | outcome |

The shield is sized by insulation, not recession (RM §4.1): even +50 % radiative uses < 45 kg.

---

## F. Parachutes (3.75 t landing mass; drag equation v_t = √(2mg/(ρ·Σ C_D·S)); capsule body C_D·S ≈ 4.9 m² subsonic)

| | Drogues | Mains |
|---|---|---|
| Canopies | 2 × D₀ 4.0 m, C_D 0.55 → **C_D·S 13.8 m²** | 3 × D₀ 21.3 m, C_D 0.78 (cluster) → **C_D·S 834 m²** |
| Deploy limits | h ≤ 10 km, Mach ≤ 0.9, **q ≤ 10 kPa** (RM) | h ≥ 2 km, **q ≤ 4 kPa** |
| Nominal deploy | 7 km at 159 m/s (subsonic terminal, Mach 0.51, q 7.5 kPa) | 3 km under drogues, 66 m/s, q 2.0 kPa; drogues cut |
| Reefing (Rec.) | 40 % for 6 s | **10 % for 8 s** (Apollo mains were reefed (U)) |
| Peak opening load (1-DOF, fill ∝ t²) | 2.3 g reefed / 3.6 g unreefed | **2.8 g** reefed / 4.6 g unreefed (fill 3 s) |
| Terminal | 82 m/s at 7 km, 66 at 3 km | **8.5 m/s at sea level** (9.8 at 3 km); **10.35 m/s on two mains** |

- **Inflation:** C_D·S(t) = C_D·S_prev + (C_D·S_stage − C_D·S_prev)·min(1, (t/t_f)²), with t_f = n·D₀/v at line stretch and n ≈ 8 (Knacke, *Parachute Recovery Systems Design Manual*, NWC TP 6575, 1991 (U)); or a fixed t_f from data. Reef stages are timed.
- **Force:** F = −½ρ|v_rel|²·C_D·S(t)·v̂_rel at the **attach point** (riser along the relative wind). The capsule hangs from it, so its torque turns the capsule apex-up. Canopy swing and riser elasticity are not modelled (state it).
- **Failure:** deploy outside the limits (q, Mach, h) → that canopy is **torn** (lost). Mains deployed above 7 km tear by q in a fast descent. One-of-three main failure as a random event is out of scope; tearing is deterministic.
- **Data:** replace `ParachuteModuleDefinition(deployedDragArea, maxDeploySpeed, minDeployPressure)` with: canopy count, C_D·S per canopy, reef fraction and time (0..n stages), fill constant n (or fill time), max deploy q, max deploy Mach, deploy altitude band (or min ambient pressure), cut on splashdown. **Speed is the wrong tear criterion**; opening force scales with q.
- **Program:** auto-arm in the entry program. Drogues at Mach < 0.9 and h < 10 km (nominal 7 km); mains at 3 km. Manual commands obey the same limits.

**Acceptance (unit):** terminal speeds above ±1 %; peak opening load ±10 % for the stated fill law; mains with q 5 kPa → torn. **(LongRun)** splashdown 8.5 ± 0.3 m/s.

---

## G. Splashdown and landing on land

- **Ocean vs land:** `ITerrainModel.KindAt` never returns `Water` today (`Terrain/SphericalTerrain.cs:44-45`). Add a land/sea mask for Earth: 0.1° bitmask, 3,600 × 1,800 = 810 KB. Sources:
  - NASA MODIS MOD44W 250 m land–water mask, downsampled; or
  - NOAA ETOPO 2022, with elevation < 0 flood-filled from the open ocean so inland basins and the Caspian read as their own (U: licence check → GM).
  - Do not threshold the Blue Marble albedo (sea ice, deserts, shallow water).
  - Earth stays a sphere (sea level = R_E 6,378.137 km): consistent in-game; a real ellipsoid sits ~10 km lower at 30° latitude (state it).
- **Water contact (minimal):** first hull contact with r ≤ R_E over `Water` → impact outcome by v_z (horizontal is ≈ 0 with no wind):
  - **≤ 11 m/s Splashed** (Apollo ≈ 9–10 m/s on 3 mains, ≈ 10.5 on 2 (U));
  - 11–15 m/s hard splashdown (capsule damaged, crew injured);
  - > 15 m/s destroyed (U).
  - Then `Situation.Splashed` with `SurfaceHold`: pinned at sea level, apex up, on the rotating Earth. Mains cut.
  - Not modelled (state it): buoyancy dynamics, waves, flotation attitude and uprighting, sinking.
- **Land:** the existing hull contact handles it; outcome limits:
  - **≤ 4 m/s** landed;
  - 4–9 m/s hard (crew injury risk; Soyuz fires soft-landing rockets to cut ~7 m/s to ~2 m/s (U));
  - > 9 m/s destroyed.
  - Show the gauge as for the legs.
- **Mission complete (slice):** the capsule is Splashed (or landed on land, hard or better) with the crew alive (life support from M6). The report shows mission elapsed time, splashdown distance from target, peak g, peak flux and ablator used.

**Acceptance:** `KindAt` agrees with the mask at 20 known coastal/ocean points (exact). An 8.5 m/s water contact → Splashed and held (zero drift over 1 day of warp, as the lunar Landed guard). 12 m/s → hard. A 9 m/s land contact → hard.

---

## H. Tests and reference values (essential only; asserted against these numbers)

| Area | Test | Reference | Tol. | Kind |
|---|---|---|---|---|
| A | Lunar ascent from the e2e landed state | 15 × 100 km, 1,837 m/s (retro) incl. 19.5 circ | 25 m/s; 0.5 km | **LongRun** |
| A | Release rule: R never re-contacts D | separation ≥ 5 m at T+3 s | outcome | unit |
| A | Plane rule: orbit normal vs r̂_site × v̂∞ | 0° | 0.05° | unit |
| B | TEI vs TOF, planar catalog | §B table | 2 m/s, 0.02 d | unit |
| B | γ_EI from (ε, h) at 121.9 km vs propagation to r_EI | — | 1e-6 rad | unit |
| B | Entry read-out on a Moon → Earth plan without an encounter; LEO return never `TooShallow` | — | exact | unit |
| B | TEI → EI → γ −6.5 ± 0.1 with MCCs ≤ 5 m/s | — | — | **LongRun** |
| D | Allen–Eggers, ballistic, exponential atmosphere (isothermal layer, H = 7,200 m, ρ₀ 1.225), β 600, V_E 7,000, γ −30° | **n_max = V²sin\|γ\|/(2eHg₀) = 63.8 g at h* = H·ln(ρ₀H/(β sin\|γ\|)) = 24.34 km**, V* = V_E·e^(−½) | with Earth μ: sim +5.5 % (gravity): 7 %; with μ ≈ 0: 1 % (U) | unit |
| D | Sutton–Graves on the same trajectory | **q_max = k√(ρ_q/R_n)(V_E e^(−1/6))³ = 4.27 MW/m² at 32.25 km** (ρ_q = β sin\|γ\|/(3H), R_n 1 m) | as above | unit |
| D | Trim: L/D and α for z_cg | 0.325 at 20°; z_cg formula | 0.002; 0.3° | unit |
| D | Corridor edges (lift-down capture, lift-up 10 g), as-built aero | −5.19°, −7.46° | 0.1° | unit (point mass) |
| D | NPC: −6.0 / −6.5 / −7.0° | miss ≤ 2 km; 5.2 / 7.6 / 9.1 g | 0.5 g | unit (point mass), **LongRun** (full vehicle) |
| E | Ablation: constant q̇ for t | Δm = 0.5·q̇·A·t/Q* | 1e-9 rel | unit |
| E | Entry heat: peak flux, load, ablator | 2.96 MW/m², 30 kJ/cm², 25 kg | 5 %, 10 %, 20–35 kg | **LongRun** |
| F | Terminal speeds | 8.46 (3 mains, SL), 10.35 (2), 81.6 (drogues, 7 km) | 1 % | unit |
| F | Tear on q > limit | torn | exact | unit |
| G | Mask, contact outcomes | §G | exact | unit/guard |
| 1 | LV-9 kick sweep 2.5–4.5° after the rate limit: no joint over the design limit | peak ≤ 71 % | — | **LongRun** |

---

## I. Numerics, performance, risks, cut order

- **Steps:** 0.02 s throughout entry and chutes. Physics warp ≤ ×4 below 140 km (as M4). Auto-drop to ×1 at EI − 10 min, at separation and at deploy events.
- **Chute stiffness:** mains open over ≥ 3 s with mass 3.75 t, so no stiffness problem. The capsule pendulum under the mains (~10 s period) is damped by aero.
- **Cost:** NPC < 0.5 ms per second of flight. Part heating is O(parts) per step.
- **Risks:**
  1. The entry attitude mode: wheels fighting trim give a false L/D.
  2. CoM data: x_cg and z_cg set L/D and stability; one wrong sign gives lift down.
  3. Corridor read-out precision: 0.1 m/s at TEI ≈ 0.6°; the planning UI needs a 0.01 m/s nudge.
  4. Q* and radiative uncertainty (U): margins are large.
  5. The lunar release rule (Finding 2).
  6. The LV-9 hand-over transient (Finding 1) also applies to any program hand-over with large gimbal authority.
- **Cut order if M5 runs long:**
  1. Bank reversals and crossrange: planar NPC, landing latitude set by TEI and MCC.
  2. Part heating of non-shield parts: replace with a rule (exposed non-shield part with q̇ > 0.3 MW/m² for > 5 s fails).
  3. Reefing: one fill stage per canopy.
  4. Land/sea mask resolution: 1° mask.
  5. NPC → constant-bank program with a manual EMS. Only if 1–4 are not enough: unguided entry is the 6.0°-skips case.
  6. Plane targeting in ASCENT: player-set azimuth with the predicted Δi shown.
- **Never cut:**
  - the release rule;
  - lift from the CoM offset with `AttitudeMode.Entry`;
  - Sutton–Graves, ablation and shield failure;
  - the general entry read-out with the corridor;
  - chute deploy limits and terminal speeds;
  - ocean/land outcome;
  - the attitude-command rate limit (Finding 1).

---

## J. Does the vehicle close?

**Yes, as designed, with the plane rule.** Fact, from the landed state: 19.53 t, 12.23 t propellant, v_e 3,481.4 m/s, dry 7.31 t.

| Return | Ascent + circ | TEI | MCC | Total | Propellant (+10 %) | Margin on 12.23 t |
|---|---|---|---|---|---|---|
| 3.0 d (Rec. default) | 1,837 | 900 | 30 | 2,767 | 10.71 (11.78) | **+0.45 t** |
| 2.5 d (Apollo-like) | 1,837 | 1,000 | 30 | 2,867 | 10.96 (12.05) | **+0.18 t** |
| Budget lines (RM) | 1,890 | 1,000 | 30 | 2,920 | 11.09 (12.20) | +0.03 t |
| 2.5 d with 10° plane error | 1,837 | ≈ 1,067 | 30 | 2,934 | 11.12 (12.23) | ≈ 0 |

- Rec. budget lines: **ascent 1,850** (incl. circularisation), **TEI 950** (2.7 d, the planning default), **MCC 30**. Total 2,830, which is +0.28 t over the reserve. The capsule enters at 3.90 t (ablator use ≈ 25 kg), so the 3,900 kg EI mass holds.
- **If the GM wants more margin**, within the catalogue, two options:
  - (a) a longer return (3.3 d: −150 m/s versus 2.5 d);
  - (b) a 5 % reserve on R only (+0.55 t of margin).
  - **No part data change is needed.** Polar or high-latitude sites (Δi ≥ 10°) would not close on R; the descent stage's 3.84 t of reserve cannot help, because D stays on the surface.

## Open questions (GM)

1. Radiative heating: keep design §8's "not modelled" with the stated 20–50 % (U), or add Tauber–Sutton (an upper bound, doubling the load)? Rec.: keep it out for M5.
2. Return-time default: 2.5 d (Apollo heritage, +0.18 t) or 3.0 d (+0.45 t)? Rec.: 2.7 d as the planning default.
3. Prograde or retrograde default for lunar ascent (near-side TEI in contact vs Apollo heritage)?
4. Land/sea mask source (MOD44W vs ETOPO 2022; licence check), and should landing on land be allowed as "mission complete"?
5. Stage-level RCS data for S2/S3 (Finding 8): add now (fixes the 18 min ORIENT) or defer?

## As built — Sprint 5 T3 (entry physics, Core + data)

- **Aero/trim:** `HeatShieldFace` hypersonic C_A 1.55; capsule CoM (0, +0.0914, −0.70) m → stack z_cg 0.0780 m, x_cg 0.741 m (0.30 D). Trim 20.09° (closed form 19.97°), L/D 0.327, β ≈ 611. A windward shield's **wake** (`IHeatShieldWake`, ≤ 40°) removes the backshell's face, side and friction terms — without it the capsule's cylinder side force swamps the Newtonian trim.
- **Entry mode** `AttitudeMode.Entry` + `ControlInput.BankAngle`: roll about v_rel only (target = attitude rolled about v̂_rel), rates damped; `AttitudeController` untouched. Bank 60° reached ± 0.01°, α within 0.17° of trim while rolling.
- **Heating** `ThermalPhase` **after Integration** (heats from the end-of-step state; a failed part breaks off via `IPartLoss` when no force is left to share). Sutton–Graves k on the body's atmosphere; references met: 63.98 g at 24.32 km (63.8 / 24.34), 4.277 MW/m² at 32.24 km (4.27 / 32.25). Ablator is a 170 kg tank on the shield (dry 400 kg).
- **Chutes:** `ParachuteModuleDefinition` replaced (q/Mach tear, altitude band, reef stage, fill n·D₀/v, order, auto altitude, riser point); integral on the capsule (drogues ×2, mains ×3). Opening 2.29 g / 2.89 g; 3 mains 8.62 m/s at 100 m (formula 8.64; 3.895 t, not 3.75).
- **Sea:** NASA GPM IMERG 0.1° mask (MOD44W needs a login); `LandSeaTerrain`; hull limits by surface in one table (land 4/9, water 11/15 m/s — land destruction was 5 m/s for every hull).
- **Entry read-out** `IEntryPredictor` on any patch with a corridor; skip-out test only above circular speed (`EntryCorridorFit.Captures`). No closed-form peak g: Allen–Eggers reads 31.6 g at a −6.4° lunar return.
- **Unguided LongRun** (10.98 km/s, 65° bank, `EntryMissionTests`): −6.5° → 8.04 g at 49 km, 2.77 MW/m², 27.1 kJ/cm², 23.0 kg ablator, chutes at 6,995 / 2,998 m, splash 8.58 m/s, 2,529 km; −6.0° skips; −7.0° 12.0 g; spun 14.5 g. The flux/load match the RM row (β 611: 2.75, 27.5), not the β 728 acceptance (2.96, 30). 0.01 s vs 0.02 s: < 0.02 % apart.
- **Off-nominal:** backwards and free — flips shield-first, 21 g lift-down, survives (capsule 531 K); −12° lift-down — capsule–shield joint breaks at ≈ 90 g, loose shield fails by over-flux; return stage attached — the stack flies broadside (α 95°), RCS quads burn, service stage peaks 639 K (< 700), no chutes (shield covered), sea impact 83 m/s.
- **After T2 (merged):** the entry mode is an axis-only hold (`AttitudeCommand.AboutAxis`): T2's disturbance estimate otherwise cancels the air's restoring moment (settled 1.3° off trim). On 1 / 1 / 0.5 kN·m: 60° bank ± 0.01°, α within 0.15° of trim, **reversal 60° R → 70° L in 12.8 s** (≈ 10°/s; a 15°/s spin slips). No bank steering below 3° α or within 5° of vertical. EXEC now **steers along the remaining Δv** (frozen for the last 4 s of thrust): TLI residual 268 → 5 mm/s, LOI 1,085 → 20 mm/s. Hull limits are per hull (`HullImpactModuleDefinition`: capsule 4/9 land, 11/15 water; default land back to 3/5). Riser pull uses the attach point's air (damps the swing; the capsule had spun to 11 rad/s under the mains). Stock LV-9 has a 13th stage, the chutes.

## As built — Sprint 5 T4 (return programs, Core)

- **SURFACE ASCENT** (`SurfaceAscentProgram`, phases LIFT-OFF/RISE/PITCH/GUIDED/CUT-OFF): one program stage request; T1's staging rules light R with D attached and release at T/W 1.2. PEG to 15 km, γ 0, v_p 1,692 m/s in n̂ = unit(r̂ × v̂∞) (prograde sign by the spin; v̂∞ from `ReturnAsymptote` 3 h after lift-off); the circularisation is proposed as a node. Flown (LongRun): 100.00 × 15.00 km, plane 0.002°, 1,814.7 + 19.5 = **1,834 m/s**, 11.53 t; D stays landed, 28.8 m away at T+3 s. Not modelled: D's descent engine relights on the shared throttle for the ≈0.3 s to release (plume on D also not modelled).
- **Return planner** (`ReturnPlanner`): TEI = Newton on (node time, prograde Δv) for (vacuum perigee ↔ γ_EI −6.5°, TEI→EI); corrections = minimum-norm Newton on (P, N, R); the node frame is the coast's patch body at the node time. Planar catalog: 996.4 m/s at 2.52 d, 894.6 at 2.94 d — **4–5 m/s under §B's table (U, not reconciled)**. On the mission date the Moon is 405,800 km out: TEI 981.6 m/s at 2.7 d, so the run takes **2.9 d at 930 m/s** (budget line 950). EXEC's energy cut-off on TEI leaves γ −7.1° (0.9 m/s vector residual); corrections 0.30 m/s restore −6.50°.
- **ENTRY** (`EntryProgram`, PREP→ARMED→CAPTURE→GUIDED→FINAL→CHUTES→SPLASHDOWN; modes GUIDED/MANUAL/BALLISTIC): NPC on |σ| (secant, ≤ 5 predictions per 1 s solve), RK4 1 s to 7 km **over a rotating Earth** (Lu 2014 Coriolis/centrifugal terms: without them the prediction ran short in the loft and the guidance flew 9.3 g); reversal dead-band **1° + 3°** (the brief's 2° + 6° let the crossrange reach 140 km). As built: −6.5° 7.4–7.8 g, miss 2.5 km at splashdown; −6.0° 7.3 g, 1.8 km; −7.0° 9.3 g, 2.6 km. BALLISTIC (10°/s spin) pulls ≈ 17 g, as T3's hand spin (the roll lags): not a safe fallback on 0.5 kN·m.
- **Mission record** (`UniverseState.Mission`, `MissionRecorderPhase`, legs by `MissionLegRules`) and **in-memory checkpoints** (`SimulationCheckpoints`, reflective deep copy of the universe and the inputs; restore replays bit-identically) — launch, before program burns, lunar touchdown, orbit after ascent, entry PREP.
- **End to end** (LongRun, twice bit-identical): splashdown in the Indian Ocean (21.1° S, 98.3° E) at 8.58 m/s after 6 d 21 h; peak 7.44 g, 2.48 MW/m², 25.4 kJ/cm², 21.5 kg ablator; return stage keeps 1.52 t = 14 % of what it burnt.
