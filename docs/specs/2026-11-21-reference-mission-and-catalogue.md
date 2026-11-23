# Spatium — Reference Mission and First-Slice Part Catalogue

- **Date:** 2026-11-21 · **Status:** v1 proposal by the `astrodynamicist`. Before it is built, the GM decides on the
  **9 m diameter** and the **vehicle scale** (§8 Q1–Q2). Engineers and technical artists build from it.
- **Scope:** game design §4, §8, §9 (Earth → Moon landing → return → splashdown), §12 (no docking). Units are SI. Frames
  are named per row. Masses in t = 1000 kg. Δv is vacuum-equivalent (back-pressure counted as loss).
- **Method:** analytic formulas (cited) plus small numerical checks by the author: a lunar descent/ascent point-mass
  integrator, a 3-DOF planar entry over US76 densities, and a 1-D gravity-turn ascent. **Fact** = sourced value.
  **Rec.** = recommendation for the sim. **(U)** = uncertain, with the range given.

**Key finding (fact):** with no docking, the return craft has to land and take off again. A single launch then needs
a **Nova / super-heavy class** vehicle: about 68 t through TLI, 215 t in LEO, about 6,400 t at lift-off with
methalox. That is why Apollo chose lunar-orbit rendezvous: direct ascent needed the ~5,000 t Nova (Brooks et al.,
*Chariots for Apollo*, NASA SP-4205, ch. 3). Nothing in the Falcon Heavy / SLS class (≤ 30 t to TLI) can fly this
mission. §2.1 shows the levers.

---

## 1. Mission profile and Δv budget

### 1.1 Constants (frame: Earth- or Moon-centred inertial, J2000; same values as the test catalogue)

| Quantity | Value | Source |
|---|---|---|
| μ Earth, μ Moon | 3.986004418e14, 4.9028e12 m³/s² | IERS / DE440 |
| R Earth (eq.), R Moon (mean) | 6,378.137 km, 1,737.4 km | IERS, IAU |
| Moon a, e, i (ecliptic), Ω at the game epoch | 384,748 km, 0.0549, 5.145°, 240.98° | `TestBodies.cs` (Meeus ch. 47) |
| Moon SOI (Laplace, a·(μM/μE)^0.4) | 66,240 km | Curtis §8.3 |
| Earth rotation speed at 28.5° N | 408.7 m/s east | 465.1·cos φ |
| g0 | 9.80665 m/s² | SI |

### 1.2 Δv budget (reference: architecture A, §2.1)

| # | Leg | Stage | Δv budget (m/s) | Basis |
|---|---|---|---|---|
| 1 | Pad → 200 km circular, i = 28.5° | S1+S2+S3 | 9,300–9,600 (capacity 9,780) | Game measurement for LV-1: 8.8–9.3 km/s (`MissionRunTests`). A heavy vehicle with lift-off T/W 1.3 adds roughly 0.1–0.3 km/s of gravity loss **(U)** |
| 2 | TLI from 200 km LEO | S3 | 3,200 | Ideal 3,131 (Hohmann to 384,748 km, 5.0 d) to 3,145 (apogee 450 Mm, 3.3 d), by vis-viva. Finite-burn loss 47 m/s (Robbins 1966: ΔV·(n·t_b)²/24 with t_b = 505 s, n = 1.185e-3 s⁻¹). Apollo 11 flew 3,181 (Orloff, NASA SP-2000-4029) |
| 3 | Outbound mid-course corrections | D | 30 | Apollo used < 10 per correction. The rest is player error |
| 4 | LOI to 100 km circular | D | 940 | v∞ 0.85–1.0 km/s → periselene 2.42–2.46 km/s against v_c 1,633.5 → 0.83–0.88 km/s, plus ≤ 5° of plane change. Apollo 11: LOI-1 889 + LOI-2 48 |
| 5 | Deorbit to 100 × 15 km | D | 20 | Hohmann: 19.5 |
| 6 | Powered descent, 15 km → touchdown | D | 1,860 | Ideal 1,692 (periselene speed of the 100 × 15 orbit). Author's gravity-turn integration: 1,830 at T/W 2.0 lunar g, 1,860 at 1.8, 1,930 at 1.5 |
| 7 | Terminal descent, hover and site change | D | 120 | About 75 s of hover at 1.62 m/s². The Apollo LM budget was similar |
| 8 | Lunar ascent to 15 × 100 km, then circularise | R | 1,900 | Ideal 1,680 + ~30 circularisation. The author's integration gives 1,890 at T/W 3.0. Apollo LM ascent: 1,845 to 17 × 83 km |
| 9 | TEI from 100 km LLO | R | 1,000 | Same geometry as LOI, plus ≤ 10° of plane change (0.89 by the cosine rule). Apollo 11: 1,001 |
| 10 | Return mid-course corrections | R | 30 | Sets the entry flight-path angle to −6.5° ± 0.2° |
| 11 | Entry, drogues, mains, splashdown | C | 0 (aero) | §4.1–4.2 |
| | **In-space total after LEO** | | **9,100** | Each in-space stage also carries **10 % extra propellant** over its listed Δv (§2) |

**Free return: yes (Rec.).** Fly TLI onto a circumlunar (figure-8) free return with periselene 100–150 km. It costs no
more Δv than a non-free-return TLI, makes a missed LOI survivable, and teaches why Apollo 8–13 flew it. The arrival
is retrograde (east to west over the near side), and LOI happens behind the Moon with no line of sight to Earth.
That is a natural first use of the comms model.

**Lunar orbit, not direct descent (Rec.)** (compared in §2.1). Lunar orbit costs about 0.45 km/s more in total. In
return it allows any near-side site, gives a phasing wait (time to choose the site and the lighting), allows abort
to orbit, and shows LOI, deorbit and TEI as separate burns, which is the lesson.

### 1.3 Launch-window notes (game epoch 2031-03-18 14:40 UTC)

