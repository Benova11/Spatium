# Return, Entry, Splashdown and the Cockpit — UX Spec

- **Date:** 2026-11-23 · **Status:** v1 for M5 (And back) · **Build:** UI Toolkit (UXML/USS + vector painter); cockpit
  displays render the same UI components to RenderTextures
- **Serves:** design §1, §3 step 6, §5, §6.3 (cockpit), §7 (entry-corridor ghost, landing point on a rotating body),
  §8 (re-entry, parachutes). Numbers: reference spec §1.2 rows 8–11, §2.3, §4.1–4.2.
- **Inherits** HUD-§n (`2026-11-20-flight-hud-and-map.md`) and PL-§n (`2026-11-22-planning-and-landing.md`): tokens,
  formatter, alert line, recede, PROG chip/PROGRAM block, node panel, hint line. Every number: value + unit + frame +
  body, from a read model (§17). Producer defaults §19, Open — GM §20.

## 1. Principles → pillars

The return is the same tools turned around: a node, a RESULT, a ghost — plus one new gauge, the entry corridor,
drawn before it is named (Legible). Every failure names its physics: skip-out, burn-through, torn canopy (Honest).
Entry is the most dangerous ten minutes, so the HUD says least and the cockpit window says most (Awe). Bank and
chutes on keys, nothing modal, the program yields (Pilot's hands). No score at the end (Serious).

## 2. The M5 flow

Landed: decide when to leave (§5) → lift-off and ascent to 15 × 100 km (§6) → TEI planned to the corridor and an
ocean (§7) → coast, MCC → entry prep at EI − 30 min (§8) → entry (§9) → chutes, splashdown (§10) → mission
summary → hall (§10.4). The cockpit (§11) is available throughout.

## 3. Staging prompt and lock-out (fixes the double-`Space` trap; applies everywhere)

**Problem:** at TLI, S2 has ~100 m/s; EXEC burns it 4 s, shows `STAGE - press SPACE`, and the pilot must press twice
(drop S2, light S3). A fast second press drops the stage that just lit. The same trap waits at lunar lift-off and in
any mid-burn staging.

**Rule 1 — the prompt states what the next press does.** The stage stack's last line (HUD-§2.1) becomes a verb line:

| Next action (Core: `staging.next`) | Prompt |
|---|---|
| Separate a spent stage, throttle 0 | `SPACE  separate S2 HEAVY` |
| Ignite (nothing to drop) | `SPACE  ignite S3 VACUUM` |
| **Pair** (§3 rule 2) | `SPACE  stage: drop S2 HEAVY, ignite S3 VACUUM` |
| Lunar lift-off pair | `SPACE  lift-off: leave S9 DESCENT, ignite S11 RETURN` |
| Jettison before entry | `SPACE  jettison S11 RETURN - capsule continues alone` |
| Drogue/main by staging | never — chutes are on `O` (§10) |
| Locked | `SPACE  locked 1.2 s - S3 VACUUM spooling` (`t.tertiary`, countdown) |
| Staging lock on (`Alt+L`) | `SPACE  staging locked (Alt+L)` |

**Rule 2 — with thrust commanded, one press keeps you thrusting.** If throttle command > 0 (or EXEC/ASCENT is in a
burn phase) and the next activation separates a stage whose engines are spent or out of propellant, and the
following activation ignites the stage now at the bottom, Core executes the two as one **staging pair**
(separate → settle if needed → ignite; order and timing are Core's). With throttle at 0, one press does one thing.
Lunar lift-off is a pair by the same rule (§6.2).

**Rule 3 — lock-out after any ignition or separation:** further `Space` presses are ignored for
`staging.lockout_s` = max(1.0 s, spool time of the engines just lit + 0.5 s) (`engine_heavy` 3.5 s,
`engine_lander` 1.5 s). The prompt shows the countdown; an ignored press flashes it and plays the refusal tick
(no alert-line text — it is not news).

**Rule 4 — dropping a firing stage with propellant asks twice.** If the press would separate an engine that is
firing and holds > 1 % propellant: the first press changes the prompt to `SPACE again to drop S3 VACUUM - firing,
3 040 m/s in it` (`caution` diamond) for 2 s; a second press within 2 s (after the lock-out) acts; else it reverts.
Hot staging inside a pair (rule 2) is exempt.

**EXEC across stages (PL-§4.3):** the node panel names the pair before the burn: `staging at +4 s: S2 HEAVY 98 m/s,
then S3 VACUUM — one SPACE press` (Advisory row, replaces the accent fine-print row). In phase STAGE, EXEC holds
attitude and shows `Press SPACE - drop S2, ignite S3; EXEC continues`. EXEC still never stages by itself (PL-§14.7).

## 4. EXEC orientation time ("engage by")

ORIENT on the 373 t stack takes ~18 min, so EXEC must start ~25 min before ignition. Core supplies
`burn.orient_time_s` (from current attitude, max turn rate and settle margin) and
`burn.engage_by_s` = ignition − orient − settle − 60 s.

| Where | When | Shows |
|---|---|---|
| Node panel, under `ign in` | always (node selected) | `engage EXEC by T+ 00:15:20 (in 6m 10s) - turning takes 18m at 0.17 deg/s` |
| Burn block (far) | > 10 min to engage-by | quiet line as PL-§4.2 |
| Burn block | ≤ 10 min to engage-by, EXEC not engaged | `ENGAGE EXEC in 4m 00s` in `t.primary`; one soft tone at 0 |
| Alert | engage-by passed, EXEC not engaged | Caution `Too late for EXEC to turn in time - 18m needed, 11m to ignition; move the node one orbit later (=)` |
| Refusal | `G` after engage-by | `EXEC unavailable - turning takes 18m, ignition in 11m; move the node later (=) or burn by hand` |
| Warp | `;` | arrives at 1× at **engage-by**, not ign − lead, when EXEC is the selected program |

## 5. On the surface

### 5.1 SURFACE block (right column, replaces the ORBIT block while landed)

The as-built ORBIT block shows dashes when landed and negative Ap/Pe in terminal descent (review N5). Landed:

```
SURFACE  Moon                          LANDED 1d 04h 12m
0.71 N  23.47 E      elev −1 938 m (datum)
SUN    12.4 deg  az 094   rising 0.51 deg/h
EARTH  58.2 deg  az 241   phase 37% (waning)
RETURN  TEI ≈ 1 004 m/s · ascent 1 890 · have 3 424 m/s  OK
LIFT-OFF  any time - plane 1.2 deg to the Moon's orbit
```

| Row | Field (§17) | Rule |
|---|---|---|
| LANDED | `surface_stay.landed_s` | time since settle |
| position | `site.lat/lon`, `.elevation_m` | deg 2 dp; elev above datum |
| SUN | `surface_stay.sun_elev_rad`, `.sun_az_rad`, `.sun_elev_rate` | caution when < 0° (`Sun set - lunar night`, M6 power) |
| EARTH | `.earth_elev_rad`, `.earth_az_rad`, `.earth_phase` | near-side: almost fixed — the honest lesson; hover: `The Moon keeps one face to Earth; Earth hangs still in its sky.` |
| RETURN | `return_estimate.{ascent_dv, tei_dv, have_dv}` | `OK` (nominal chip + word) / `SHORT 312 m/s` (warning) — the stranded check before lift-off |
| LIFT-OFF | `ascent_window` (§5.2) | one line |

### 5.2 Lunar ascent window

For the return, what matters is the **plane** the ascent puts the vehicle in: TEI is cheap from a low-inclination
lunar orbit whenever it is flown (reference §1.3: ≤ 15° to the Moon's orbit plane, TEI ≤ 1.0 km/s every 118 min);
from a high-latitude site the plane drifts with the Moon's rotation and only some lift-off times are cheap.

- Core: `ascent_window` = for lift-off now and every hour for 48 h: target plane inclination to the Moon's orbit
  plane and the TEI Δv from it (`ILaunchWindowCalculator` with site = landing site, target = Earth direction, if it
  generalises; else a new strategy — engineering's call).
- **Flat case** (|Δv spread| < 20 m/s): one line `LIFT-OFF any time - plane 1.2 deg to the Moon's orbit`.
- **Varying case:** a 48 h strip under the row, bar height = TEI Δv, best window marked with an open triangle:
  `LIFT-OFF best in 7h 20m - TEI 1 012 m/s (now 1 380)` · `[Warp to window ;]`. The window is an event for `;`.

### 5.3 Earth launch window (pad)

The Core calculator exists (`ILaunchWindowCalculator.TryFindNext`): show it where the decision is made.

| Where | Shows |
|---|---|
| Pad HUD, right column, while a target is set and the vehicle is on the pad | `WINDOW Moon  next 2031-03-26 01:15 UTC (in 3h 12m)` · `plane 28.50 deg, heading 090 - holds the Moon at arrival` · `then in 12h 24m` · `[Warp to window ;]` |
| Map, pad vehicle focused | the target plane as a dashed great circle on Earth through the site at window time (`line.strong`) |
| ASCENT program | uses the window's plane; refusal before it: none — launching off-window is allowed, with advisory `Launching 2h 10m before the window - plane change to the Moon ≈ 640 m/s` |

No target set: block absent; hint `Set the Moon as target (map, Y) to see launch windows.`

## 6. Lunar ascent

### 6.1 HUD (airless ascent)

```
+-----------------------------------------------------------------------------------+
| T+ 5d 01:02:14   [ADVISORY Lift-off - S9 DESCENT left on the surface]  ORBIT Moon |
|                                                            Ap  38.1 km  in 2m 10s  |
|                                                            Pe  —  (suborbital)     |
|                                                     PROGRAM ASCENT  ACTIVE  G off |
|                                                     RISE > [PITCH] > GUIDED > ... |
|                                                     target 15 x 100 km  Inc 1.2   |
|      SPD SRF Moon        .---------.     ALT DATUM Moon        THR [|] 100%       |
|        412.6 m/s        /    [+]    \       2.41 km            TWR 4.12 Moon      |
|      VS  +38.2 m/s     |  --( W )--  |   RDR 2.12 km          ACC 0.69 g         |
|      HS  410.8 m/s      \     x     /    CLR  1.84 km @ 41 km  dv 2 811 m/s       |
|      TTI —               '---------'     ORBIT in 5m 40s  togo 1 290 m/s          |
| STAGES  > S11 RETURN ... SPACE locked 0.8 s                       PROG [ASCENT v]  |
+-----------------------------------------------------------------------------------+
```

| Element | Field | Rule (differs from Earth ascent) |
|---|---|---|
| No atmosphere column | — | MACH/Q/AOA absent on airless bodies (as the landing column rule) |
| `CLR` terrain clearance | `ascent.min_clearance_m`, `.clearance_at_range_m` | least predicted height above terrain along the next 60 s of the guided path; `caution` < 500 m, `warning` < 150 m: `Terrain 120 m below the ascent path in 14s - pitch up` |
| `ORBIT in` / `togo` | `ascent.time_to_insertion_s`, `.dv_to_go_mps` | from guidance |
| Target line | `ascent.target` {ap, pe, inc, heading} | `target 15 x 100 km  Inc 1.2` (Moon) |
| RDR | as PL-§7.2 | primary below 3 km, then hands back to ALT DATUM |
| Ap/Pe | ORBIT block | `Pe — (suborbital)` instead of a negative number (§5.1 / N5) |

### 6.2 Lift-off sequence and ASCENT phases

| Phase | What happens | Player sees / can do |
|---|---|---|
| ARMED | `G` with ASCENT selected; checks pass | `lift-off in 0m 10s` countdown (10 s, cancel `G`); refusals: `ASCENT unavailable - S11 RETURN T/W 0.9 (Moon)`, `... solar wings deployed - stow (limit 0.5 g)` |
| LIFT-OFF | staging pair (§3 rule 2): S11 ignites, S9 separated, stays as a landed vehicle | advisory `Lift-off - S9 DESCENT left on the surface`; structure-borne thump; DOWN camera holds on the descent stage for 1 s |
| RISE | vertical to `ascent.rise_height_m` (default 150 m RDR) — clears the descent stage and slopes | — |
| PITCH | pitch-over to the target heading | heading tape tick at target |
| GUIDED | explicit guidance to insertion (Pe 15 km, Ap 100 km in the target plane) | CLR, `ORBIT in`, `togo` |
| CUT-OFF | engine cut at insertion | `Ascent complete - orbit Ap 100.2 km / Pe 15.1 km (Moon)` |
| (CIRCULARISE) | the program offers a node at Ap: `Circularise at Ap: node added, 28 m/s - G to execute` | a normal EXEC node; the player decides |

Manual lift-off: throttle `Z`, then `Space` (the prompt already reads `lift-off: leave S9 DESCENT, ignite S11
RETURN`). Take-over: as HUD-§5. **Abort to orbit from DESCENT** (PL-§7.5 hook): `G` on ASCENT during DESCENT
BRAKING/APPROACH stages a pair if commanded and flies GUIDED to 15 × 100 km; refusal if the descent stage alone cannot
make orbit and the return stage is the only option: `ASCENT from descent: S9 has 412 m/s; abort stages to S11 RETURN`.

### 6.3 Stage labels (review B2)

Stages are labelled by **role**, not engine: `S9 DESCENT`, `S11 RETURN`, `S13 CAPSULE` (role from the stage's
defining part: lander → DESCENT, service → RETURN, command → CAPSULE; launcher stages keep the engine name).
Engine, mass, Isp on hover. Restart count reads `ign 9` (not `R9`), matching the node panel.

## 7. Planning the return (TEI)

### 7.1 Node panel RESULT for a return

```
RESULT   Moon -> Earth                         PLAN
  SOI exit Moon in 14h 10m      v∞ 1 041 m/s
  Entry in 3d 02h 41m   (EI 121.9 km, Earth)
  Pe 41.2 km (Earth) - IN CORRIDOR
  γ  −6.38 deg   [ ··· |=====◆==|=== ··· ]  target −6.50
                  −5.2 SKIP     −7.4 10.5 g
  Splash  27.3 N 141.2 W  ocean   in 3d 02h 52m
  Return 3d 02h 52m from TEI
```

| Row | Field | Rule |
|---|---|---|
| Entry in | `entry_pred.ei_time_s` | time of crossing `body.entry_corridor.interface_alt_m` |
| Pe + verdict | `.return_pe_alt_m`, `.corridor_fit` | words: `IN CORRIDOR` (nominal chip) · `TOO SHALLOW - skips out` (caution) · `TOO STEEP - 10.5 g` (warning, g from Core) · `MISSES - Pe above the atmosphere` (caution) · `IMPACT - no atmosphere pass` n/a on Earth |
| γ gauge | `.gamma_ei_rad`, `body.entry_corridor` {min, max, target} | §7.2 |
| Splash | `.landing_point` {lat, lon, surface_kind}, `.landing_time_s` | for nominal ENTRY guidance; `land` in `caution`: `Splash on land (Asia) - shift TEI by an orbit (±1 orbit)` |
| Return | `.return_duration_s` | TEI → splashdown |

**Free-return wording** (TLI RESULT, replacing PL-§3.4 `Return` row): `Return Pe 50.1 km (Earth) - free return, in
entry corridor (−6.0 deg)` / `Return Pe 12 km (Earth) - returns to atmosphere, too steep (−8.9 deg)` / `... too
shallow (−4.6 deg), skips out` / `Return Pe 3 412 km (Earth) - no return`. Data exists (`ReturnsToAtmosphere`,
`InEntryCorridor`, `ReturnEntryCorridor` fit).

### 7.2 Corridor gauge (one component: node panel, entry column, cockpit MFD)

```
   SHALLOW                 CORRIDOR                  STEEP
 ···········|=========================◆======|·················
          −5.2          −6.0     ▲−6.5      −7.4
          skips out             target        > 10.5 g
```

- Horizontal scale −4.0° … −9.0° (fixed, so the eye learns it). Corridor band filled `line.strong`; outside dotted;
  target tick `▲`; the vehicle's γ as a filled diamond `accent`, with the value above it. Outside the band the diamond
  becomes `caution`/`warning` and the end word lights — shape, word and colour together.
- While dragging a node, a hollow diamond marks the γ before the drag (`was −5.91`) — 1 m/s moving γ by tenths of
  a degree is the lesson.
- Corridor limits are body + capsule data from Core (`EntryCorridor`), never UI constants.

### 7.3 Map

| Element | Spec |
|---|---|
| Entry-corridor ghost | at Earth focus, on the return patch near Pe: two `line.subtle` arcs at EI altitude bounding the corridor's Pe band; the path segment between EI and splash in `caution` ticks (HUD-§3.2) |
| EI marker | open circle on the path, label `EI −6.38 deg in 3d 02h` |
| Splash marker | circled dot on the **rotating** Earth at its position at landing time, label `Splash 27.3 N 141.2 W ocean`; `land` in `caution` |
| Reach footprint | dashed ellipse around the splash marker: the downrange/crossrange the ENTRY program can steer (`entry_pred.footprint`) |
| Ground track | `accent` 1 px from EI to splash, drawn on Earth |
| Recovery target | clicking Earth's surface (map, Earth focus) → card `27.3 N 141.2 W · ocean · [Set as recovery target  Y]`; a body-fixed target as PL-§7.4 sites. Optional: without one, ENTRY flies the nominal range |

Teaching: `[+1 orbit]` on the TEI node moves the splash marker ~30° west (Earth turns during the extra 2 h) — the
rotating-Earth lesson without a word (hint §14).

### 7.4 Return alerts

| Case | Level | Text |
|---|---|---|
| Plan outside corridor | Caution (panel) | `Entry −8.9 deg - too steep; 10.5 g at −7.4, more beyond. Correct with a mid-course burn` |
| Plan exceeds the stage | Caution | as PL-§4.4, names `S11 RETURN` |
| Not enough Δv for any TEI | Warning, sticky | `S11 RETURN has 312 m/s - TEI from this orbit needs 1 004 m/s; no return possible` + [Revert to launch] [Revert to checkpoint] |

### 7.5 Mid-course corrections

Same tools at `Caps Lock` fineness. The burn block and HUD TARGET block (target = Earth) gain the line
`ENTRY −6.38 deg  IN CORRIDOR  in 2d 04h`. Recommended MCC times are not computed (no solver, PL-§11).

## 8. Before entry: separation and attitude

### 8.1 ENTRY program, PREP phase (checklist in the PROGRAM block)

ENTRY is selected by default when the reference body has an atmosphere, the path enters it and a capsule with a heat
shield is aboard. Warp drops to 1× at **EI − 30 min** if PREP has not run (a new `;` event: `next: entry prep in …`).

```
PROGRAM  ENTRY  ACTIVE                         G off
[PREP] > ARMED > CAPTURE > GUIDED > FINAL > CHUTES
EI in 24m 10s
 [x] orient for separation   RETRO hold
 [>] jettison S11 RETURN     SPACE
 [ ] heat shield forward     auto after jettison
 [ ] chutes armed            auto (Alt+O)
```

| Step | Who | Rule |
|---|---|---|
| Orient | program | holds retrograde; separation is a normal stage action |
| Jettison | **the player presses `Space`** (EXEC rule: programs never drop a stage). Prompt per §3 | the step waits; status `Press SPACE to jettison S11 RETURN` |
| Shield forward | program | turns to the trim attitude: heat shield into the airflow, lift vector up; RCS from the capsule |
| Chutes armed | capsule (§10.1) | ticks itself |

By hand: the same checklist shows as a **passive list** in the entry column whenever EI < 30 min, ticks from state
(no program needed). The return stage, once free, is a separate vehicle (it will burn up; map shows it in
`text.tertiary`).

### 8.2 Alerts

| Case | Level | Text |
|---|---|---|
| EI < 10 min, stage attached | Warning | `S11 RETURN still attached - entry in 9m; the heat shield is covered. Jettison (SPACE)` |
| At EI, stage attached | Warning | `Entering with S11 RETURN attached - the shield cannot take the airflow` (outcome is Core's: break-up and burn) |
| Wrong attitude, q > 100 Pa | Warning | `Heat shield 74 deg off the airflow - turn retrograde (Alt+2) or engage ENTRY (G)` |
| Chutes disarmed at EI | Caution | `Parachutes disarmed - arm with Alt+O` |
| RCS propellant < 20 % (capsule) | Caution | `Capsule RCS 18% - bank control will run short` |

## 9. Entry instruments

### 9.1 Layout (16:9) — entry column replaces the landing column; atmosphere column returns

```
+-----------------------------------------------------------------------------------+
| T+ 8d 22:14:06  [CAUTION Climbing - lift up will skip out; bank to 70 deg]  ENTRY  |
|                                                         γ [··|===◆===|··] −6.41 EI |
|                                                     PROGRAM ENTRY ACTIVE   G off   |
|                                                     CAPTURE > [GUIDED] > FINAL    |
|                                                     BANK GUIDED 62 R · reversal 1 |
|      SPD SRF Earth       .---------.     ALT ASL Earth         G  [|||||||--] 6.8  |
|      9 812.4 m/s        /    lift   \       61.2 km               peak 7.1  lim 12|
|      VS  −112 m/s      |  BANK  62 R |    RNG  1 412 km         HEAT 2.31 MW/m2  |
|      MACH 31.2         |   (dial)    |    XR   8.2 km L         SHIELD 151/170 kg |
|      Q    18.4 kPa      \           /     PRED +12 km long      BOND 318 / 560 K  |
|                          '---------'                          CHUTES ARMED  D  M  |
|        HOLD [OFF][STAB][RETRO]...                              PROG [ENTRY v]     |
+-----------------------------------------------------------------------------------+
```

- The **ADI ball is replaced by the bank indicator** from CAPTURE until drogue (at trim, bank is the one control).
  Frame SRF (Earth, atmosphere-relative); MACH/Q/AOA as built (AOA shows trim ≈ 20°); systems strip `TEMP`
  (HUD-§2.7). Nothing recedes from EI to splash.

### 9.2 Instruments

| Element | Field | Unit / frame | Rule |
|---|---|---|---|
| Bank indicator | `entry.bank_rad`, `.bank_cmd_rad`, `.lift_dir` | deg, from lift-up about the velocity vector | dial seen from behind the capsule: capsule outline, **lift arrow** (`accent`), guidance's command as an open triangle on the rim; `0 = lift up`, `180 = lift down`; label `BANK 62 R` |
| G meter | `entry.g`, `.g_peak`, `capsule.crew_g_limit` | g (g0), proper acceleration | bar 0–15 g, limit tick, peak-hold needle; caution ≥ 80 % of limit, warning ≥ limit |
| HEAT | `entry.heat_flux_wpm2` | MW/m², stagnation, cold wall (Sutton–Graves) | hover: `heat load 18.2 kJ/cm2` |
| SHIELD | `entry.ablator_kg`, `.ablator_initial_kg` | kg | caution < 25 % left |
| BOND | `entry.bondline_k`, `part.bondline_limit_k` | K, behind the ablator | the one that fails: caution ≥ 80 %, warning ≥ 95 % |
| RNG | `entry.range_to_target_m` | km along the surface to target or nominal splash | — |
| XR | `entry.crossrange_m` | km, L/R of the ground track | — |
| PRED | `entry.predicted_miss_m` | km, long (+)/short (−) at the current bank plan | `caution` beyond the footprint |
| γ gauge | `entry.gamma_rad` | deg, atmosphere-relative | before CAPTURE: the §7.2 gauge; after: hidden |
| Skip cue | `entry.skip_predicted`, `.exit_ap_alt_m` | — | Caution `Climbing - lift up will skip out; bank to 70 deg`; if exit predicted: Warning `Leaving the atmosphere at 7.9 km/s - next entry in 1h 42m` |

### 9.3 ENTRY program

| Phase | Starts | Does | Player can |
|---|---|---|---|
| PREP | engaged before EI − 5 min | §8.1 | jettison with `Space` |
| ARMED | checklist done | holds trim attitude, lift up; warp ≤ 4× allowed above the atmosphere ceiling | warp to EI (`;`) |
| CAPTURE | 0.05 g | lift up (or the bank Core's guidance needs) until the descent rate is captured | — |
| GUIDED | capture done | bank modulation to range, with bank reversals to null crossrange (count shown) | **trim bank** (below) |
| FINAL | Mach < 3 or v < 1 km/s | holds lift up, damps rates | — |
| CHUTES | drogue line | drogue, then main per §10 | `O` early (envelope rules) |
| SPLASHDOWN | contact | done → §10.4 | — |

**Manual bank (P66 analogue, PL-§14.9):** under ENTRY, `Q`/`E` switch the bank to **BANK MAN** and step the command
±5° per press (held: 15°/s); the program keeps trim and damping and still draws its own command on the rim
(`fly the triangle`). Status: `BANK MAN 45 R · guidance 62 R · C returns to guided`. **`C` while a program runs =
next mode** (ENTRY: GUIDED → BANK MAN → BACKUP → SPIN). `W S A D`, holds, `G` disengage as HUD-§5. Disengaged: `STAB` hold, roll
by hand — the full manual entry.

**Warp:** ≤ 4× from the atmosphere ceiling to splash (HUD-§4); auto-drop to 1× at the ceiling as today; entry
lasts ~10 min, chutes ~6 min — 4× is the right ceiling.

**Comm blackout:** not modelled; **no fake cue**. The plasma glow (VFX, window) is the visual; comms/LOS arrive in
M6 with the comms model, where blackout can be real.

## 10. Parachutes and splashdown

### 10.1 CHUTES row (entry column, PL-§11 hook)

```
CHUTES ARMED   DROGUE  ◇ safe in 1m 12s  (q 10 / M 0.9 / 10 km)
               MAIN    ◇ after drogue    (q 4 kPa / ≥ 2 km)
```

| State | Glyph + word | Shown |
|---|---|---|
| SAFE (disarmed) | `SAFE` `t.tertiary` | until armed |
| ARMED | `ARMED` nominal chip | auto-deploy on (capsule baro function) |
| Envelope | per set: `safe in 1m 12s` / `SAFE TO DEPLOY` (nominal chip) / `OUTSIDE - q 22 kPa > 10` | always, from `chutes[].envelope` |
| Deployed | ring glyph, `DEPLOYED  load 64 kN` · `FILLING 2s` | — |
| Torn | X glyph, `TORN` warning | — |
| Cut/failed | `FAILED` | — |

- **Automatic:** armed by default once the return stage is jettisoned (`Alt+O` arms/disarms — the capsule's baro
  switch, not the program); deploys drogues at `drogue_auto_alt_m` (7 km) inside the envelope, mains at
  `main_auto_alt_m` (3 km). Values are capsule data.
- **Manual `O`:** deploys the next set (drogue, then main). Inside the envelope: acts. Outside: first press changes
  the row to `O again - q 22 kPa: drogues will tear` for 2 s (§3 rule 4 pattern); second press acts and Core decides
  the outcome.
- **Descent rate under canopy:** speed block `VS −8.6 m/s` primary, `est. splash 8.5 m/s in 5m 40s`.

### 10.2 Alerts

| Case | Level | Text |
|---|---|---|
| Drogue torn | Warning | `Drogue torn - deployed at q 22 kPa, limit 10 kPa` |
| Main failed (one of three) | Caution | `Main 2 failed - splash est. 10.4 m/s (limit 12)` |
| No mains below 2 km | Warning | `Mains not deployed - 2 km; deploy now (O)` |
| Too fast for mains | Caution | `Mains held - q 6.1 kPa > 4 kPa; wait 8s` (automatic mode) |

### 10.3 Splashdown / landing report (sibling of PL-§7.6)

| Moment | Response |
|---|---|
| Contact | water: splash sound, camera shake 0.3 s (reduce-motion off); `CONTACT` chip |
| Settled (floating upright 2 s) | speed block `SPLASHDOWN`; advisory `Splashdown 8.4 m/s at 27.31 N 141.20 W - ocean, peak 6.2 g (Earth)` |
| Land | `Landed on land 8.6 m/s at 31.2 N 112.4 E - capsule limit 9 m/s; within limits (Earth)` or vehicle-lost |
| Hard | Caution `Hard splashdown 12.6 m/s - above the 12 m/s capsule limit` (limits from the contact model) |

### 10.4 Mission complete (first slice)

Shown 4 s after a successful splashdown (or `Enter`). A centred panel on `bg.panel` over the bobbing capsule; the
HUD hides; the world keeps running at 1×. Not shown after a revert or a lost capsule.

```
                 MISSION COMPLETE  —  LV-9 / capsule 2 crew
   Launched 2031-03-26 01:15 UTC     Splashdown 2031-04-04 06:42 UTC
   Mission elapsed  9d 05h 27m
   LEG                    PLANNED      USED      BUDGET
   Ascent to orbit             —     8 982 m/s    9 300
   TLI (free return)       3 164     3 230        3 222
   ...                       ...       ...          ...
   TEI                     1 002     1 006        1 000
   Moon  0.71 N 23.47 E  28 m from the site · Sun 11 deg · 1d 04h on the surface
   Earth 27.31 N 141.20 W ocean · entry −6.41 deg · peak 6.2 g · 2.6 MW/m2
                    [View the map  M]   [Return to the hall  Enter]
```

Legs come from Core's mission record, not UI bookkeeping. No score, grade or medal. `Esc` closes the panel.

## 11. Cockpit view (interior)

### 11.1 Camera

- **Position:** the commander's eye point in `capsule_2m5` (left seat), one per crewed capsule (design §6.3).
  Available whenever the active vehicle contains a crewed capsule — on the pad, in a stack, in flight.
- **`V` cycle:** CHASE → FREE → ORBIT → **COCKPIT** (→ DOWN, airless < 5 km RDR). Absent items skipped.
- **Head look:** right-drag rotates the head (yaw ±120°, pitch −60/+70°), stays where released; `Backspace`
  recentres (same verbs as the external camera). Wheel = field of view 40–90° (default 70°). No free mouse-look:
  the cursor stays for the HUD.
- **Motion:** g-load vibration ≤ 0.3° at launch, max-Q, entry and splash; reduce-motion: none. No head bob.

### 11.2 Panel: real geometry, working displays

| Item | Kind | Shows | Size at 1080p, FOV 70° |
|---|---|---|---|
| Left display ORBIT | RenderTexture, UI component | orbit diagram around the reference body + Ap/Pe/Inc; in PREP/entry: corridor gauge, RNG, XR | ≥ 480 px wide; 7 lines max at ≥ 18 px |
| Centre display ATTITUDE | RT | the same ADI ball (HUD-§2.2 glyphs), HDG/PIT/ROL; in entry: the bank indicator | ≥ 480 px |
| Right display TELEMETRY | RT | SPD/ALT/VS, THR, stage Δv, program + phase; in entry: G, HEAT, SHIELD, BOND, CHUTES | ≥ 480 px |
| Event timer | 7-segment, emissive | `T+` MET | 32 px digits |
| G meter | mechanical needle + max-hold needle | g | 160 px dial |
| Caution & warning | two lamps `MASTER CAUTION` `MASTER ALARM` | lit with the alert level (word on the lamp) | readable label |
| Event lamps | `CONTACT`, `DROGUE`, `MAIN`, `STAGE` | lit by state | — |
| Switches, hand controller | geometry only | **animate to the key state** (chute arm switch flips on `Alt+O`; controller deflects with `W S A D Q E`) | — |

Display pages switch by mission phase (no page keys). Text ≥ 18 px on screen at default FOV; the displays are
built from the HUD components, so wording and numbers are identical (one formatter).

### 11.3 HUD in the cockpit

Overlay **minimal**: clock/warp, alert, hint, PROGRAM block, stage prompt; the rest is on the displays. Setting
*Cockpit overlay: minimal / full / none*; `F2` hides all; `M` leaves and returns.

### 11.4 Light

Sun through the windows with real shadows moving across the panel as the vehicle turns; earthshine; displays
emissive with a **readability floor** tied to exposure (the panel stays readable with the sunlit Earth in the
window — the one deliberate cheat, stated); `F4` cycles panel lighting DAY / DIM / NIGHT (dark-adapted: displays
25 %, floodlights off — stars come out in the window). Entry: orange plasma light through the windows on the panel,
flicker ≤ 2 Hz (reduce-motion: steady).

### 11.5 Best moments (look captures)

Launch, the first Earth limb, the Moon filling the window, the lunar horizon from the surface, Earth during the
coast home, **entry** plasma glow, then the drogue jolt and blue sky.

### 11.6 Not in M5 (rule)

**The cockpit is read-only.** Nothing in it is clicked; every control is a key first and the geometry shows its
state. Clickable switches only once every one has a key, a tooltip and a reason — not before M6, and never as the
only path. No lander interior, no second seat, no helmet overlay, no interactive checklists in 3D.

## 12. Failure and recovery

| Failure | Told (exact) | What the player can still do |
|---|---|---|
| Burn-through | vehicle lost: `Heat shield burn-through - bondline 560 K exceeded at 64 km (Earth)` | [Revert to checkpoint] [Revert to launch] |
| Skip-out | Warning as §9.2; then advisory `Skipped out - Ap 41 200 km, next entry in 1d 06h (Earth)` | coast to the next entry (path returns to the atmosphere), plan a correction with capsule RCS; life support time arrives in M6 |
| Crew g limit | Warning while above; then `Crew limit exceeded - 14.2 g for 6s (limit 12 g)` (outcome: Open — GM §20) | — |
| Chute failure | §10.2 | deploy mains by hand; one main out still lands at 10.4 m/s |
| Hard landing on land | vehicle lost: `Ground impact at 9.6 m/s - capsule limit 9 m/s (Earth)` | revert |
| Out of propellant before TEI | §7.4 sticky warning | revert; or stay in lunar orbit (sandbox) |
| Stage attached at entry | §8.2 then vehicle lost with its cause | revert |

### 12.1 Minimum save UX for M5: **in-memory checkpoints**

A full mission is 20–40 min of wall time; losing it to a burn-through teaches nothing. M5 keeps **automatic in-memory checkpoints** (Core state is serializable, ADR-0011) at: lunar touchdown, lunar orbit
after ascent, TEI − 10 min, EI − 30 min. The vehicle-lost panel and the pause menu offer `[Revert to checkpoint:
EI − 30 min (Earth)]` beside `[Revert to launch]` (`F10`). Not written to disk; lost on quit (stated in the menu).
Advisory on each: `Checkpoint - entry prep`. No key in M5 (`F9` stays reserved).

## 13. Key table additions (checked against HUD-§5, PL-§9)

| Action | Key | View | Check |
|---|---|---|---|
| Parachutes: deploy next set | `O` | flight, cockpit | the last free letter |
| Parachutes: arm / disarm | `Alt+O` | flight, cockpit | Alt+letter unused in flight |
| Program: next mode while running (ENTRY guided ↔ bank manual) | `C` | flight | widens `C`: selection when idle, mode when running |
| Bank trim under ENTRY | `Q` / `E` | flight | roll keys, same sense; P66 rule |
| Head look · recentre · FOV | right-drag · `Backspace` · wheel | cockpit | same verbs as external |
| Panel lighting DAY/DIM/NIGHT | `F4` | cockpit | free |
| Warp to window / entry prep | `;` | both | new events in the `;` list |
| Recovery target (click Earth) | click, `Y` | map | as sites |

Reserved still: `R`, `I J K L H N`, `1`–`9`, `F5`/`F9`.

## 14. Teaching (hint line, PL-§10 format, each once per save)

| Trigger | Text |
|---|---|
| First landed | `The Sun climbs about 12 deg a day here. Earth stays almost fixed in the sky.` |
| First TEI node | `Each lunar orbit you wait, Earth turns about 30 deg under the return. Use +1 orbit to choose the ocean.` |
| First corridor gauge | `Entry angle: too shallow skips back to space, too steep crushes. Aim for −6.5 deg.` |
| First return coast | `Entry angle drifts with small errors. A burn of a few m/s a day out puts it back on −6.5 deg.` |
| EI − 30 min | `Jettison the return stage, then turn the heat shield into the airflow.` |
| 0.05 g | `The capsule flies with lift. Rolling it moves the lift up, down or sideways.` |
| First skip cue | `Lift up while climbing will carry you out of the air. Roll the lift down.` |
| Drogue safe | `Drogues open below Mach 0.9 and 10 kPa. Faster, they tear.` |

## 15–16. M4 debts; as built (S5 T5)

Open: surface point picking, glossary for γ/EI/BOND/XR, phase arc, descent footprint, impact marker, stop point on the
ground. **T5:** one column table (`HudColumn`), entry from EI − 30 min; BOND = Core's hottest part; one corridor gauge
(HUD, node panel, cockpit), steep end `STEEP - overload` (no g in Core), `was` only for time drags; map splash on its
ground point as drawn; crew g 12 g > 1 s, recorded only; splash limits the capsule's (land hard > 4 m/s); `Q`/`E` BANK
MAN, mode on the bank label (`SPIN - EMERGENCY ≈15 g, above the 12 g crew limit`); TEI button takes the shortest return in budget. **T8:** skip cue
and exit warning from ENTRY's predictions; CLR (conic + sensed acceleration, 60 s); stage row `HELD`; CHUTES rows name the condition
(`auto at 7.0 km · safe below q 10 kPa, M 0.9`), a time only in the last 2 min; Core tears a set whole: `Main failed - torn at q …; no parachute
left`; both reverts ask first; crew over the limit ends the summary `MISSION ENDED`; object card offers `Plan the free return (TLI)`. Not built: RCS
18 %, `est. splash`, outbound MCC on the card (Core's needs a site and a landing time).

## 17. Read models engineering must supply

| Read model | Fields |
|---|---|
| **Staging** | `staging.next` {kind (separate/ignite/pair/liftoff/jettison), stages[] {id, role_label}, dv_left_mps, firing}, `staging.lockout_s_left`, `staging.confirm_pending`, `staging.locked` |
| **Burn** (extends PL) | `burn.orient_time_s`, `burn.engage_by_s`, `burn.max_turn_rate_rad_s`, `burn.staging_at_s` |
| **Surface stay** | `surface_stay.landed_s`, `.sun_elev_rad`, `.sun_az_rad`, `.sun_elev_rate`, `.earth_elev_rad`, `.earth_az_rad`, `.earth_phase` |
| **Return estimate / ascent window** | `return_estimate.ascent_dv_mps`, `.tei_dv_mps`, `.have_dv_mps`, `.shortfall_mps`; `ascent_window.samples[]` {liftoff_time_s, plane_inc_rad, tei_dv_mps}, `.best` |
| **Earth launch window** | `launch_window` {launch_time_s, arrival_time_s, inclination_rad, heading_rad, next_after_s} (from `ILaunchWindowCalculator`), `.offwindow_plane_change_dv_mps` |
| **Ascent** | `ascent.target` {ap, pe, inc, heading}, `.min_clearance_m`, `.clearance_at_range_m`, `.time_to_insertion_s`, `.dv_to_go_mps`, `.rise_height_m` |
| **Entry prediction** (per plan and current path) | `entry_pred.ei_time_s`, `.gamma_ei_rad`, `.corridor_fit`, `.return_pe_alt_m`, `.landing_point` {lat, lon, surface_kind}, `.landing_time_s`, `.return_duration_s`, `.footprint`, `.ground_track`; `body.entry_corridor` {interface_alt_m, min, max, target} |
| **Entry** | `entry.g`, `.g_peak`, `.heat_flux_wpm2`, `.heat_load_jpm2`, `.ablator_kg`, `.ablator_initial_kg`, `.bondline_k`, `.surface_temp_k`, `.bank_rad`, `.bank_cmd_rad`, `.bank_mode`, `.reversals`, `.lift_dir`, `.gamma_rad`, `.range_to_target_m`, `.crossrange_m`, `.predicted_miss_m`, `.skip_predicted`, `.exit_ap_alt_m`, `.next_entry_s`; `capsule.crew_g_limit`, `part.bondline_limit_k` |
| **Prep** | `entry_prep.steps[]` {kind, done}, `entry_prep.stage_attached` |
| **Chutes** | `chutes[]` {set (drogue/main), state, count, failed, load_n, fill_s_left, envelope {q_limit, mach_limit, alt_min, alt_max, ok, time_to_ok_s, first_violation}}, `chutes.armed`, `.auto_alts_m` |
| **Splash** | `splash` {kind (water/land), v_vert_mps, v_horiz_mps, peak_g, lat, lon, within_limits, limit_kind}, `descent.est_splash_mps`, `.time_to_splash_s` |
| **Mission record** | `mission.legs[]` {name, planned_mps, used_mps, budget_mps}, `.met_s`, `.launch_utc`, `.end_utc`, `.moon_site`, `.splash`, `.peaks` {g, heat} |
| **Checkpoints** | `checkpoints[]` {kind, time_s, label} |
| **Flight computer** (extends) | ENTRY and lunar ASCENT phases; `fc.active.mode` (guided/bank-man); status kinds for §4, §6, §8, §9 |

Budgets, corridor, chute and crew limits have one home each in Core data; gauges and summary read them.

## 18. Edge cases

| Case | Behaviour |
|---|---|
| Paused | planning works; ENTRY frozen; head look works |
| High warp near EI | clamps at EI − 30 min (prep) and the atmosphere ceiling |
| Map during entry | allowed; flight strip shows `G 6.8 · HEAT 2.31 · BANK 62 R` |
| No target, no recovery target | ENTRY flies nominal range; RNG measures to the predicted splash |
| ENTRY engaged on the Moon | not listed (no atmosphere) |

## 19. Producer defaults (my recommendation; GM may overturn)

1. Staging pair with thrust commanded; lock-out max(1 s, spool + 0.5 s); a firing stage with propellant drops only
   on a second press (§3).
2. EXEC `engage by`; `;` arrives at it; a late engage is refused with the reason (§4).
3. Stage labels by role and `ign n` (§6.3).
4. Ascent window one line when flat, a 48 h strip when not; Earth window on the pad HUD (§5).
5. Corridor gauge on a fixed −4 … −9° scale, limits from `EntryCorridor` (§7.2).
6. Recovery target optional; ENTRY never jettisons; bank trim on `Q`/`E`, `C` back to guided (§8–9).
7. Chutes armed after jettison (baro), `O` manual, outside-envelope asks twice (§10).
8. No comm-blackout cue; warp ≤ 4× in the atmosphere and under canopy.
9. Cockpit read-only, minimal overlay, displays built from the HUD components with a readability floor (§11).
10. In-memory checkpoints in M5; quicksave stays M6 (§12.1). Minimal hints now (§14). STOP in braking (§16).

## 20. Open — GM decisions

1. **Crew g limit and its outcome** — recommend 12 g sustained limit as capsule data; exceeding it ends the mission
   (`crew limit exceeded`) without destroying the vehicle.
2. **Ocean names** on the splash label (needs a region table) — recommend `ocean`/`land` only for M5.
3. **Checkpoints in M5** (vs nothing until M6 quicksave) — recommend yes, in memory.
4. **Land landing survivable?** — recommend the contact model decides with a capsule limit of 9 m/s.

## 21. Hooks for M6

Life support: `O2/H2O/FOOD time left` in the SURFACE block, summary and skip-out advisory. Power: Sun row (lunar
night), systems strip `PWR`. Comms: real plasma blackout and behind-the-Moon LOS, stamped on the cockpit displays.
Quicksave: checkpoints become saves on `F5`/`F9`. Polish: clickable-switch review (§11.6), more capsule interiors.

## 22. Review checklist (gate 6)

1. TLI with ~100 m/s left in S2: one `Space` in EXEC's STAGE drops S2 and lights S3; a second press inside the
   lock-out does nothing; dropping a firing stage with propellant needs two presses.
2. On the 373 t stack, the node panel shows `engage by`; `;` arrives at it; `G` after it is refused with the reason.
3. Landed: SURFACE block reads Sun, Earth, RETURN `OK`; no dashes or negative apsides anywhere.
4. Lunar lift-off by ASCENT and by hand (`Z`, `Space`): one press, descent stage stays, orbit 15 × 100 km (Moon).
5. TEI plan: γ gauge, `IN CORRIDOR`, splash marker on the rotating Earth; `+1 orbit` moves it ~30° west.
6. An MCC of a few m/s moves γ visibly; `was` diamond shows the change.
7. PREP checklist ticks; entering with the stage attached or shield aft warns with the cause.
8. ENTRY at −6.5°: peak ≈ 7.2 g, ≈ 2.7 MW/m² (reference §4.1) on the read-outs; bank trim by `Q`/`E`, `C` back.
9. Lift up held at −6.5° skips out and says so; a −7.4° entry reaches ≈ 10.5 g with lift up.
10. Chutes: drogue 7 km, mains 3 km, splash ≈ 8.5 m/s; early `O` asks twice and tears with the q named.
11. Mission summary: legs match Core's record; no score; `Enter` returns to the hall.
12. Cockpit: three displays readable at 1080p (≥ 18 px); windows right at launch, Moon and entry; nothing clickable.
13. Every new label has a glossary line; colour-blind pass (gauge, chutes, bank) reads by shape and word.
14. Reduce-motion: no vibration, flicker, shake or camera ease.
15. Revert to checkpoint from a burn-through returns to EI − 30 min with the plan intact.

## 23. As built (Sprint 5 T1: §3, §4, §5.1, §6.3, §16; review B2–B3, N4–N19)

- **Staging (§3), Core `StagingRules` (state `VehicleState.Staging`, saved):** the prompt is Core's `StagingNext` worded by `StagingText`;
  stages are numbered by activation (`S4 CORE`, `S7 TLI`, `S9 DESCENT`, `S11 RETURN`), not the propulsive order the examples use. A
  pilot's SPACE is consumed at once (ignored in the lock-out, never replayed). Pair = separation now, ignition at the first step with no
  engine lit on what is left. **Lift-off** follows the M5 brief §A, not §6.2's order: one request lights the return engine with the
  descent stage attached and the separation fires itself at thrust ≥ 1.2 × the departing stage's weight (the clamp-release T/W, one
  field); prompt `lift-off: ignite S11 RETURN, release S9 DESCENT`; at throttle 0 the next SPACE calls it off. Confirm-to-drop: `separate S9 DESCENT (firing - press twice)`, then
  `again to drop S9 DESCENT - firing, 2 949 m/s left`. Programs (ASCENT) are exempt and still stop at the payload marker; a program's
  request on the surface does the same lift-off. No `Alt+L` staging lock, no refusal tick, no ignored-press flash yet (Core exposes
  `SinceIgnored`). EXEC STAGE status: `Press SPACE once - drop and ignite (the stage prompt names them); EXEC continues`.
- **Engage-by (§4):** orient time is S5 T2's `IAttitudeAuthority.OrientTime` for the angle from the nose now to the node's burn vector
  (TLI ~2 min since T2); engage-by = ignition − turn − 60 s. Node panel: `engage EXEC in 6m 10s - turning takes 2m 03s at 0.9 deg/s` (mean
  rate; no `T+` clock time);
  past it the row is a caution, `G` is refused with the numbers and the alert line holds the caution. `;` arrives at engage-by while EXEC
  is off (`next: engage EXEC (node 1) in …`).
- **SURFACE block (§5.1):** position, Sun (rate per hour; `- Sun set` caution below the horizon), the parent body with its phase, time
  since touchdown; RETURN and LIFT-OFF rows not built. Earth's hover line is in the parent row's tooltip.
- **Roles (§6.3):** authored on the stock blueprints (asset, design, craft file `role`); a design's default from its parts by one table
  (command module → CAPSULE, legs → DESCENT, clamps → BOOST, else the engine's first word). No engine/mass/Isp hover yet. `ign 9`.
- **STOP (§16):** Core integrates the full-thrust surface-retrograde stop in any regime (≤ 1 000 midpoint steps, ~200 typical;
  centrifugal relief and the curved ground, so a stop from orbital speed is judged honestly; limited by the stage's burn time; stop
  point lat/lon); BRAKING shows the gauge and `dv margin +412 m/s · throttle 92%` (margin = stage Δv over what that stop spends); HVR
  from APPROACH on. Stop point not drawn on the terrain yet. Site marker: halo, label plate, 24 px, drop line below 2 km from 30 m up.
- **Review fixes:** strip presented every frame (B3); the warp reason names the vehicle that holds it (`LV-9 debris in the atmosphere
  (Earth)`, N4: it was debris, not stale); `Pe — (suborbital)` (N5); `touchdown est.` (N6); `SITE 650 km · slope 1.2°` (N7);
  `G engage`/`G disengage`, hidden when DONE (N9); phase row current ± 1 with `...` (N10); REL AN/DN on two lines (N13); labels collide
  by their width, ghost `Moon at SOI 2d 10h` (N14); handles 40 px, markers under an open gizmo fade (N15); a hover glossary line shows
  any tooltip on the HUD (N18, N19 — runtime UI Toolkit shows no tooltips).
- **Keys (first-session checklist):** buttons never keep focus; UI Toolkit Tab navigation off in flight/map; `Backspace` deletes the
  selected node; `Esc` steps back map selection before the menu; wheel by delta, ≤ 3 notches a frame. Revert without `F10`: the flight
  menu's REVERT TO LAUNCH. **Left for the GM's session:** layout-aware key names in prompts (bindings are physical positions; prompts
  print US names), `Cmd+Q` confirm (`Application.wantsToQuit` not hooked), the wheel's feel on a Mac mouse/trackpad.
