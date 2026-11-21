# Spatium — M4 "To the Moon": Flight-Dynamics Brief

- **Date:** 2026-11-22 · **Status:** v1 by the `astrodynamicist`, for the M4 engineers. Builds on the
  [reference mission](2026-11-21-reference-mission-and-catalogue.md) (cited as RM §n) and the
  [simulation contracts](2026-11-20-simulation-architecture.md).
- **Conventions:** SI units. Frames: **ECI**/**MCI** = Earth- or Moon-centred inertial (J2000 ecliptic axes, spec §1);
  **BF** = body-fixed; **site frame** = local up/east/north at the landing site, in BF. Epochs are simulation time. Masses
  in t = 1000 kg. **(U)** = uncertain, with the range given. **Fact** = sourced or derived here. **Rec.** = recommendation.
- **Method:** closed forms (cited), plus numerical checks by the author. These are: a finite-burn TLI integrator
  (RK4, 0.05 s steps); a planar patched-conic propagator (universal-variable Kepler) and a planar Earth–Moon 3-body
  integrator, both with the Moon on a circular orbit of a = 384,748 km; a toy lunar-descent integrator; and a 1-DOF
  leg model. The current LV-9 LongRun was run on `development`: 9,035 m/s expended, 201 × 200 km, third stage (S3)
  full, gravity loss 1,541 m/s, steering loss 63 m/s, S2 nose at −9° pitch before cut-off (a lofted ascent that then dives).

## Findings (summary)

| # | Finding | Grade |
|---|---|---|
| 1 | The closed loop's failure is a design defect, not the T/W. Its vertical term 6Δh/t_go² − 4ḣ/t_go needs the altitude target met within t_go, so near cut-off it saturates whatever the stage. Fix: PEG/UPFG with terminal freeze and a free-radius fallback (§A) | **Blocker** for player designs |
| 2 | `RailsFloor` uses one global `MaxHeight`. With LOLA terrain the Moon's highest point is +10.8 km, so the floor is 15.8 km and the 100 × 15 km descent orbit can never go on rails. Use a latitude-band floor (§E) | **Blocker** once terrain lands |
| 3 | The predictor's `Impact` uses the reference radius. On the Moon the relief is −9.1…+10.8 km. Impact and time-to-impact read-outs must query the terrain (§C, §E) | Note |
| 4 | A `ManoeuvreNode` does not record the body its basis belongs to. Dragging a node across an SOI boundary reinterprets its components, so the planned Δv vector jumps (§B) | Note |
| 5 | TLI budget (RM §1.2 row 2, 3,200 m/s): the free return in our model costs **3,159** ideal. S3 arrives in LEO full (258.5 t), so the fixed-attitude finite-burn loss is **62 m/s** and the total is 3,221. S3 still has 4,061 m/s of capacity, so the vehicle is fine but the budget line is not: change it to 3,160 + 30…62 | Note |
| 6 | The LV-9 test asserts "S3 propellant ≥ 130.8 t". That threshold assumes 215 t in LEO. The physical check is Δv: S3 needs 153.3 t (168.6 t with the 10 % reserve) of its 175.9 t for 3,200 m/s from 258.5 t | Note |
| 7 | RM §4.3 gives 0.49 m peak leg stroke at 3 m/s on 4 legs. The exact 1-DOF value is **0.416 m**. The 2-leg case at 3 m/s does bottom out (0.748 m) | Note |
| 8 | LOI (RM row 4: 940 m/s): the free-return arrival has v∞ = 1.07 km/s, so LOI = 912 m/s, or 929 m/s with 5° of plane change. The margin is 11 m/s | Note |

---

## A. Ascent guidance (replaces the closed loop; keeps vertical rise, kick and gravity turn)

### Recommendation
**UPFG-lite**, i.e. Shuttle Unified Powered Flight Guidance in standard-ascent mode (Brand et al. 1973, NTRS
19740004402; McHenry et al., *J. Astronaut. Sci.* 27(1), 1979; open reference implementation: PEGAS, `upfg.m`).
Reasons:
- It is linear-tangent steering (λ + λ̇·(t − t_λ)), which is the vacuum optimum (Bryson & Ho §2.7).
- Its corrector is analytic. Thrust integrals over a list of stages replace the numerical shooting a
  linear-tangent predictor-corrector needs, so the cost is constant: about 1 Kepler solve and about 200 flops per cycle.
- It handles multiple stages, a g-limit and staging gaps.
- It is deterministic.

Its memory is one value struct carried on `ControlInput` (as `AscentBreakStamp` is now):
`PoweredGuidanceMemory { Vector3d VGo, RGrav, RBias; double TGo, TLambda; Vector3d Lambda, LambdaDot;
Vector3d SensedDvAtCycle; int ConvergedCycles; InsertionMode Mode; bool Frozen; }`. It needs one new
`VehicleState.SensedDeltaV`: the ∫(non-gravitational force / m) dt as an inertial vector, which is what an IMU accumulates.
The same core, with a different `IBurnTarget`, executes long node burns (§B).

### Algorithm (one cycle; run every fixed step after the hand-over; ECI)
Inputs:
- r, v, t, m.
- A stage list up to the **payload marker**. For each stage: F_vac, v_e = I_sp·g₀, the propellant left, and the gap
  before it (separation plus spool, s).
- The g-limit a_max.

Target:
- r_t = R + h.
- γ_d = 0.
- v_t = √(μ/r_t).
- Plane unit normal **i_h**. Take it from (i, Ω) when given. Otherwise freeze it at the hand-over as r × v.

1. **v_go update:** v_go ← v_go − (SensedDeltaV − SensedDvAtCycle). Initialise at hand-over: v_go = v_t·î_downrange − v.
2. **t_go across stages.** Walk the stages and use up |v_go|. For each stage: a₀ = F/m, τ = v_e/a₀.
   - Constant thrust: L = −v_e ln(1 − t_b/τ). The last stage uses t_b = τ(1 − e^{−ΔV_rem/v_e}).
   - At the g-limit (once a reaches a_max, the throttle holds a constant acceleration): L = a_max·t_b.
   - Split a stage where it reaches the limit, at t* = τ(1 − a₀/a_max).
   - t_go = Σ t_b + Σ gaps.
3. **Thrust integrals** (per segment, accumulated; PEGAS form). Constant thrust:
   J = τL − v_e t_b; S = −J + t_b L; Q = Sτ − v_e t_b²/2; P = Qτ − v_e t_b³/6. Constant acceleration:
   J = L t_b/2; S = J t_b/3 … (per PEGAS). Accumulate with the time offset T of the segment start:
   J += J_i + L_i T; S += S_i + L_prev t_b,i; Q += Q_i + J_prev t_b,i; P += P_i + H_prev t_b,i; and H = J·t_go − Q.
   **Verify the accumulation against PEGAS (U: transcription).**
4. **Steering:**
   - λ = v̂_go, t_λ = t + J/L.
   - r_go = r_d − (r + v t_go + r_grav) + r_bias.
   - Enforce free downrange: replace r_go's component along **i_z** (downrange) so that λ·r_go = S.
   - λ̇ = (r_go − Sλ)/(Q − S·J/L).
   - Command î_F = unit(λ − λ̇·J/L), applied as unit(λ + λ̇(t − t_λ)) between cycles.
5. **Thrust-integral corrections** (UPFG): φ = angle(î_F, λ), φ̇ = |λ̇|.
   v_thrust = (L − ½Lφ² − Jφφ̇ − ½Hφ̇²)λ − (Lφ + Jφ̇)·unit(λ̇);
   r_thrust = (S − ½Sφ² − Qφφ̇ − ½Pφ̇²)λ − (Sφ + Qφ̇)·unit(λ̇).
   v_bias = v_go − v_thrust; r_bias = r_go − r_thrust.
6. **Gravity:**
   - r_c1 = r − r_thrust/10 − v_thrust·t_go/30; v_c1 = v + 1.2 r_thrust/t_go − v_thrust/10.
   - (r_c2, v_c2) = `IGravityModel.Coast(r_c1, v_c1, t_go)`. Use the model, not the Kepler solver, so n-body inherits it.
   - v_grav = v_c2 − v_c1; r_grav = r_c2 − r_c1 − v_c1 t_go.
7. **Target update:**
   - r_p = r + v t_go + r_grav + r_thrust. Project it onto the plane: r_p −= (r_p·î_h) î_h.
   - r_d = r_t·r̂_p (Direct mode).
   - î_z = î_h × r̂_d.
   - v_d = v_t(cos γ_d î_z + sin γ_d r̂_d).
   - v_go = v_d − v − v_grav + v_bias.
8. **Convergence:** converged when |Δt_go|/t_go < 0.01 for 3 consecutive cycles. Until then hold the gravity-turn
   prograde, as now. Never steer on an unconverged solution.

**Near cut-off (the terminal freeze):** when t_go < **T_freeze = max(4 s, 2 cycles)**, stop steps 2–8. Keep step 1 and
fly î_F = unit(λ + λ̇(t − t_λ)) with the last values. Cut off when **|v_go| ≤ ShutdownDeltaV** (the existing tail-off).
Also cut off if v_go·î_F ≤ 0, which means overshoot. Keep the existing closed-throttle latch through the tail-off. When
a_T·dt > 0.05 m/s and the engine can throttle, go to minimum throttle for the last 2 s. Cutting off inside the step
(§B) bounds the residual at ≤ 0.02 m/s.

**Staging inside the burn:**
- When a stage depletes and the next activation is at or before the marker, request it (as now).
- During the gap (no thrust), skip the corrector and hold î_F. t_go keeps falling by dt, and step 2 includes the gap.
- After ignition, require 2 converged cycles before steering again.
- The g-limit enters only through the segment split in step 2. The throttle law stays as it is.

**Insertion mode (the low-T/W case and player designs).** `Direct` is the default. **`ViaApoapsis`** latches once on any of:
- (a) the solution has not converged 5 s after the hand-over or after a staging;
- (b) |λ̇|·t_go > 0.5 rad (more than ~30° of turn is needed in the remaining burn);
- (c) the remaining ascent stages cannot supply |v_go| (Σ L < |v_go|).

In `ViaApoapsis`:
- r_d is free: r_d = max(|r_p|, R + h_safe), where h_safe = top of the atmosphere + 10 km (150 km for Earth).
- γ_d = 0.
- v_d = √(2μ r_t / (r_d(r_d + r_t))), which places the apoapsis at h.
- After cut-off the program plants a **circularisation node** at apoapsis, with Δv = √(μ/r_t) − v_apo, and hands it to
  the node executor (§B).

This is the honest low-T/W answer: on a 200 km target a 0.37 T/W stage finishes directly. The burn–coast–burn mode
pays only for high targets or nearly-spent stages. For LV-9 at T/W 0.37 a coast mode is **not** required for 200 km.

**Guards:**
- A NaN, negative or non-finite t_go holds attitude and counts as unconverged.
- A t_go that grows for more than 10 cycles switches to `ViaApoapsis`.
- `SteeringErrorLimit` (3°) still bounds the command.
- If the last ascent stage burns out with |v_go| > 1 m/s, the program disengages with the new outcome
  `AscentOutcome.AscentStagesSpent`. It **never stages past the marker**.

**Payload marker (data, Rec.):**
- Add `VehicleBlueprint.AscentStageLimit` (int, craft file), drawn in the assembly stage list as a "Payload ▸" divider.
- Default from `IAutoStaging`: the last stage before the first activation that would ignite an engine in a section
  holding a `CommandModule`, `LandingLeg` or `HeatShield` part.
- LV-9 → the stage that ignites S3. `decoupler_3m7` + D ignition fall beyond the marker.
- t_go and staging see only stages ≤ the marker. The marker is the guard for every program, not only ascent.

### Parameters (per vehicle, `AscentParameters` v2)
- Kept: target altitude, pitch-over speed, kick, hand-over q/altitude, azimuth, a_max, q-bucket, jettison rules,
  orbit tolerance, steering limit, release T/W.
- New: optional **inclination and LAN**, `InsertionMode {Auto, Direct, ViaApoapsis}`, h_safe, T_freeze (4 s),
  convergence tolerance (1 %, 3 cycles), cycle period (every step; 0.1 s is acceptable).
- `MinTimeToGo` and `CutoffMargin` are retired.

### Acceptance (estimates; measure in LongRun)
| Vehicle | Kick window, all reaching 200 ± 5 km circular, AoA < 3° above 5 kPa | Δv expended | Other |
|---|---|---|---|
| LV-1 | ≥ 3° wide, e.g. 4–8° **(U)** | 8.9–9.2 km/s **(U ±0.1)** | i = 28.5 ± 0.1° |
| LV-9 | **2.5–4.5°** (today 3–4°) **(U)** | 8.95–9.10 km/s (today 9,035, with 63 m/s of steering loss) | S3 Δv left ≥ 3,200 + 62 m/s + the 10 % propellant reserve, i.e. S3 propellant ≥ 168.6 t at 258.5 t in LEO. The pending 2.5° case passes and never stages past the marker |

The high-kick edge is set by aerodynamics (tumbling in dense air) and is unchanged by PEG. PEG widens the lofted (low-kick) edge.

**As built (S4 T1):** `Direct` only (`ViaApoapsis`/`Auto` not built: the free-radius target chases its rising r_d, and
trigger (b) fires on any first-stage hand-over). Two departures: r_bias enters r_go before the downrange replacement (brief
order; PEGAS adds it after, which drifted), φ̇ = −φL/J (PEGAS), and r_d/v_go start over the burn's end, gravity included.
Integrals match quadrature to 1e-9. Flown (LongRun): LV-9 2.0–4.5° all 200 ± 2 km, 3.5° 8,994 m/s (steering 12),
2.5° 9,194; LV-1 5–8° (Δv 8,893 at 7°, 1.19 t left). The S3 check is 1.1·m₀(1 − e^(−3200/v_e)): 168.0 t at the as-built
257.5 t. The marker is authored (LV-9 6), not proposed: the legs carry no `LandingLeg` module yet.
**As built (S4 T10):** plane from the site and inertial azimuth at lift-off (β_i = β + asin(v_rot cos β/v_o)), saved on the
program: i 28.50° (was 28.62–28.72°), orbit ± 0.5 km. Gap = activations to ignition × step + spool/2 (0.04 s flown). LV-9 on S2
alone at 3.0–4.0° (S2 left 13/86/100 m/s); 2.5°/4.5° need S3; 4.1–4.3° break up at T+161 s. Kick 3.8° (S2 106 m/s); derived
kick linear in excess T/W (LV-9 5.11°, 129 m/s).

---

## B. Manoeuvre nodes and burn execution

### Recommendation
- A node is **(t_n, Δv_P, Δv_N, Δv_R, frameBody)**.
- **Basis (fact, as built in `ManoeuvreBasis`):** in the BCI frame of the body that owns the predicted patch containing
  t_n, with velocity relative to that body:
  - P̂ = v̂.
  - N̂ = (r × v)/|r × v|.
  - R̂ = P̂ × N̂ (radial-out on a circular orbit).
- **Add `frameBody`.** When an edit moves t_n into a patch with a different body, keep the **inertial** Δv vector and
  re-express its components in the new basis. Flag it in the UI. Under n-body, "owning body" is the predictor's
  dominant body (a role, ADR-0013).
- Execution: **hold the inertial node vector** when n·t_b < 0.2 rad (Robbins loss < 0.17 %). Otherwise use the **UPFG
  core with a conic target** (stretch; see the scope note).
- Start burns by the half-Δv rule. Cut off on the target quantity, not on the burn time.

### Formulas
- **Burn time, one stage** (throttle θ, v_e = I_sp g₀): t_b = (m₀v_e/(θF))(1 − e^{−Δv/v_e}).
- **Start offset:** t_½ = (m₀v_e/(θF))(1 − e^{−Δv/(2v_e)}). **t_start = t_n − t_½.**
- **Multi-stage or g-limited:** walk the segments as in §A step 2. t_½ is the time at which the cumulative Δv reaches Δv/2, gaps included.
- **Robbins finite-burn loss** for an inertially fixed burn centred on the node (Robbins, *AIAA J.* 4(8), 1966):
  ΔV_loss ≈ ΔV·(n t_b)²/24, with n the orbital angular rate at the node.
- **Cut-off, fixed vector:** keep Δv_go = Δv_node,inertial − (SensedDeltaV − SensedDeltaV_start), cut at Δv_go·û ≤ ShutdownDeltaV.
  For |Δv| ≥ 100 m/s, cut instead when the osculating specific energy reaches the planned post-node energy. This
  recovers the gravity loss: the burn lands on the planned apoapsis, and the argument of periapsis moves −0.4°.
- **Conic target (UPFG burn mode):** the target is the post-node conic (h, e vector). Each cycle, r_d, v_d and γ_d are
  the conic's values at the true anomaly of the predicted cut-off point r̂_p. Downrange is free, as in §A.
- **Cut-off within the step (Rec., Propulsion):** let the commanded cut-off fall inside the step, with thrust scaled
  by the fraction of the step. At the end of TLI, a·dt = 0.18 m/s, which alone would give ~100 km of periselene error (§C).

### Reference values: TLI on LV-9 S3 (fact, author's integration)
Conditions: F 930 kN, I_sp 363 s, 258.5 t in a 200 km circular orbit (n = 1.1834e-3 s⁻¹), Δv_imp 3,131.4.

| Steering | Burn | Δv flown | Loss | Post-burn | MCC at +1 d to restore the impulsive arrival |
|---|---|---|---|---|---|
| Inertial node vector, energy cut-off | 586 s | 3,193 | **62** (Robbins: 61.2) | ω −0.40°, perigee 197.6 km | 15 m/s |
| Prograde tracking | 583 s | 3,163 | 32 | ω −2.7°, perigee 286 km | larger |
| Linear rate 0.7 n | 582 s | 3,161 | 29 | ω −1.1° | 41 m/s (not re-targeted) |
| UPFG conic target | — | ≈ 3,160 **(U)** | 25–35 **(U)** | on the planned conic | 1–5 **(U)** |

- t_b(258.5 t) = 578.9 s, **t_½ = 352.1 s** (the naive t_b/2 is 289 s). At 215 t: t_b = 481.5 s, loss 42.6.
- **Error budget:**
  - 1 m/s of TLI error → ~1,900 km at +3 d (Earth-only) and **≈ 560 km of periselene** on the free return.
  - The required TLI residual is therefore ≤ 0.05–0.1 m/s, then MCC.
  - Pointing: 1° of node-vector error over 3,160 m/s is a 55 m/s cross component, so the attitude hold must be < 0.1°
    before ignition (rails attitude tolerance is 2°: use a 0.1° "ready to burn" gate).
- Splitting TLI into two perigee burns would cut the loss to ~¼, but it costs a revolution and a restart (S3 has 3).
  **Not recommended** for M4. Keep one burn; cut-first fallback: inertial vector + energy cut-off + MCC.

### Assist versus player
- **Execute-node assist:**
  1. Warp to t_start − 60 s.
  2. Hold the node vector (`AttitudeMode.Manoeuvre`) and gate on < 0.1° and < 0.005 rad/s.
  3. Settle the propellant with RCS when the engine needs it.
  4. Ignite at t_start and steer by the law above.
  5. Go to minimum throttle when the remaining Δv < a_min·2 s.
  6. Cut off.
  7. Show the residual in (P, N, R), then disengage.
  8. It never stages past the payload marker, and in space it never stages at all. The player stages.
- **By hand:** the player places and drags the node, chooses its time, and can fly the burn with the node-vector hold
  plus manual throttle against the "Δv remaining" read-out.

### Acceptance
- t_start = t_n − t_½ to 1 step.
- Impulsive equivalence: a 100 m/s prograde burn in LEO on LV-1 S2 gives apoapsis within 2 km of the impulsive plan.
- TLI fixed vector: loss = Robbins ± 5 %, ω shift −0.40 ± 0.05°.
- Residual after execution ≤ 0.1 m/s (≤ 0.02 m/s with cut-off within the step).

**As built (S4 T2, `Core/Planning`):** `ManoeuvreNode` carries `FrameBody`; a move into another body's patch keeps the
inertial Δv (1e-12). `INodeBurnCalculator`: t_b 578.9 s, t½ 352.1 s, Robbins 61.2 m/s on the reference case.

**As built (S4 T4, EXEC):** `Flight.NodeExecutionProgram`, state saved on `VehicleState.Program`. Fixed inertial vector;
energy cut-off from 100 m/s (mostly along-track), else Δv_go·û. The cut falls inside the step: `ICutOffForecast` plays the
spool-down forward and Propulsion runs that share of the step. Measured: 100 m/s LEO residual 0.06 mm/s (2 s spool). TLI on
LV-9 S3 (257.5 t): loss 62.4 vs Robbins 62.0 m/s (0.7 %), ω −0.38°, residual 1.8 mm/s. Post-TLI periselene −1,034 km
(impact); MCC at +1 d 17.0 m/s by EXEC → 110.9 km.

---

## C. Earth → Moon in patched conics

### Recommendation
- Moon SOI: **66,243 km**, Laplace a(μ_M/μ_E)^{2/5} with a = 384,748 km. `BodyCatalog` already derives it. Not the Hill
  radius (61,580 km).
- Fly a **circumlunar free return** (RM §1.2). The map shows the read-outs below. The predictor gains a list of events.

### Values (fact; 200 km circular LEO, v_c = 7,784.3 m/s, period 88.49 min)
| Transfer (Earth-only conic) | Δv_TLI | TOF to r = 384,748 km | Moon lead at TLI φ = ν − n_M·TOF |
|---|---|---|---|
| Hohmann (r_a = 384,748 km) | 3,131.4 | 4.99 d | 114.3° |
| r_a 450,000 km | 3,144.8 | 3.33 d | 130.4° |
| **Free return** (planar circular Moon; periselene 110 km, return perigee 50 km): v∞ 1,068 m/s, SOI entry +54.3 h, periselene +69.0 h, SOI exit +83.8 h, turn 88.7° | **3,158.7** | — | **132.83°** |

- n_M = 2.6617e-6 rad/s (sidereal month 27.3217 d).
- **Departure timing:** one second of delay changes φ by (n_LEO − n_M)·1 s = 0.0677°.
- **Free-return sensitivities** (patched, fact):
  - ∂h_periselene/∂Δv = **+557 km per m/s**; ∂h_return-perigee/∂Δv = **−10,300 km per m/s**.
  - ∂h_periselene/∂t_TLI = **+230 km per s** (later TLI = lower φ); ∂h_return-perigee/∂t_TLI = −4,000 km per s.
  - The return perigee is the touchy quantity. It is set by MCC, not by TLI.
- **Out of plane:** the Moon's orbit is inclined 21.4° to the equator at the epoch (RM §1.3). The parking plane must
  contain the Moon's arrival direction, so it must have i ≥ 21.4° (28.5° from the Cape). There are two launch times per day.

### Read-outs the map must show (all from the predictor; model-agnostic names)
- **Encounter marker:** the time of the SOI change and the time to it.
- **Closest approach** to the target body when there is no encounter: distance and time.
- **Periapsis inside the target's SOI:** altitude above the datum and above the terrain (§E), time, speed.
- **Inclination of the arrival conic** to the target's equator and to its orbit plane, and the sense (prograde or retrograde).
- **v∞** at the target.
- **Return perigee altitude** and **entry flight-path angle at 121.9 km**, for M5's corridor ghost.
- **Δv** of every node, and the estimated finite-burn loss (Robbins).

Contract: add to `TrajectoryPrediction` an **event list**:
`TrajectoryEvent {Kind: ReferenceChange | ClosestApproach | Periapsis | Apoapsis | Impact | AtmosphereEntry | Node,
Time, Body, Distance, StateInBodyFrame}`. An n-body predictor emits the same kinds. `TrajectoryPatch.Elements` must be
documented as **osculating at StartTime** (a Note against ADR-0013's "osculating" role).

### Root finding (the existing `PatchedConicsGravityModel` is right; keep its structure)
- **SOI entry:** scan f(t) = |r_v(t) − r_M(t)| − ρ_SOI.
  - Step h = min(T_child, T_vehicle)/180. T_vehicle = 2π√(|a|³/μ). On the TLI conic (a ≈ 2.2e8 m) h ≈ 1.4 h.
  - Bracket by sign change, plus a range-rate sign change → refine the minimum → test it for grazing.
  - Bisect to 1e-6 s.
  - Cost: about 50–70 scan samples per 3 days, plus about 45 bisections.
- **Closest approach:** the same scan on ḋ = (Δr·Δv)/|Δr|, then bisection (or Brent) on ḋ = 0 to 1e-3 s. Expose it.
  It is the read-out when there is no encounter.
- **SOI exit:** analytic `TryGetTimeToRadius`.
  - Check value: hyperbola v∞ 1,068.25 m/s, r_p 1,847.4 km → e = 1.42999, and periapsis to SOI takes
    **t = √(|a|³/μ)(e sinh F − F) = 14.774 h**, with cosh F = (1 + ρ/|a|)/e and |a| = μ/v∞².
- **Impact on an airless body:** first against R + MaxHeight(band), then refine against the terrain along the last
  arc by bisection on h_terrain(r(t)).

### The SOI boundary
- **Transform (fact, as built):** r_new = r_old − r_M(t_c), v_new = v_old − v_M(t_c). The inertial state is continuous.
  Selenocentric energy ε = v_new²/2 − μ_M/|r_new| is then conserved on the Moon patch.
- What patched conics drop: the Moon's pull outside the SOI (μ_M/ρ² = 1.12e-3 m/s² at the boundary) and the Earth's
  tide inside it (2μ_E ρ/D³ = 0.93e-3 m/s²). The two are of the same size; that is what the Laplace radius balances.
- **Error versus 3-body for this mission (fact, author's integration; planar, circular Moon, no Sun):**
  - The same TLI state that gives a **110 km** periselene in patched conics **impacts** in the 3-body model: closest
    approach 1,313 km from the centre (−424 km). Periselene radius is −534 km, arrival 0.95 h earlier.
  - Restoring it costs **2.9 m/s prograde at +6 h**, or **5.2 m/s at +24 h**.
- **State in design §8:** "Patched conics misplace a lunar periselene by ~500 km (U ±200) and the arrival by ~1 h for
  the same TLI; a real flight corrects that with ≈ 3–10 m/s of mid-course correction."
- **Warp through the SOI change:** rails jumps are already split at the crossing, and they are exact. Rec.:
  - `IWarpEventSchedule` drops warp to ≤ ×1,000 at 10 min before the change and resumes after it, for the player's sake.
  - No sub-stepping is needed on rails.
  - Physics warp (off rails) across an SOI: the `ReferenceFramePhase` check every step is enough. Per step the
    vehicle moves ≤ 4 × 0.02 × 2.5 km/s = 200 m against a 66,243 km sphere.

### MCC sizes to expect (Rec. budget 30 m/s, as in RM)
- In-model execution errors: 0.1 m/s of TLI residual → ≈ 0.5–1 m/s at +6 h.
- A fixed-attitude TLI → ≈ 15 m/s.
- Return-perigee trim → 0.5–3 m/s.
- Apollo flew 0–7 m/s per correction (Orloff, SP-2000-4029).

### Acceptance
- TLI read-outs equal vis-viva to 0.1 m/s.
- A free return found by dragging nodes in-game: periselene 100–150 km, return perigee 30–70 km, with Δv_TLI = 3,159 ± 10 m/s
  (non-planar Moon: ± 15 **(U)**).

**As built (S4 T2):** event list on `TrajectoryPrediction`; closest approach and terrain impact (band max, then
Illinois root) are `IClosestApproachSearch`/`IImpactSearch`. Planar catalog: free return 3,158.74 m/s, φ 132.829°,
v∞ 1,068.3, SOI +54.3 h, periselene +69.0 h, exit +83.8 h; SOI exit 14.774 h. Cost 0.76 ms cold, 0.21 ms dragging.

---

## D. Lunar orbit insertion, descent and landing

### Values (fact; μ_M 4.9028e12, R 1,737.4 km, g_surface **1.6242 m/s²**, synchronous rotation 27.3217 d, equatorial surface speed **4.62 m/s**)
- **100 km LLO:** v_c **1,633.5 m/s**, period **117.8 min**.
- **LOI** = √(v∞² + 2μ/r_p) − v_c:
  - 824 m/s (v∞ 0.84 km/s), 882 (1.00), **912 (1.07, the free return)**.
  - With 5° of plane change, by the cosine rule: 929.
  - Burn 359 s on D (67.2 t, 150 kN). Robbins loss ≈ 9 m/s.
- **Deorbit to 100 × 15 km:** 19.5 m/s. Periselene speed 1,692.3 m/s. Half-period 56.9 min.
- **Powered descent (PDI → touchdown):**
  - Ideal 1,692. RM gravity-turn integration: 1,830–1,930 at T/W 2.0–1.5 lunar g.
  - Author's toy E-guidance with gates: **≈ 2,030 including 60 m of terminal descent**, very sensitive to the PDI
    point (+28 m/s per degree late).
  - Budget (RM): 1,860 + 120 hover. Reserve on D at landing: 3.89 t ≈ 500 m/s, which covers the guidance penalty.

### Recommendation: a "descent program" (assist) with three phases, plus manual
Frame: site frame, surface-relative velocity v_s = v − ω_M × r.

1. **BRAKE (PDI → high gate).** E-guidance / ZEM-ZEV (Cherry 1964; Ebrahimi et al., *JGCD* 31(2), 2008). Apollo's
   P63 was the quadratic member of this family (Klumpp, *Automatica* 10, 1974).
   - ZEM = r_T − (r + v t_go + ½g t_go²); ZEV = v_T − (v + g t_go).
   - **a_cmd = 6·ZEM/t_go² − 2·ZEV/t_go**; thrust acceleration = a_cmd − g.
   - g is evaluated at the current position. Recompute every step.
   - t_go: start from the constant-deceleration estimate 2R_go/(v_h + v_hT). Take one secant step so that
     |a_cmd − g|·m/F_max = **0.90** (10 % throttle margin, as Apollo's throttle recovery). Clamp t_go ≥ 1 s.
   - **PDI rule:** ignite when the required throttle first reaches 0.90.
   - High gate: **h 2,000 m, 4 km before the site, v_h 50 m/s, v_z −30 m/s (Rec.; Apollo-like (U))**.
2. **APPROACH (high gate → low gate).** Same law. Low gate: **h 60 m, 30 m before the site, v_h 2, v_z −2**.
   - The site is visible. **Redesignation** moves r_T: up to ±1 km cross/down-range above 500 m altitude, costing ≤ 60 m/s.
   - Steering must keep the tilt from vertical ≤ 45° in this phase.
3. **TERMINAL (vertical).**
   - v_z,ref = −1.5 m/s above 15 m radar altitude, −1.0 below.
   - Horizontal: a_h = −v_h,s/τ with τ = 3 s. Vertical: a_z = (v_z,ref − v_z)/1 s.
   - Tilt ≤ 15°. Throttle limits 0.20–1.0.
   - Manual "rate of descent" mode (Apollo P66 analogue): ±0.3 m/s per click.
   - **Engine cut-off at first leg contact** (stroke > 0.02 m), or at the player's command.

**Guards:**
- Required throttle > 1 for 3 s in BRAKE → abort prompt.
- Radar altitude < 0 while v_z < −5 → no guard; it is a crash.
- Propellant < hover reserve → bingo warning.

**Read-outs:**
- Radar altitude: the lowest leg pad above the terrain along local vertical. Datum altitude: r − 1,737.4 km.
- v_z and v_h relative to the rotating surface.
- **Time to impact:** t_i = (−v_z + √(v_z² + 2g h_r))/g.
- **Suicide-burn (stopping) altitude:** h_stop = v_z t_spool + v_z²/(2(a_T,max − g)), with a_T,max = F/m.
  For a non-vertical approach use |v_s| and γ. Show h_r − h_stop.
- Tilt, throttle margin, hover time left t = (v_e/g)·ln(m/(m − m_p)).

### Touchdown and contact (`Contact` v1)
Replace the single-plane inelastic stop with **per-leg spring-dampers** at the deployed pad points (pad radius 5.5 m),
plus **penalty contact on the hull rim**.

**Per leg:**
- Compression s = penetration of the pad along the terrain normal, clamped to [0, stroke].
- F_n = max(0, k s + c ṡ); there is no tension.
- k = 100 kN/m, c = 37.5 kN·s/m, stroke 0.70 m.
- At the stroke end, a bump stop k_stop = 1.0e6 N/m with ζ 0.5.
- If F_n > 150 kN, the leg fails: `PartBroken`.

**Friction:**
- Coulomb μ = 0.6 (U), regularised: F_t = −min(μF_n, m_eff|v_t|/dt)·v̂_t.
- This is a velocity-level clamp: it never reverses the slip within a step.

**Hull:** k_rim = 2e6 N/m, ζ 0.5. Rim speed > 3 m/s → destruction, keeping `ContactSettings.DestructionSpeed` for the hull.

**Tip-over:**
- Emergent from the rigid body. No scripted criterion.
- Read-out: static margin = the distance from the CoM's ground projection (along g) to the support-polygon edge, and the
  tip angle atan(margin/h_CoM).
- RM §4.3: 35.7° on flat ground, critical lateral speed 1.6 m/s on 12° (U).

**"Landed" hold:**
- Condition: ≥ 3 legs loaded, |v_s| < 0.05 m/s and |ω_rel| < 0.005 rad/s for 1.0 s.
- Then pin to the body (the existing `SurfaceHold`), with the attitude kept.
- It wakes when (F/m + g − ω×(ω×r))·up > 0, or on any engine or RCS thrust.

**Touchdown limits** (RM §4.3): v_z ≤ 3.0 m/s (≤ 2.5 m/s on slopes), v_h ≤ 1.0 m/s, slope ≤ 12°.
They are outcomes of the model, shown as a gauge, not asserted.

**Lander at touchdown** (RM §2.3): **28.87 t**, lunar weight 46.9 kN. Static stroke mg/(4k) = **0.117 m**.
ω = √(4k/m) = 3.72 rad/s, ζ = 0.698.

### Acceptance (1-DOF reference values; fact, this author)
| Case (28.87 t, lunar g) | Peak stroke | Peak leg force | Settled stroke |
|---|---|---|---|
| 3.0 m/s, 4 legs | **0.416 m** | 112.5 kN (c·v at contact) | 0.117 m |
| 2.0 m/s, 4 legs | 0.295 m | 75.0 kN | 0.117 m |
| 2.5 m/s, 2 legs | 0.646 m | 97.5 kN | — |
| 3.0 m/s, 2 legs | **0.748 m: bottoms out** | 115.7 kN | — |

At dt = 0.02 s the peak stroke is 2 % low against dt = 0.0002 s.

**Descent program:**
- From the 100 × 15 km orbit, it lands within 100 m of the designated site.
- Touchdown at v_z −1.0 ± 0.3 m/s and v_h < 0.3 m/s.
- Δv from PDI to touchdown ≤ 2,000 m/s **(U ±5 %)**.
- Throttle saturated < 5 % of BRAKE time.

**As built (S4 T4, DESCENT):** `Flight.DescentProgram`. ZEM/ZEV uses the gravity model's free fall: constant g fails over
the 15° braking arc. BRAKING flies the steadiest arrival (least |ȧ|·t/|a|) on a fixed clock below 300 s. PDI fires when it
needs 0.90 throttle. APPROACH takes the shorter of the range and height estimates. TERMINAL and gates as above. Note: the
control law is a = 6ZEM/t² − 2ZEV/t; "a_cmd − g" counts g twice. LongRun, LOLA site, one 150 m redesignation: Landed 27.5 m
from the site, sink 1.00, drift 0.00 m/s, saturated 0 %, 2.98 t left. **Δv from PDI 2,158 m/s, over 2,000:** braking 1,847
(climbs 4 km, throttle falls 0.90→0.55), approach + terminal 311. Tried and dropped: braking-throttle floor (climbs 26
km, unreachable) and a least-Δv or shortest-feasible arrival (2,155; the linear-a profile is the limit, not t_go). Lit:
the mission's epoch puts the Sun at 11° over the site at touchdown.
**As built (S4 T10, BRAKING):** constant 0.90 throttle, UPFG linear-tangent to the gate's radius, plane and velocity, downrange
free; PDI when the predicted cut-off reaches the gate; trim θ·D/(D + miss) until t_go 30 s. LongRun: Δv from PDI **2,034**
(braking 1,723, approach 228, terminal 83; was 2,158), climbs 605 m, throttle 0.900–0.901, 0 % saturated, 27.6 m, 3.99 t left.
Contact: tip read-out compliant (α + Δθ = atan(m/h); 10° slope settles 11.32°); two legs first (< 3 pads in 0.1 s) → 2.5 m/s;
hull destruction 5 m/s (U).

---

## E. Lunar terrain

### Recommendation (staged; NASA LRO LOLA data is public domain)
1. **Global:** LOLA LDEM_16 (16 px/°, 1.895 km pixels, int16, 5760 × 2880, ~33 MB) for the map, approach and the
   rails floor. Or LDEM_4 (7.58 km, ~2 MB) if size matters. LDEM tiers: [ODE GDRDEM](https://ode.rsl.wustl.edu/moon/pagehelp/Content/Missions_Instruments/LRO/LOLA/GDR/GDRDEM.htm).
2. **Landing region:** LDEM_256 (118 m), cut to a 6° × 6° tile around the site (1536² × 2 B ≈ 4.7 MB).
3. **Procedural detail below ~200 m:**
   - Seeded craters with an equilibrium size-frequency N(>D) ∝ D⁻² **(U)**, depth/diameter 0.2 when fresh, rim height 0.04 D.
   - Plus band-limited fBm of 1–3 m amplitude at 10 m scales **(U)**.
   - A pure function of (seed, lat, lon), added to the DEM with a smooth fade (C¹).

**`ITerrainModel` v1:**
- `HeightAt` (double, BF lat/lon, above R_ref = **1,737.4 km**, the IAU/LOLA datum).
- New `NormalAt`, from the analytic gradient.
- `MaxHeightInBand(body, latMin, latMax)`.
- Interpolation: **bicubic Catmull-Rom** (C¹) on the DEM grid. Contact needs a continuous normal, or legs chatter at cell
  edges. Work in a local tangent-plane tile near the site to avoid pole and seam singularities.
- Deterministic: no float, and no `Dictionary` iteration.

**Altitudes:**
- Radar altitude = r − (R_ref + h(lat, lon)), minus the pad offset.
- Datum altitude = r − R_ref.
- Rails and predictor impact use the terrain (Finding 3).

**Rails floor (Blocker 2):**
- floor(i) = R_ref + MaxHeightInBand(|lat| ≤ i) + 2 km, where i is the orbit's inclination to the lunar equator.
- Store band maxima per 1° of latitude, precomputed from LDEM_16.
- Global relief is **−9.13 to +10.79 km** (Smith et al., *GRL* 37, 2010). The equatorial near side is much lower. Band
  maxima must be measured from the tile **(U)**.

### Recommended first landing region
- **SW Mare Tranquillitatis near 0.7° N, 23.5° E.** Apollo 11 was at 0.674° N, 23.473° E (LROC). Land about 10–20 km
  away to keep the heritage site intact (Rec.).
- Why:
  - Flat mare: regional slopes mostly < 5° (U).
  - Equatorial: LLO inclination is low, and TEI is available on every orbit (RM §1.3).
  - Near side: line of sight to Earth.
  - Longitude ≈ +20° matches RM's lighting window (land ≈ 2031-03-30).
  - Excellent LOLA and LROC coverage.
- Mare datum height ≈ −1.9 km **(U ±0.5)**.

### Acceptance
- `HeightAt` is C¹: across cell edges the jump in the gradient < 1e-6 per metre.
- Determinism: the same (seed, lat, lon) gives bit-identical results.
- Normals agree with a finite-difference gradient to 1e-4.
- The 100 × 15 km orbit over the band stays on rails.

**As built (S4 T3, loading rule S4 T9):** a body's grids load once per session when it is first needed, not at start
(`TerrainLoader`): at start only the launch body's (none for the Earth, so an Earth-only session never reads the 33 MB
grid); afterwards as soon as the active vehicle's reference body, its target, or any patch of the plan or current path is
that body (`TerrainStreamingPresenter`) — a TLI path reaches the Moon days of simulation time before any descent, and the
~1.3 s decode runs on the thread pool. Until a field is registered, surface, contact, rails-floor and impact queries use the
analytic sphere. A missing or bad address is logged and the body keeps the sphere for the session; handles are released in
a `finally`. No rails→physics gate near an unloaded surface: pre-loading on reach is the guarantee (a session started at a
non-launch body's surface would need its own start-time load).
**As built (S4 T10):** a loaded field is staged; it is applied on a step boundary with every vehicle on the body 5 km clear of
old and new ground, and at session start before the first step (launch, reference and target bodies).

---

## F. Lunar ascent and TEI (values for the M4 margin check; built in M5)
| Item | Value | Source |
|---|---|---|
| Ascent to 15 × 100 km, then circularise | 1,680 ideal; **1,890** at T/W 4.7 lunar | RM row 8; Apollo LM 1,845 to 17 × 83 km |
| Direct ascent to TEI (option B) | ≈ 2,700 | RM §2.1 |
| TEI from 100 km LLO | **1,000** (≤ 10° plane change, cosine rule) | RM row 9; Apollo 11 1,001 |
| Return time | 2.5–3.0 d (Apollo 11: TEI → splashdown 60 h) | Orloff SP-2000-4029 |
| Entry interface | h 121.9 km, v_inertial **10.98 km/s**, **γ −6.5°**; corridor −5.2° (overshoot) … −7.4° (undershoot), L/D 0.3 | RM §4.1 (U ±0.2°) |
| Check | R: 12.23 t loaded vs 11.12 t needed for 2,930 m/s (ascent + TEI + MCC) | RM §2.3 ✓ |

**As built (S4 T10):** "free return" = γ at 121.9 km inside −7.4…−5.2° (TN D-6725; body data, γ from ε and h); returns to the
atmosphere otherwise. Two families: 3,158.7 m/s (φ 132.83°) and 3,178.5 (φ 135.0°); at D = 369,600 km 3,155.3, +65.5 h,
v∞ 1,078, φ 132.5°. Hall ascent loss 2,300/ψ₀ − 120 m/s (ψ₀ 1.1–2.5, ±10 %); TLI 3,222, LOI 929.

---

## G. Tests (essential only; asserted against these numbers)
| Area | Test | Reference | Tolerance | Kind |
|---|---|---|---|---|
| A | UPFG, vacuum, single constant-thrust stage from a given state to a 200 km circular orbit | r = R + 200 km, γ = 0, v = 7,784.26 | 200 m, 0.02°, 0.3 m/s, Δi 0.01° | unit |
| A | Two stages with a 4 s gap, and a g-limited stage | the same constraints; converges ≤ 3 cycles after each ignition | as above | unit |
| A | Thrust integrals vs numerical quadrature of the burn | L, J, S, Q, P | 1e-9 relative | unit |
| A | Terminal freeze: no command step > SteeringErrorLimit; |v_go| at cut-off ≤ 0.05 m/s | — | — | unit |
| A | Payload marker: the program never activates a stage > `AscentStageLimit` | — | exact | unit |
| A | LV-1 and LV-9 kick sweeps (§A table); the pending 2.5° case passes | 200 ± 5 km | Δv band | **LongRun** |
| B | t_b and t_½ | 578.9 s, 352.1 s (258.5 t, 930 kN, 363 s, 3,131.4 m/s) | 0.1 s | unit |
| B | Fixed-vector TLI: loss vs Robbins | 61.2 m/s | ±5 % | unit (integrator only) |
| B | Node execution in LEO (100 m/s): residual; apoapsis vs impulsive | 0 m/s; impulsive | ≤ 0.1 m/s; 2 km | unit |
| B | Node frame across an SOI: the inertial Δv vector is preserved on re-anchor | — | 1e-12 relative | unit |
| C | TLI vis-viva (§C table) | 3,131.4 / 3,144.8 | 0.1 m/s | unit |
| C | SOI entry time, closed form: constructed coplanar circular orbits (vehicle r_v, child r_c, phase rate n_v − n_c); entry when cos Δθ = (r_v² + r_c² − ρ²)/(2r_v r_c) | analytic | 1e-3 s | unit |
| C | SOI exit time on the reference hyperbola | 14.774 h | 1 s | unit |
| C | SOI transform: inertial continuity; selenocentric ε conserved on the patch | — | 1e-9 relative; 1e-10 relative | guard |
| C | Closest approach on a non-encounter: the predictor matches a brute-force 1 s scan | — | 1 km, 1 s | unit |
| C | Free-return sensitivities in the game's ephemeris (planar test catalog: e = i = 0) | TLI 3,158.7 m/s, φ 132.83°, periselene 110 km, return perigee 50 km | 1 m/s, 0.05°, 10 km | unit |
| D | LOI, deorbit, LLO values | 912 / 19.5 / 1,633.5 / 117.8 min | 1 m/s / 0.1 / 0.1 / 0.1 | unit |
| D | Leg drop (§D table) at dt 0.02 | 0.416 m, 112.5 kN, 0.117 m | 3 %, 1 %, 1 mm | unit |
| D | Tip: 12° slope, 1.0 m/s downhill → stands; 2.5 m/s → tips | RM §4.3 | outcome | unit |
| D | Settling to Landed within 3 s; at rest, zero drift over 1 day of warp | — | 1 mm | guard |
| D | Descent program 100 × 15 km → touchdown (§D acceptance) | — | — | **LongRun** |
| E | Terrain C¹, determinism, normals (§E) | — | — | unit |
| E | Rails: a 100 × 15 km lunar orbit goes on rails; a 100 × 5 km orbit does not | — | — | unit |
| H | Predictor cost (below) | ≤ 1 ms | — | perf (non-gating) |

---

## H. Numerics and performance

**Predictor, 3 patches plus nodes, while a node is dragged at 60 fps (estimate):**

| Part | Kepler solves |
|---|---|
| LEO patch to the node (≤ 1 rev; Moon scan at 29.5 s steps) | ≤ 180 |
| TLI patch, scan at 1.4 h for 2.3 d | ≈ 40 + 45 bisection |
| Lunar patch (exit analytic, no children) | ≈ 3 |
| Return patch to perigee or entry (Earth) | ≈ 60 + 45 |
| **Total predictor** | **≈ 400**. At 1–3 µs each in .NET that is **0.4–1.2 ms** |
| Sampler, 3 × 256 points | **≈ 0.3–0.6 ms** |

Rec.:
- (a) **Cache the prefix.** Patches before the first edited node do not change. Key the cache on (state epoch, node
  list hash). The vehicle's state changes the prefix only off rails.
- (b) While dragging, use **TimeTolerance 1e-3 s** and recompute once per frame. Refine to 1e-6 s on release.
- (c) Keep it allocation-free (as built).
- (d) Cap the patches at 6, the horizon at 30 d, and the scan at 2e5 samples per call.
- (e) For M4, run the predictor on the main thread. A worker thread is allowed later, because it is a pure function.

**Fixed step and contact:**
- Integration holds the contact force over the 0.02 s step: explicit in the force, RK4 in the kinematics. Per step this
  injects energy at a rate of about ½ω²dt per second, against damping of 2ζω.
- **Stability rule: ζ ≥ ω·dt/4, plus margin.**
- Values here:
  - legs ωdt = 0.074 (4 legs), 0.053 (2 legs), rocking ≈ 0.06–0.08 → stable, with ζ 0.7 ≫ 0.02;
  - the bump stop on one leg ω ≈ 7 rad/s → 0.14;
  - the hull k_rim 2e6 on 28.9 t → ω 8.3, ωdt 0.17.
- **50 Hz needs no sub-stepping.** Rules:
  - (1) keep ωdt ≤ 0.5 for every contact (k ≤ 625·m_eff);
  - (2) no undamped contact (ζ ≥ 0.3);
  - (3) use the velocity-clamped friction above. A plain regularised Coulomb law at v_ε = 0.05 m/s gives a rotational
    c·dt/I ≈ 1.1 (I ≈ 6e5 kg·m², CoM 7.7 m up), which is marginal.
- If a player part breaks rule (1), Contact declares `MaxStep` = 0.5/ω_max and the coordinator respects it (rules §11.2).

**Warp near terrain:**
- Off rails within 5 km of the terrain, or with any leg loaded: physics warp ≤ ×4 (as built). ×1 below 500 m radar
  in DESCENT (as built: `DescentWarpCeiling`, an `IWarpCeiling` on `WarpLimits`).
- Landed and held → rails at any rate (the hold is exact).
- Powered descent at ×4 takes 4 steps of 0.02 s per frame. That is fine: the guidance is per step.

**Guidance cost:** UPFG is ≈ 1 `Coast` plus ≈ 300 flops per cycle. Per step this is negligible next to the 81-part
step (measured: LongRun step-cost line).

---

## I. Risks and what to cut first

**Risks:**
1. Transcribing UPFG wrongly. Mitigate with the integral-vs-quadrature unit test and PEGAS as the reference.
2. Free-return planning by dragging is fiddly: 1 s of TLI timing moves periselene 230 km. Give the node a **fine
   time-nudge (±1 s)** and Δv handles at 0.01 m/s resolution.
3. Contact chatter at DEM cell edges if the interpolation is not C¹.
4. The tall lander (CoM 7.7 m) on real slopes: tip-overs that feel unfair. Show the static-margin gauge.
5. The rails floor, without the band table (Blocker 2).
6. Descent Δv above budget when PDI is late (+28 m/s per degree): the program must own the PDI timing.

**Cut order if M4 runs long:**
1. UPFG burn mode for nodes. Use the fixed vector + energy cut-off, and budget 62 m/s loss + 15 m/s MCC.
2. Procedural sub-200 m detail. Use DEM only; fBm later.
3. The `ViaApoapsis` insertion mode. Keep `Direct` + terminal freeze + the marker, which fix the known failure.
4. Site redesignation in APPROACH. Keep terminal manual.
5. LDEM_256 tile. Use LDEM_64 (474 m) near the site.

**Never cut:** per-leg contact, the payload marker, terminal freeze, SOI events and closest approach, terrain-aware
impact and the rails floor.

**Open questions (GM):**
- (1) Land at the Apollo 11 site itself or nearby?
- (2) Should the ascent program offer the inclination/LAN target in M4, or only due east?
- (3) Should the descent program's engine cut-off default be at contact (Apollo) or at a 1 m radar altitude?