| Item | Value / method |
|---|---|
| Moon's inclination to Earth's equator | **21.4°** at the epoch: cos i = cos ε cos i_M − sin ε sin i_M cos Ω, with ε = 23.439°, Ω = 240.98°. Over the 18.6-yr node cycle it ranges 18.3°–28.6°. Fixed in the game, because the elements are mean and fixed |
| Parking orbit from 28.5° N | i ≥ 28.5° (due-east launch, best performance). Because 28.5° > 21.4°, a parking plane that contains the Moon's arrival direction exists every day. There are **two launch times per day** (the site crosses the required plane once on each node side) |
| Lunar phase at the epoch | Mean elongation D = 301.6° (Meeus ch. 47), so **new Moon ≈ 2031-03-23 09:45 UTC** (mean, ±14 h **(U)**). First quarter ≈ 03-30, full ≈ 04-07 |
| Lighting rule | Land with the Sun 7–15° up (aim 11°) **behind the approach**, its azimuth ≤ 30° off the track's tail (S6 T11). The free return arrives retrograde, so this is the morning Sun, as for Apollo: braking over sunlit ground, shadows ahead, 14 d of daylight to follow. On the near-side equator, sunrise at λ (east +) comes at D ≈ 90° − λ; the Sun climbs 12.2°/day |
| First good opportunity | Site at λ ≈ +20°, latitude ≤ 10°: Sun at 10° when D ≈ 80°, i.e. **landing ≈ 2031-03-30 00:00 UTC**, LOI ≈ 03-29, **TLI and launch ≈ 2031-03-26**. Western sites shift this later by about 2 h per degree of longitude. **Some** near-side site has good light for any arrival from about 03-24 to 04-06. The window repeats every 29.53 d |
| Transfer time | 3.0–3.5 d out (Apollo 11: 73 h to LOI). About 3.0 d back. **Nominal mission 9.2 d; design 12 d** |
| Return | TEI is possible on every 118 min orbit. Keep LLO inclination ≤ 15° to the Moon's orbit plane (sites with \|lat\| ≤ ~10°). Then the Earth stays near the orbit plane and TEI stays ≤ 1.0 km/s whenever the crew leaves. Polar or high-latitude sites cost a growing plane change (up to ~+0.5 km/s) **(U)** |

**How to compute TLI opportunities with the game's own ephemeris** (patched conics, Earth-centred inertial; equatorial
axes = J2000 ecliptic rotated by ε):
1. Scan arrival times t_A (1 h steps). Take r̂_M(t_A) from `IEphemeris` and convert to equatorial right ascension α
   and declination δ.
2. The parking plane must contain r̂_M: u = asin(sin δ / sin i), or π − u (two solutions).
   Ω = α − atan2(cos i · sin u, cos u).
3. Launch when the site crosses that plane: u_L = asin(sin φ / sin i). The site's sidereal angle must equal
   Ω + atan2(cos i · sin u_L, cos u_L). Solve for t_L from GMST(t) + λ_site.
4. TLI at t_A − TOF (TOF 3.0–3.5 d), near the antipode of r̂_M(t_A). Then refine: vary the TLI time and Δv through
   `ITrajectoryPredictor` until periselene = 100–150 km on a free return. Without this solver the player does the same
   by dragging the manoeuvre node until the encounter shows.
5. Accept the pass if the site's Sun is 7–15° up and ≤ 30° off the approach's tail (`OutboundPlanningSettings.AcceptsLighting`).

---

## 2. The reference vehicle

### 2.1 Architecture options (2 crew unless stated; same stage models and margins throughout)

| Option | Δv split | TLI mass | LEO mass | Lift-off (methalox) | Teaches | Verdict |
|---|---|---|---|---|---|---|
| **A. Lunar orbit, one lander.** D does MCC + LOI + descent and stays on the Moon. R (with the capsule) does ascent + TEI. Both methalox | D 2.97, R 2.93 km/s | **67.8 t** | **215 t** | **≈ 6,400 t** | LOI, phasing, site choice, ascent to orbit, TEI | **Recommended** |
| A-h. As A, with R on hypergolics (Isp 320 s) | same | ≈ 78 t | ≈ 242 t | ≈ 7,200 t | as A | Rejected: +15 % mass for storability the sim does not model |
| B. Direct descent from the approach hyperbola, direct return from the surface | D ≈ 2.78, R ≈ 2.70 km/s | ≈ 57 t | ≈ 187 t | ≈ 5,500 t | Little orbital mechanics. Site and return time are fixed by geometry | Allowed as a player variation, not the reference |
| C. As A with a 3-crew 3.7 m capsule (5.2 t) | as A | ≈ 81 t | ≈ 249 t | ≈ 7,400 t | as A | Rejected on mass |
| (Out of scope) Lunar-orbit rendezvous, 2 crew | — | ≈ 35–45 t **(U)** | — | ≈ 3,500–4,500 t | — | Needs docking (§12) |

The ≈ rows are scaled from the A sizing. A "crasher" braking stage (jettisoned a few km above the surface) saves about
5–8 % of TLI mass but adds staging during powered descent. Not for the slice.

**Levers if 6,400 t is too large (GM, §8 Q2):**

| Lever | Lift-off effect |
|---|---|
| Option B | −14 % |
| Hydrolox S2 + S3 (Isp ~450 s). Boil-off is moot: the stages live < 6 h. Adds an LH2 tank and an H2 engine | ≈ −30 % **(U)** |
| 5 % in-space propellant reserve instead of 10 % | ≈ −8 % |
| Docking (LOR) | ≈ −35 % |

### 2.2 Stage model assumptions (Rec., with sanity anchors)

| Item | Value | Anchor |
|---|---|---|
| Methalox bulk density (O/F 3.6, 95 % fill) | 832.6 kg/m³ × 0.95 (LV-1 convention) | `VehicleContentBuilder` |
| In-space methalox tankage | 8 % of propellant (insulated, pump-fed) | Centaur / LM DPS: 6–10 % |
| Launcher tankage | 6.6 % of propellant (the existing 3.7 m tanks' ratio) | LV-1 data |
| Propellant margin | Loaded = 1.10 × needed for the listed Δv. The reserve is carried to burnout | Brief |
| Launcher margin | Carried as Δv: capacity 9.78 km/s against a need of 9.3–9.6 | §1.2 row 1 |
| Methalox for D and R | Isp 355 s. **Justification:** one propellant pair for every main engine (one resource set, one engine family). The highest Isp of the storable-in-practice options (≥ 30 s over pressure-fed hypergolics, which is −15 % stack mass). Credible for ≤ 2 weeks with passive insulation. Boil-off is unmodelled, so the sim neither rewards nor punishes it falsely at this mission length. RCS stays on MMH/NTO (small, self-pressurised, instant, the industry norm) | Methalox lander engines are in development this decade (design §2 era) |

### 2.3 In-space stack (masses at TLI; frame-independent)

| Element | Parts | Dry / fixed (kg) | Propellant loaded / needed (kg) | Wet (kg) |
|---|---|---|---|---|
| **C** Capsule + heat shield | `capsule_2m5`, `heatshield_2m5` | 3,330 (dry 3,250 incl. crew allowance 200; RCS 60; consumables 15) + heat shield 570 (ablator 170) | — | **3,900** at EI |
| **R** Return stage (service) | `service_3m7`, `engine_lander`, 2× `solar_wing`, `antenna_hga`, 4× `rcs_quad` | 3,409 (body 2,368 incl. 978 tankage and 40 battery; engine 280; wings 80; HGA 25; quads 80; RCS prop 400; consumables 176) | 12,228 / 11,117 | **15,638** |
| **D** Descent stage | `lander_descent_3m7`, `engine_lander`, 4× `leg_lander` | 5,442 (body 4,722 incl. 3,422 tankage; engine 280; legs 440) | 42,772 / 38,883 | **48,213** |
| **Stack through TLI** | (+ `decoupler_3m7` stays on S3) | | | **67,751** |

**Phase-by-phase (Tsiolkovsky, Isp 355 s, F = 150 kN; lunar g = 1.62 m/s²):**

| Burn | m₀ → m₁ (t) | Propellant (t) | T/W (Earth g / lunar g) | Burn time (s) |
|---|---|---|---|---|
| D: outbound MCC | 67.75 → 67.17 | 0.58 | 0.23 / 1.37 | 13 |
| D: LOI | 67.17 → 51.28 | 15.89 | 0.23 / 1.38 | 369 |
| D: deorbit | 51.28 → 50.98 | 0.29 | 0.30 / 1.81 | 7 |
| D: PDI → touchdown | 50.98 → 29.88 | 21.10 | 0.30 / 1.82 at ignition | 490 |
| D: terminal / hover | 29.88 → 28.87 | 1.01 | 0.51 / 3.10 | 23 |
| *Landed:* 28.87 t with 3.89 t of D reserve (≈ 500 m/s, about 3.5 min of hover). **Hover throttle: 31 %** (27 % with the reserve spent) → **minimum throttle ≤ 20 % (Rec.)** | | | | |
| R: ascent + circularise | 19.54 → 11.32 | 8.22 | 0.78 / 4.74 | 191 |
| R: TEI | 11.32 → 8.49 | 2.83 | 1.35 (throttle ≥ 50 % optional) | 66 |
| R: return MCC | 8.49 → 8.42 | 0.07 | — | 2 |
| *R jettisoned before EI* with 1.11 t reserve (≈ 490 m/s). Capsule enters at 3.90 t | | | | |

### 2.4 Launcher "LV-9" (3 stages, all methalox; requires the 9.0 m standard, §8 Q1)

**Recommendation: a single-stick 9 m core rather than strap-ons.** Fact-checked alternatives:
- **Clusters of the existing 3.7 m first stage** (7 cores, 63 × `engine_booster`) top out at ≈ 8.4 km/s with this
  payload.
- **5.2 m tri-core with 2.6 MN engines** needs about 5,000–5,900 t with 90–100 m cores (5.2 m diameter, length/diameter
  ≈ 18–30). Not a credible structure.
- **For the loads model (ADR-0018)** a single stick is one axial/bending load path. Strap-ons add radial shear and
  moment through one modelled connection per booster, which is a harder first validation. Radial attach is still
  exercised by legs, wings, the HGA and RCS quads.

| Stage | Parts | Propellant (t) | Dry (t) | Engines | Ignition T/W | Burn (s) | Notes |
|---|---|---|---|---|---|---|---|
| **S1** | 11 × `tank_9m_l8`, `mount_9m_34`, 34 × `engine_heavy` | 4,429 | 362 | 34 × 2.6 MN vac (82.6 MN at sea level) | **1.32** at sea level | 172 | Throttle to 87 % in the last ~20 s to stay ≤ 4.0 g (4.6 g at full thrust). Staging at ≈ 2.7–2.9 km/s, 80–100 km |
| interstage | `interstage_9m` | — | 8 | — | — | — | Hot staging (S2 lights first). Vented |
| **S2** | 3 × `tank_9m_l8`, `mount_9m_7`, 7 × `engine_heavy` | 1,208 | 99 | 7 × 2.6 MN | **1.17** | 228 | Throttle to 82 % at the end so ≤ 4.0 g (4.9 g at full) |
| adapter | `adapter_9m_3m7` | — | 5 | — | — | — | Conical interstage. Encloses `engine_vacuum` |
| shroud | `fairing_lander_5m2` | — | 6 | — | — | — | Jettisoned during S2 above ~110 km (q < 0.5 kPa) |
| **S3** (orbit + TLI) | `tank_3m7_l16`, `tank_3m7_l6_upper`, `engine_vacuum`, `adapter_payload_3m7`, `decoupler_3m7` | 187 | 14.85 | 1 × 930 kN, 363 s | **0.35** (insertion), **0.44** (TLI) | 209 + 507 | 3 ignitions: insertion, TLI, disposal. Exactly the existing upper stage plus one tank |
| payload | stack §2.3 | | | | | | 67.75 t |

| Check | Value | Limit / status |
|---|---|---|
| Lift-off mass | **6,387 t** (height ≈ 169 m) | — |
| Mass in LEO (200 km, 28.5°) | **215.0 t** = S3 14.85 + TLI propellant 132.4 + stack 67.75 | — |
| Ideal Δv to LEO | 4,060 (S1) + 4,910 (S2) + 815 (S3) = 9,780 m/s | Need 9.3–9.6. Margin 0.2–0.5 km/s, about 12–30 t of S3 propellant. **Fly in the mission runner (§7). If below 0.25 km/s, add a 12th S1 tank (+0.17 km/s)** |
| Lift-off T/W | 1.32 | ≥ 1.25 ✓ |
| Max-Q | ≈ 27–31 kPa at ~10 km, Mach 1.2–1.35 (author's 1-D gravity turn, C_D 0.55 on 63.6 m²) **(U ±20 %)** | Typical ≤ 35 kPa ✓ |
| Peak g | 4.0 by throttling (S1, S2); S3 ≤ 1.0 at the end of TLI | ≤ 4–5 ✓ |
| Restarts | `engine_heavy` 1 ignition per flight (2 rated). `engine_vacuum` 3 ignitions (has 3 restarts). `engine_lander` ≤ 5 per stage (10 rated) | ✓ |

---

## 3. Catalogue (27 parts: 9 exist, 18 new; two are deferrable)

Diameters: stack diameter at the node (standards 1.25 / 2.5 / 3.7 / 5.2, **+9.0 proposed**). Length: along the stack
axis. "Ign." = rated ignitions (restarts = ign. − 1). Structural classes are in §3.2. Status: **E** exists, **N** new
art needed, **D** data-only.

### 3.1 Parts

| # | id | Cat. | Ø / length (m) | Dry (kg) | Resources | Modules and key numbers | Nodes | SC | St. |
|---|---|---|---|---|---|---|---|---|---|
| 1 | `tank_3m7_l16` | tank | 3.7 / 16 | 9,000 | methalox 136 t | Tank | stack ×2 | B | E |
| 2 | `tank_3m7_l8` | tank | 3.7 / 8 | 4,800 | methalox 68 t | Tank | stack ×2 | B | E |
| 3 | `tank_3m7_l6_upper` | tank | 3.7 / 6 | 4,000 | methalox 51 t | Tank | stack ×2, engine ×1 | B | E |
| 4 | `mount_3m7_9` | structure | 3.7 / 2 | 2,500 | — | Launch clamp | stack, engine ×9 | B | E |
| 5 | `engine_booster` | engine | 1.25 node / 2.8 | 470 | — | 850 kN vac; Isp 327/300 s; throttle 0.4–1; gimbal 5°; ign. 4 | stack top | B | E |
| 6 | `engine_vacuum` | engine | 1.25 node / 4.2 | 550 | — | 930 kN; Isp 363 s; throttle 0.4–1; gimbal 4°; ign. 4 | stack top | B | E |
| 7 | `interstage_3m7` | decoupler | 3.7 / 5 | 1,500 | — | Decoupler 60 kN·s | stack ×2 | B | E |
| 8 | `fairing_3m7` | structure | 3.7 / 9 | 1,900 | — | Jettison 3 kN·s | stack ×2 | C | E |
| 9 | `adapter_payload_3m7` | command | 3.7 / 1.2 | 1,000 | **add:** MMH/NTO 150 kg | Uncrewed command (S3 guidance). **Add:** RCS/ullage 4 × 220 N, because S3 needs settling for its restarts | stack ×2 | B | E (+D) |
| 10 | `tank_9m_l8` | tank | **9.0** / 8 | 26,500 | methalox 402.6 t (LOX 315.1, CH4 87.5) | Tank | stack ×2 | A | N |
| 11 | `mount_9m_34` | structure | 9.0 / 4.5 | 14,000 | — | Launch clamp (8 hold-downs). Aft heat shield. Engine pattern 4 + 12 + 18 (our own, not 3 + 10 + 20) | stack, engine ×34 | A | N |
| 12 | `mount_9m_7` | structure | 9.0 / 3.5 | 8,000 | — | Engine pattern 1 + 6 | stack, engine ×7 | A | N |
| 13 | `engine_heavy` | engine | 1.3 exit / 3.1 | 1,700 | — | **2.60 MN vac (2.43 MN at sea level); Isp 350/327 s; O/F 3.6; throttle 0.40–1; gimbal 6°; ign. 2; spool 3.0 s** (high-chamber-pressure staged-combustion class) | stack top | A | N |
| 14 | `interstage_9m` | decoupler | 9.0 / 7 | 8,000 | — | Decoupler; ejection 1.0e6 N·s (≈ 0.6 m/s on S2); vented for hot staging | stack ×2 | A | N |
| 15 | `adapter_9m_3m7` | decoupler | 9.0 → 3.7 / 7 | 5,000 | — | Decoupler (stays with S2); ejection 1.5e5 N·s | stack ×2 | A/B | N |
| 16 | `fairing_lander_5m2` | structure | 3.7 base, 5.2 barrel / 9.5 | 6,000 | — | Jettisoned in one piece (petals): 2e4 N·s. Open top ring 3.7 m closes around `service_3m7`. Encloses the lander, folded legs and the decoupler | stack bottom (shares the adapter's top node with the decoupler, as `fairing_3m7` does on LV-1) | C | N |
| 17 | `decoupler_3m7` | decoupler | 3.7 / 1.0 | 300 | — | Ring that encloses the landing-engine bell; ejection 3e4 N·s (0.45 m/s on 67.8 t); stays with S3 | stack ×2 | C | N |
| 18 | `lander_descent_3m7` | tank / lander | 3.7 nodes; octagon **4.2 across flats (4.55 corners) / 4.9** | 4,722 | methalox **42.8 t** (LOX 33.5, CH4 9.3) in 4 tanks, 54 m³ | Tank. Separation plane at the top (D stays). Engine well 1.0 m deep. Landing-radar flag | stack top/bottom, engine ×1, radial ×4 (legs, at the corners) | C | N |
| 19 | `engine_lander` | engine | 1.1 exit / 1.9 | 280 | — | **150 kN vac; Isp 355/240 s; throttle 0.20–1.00; gimbal 6°; ign. 10; spool 1.0 s.** Used on D and on R | stack top | C | N |
| 20 | `leg_lander` | gear | stowed 4.5 long; pad Ø 0.9 | 110 | — | Deployable (10 s). Deployed pad radius **5.5 m** from the axis (footprint Ø 11 m). **Stroke 0.70 m; k 100 kN/m; c 37.5 kN·s/m (ζ 0.7 for the 28.9 t landed mass); crush/limit 150 kN per leg.** Friction μ 0.6 on regolith **(U)** | radial | E | N |
| 21 | `service_3m7` | service | 3.7 bottom, 2.5 top / 3.4 | 2,368 | methalox **12.23 t**; MMH/NTO 400 kg; O₂ 22, water 72, food 44, LiOH 38 kg; battery 6 kWh | Tank, RCS host (feeds the quads), power distribution, consumables store, omni antenna 0 dBi | stack ×2, engine ×1 (recessed into D's well), radial ×8 (2 wings, HGA, 4 RCS, 1 spare) | C | N |
| 22 | `capsule_2m5` | command | 2.5 base / 2.4 | 3,250 (incl. crew allowance 2 × 100) | MMH/NTO 60 kg; O₂ 5, water 10 kg; battery 4.5 kWh | Command (crew 2, cockpit). Integrated RCS 12 × 220 N, Isp 285 s. **Trim L/D 0.30** (offset CG, ~20° angle of attack). C_D 1.30 hypersonic, 1.0 subsonic. Parachutes: **2 drogues D₀ 4.0 m (C_D 0.55)**, deploy limits q ≤ 10 kPa, Mach ≤ 0.9, h ≤ 10 km. **3 mains D₀ 21.3 m (C_D 0.78 as a cluster)**, deploy q ≤ 4 kPa, h ≥ 2 km, 3 s fill. Flotation | stack bottom (2.5), top (2.5, reserved for an escape tower) | D | N |
| 23 | `heatshield_2m5` | heat shield | 2.5 / 0.3 | 400 | **ablator 170 kg** | Heat shield: nose radius **3.0 m**, Q* 30 MJ/kg **(U 20–60)**, surface limit 3,300 K, bondline limit 560 K. Separation plane at the bottom (stays with the capsule) | stack ×2 | D | N |
| 24 | `solar_wing` | power | 1.0 × 6.0 deployed | 40 | — | **6.0 m², 2.08 kW at 1 AU normal incidence** (30 % cells × 0.85 packing × 1,361 W/m²); 1-axis tracking; retractable (30 s); **deployed load limit 0.5 g** (stow before ascent and TEI) | radial | E | N |
| 25 | `antenna_hga` | comms | Ø 0.9 dish | 25 | — | S-band 2.2 GHz; **gain 23.7 dBi** (η 0.55); 20 W transmit; 2-axis pointing; deployed limit 1 g | radial | E | N |
| 26 | `rcs_quad` | RCS | 0.4 block | 20 | (host's MMH/NTO) | 4 × 220 N, Isp 285 s vac | radial | E | N |
| 27 | `battery_pack` | power | 0.6 × 0.4 × 0.3 | 35 | 5 kWh | Battery | radial | E | N (deferrable → D: battery modules in the capsule and service only) |

Not counted: `payload_mass_sim` (test only). Unused by the reference but kept for player variations: #2, #4, #5, #7,
#8 (LV-1 and satellites). Launch tower: the scene, not a part. It must serve a capsule at ≈ 165 m (the LV-1 pad is too
short). **Deferrable to reach 25:** #27, and #12 if S2 reuses #11's inner ring of 7 nodes.

**Integration notes.**
- Root and tree: capsule → heat shield → service → lander → decoupler → `adapter_payload_3m7` → S3 → adapter → S2 →
  interstage → S1. The fairing is a second child of `adapter_payload_3m7`'s top node. No loops.
- `adapter_payload_3m7` currently declares `Stack(1.2, 3.7, 2.5)`: the top node is 3.7 m and the bottom node is 2.5 m,
  yet it sits on a 3.7 m tank. **Check the node sizes** (Note).
- The landing engine on R fires through the well in D's top. Separate first (decoupler), then ignite: a "fire in the
  hole" start is not needed in the sim.

### 3.2 Structural classes (proposal for `IStructuralModel` data; ultimate limits at a connection, ×1.4 over the computed peak) **(U)**

| SC | Parts | Axial compression / tension | Bending | Shear | Sizing case |
|---|---|---|---|---|---|
| A | 9 m launcher | 90 MN / 30 MN | 60 MN·m | 5 MN | S1/S2 joint at 4 g: 1,600 t × 4 g = 63 MN. Max-Q ~28 kPa × 63.6 m² × C_Nα 2.5 × α 4° at a ~70 m arm ≈ 22 MN·m |
| B | 3.7 m launch path, S3 | 16 MN / 6 MN | 6 MN·m | 1 MN | 286 t above the adapter × 4 g = 11 MN |
| C | Lander stack, shroud, decoupler | 3.5 MN / 1.5 MN | 1.5 MN·m | 0.4 MN | 68 t × 4 g × 1.3 |
| D | Capsule and heat shield | 1.0 MN / 0.3 MN | 0.4 MN·m | 0.15 MN | Launch 4 g, main-chute opening ≈ 4 g, splashdown ≈ 10–15 g |
| E | Radial light parts | per part: g-limits as above; quads and legs 150 kN | — | — | Deployed appendages, touchdown |

Existing parts already carry M2's limits. Where M2 set them, those values win; reconcile the rest in M3.

---

## 4. Numbers the later milestones need

### 4.1 Entry (M5). Frame: Earth-centred, atmosphere-relative; US76 densities; 3-DOF planar; constant L/D 0.3

| Quantity | Value | Formula / source |
|---|---|---|
| Entry interface | h = 121.9 km (400 kft); v_inertial = **10.98 km/s** (vis-viva, a ≈ 195,000 km); atmosphere-relative 10.6–11.0 km/s (eastward vs. westward entry). The sim used 11.0 (conservative) | Apollo EI convention |
| Ballistic coefficient β = m/(C_D A) | **611 kg/m²** (3,900 kg, C_D 1.30, A 4.909 m²) | Apollo ≈ 300–400 (3.9 m). A smaller capsule is denser |
| Nose radius R_n | **3.0 m** (1.2 D, Apollo's ratio 4.69/3.91) | — |
| Corridor (γ at EI) | **−5.2° (overshoot: full lift-down still captures) to −7.4° (undershoot: 10.5 g with full lift-up). Target −6.5°** | Author's integration. Apollo's corridor was ≈ −5.3 to −7.4 (Graves & Harpold, NASA TN D-6725) **(U ±0.2°)** |
| Peak deceleration | **7.2 g** (bank 55°) – 7.7 g (bank 60°) at −6.5°. Ballistic (L/D 0) 13.9 g | Allen & Eggers (NACA TR-1381) flat-Earth bound n = v² sin\|γ\| / (2eHg₀) = 36 g. Curvature lowers it |
| Holding full lift-up at −6.5° | **Skips out.** Guidance must roll the lift vector: lift-up to capture, then bank 55–70° | Teaching point: the corridor read-out |
| Peak convective heat flux (stagnation, cold wall) | **2.7 MW/m² (270 W/cm²)** at −6.5°; 3.2 MW/m² at −7.4° | **Sutton–Graves:** q = k √(ρ/R_n) v³, k = 1.7415e-4 kg^½/m (NASA TR R-376) |
| Stagnation heat load | **24–31 kJ/cm²** (2.4–3.1e8 J/m²). A deeper bank gives a shorter entry and a smaller load | Integral of q |
| Radiative heating | Not modelled (design §8). At 11 km/s and R_n 3 m it adds ≈ 5–15 % **(U)**; the Tauber–Sutton correlation can be added later | Tauber & Sutton 1991 |
| Surface temperature | Radiative equilibrium T = (q/εσ)^¼ = **2,740 K** at 2.7 MW/m², ε 0.85 | Stefan–Boltzmann |
| Ablation | ṁ = q_cw·A/Q*. Mean load ≈ 0.5 × stagnation, over 5.1 m² → ≈ 7.1e8 J → **≈ 24 kg ablated** with Q* = 30 MJ/kg. Loaded 170 kg (≈ 6 cm at 520 kg/m³). The shield is sized by insulation (bondline), not by recession | Low-density phenolic-epoxy class; Apollo had 1.7–6.9 cm **(U)** |

### 4.2 Parachutes and splashdown (sea-level ρ 1.225 kg/m³; drag equation v = √(2mg / (ρ C_D S)))

| Phase | Numbers |
|---|---|
| Landing mass | ≈ 3,750 kg (EI 3,900, less ablated material, RCS propellant and drogues) |
| Drogues (2 × D₀ 4.0 m, S 25.1 m² total) | Deploy at ≈ 7 km when the capsule is at subsonic terminal speed (162 m/s, Mach 0.51, **q 7.5 kPa**). Under drogues: 96 m/s at 7 km, 78 m/s at 3 km |
| Mains (3 × D₀ 21.3 m, S 1,065 m² total, C_D 0.78) | Deploy at 3 km, q 2.7 kPa. **Splashdown 8.5 m/s** at sea level. One main failed: **10.4 m/s** (still survivable) |
| Splashdown | Water contact (surface kind "ocean" in `ITerrainModel`). Impact ≈ 10–15 g peak, short duration. Capsule SC-D. Floats with the apex up |

### 4.3 Landing legs (Moon; lunar g 1.62 m/s²; landed mass 28.87 t)

| Quantity | Value |
|---|---|
| Touchdown limits (spec) | ≤ 3.0 m/s vertical, ≤ 1.0 m/s horizontal, slope ≤ 12° |
| Energy to absorb | ½m(3²) = 130 kJ vertical (+ 14 kJ horizontal) + mg·stroke = 28 kJ → **≈ 172 kJ** |
| Spring-damper response, 4 legs | ω = √(4k/m) = 3.72 rad/s. Peak compression ≈ (v₀/ω)·e^(−ζφ/√(1−ζ²)) ≈ 0.37 m + 0.12 m static ≈ **0.49 m < 0.70 m stroke**. Peak damper force 113 kN per leg ≈ 1.6 Earth-g on the vehicle |
| Two-leg first contact (on a slope) | The force per leg stays ≈ 115–130 kN, because the damper force c·v does not depend on how many legs touch. Compression grows to ≈ 0.7–0.8 m (ω = √(2k/m) = 2.6 rad/s), so a 3 m/s touchdown on two legs can bottom out. Spec: ≤ 2.5 m/s on slopes. Verify in the M4 contact tests **(U)** |
| Centre of mass height | ≈ 7.7 m (D 4.45, R 8.6, C 11.6 m above the ground) |
| Tip-over | Pad radius 5.5 m: static tip angle 35.7°. On a 12° slope, 23.7° remain. Energy barrier g·L(1 − cos 23.7°) → **critical lateral speed 1.6 m/s > 1.0 spec ✓**. Engine-bell clearance ≈ 0.5 m after full stroke |

### 4.4 Power (frame: heliocentric distance ≈ 1 AU; eclipses by the Earth and the Moon modelled)

| Item | Value |
|---|---|
| Demand | Cruise 1.6 kW (capsule + service), surface 1.8 kW, peak 2.6 kW during burns |
| Generation | 2 × `solar_wing` = 4.2 kW at normal incidence; ≥ 2.1 kW within 60° off-Sun |
| Eclipses | LEO 200 km: 37 min of 88.4 min (shadow half-angle asin(R/r) = 75.8°). LLO 100 km: **46 min of 118 min** (71.0°). Battery energy 1.6 kW × 0.77 h = **1.23 kWh** of 6 kWh (≈ 20 % depth of discharge) |
| Wings stowed (ascent, TEI) | ≈ 30 min on the battery: 0.8 kWh |
| Capsule alone | From separation (EI − 20 min) to 4 h after splashdown: 1.6 kW × 0.3 h + 0.6 kW × 4.2 h ≈ **3.0 kWh** of 4.5 kWh |
| Lunar night | Avoided by design: land in the morning (Sun 7–15°). Sunset 13.9 d after touchdown; a ≤ 3 d stay ends with the Sun at ≈ 45°. No lunar eclipse in the waxing window |

### 4.5 Consumables (NASA BVAD 2018, NASA/TP-2015-218570/REV1, nominal values rounded **(U ±15 %)**)

| Item | per crew-day | 2 crew × 12 d (24 crew-days) |
|---|---|---|
| O₂ (+10 % leakage) | 0.84 kg | 22 kg |
| Water (drink 2.0 + food preparation 0.8 + hygiene 0.2) | 3.0 kg | 72 kg |
| Food incl. packaging | 1.8 kg | 44 kg |
| CO₂ removal (LiOH; 1.04 kg CO₂ per crew-day) | 1.6 kg incl. canister | 38 kg |
| Capsule reserve (1 d) | — | O₂ 5, water 10 kg |

Mission: nominal 9.2 d (LEO 0.1 + outbound 3.3 + LLO 0.5 + surface 2.0 + LLO 0.3 + return 3.0); design 12 d. The
service module carries the bulk (it lands and returns with the crew). The capsule carries entry and recovery reserves.

### 4.6 Communications (frame: Earth–Moon line; fixed ground sites)

| Item | Value |
|---|---|
| Range | 356,000–407,000 km (mean 384,748) |
| One-way light time | **1.28 s** mean (1.19–1.36 s); surface to surface ≈ 1.26 s |
| Free-space path loss 20 log₁₀(4πd/λ) | **211.0 dB** at S-band 2.2 GHz; 222.6 dB at X-band 8.4 GHz |
| Link | P_r = P_t + G_t + G_r − FSPL. HGA: 13 dBW + 23.7 + 53.0 (26 m ground dish) − 211 = **−121 dBW**. With noise −148.6 dBW at 100 K and 1 MHz, that is 27 dB, enough for a high-rate link. Omni (0 dBi): −145 dBW, voice and telemetry only |
| Loss of signal | Behind the Moon (LOI, the far-side half of every LLO orbit). During entry blackout (plasma, ≈ 3–4 min around peak heating) |

---

## 5. Sanity anchors (real hardware; ours are original designs)

| Ours | Anchor |
|---|---|
| Capsule 3.9 t, 2.5 m, 2 crew, L/D 0.3 | Gemini reentry module ≈ 2 t at 2.3 m (LEO); Apollo CM 5.6 t at 3.9 m, L/D ≈ 0.3 |
| Return stage 15.6 t wet, Δv 2.93 km/s | Apollo LM ascent stage 4.7 t (to LLO only); Apollo SM 24.5 t |
| Descent stage 48.2 t, 150 kN, throttle 20–100 % | Apollo LM descent 10.1 t at 45 kN, 10–60 % + 100 %; methalox HLS-class landers |
| LV-9: 6.4 kt, 82.6 MN | Saturn V 2.97 kt / 34 MN; Nova studies ≈ 4–5 kt; Super Heavy + Ship ≈ 5 kt / ~74 MN |
| `engine_heavy` 2.6 MN, Isp 350/327 s | Full-flow methalox engines of this decade, ~2.3–2.6 MN, Isp ~327 s at sea level |

---

## 6. Honest-simulation notes (fact → what the player should learn)

- **Patched conics on a free return.** In-game the free return is exact for the model. Against reality (n-body),
  periselene and return perigee shift by tens to hundreds of km, because Earth's tide inside the lunar SOI is
  ignored. The map shows a kink at the SOI crossing (66,240 km) in the Earth frame. State it in the glossary. When
  n-body arrives (ADR-0013), saved coasting trajectories will need a correction: budget 30 m/s.
- **Low lunar orbits are perfect** in patched conics. Real 100 km orbits drift under mascons over weeks. That does not
  matter for a 3-day stay; state it.
- **Fixed mean elements.** The Moon's position drifts from real 2031 by up to ~3°. In-game dates are self-consistent,
  but they are not the real 2031 windows.
- **Ballistic entry is deadly** (14 g). A trimmed capsule must roll its lift vector. The game must not let a capsule
  fly a lunar return at 6 g without lift.

---

## 7. What the simulation must do that it cannot yet (for the producer, by milestone)

| M | Capability | Why / acceptance against analytic values |
|---|---|---|
| M3 | Several children on one node (fairing + decoupler). Radial nodes. Deployable modules with stowed/deployed load limits (legs, wings, HGA) | §3 tree; wing limit 0.5 g |
| M3 | Resources: lox, ch4, mmh, nto, ablator, o2, water, food, lioh, electric charge. Partial fill. Per-stage Δv read-out for multi-engine, throttled, shared-tank stages | Read-outs match §2.3 within 1 % |
| M3 | Rated ignitions per engine. Ullage/settling for restarts (RCS on `adapter_payload_3m7`) | S3 restart needs settled propellant |
| M3 | **9.0 m standard** in `standards.py` / the validator (GM); 9 m tower | §8 Q1 |
| M4 | Manoeuvre nodes with patched-conic prediction across SOI, encounter/closest approach, periselene, free-return check. Finite-burn execution by the flight computer | TLI 3.13–3.15 km/s ideal; LOI 0.83–0.88; transfer 3–4 d (§1.2) |
| M4 | SOI handoff Earth ↔ Moon on rails. Warp drops at SOI and nodes | v∞ ≈ 0.85–1.0 km/s at the Moon |
| M4 | Moon terrain (`ITerrainModel` heights, slope, near-side sites). Leg contact (spring/damper per leg, friction, tip-over). Rest pinned on the rotating Moon | §4.3 values |
| M4 | Landing guidance: gravity turn from PDI, then a vertical terminal phase and hover/site redesignation. Read-outs relative to the rotating surface. Throttle 20–100 % | PDI → touchdown 1.83–1.93 km/s at T/W 2.0–1.5 lunar g |
| M4 | RCS translation and attitude from host tanks. Stack control through D's gimbal | — |
| M5 | Lunar ascent guidance to 15 × 100 km. TEI planning targeted to γ_EI. **Entry-corridor ghost** | Corridor −5.2° … −7.4° |
| M5 | Capsule aerodynamics with trim L/D and bank control. Entry guidance (constant bank or predictor-corrector) | 7.2 g, 2.7 MW/m² at −6.5° / bank 55° |
| M5 | Sutton–Graves heating, per-part temperature, ablation via Q*, blackout | §4.1 |
| M5 | Drogue and main parachutes (deploy limits, fill time, failure on exceeding q). Ocean contact, flotation | 8.5 m/s at splashdown; 10.4 m/s with one main out |
| M6 | Life support (§4.5). Power (wing tracking, Earth/Moon eclipses, battery). Comms LOS with lunar occultation, 1.28 s delay, link margin. Quicksave across a 9-day mission | §4.4–4.6 |
| M6 | Mission runner: fly LV-9 to LEO and measure the Δv expended. Fly the whole mission headless | Launcher margin ≥ 0.25 km/s, or add a tank |

---

## 8. Open questions (GM) and risks

1. **Q1: add a 9.0 m standard diameter?** Without it, no credible-proportioned launcher exists for this mission (§2.4).
2. **Q2: accept a 6.4 kt, ≈ 169 m, 42-engine launcher** (34 + 7 + 1) for the slice? Or take a lever from §2.1:
   Option B, hydrolox upper stages, 5 % reserves, or docking.
3. **Risk:** launcher Δv margin is thin (0.2–0.5 km/s) until the mission runner measures losses for a T/W 1.3 heavy.
4. **Risk:** performance with 34 heavy plumes, and a 169 m vehicle against floating-origin and camera framing.
5. **Risk:** a tall landed stack (centre of mass 7.7 m) makes tip-over sensitive to the terrain model's slope and
   friction values **(U)**.
6. **Risk:** entry numbers depend on C_D, trim L/D and Q* **(U)**. Tune them against §4.1 in M5, not by feel.
7. **Not modelled, by design:** launch escape (an abort tower can later use the capsule's top node), boil-off,
   radiative heating, mascons.

---

## 9. As built (Sprint 3 T5, data differences only)

| Item | Spec | Built | Why |
|---|---|---|---|
| `tank_9m_l8` propellant | 402.6 t | 402.6 t (π·4.5²·8 m³ × 0.95 × 832.6) | A 9 m section is a barrel segment of a stage-long tank; `TankGeometry`'s per-tank domes would give 302 t |
| S3 propellant (`tank_3m7_l16` + `tank_3m7_l6_upper`) | 187 t | 175.9 t | LV-1's tanks at their geometric capacity |
| `adapter_payload_3m7` on the lunar stack | in S3 (1 t) | not used | Its top node is 2.5 m; `decoupler_3m7` (3.7 m) sits on the S3 tank; the capsule's command module flies the vehicle |
| Shroud parent | adapter top node | `decoupler_3m7` bottom plane (shared plane) | No payload adapter |
| `mount_9m_7` | own part, 8 t | data-only variant: `mount_9m_34`'s art and nodes 0–3, 4, 8, 12, no hold-downs | Art batch reused the 34-engine mount |
| Fixed masses | resources | in dry mass: service 400 kg RCS + 176 kg consumables, capsule 75 kg, shield 170 kg ablator | No RCS, life-support or ablation module yet |
| Lift-off | 6,387 t, T/W 1.32, ≈ 169 m | 6,375 t, T/W 1.322, 169.5 m, 81 parts | — |
| Δv (vacuum, analysis) | S1 4,060 · S2 4,910 · S3 815 to LEO | S1 4,071 · S2 4,993 · S3 4,091 (full load) | Fairing and adapter mass as listed; no payload adapter |
| Flown to 200 km (kick 3.5°, LongRun) | S3 does insertion, 215 t in LEO | S2 completes insertion (Δv expended 9,035 m/s); S3 full, 175.9 t vs 130.8 t TLI needs with reserve (+45 t) | Lower losses than assumed (gravity 1.54 km/s) |
| Design compressions | class A–D | `SizingMargin` 1.5 × sizing load: 9 m tank 132.6 MN, stage joint 94.1 MN, S3 base 17.7 MN, spacecraft base 4.95 MN, service 1.28 MN, capsule/shield 0.86 MN, shroud 1.07 MN | S3 base sized to its flown peak (11.8 MN equiv. with steering bending; T7): peaks flown ≤ 69.5 % of failure, within the design limit |
| Ascent leg (hall estimate, T7) | 9,300–9,600 | 8,926 m/s: 7,784 − 409 + 1,550 (gravity + steering + drag, flown mean of LV-1 1,478 / LV-9 1,623); back-pressure carried by the pad stages | Flown expended: LV-1 8,902, LV-9 9,034 |

**Flown end to end (S4 T8; `LunarMissionEndToEndTests` LongRun = `mission_moon` in game, identical to the figures shown).**
Window: lift-off game start + 7.441 d (due east, plane = site north at lift-off holding the Moon at arrival; Moon δ 21.4°).

| Leg | Stage | Budget m/s | Planned | Used | Left after (t) |
|---|---|---|---|---|---|
| Ascent (kick 3.2°, S5 T2) | S1+S2 | 9,300–9,600 | — | 8,997 | S3 175.9 |
| TLI (free return; ORIENT 123 s) | S2 rest + S3 | 3,240 | 3,163.8 | 3,229.3 | S3 25.0 (dropped) |
| MCC (+1 d, plane over site) | D | 30 | 13.7 | 13.7 | D 42.5 |
| LOI | D | 929 (940) | 898.3 | 902.0 | D 27.1 |
| Deorbit (from 112 × 108 km) | D | 22 | 21.3 | 21.3 | D 26.8 |
| PDI → touchdown | D | ≤ 2,100 | — | 2,046 | D 3.84 |
| Lunar ascent + circularisation (M5) | R | 1,850 | — | — | — |
| TEI, 2.7 d (M5) | R | 950 | — | — | — |
| Return corrections (M5) | R | 30 | — | — | — |

Landed 27 m from the site, 1.00 m/s, Sun 11° 6° off the approach's tail (27° at PDI; S6 T11), 9 orbits in LLO, crossrange 0.2 km (no plane change), T+3 d 20 h 28 m.
Return stage + capsule on the Moon 19.53 t, 12.23 t propellant, 3,424 m/s: M5's 2,830 m/s needs 11.96 t with the 10 %
reserve — closes by 0.27 t (+594 m/s without the reserve). TLI 11 m/s inside its 3,240 line (planned + predicted loss + 10).
