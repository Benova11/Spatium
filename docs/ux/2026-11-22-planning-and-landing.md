# Planning, Burns, Coast and Landing — UX Spec

- **Date:** 2026-11-22 · **Status:** v1 for M4 (To the Moon) · **Build:** UI Toolkit (UXML/USS + vector painter)
- **Serves:** design §1 (Legible, Honest, Awe), §3 steps 4–6, §5 (holds, flight computer, warp), §6 map, §7.
  Mission numbers from `docs/specs/2026-11-21-reference-mission-and-catalogue.md` §1–2, §4.3.
- **Inherits** `2026-11-20-flight-hud-and-map.md` (HUD-§n below): tokens, fonts, formatter, alert line, recede
  rules, key table, as-built §10. No second style. Every number: value + unit + frame + reference body, from a
  read model (§12), never Core state. **Producer defaults** in §14.

## 1. Principles → pillars

Plan drawn before written; the gizmo's handles **are** the ball's markers, so a direction learnt planning is the
one flown (Legible). Every result names body and cause (Honest). Blocks appear only with something to say; the
landing column replaces the atmosphere column (Awe). Every planning action on a key; nothing modal in a burn;
programs yield to any flight key (Pilot's hands). Detail on hover and in the node panel (Scales with skill).

## 2. Target

### 2.1 Selecting

| Step | Input | Response | Exit |
|---|---|---|---|
| 1 Pick | map: click a body (or its label) | selection ring `accent` 1.5 px; **object card**: name, radius, distance, `[Focus]` `[Set as target  Y]` | `Esc`, click empty space |
| 2 Set | `[Set as target]` or `Y` on the selected/hovered object | ring → target diamond glyph on the body; HUD target block (§2.2); ADI target markers; AN/DN re-reference to the target's plane; hint (§10) on first use | — |
| 3 Clear | `Y` on the target, card `[Clear target]` | all of the above removed; advisory none (silent) | — |

- **Targetable in M4:** bodies (Moon, Earth, Sun) and a **landing site** (a body-fixed point, §7.4). Vehicles
  and debris are not (rendezvous is out, §11). One target at a time.
- Target persists per vehicle in the save. Target = current reference body is allowed (Moon after SOI entry): the
  block collapses to `TARGET Moon - reference body`; encounter rows hide.

### 2.2 What changes

| Where | Element | Shows |
|---|---|---|
| HUD right column, under ORBIT | **TARGET block** | `TARGET Moon` · `DIST 384 210 km` · `REL INC 2.41 deg` · `PHASE 112.3 deg` (only when the target orbits the vehicle's reference body) · encounter row: `CA 1 812 km in 2d 22h` or `SOI in 2d 14h` (from the active plan if one exists, else the current path; tag `PLAN` / `PATH`) |
| ADI | target / anti-target | diamond / diamond with X (`marker`), HUD-§2.2 glyphs; `TGT` hold (`Alt+8`) now available |
| Map | AN/DN | relative to the target's orbit plane (`REL AN`/`REL DN`); hover: rel. inclination, time-to, `Plane change here 241 m/s` |
| Map | phase arc | thin `line.subtle` arc at the reference body between the vehicle's radius line and the target's, labelled `112.3°`, while a node is selected (teaches phase angle without a word) |

## 3. Manoeuvre nodes (map)

### 3.1 Creating

| Step | Input | Response |
|---|---|---|
| 1 Hover the path | cursor within 10 px of any drawn patch (current or planned) | ghost dot + card (HUD-§3.4): time, altitude, speed |
| 2 Create | **double-click** the path; or click to pin the card, then `[Add manoeuvre  B]`; or `B` while hovering | node glyph (open square + crosshair, `accent`) at that instant, selected, gizmo open, node panel opens; first time: hint |
| 3 Cancel | `Del` / panel `[Delete]` | node gone, plan redraws ≤ 100 ms |

`B` replaces HUD-§3.4's `N`, which is reserved for RCS translation (HUD-§5) — conflict found and fixed here.
Nodes can sit on **any drawn patch**, including one after an SOI change (the LOI node is planned on the Moon patch
while still 2 days out). Not on a segment below the surface or before the present.

### 3.2 The gizmo

```
                      ^ NRM (triangle)
                      |
        RAD-  (o)-  [ + ]  -(o) PRO (circle, 3 ticks)        handles 18 px, 56 px from the node,
       (spokes in)   / |  \                                  along the true 3D directions projected;
               RETRO (x)   v ANRM (triangle + dot)           shared glyphs with the ADI (HUD-§2.2)
                  RAD+ (spokes out)
     -----dashed planned path------ [+]=====solid current path=====>
```

| Interaction | Input | Rule |
|---|---|---|
| Add Δv along a handle | left-drag the handle outward (rate control: the handle is on a spring) | rate = 1 m/s per s × (d / 24 px)³, cap 500 m/s per s; released handle springs back in 120 ms (reduce-motion: jump). `Caps Lock` ×0.1. The dragged handle shows `PRO +842.1` |
| Step | wheel over a handle | ±1 m/s per notch; `Alt` ×10; `Caps Lock` ×0.1 |
| Keyboard (node selected, map) | `↑`/`↓` pro/retro · `→`/`←` radial out/in · `PgUp`/`PgDn` normal/anti-normal | 1 m/s per press, auto-repeat 10/s after 400 ms; `Alt` ×10; `Caps Lock` ×0.1 |
| Numeric entry | click a component value in the node panel | text field, `Enter` commits, `Esc` reverts; field holds the keyboard while focused (tag `KEYS TO FIELD`); click away commits |
| Move in time | drag the node's centre along the path (snaps to it, card shows `T+` and `in …`); `[` / `]` −/+ 10 s (`Alt` 100 s, `Caps Lock` 1 s) | cannot pass the present or a later node (stops with a tick) |
| ±1 orbit | panel `[−1 orbit]` `[+1 orbit]`; `-` / `=` | only on closed orbits; else dimmed, tooltip `Path is open (escape) - no next orbit` |
| Δv arrow | `text.primary` 2 px arrow from the node along the total Δv, length log-scaled (24–96 px) | shows the sum the handles built |

### 3.3 Predicted trajectory and patches

| Line | Style (all constant screen width, occluded by bodies, HUD-§3.2) |
|---|---|
| Current path, patch 1 | `accent` 2 px solid (as built) |
| Current path, patches 2–3 | `accent` 2 px dashed 8/6 at 70% / 45% |
| Planned path (after the last node), patch 1 | `text.primary` 2 px dashed 4/4 |
| Planned, patches 2–3 | `text.primary` dashed 4/4 at 70% / 45% |
| Current path after the first node | drawn `accent` 1 px at 35% — what happens if you do not burn |
| Patch point | open circle 8 px + label `SOI Moon` / `SOI exit Moon`, hover: time, speed in both frames |
| Target ghost | the target body as an outline (`line.strong`, dashed) at the **SOI-entry or CA time**, its SOI dotted, label `Moon at SOI entry, 2d 14h` |
| CA pair | open diamond on the path + target ghost, joined by a 1 px dotted line labelled `CA 1 812 km` |

- **Patches shown:** the current one plus **3** (setting 1–6). Three is the minimum that shows a free return
  (Earth → Moon → Earth). Path ends at impact, at the patch limit, or after one closed revolution.
- **Draw frame = the map's focused body** (vehicle focus → its reference body). Focus Earth: the lunar flyby is a
  kinked loop in Earth's frame; focus Moon: the same patch is a clean hyperbola. The kink is real for patched
  conics — glossary line on the patch point (reference §6).
- Patch distinction is by **dash, brightness and label**, never hue alone.
- **Live update:** the plan, read-outs and ghosts follow a drag within 100 ms. If prediction takes longer, the
  previous line stays at 50% and the panel shows `computing`; never a frozen cursor.

### 3.4 Node panel (map, right column under FOCUS/ORBIT)

```
MANOEUVRE 1 of 2  NEXT                     [<] [>]  [x]
at T+ 03:12:40   in 42m 10s          [-1 orbit] [+1 orbit]
PRO   + 3 141.2 m/s      RAD  −   4.6     NRM  +  12.0
dv      3 141.3 m/s   of 3 412 m/s (S3 VACUUM, S5 LANDER)
burn    8m 25s   S3 7m 10s + S5 1m 15s    ign 2 of 3 left
ign in  38m 00s   (half the dv before the node)
loss    est. 47 m/s  finite burn, 9% of the orbit
RESULT   Earth -> Moon -> Earth           PLAN
  SOI Moon in 2d 14h 06m
  Pe  112.4 km (Moon)   Inc 168.4 deg retrograde
  Return Pe 48 km (Earth) - free return
[Warp to node  ;]  [Execute  G]  [Reset]  [Delete  Del]
```

| Row | Field (§12) | Rule |
|---|---|---|
| Components | `node.dv_prograde_mps` etc. | orbit frame at the node time (prograde/normal/radial of the patch it sits on); 1 dp |
| `dv … of` | `node.dv_mps`, `plan.dv_available_mps`, stages used | caution text when short (§4.4) |
| `burn` | `node.burn_s`, `node.burn_split[]` | current throttle limit, stage by stage, with staging gaps |
| `ign in` | `node.ignition_lead_s` | time to expend **half the Δv** (not half the time; accel. rises as mass falls) |
| `loss` | `node.finite_burn_loss_mps` | shown when > 5 m/s; caution when burn > 25% of the period (§4.4) |
| RESULT | `node.result` (§12) | rows depend on the result: closed orbit `Ap/Pe/Inc` (ref body); escape `v∞ 0.91 km/s`; encounter `SOI`, `Pe`, `Inc`; no encounter `CA`; impact `Impact (Moon) in 2d 16h` in `warning` |
| Return | `node.result.return_pe_m` | when the chain leaves the target's SOI back into the departure body: `Return Pe 48 km (Earth) - free return` if Pe < atmosphere ceiling, else `Return Pe 3 412 km (Earth) - no return` |

Multiple nodes: each evaluates on the path left by the previous ones; the panel's RESULT is for the selected node,
the HUD/map encounter rows for the **whole plan**. `[<] [>]` / `Tab` step through nodes. Nodes are numbered in
time order and renumber on move.

### 3.5 Node states

| State | When | Map glyph | Panel tag |
|---|---|---|---|
| PLANNED | future, not next | `accent` 60% | — |
| NEXT | earliest future node | `accent` 100% | `NEXT` |
| IMMINENT | within `ign in` + 60 s | filled centre | `IGN IN 0m 42s` |
| BURNING | engine firing for it | gizmo locked (`Disengage or finish the burn to edit`) | `BURNING` |
| DONE | residual < 0.5 m/s, throttle 0 | removed after advisory `Manoeuvre 1 complete - residual 0.2 m/s` | — |
| MISSED | node time passed without burning | `text.tertiary`, kept | `MISSED 42s ago - drag to a later time or delete` |
| INVALID | an earlier edit ends the path before it | X through glyph | `Path ends before this node - impact (Moon) in 2d 16h` |

### 3.6 Warp to node

`[Warp to node]` or `;` (**warp to next event**: next node, SOI change, pinned point, in that order of time) sets
the highest allowed rung and arrives at 1× at `ign in − lead`, lead = max(60 s setting, estimated orient time
from current attitude and max turn rate). Warp still obeys HUD-§4 limits; the clock clamps to the event, never
overshoots.

## 4. Executing a burn

### 4.1 Flight HUD during a burn (16:9)

```
+-----------------------------------------------------------------------------------+
| T+ 03:11:58     [ADVISORY S3 ignition - manoeuvre 1]      ORBIT Earth  Ap 18 940 km |
| WARP x1  [1 2 4 | ...]                                    Pe 198.0 km   SOI —      |
|                                                           TARGET Moon  CA 22 400 km |
|                                                           BURN 1 S3  rem 1 872 m/s |
|                                                           [#####-----]  4m 51s     |
|                                                           PROGRAM EXEC  [BURN]     |
| STAGES ...                                                                        |
|      SPD ORB Earth      .---------.      ALT ASL Earth        THR [|] 100%        |
|      8 912.4 m/s       /    [+]    \     412 km               TWR 0.38 local      |
|                       |  --( W )--  |                         ACC 0.39 g          |
|                        '---------'                                                |
|        HOLD [OFF][STAB][PRO][RETRO][NRM][ANRM][RAD+][RAD-][MNV]   PROG [EXEC v]   |
+-----------------------------------------------------------------------------------+
```

### 4.2 Burn block (HUD right column, appears when a node exists)

| State | Line(s) | Recede |
|---|---|---|
| Far (> 10 min to ign.) | `BURN 1  in 38m 00s · dv 3 141 m/s · 8m 25s` | Quiet: this one line at 40% |
| Countdown (≤ 10 min) | adds `IGN IN 0m 42s` in `t.primary`; from 10 s, seconds in `t.primary` and one soft tone at 0 | never recedes |
| Burning | `rem 1 872 m/s` + bar (fill = remaining) + `4m 51s` left at current thrust; `ERR 0.4 deg` (attitude off the node vector) | never recedes |
| After | `residual 0.2 m/s` for 5 s, then the next node's line or nothing | — |

**ADI:** manoeuvre marker (open square + crosshair, `accent`) = the **remaining** Δv vector (target velocity −
current), so it drifts if the burn is off and the pilot sees what to correct; off-ball it clamps to the rim.
Hold **`MNV`** (`Alt+7`) holds that vector; it appears in the hold row once a node exists.

### 4.3 By hand vs the EXEC program

| | By hand | `EXEC` program (`G` with EXEC selected, §6) |
|---|---|---|
| Point | `Alt+7` MNV hold, or fly the marker | MNV hold, shown as phase `ORIENT` |
| Wait | warp yourself (`;`) | phase `WAIT`; warp allowed up to the lead; program drops warp itself |
| Settle | — (an unsettled restart fails: §4.4) | phase `SETTLE`: RCS ullage 5 s when the engine needs settled propellant |
| Ignite | `Z` at `IGN IN 0` | at `ign in` = 0 |
| Burn | watch `rem`; MNV hold tracks the remaining vector | full throttle, tracks the vector |
| End | cut with `X` at 0; over/undershoot is yours | phase `TRIM`: throttle down so the last 2 s run at min throttle; cut when `rem` < 0.1 m/s or starts rising |
| Report | burn block shows `residual` | same + advisory `Manoeuvre 1 complete - residual 0.1 m/s` |

**Interrupting EXEC:** any attitude, throttle, `Z`/`X`, hold key or `G` disengages it in the same frame and acts
(HUD-§5 ascent rule). Warp, camera, map and node keys do not. `Space` disengages, except in the phase `STAGE`
(below), where it is the expected input. Disengaging never cuts the engine except `X`.

### 4.4 Burn alerts

| Case | Level | Text |
|---|---|---|
| Plan exceeds the vehicle | Caution (panel + on create) | `Manoeuvre 1 needs 3 412 m/s - 212 m/s more than the vehicle has (S3, S5)` |
| Plan crosses a stage | Advisory (panel) | `Burn continues on S5 after S3 runs dry - stage with SPACE` |
| Stage dry mid-burn, more needed | Caution | `S3 propellant depleted - 167 m/s of manoeuvre 1 remaining` · EXEC enters `STAGE`: holds attitude, status `Press SPACE to stage - program continues` |
| Long burn | Caution (panel) | `Burn 32m is 35% of the orbit - the result will differ from the plan; split it into two burns` |
| No ignitions left | Caution | `S3 VACUUM has no ignitions left - burn cannot start` |
| Unsettled restart | Caution | `S3 ignition failed - propellant unsettled; fire RCS forward first` |
| Off-vector at ignition | Advisory | `Ignition 6.2 deg off the manoeuvre vector` |
| Overburn | Caution | `Manoeuvre 1 overburnt by 14 m/s - plan a correction` |

## 5. The coast

### 5.1 Warp

- HUD-§4 ladder and limits stand. `;` warps to the next event (§3.6). Auto-drop to 1× at: ignition − lead,
  **SOI change**, pinned point − 10 s, atmosphere ceiling, 60 s before impact (HUD-§4, design §5).
- The ladder shows the **next event** under the rungs: `next: SOI Moon in 2d 14h` (`t.caption`) — why warp stops.

### 5.2 SOI change moment

| t | Response |
|---|---|
| −0 | warp at 1× (clock clamped); advisory `Entered Moon sphere of influence - orbit now relative to Moon` (exists) |
| 0 | ORBIT block body tag and every frame tag flip `Earth` → `Moon`, flash once (reduce-motion: none). Values recompute: hyperbolic rows `Pe`, `in`, `Inc`, `v∞ 0.91 km/s`, `Ap —`, `Per —`, `SOI exit in 1d 02h` |
| 0 | map: if focus is Vehicle the draw frame becomes the Moon, camera **keeps** its world framing for 0.6 s then eases to frame the Moon patch (reduce-motion: cut); if focus is a body, nothing moves |
| 0 | ADI ORB markers re-reference to the Moon (prograde jumps — expected; the advisory explains it) |

ORBIT block gains a permanent row `SOI  Moon in 2d 14h` / `SOI exit in …` / `—` (time to the next SOI change on
the current path).

### 5.3 Mid-course correction

Same tools, finer: a node on the coast at `Caps Lock` (0.1 m/s). While dragging, RESULT shows the change:
`Pe 112.4 km (Moon)  was 1 840.0` — 2 m/s moving lunar Pe by hundreds of km is the lesson.

## 6. Flight computer

### 6.1 One place: PROG chip + PROGRAM block

- The hold row's `ASCENT` chip (as built) becomes **`PROG [ASCENT v]`**: shows the **selected** program; click
  opens a list upward; `C` steps the selection; **`G` engages / disengages the selected program** (G keeps its
  meaning for ascent). Only one program runs.
- **Default selection** (re-evaluated when no program runs): on the pad or ascending in an atmosphere → ASCENT;
  a future node exists → EXEC; airless reference body with Pe below `descent_engage_pe_m` or ALT below the
  surface-frame ceiling → DESCENT. The player's manual choice holds until the context changes.
- **PROGRAM block** (right column, last) shows while a program is ARMED/ACTIVE/HOLD, or 5 s after REFUSED/DONE:

```
PROGRAM  DESCENT  ACTIVE                       G off
BRAKING > [APPROACH] > TERMINAL > CONTACT
site 0.42 km ahead · pitch-over done · HVR 2m 58s
```

Phases are words in a row, current one bracketed + `accent` underline (never colour alone).

### 6.2 Programs

| Program | Phases | Engage conditions (else REFUSED with the first failing reason) |
|---|---|---|
| ASCENT (exists) | as built | as built |
| EXEC | ORIENT → WAIT → (SETTLE) → BURN → (STAGE) → TRIM → CUT-OFF | a future node; an engine in the active or next stage with ignitions left; attitude authority |
| DESCENT | ARMED (`PDI in 4m 12s`) → BRAKING → APPROACH → TERMINAL → CONTACT → LANDED | airless reference body; Pe < 30 km above datum or already below 15 km; a throttleable engine with min throttle below hover throttle; local T/W ≥ 1.3 at full throttle; legs present |
| ENTRY (M5) | not listed until M5 | — |

| Refusal (examples, alert line, Advisory) |
|---|
| `EXEC unavailable - no manoeuvre planned` |
| `EXEC unavailable - manoeuvre 1 is in the past` |
| `EXEC unavailable - S3 VACUUM has no ignitions left` |
| `DESCENT unavailable - periapsis 98 km above datum (Moon); lower it below 30 km` |
| `DESCENT unavailable - T/W 1.12 (Moon) at full throttle; 1.30 needed` |
| `DESCENT unavailable - minimum throttle 40% exceeds hover throttle 31%` |
| `Programs unavailable - no attitude control` |

**Disengage:** `G`; any flight key (§4.3 rule); a program that finishes reports DONE with an advisory and leaves
the hold on STAB.

### 6.3 What is visible when

| Element | Default | Appears |
|---|---|---|
| Hold chips MNV, TGT, UP | hidden | MNV when a node exists; TGT when a target is set; UP below the surface-frame ceiling |
| TARGET block | hidden | target set |
| BURN block | hidden | a node exists (one line when far) |
| PROGRAM block | hidden | program not OFF, or 5 s after a refusal/finish |
| Landing column (§7) | hidden | airless body and below the surface-frame ceiling (Moon 15 km), or DESCENT engaged |
| Hint line (§10) | when hints are on | its trigger |

## 7. Lunar orbit, descent and landing

### 7.1 Landing configuration (16:9)

The atmosphere column (MACH/Q/AOA) does not apply on an airless body; the **surface column** takes its place in the
speed block. Nothing new covers the centre.

```
+-----------------------------------------------------------------------------------+
| T+ 3d 02:41:10   [CAUTION Legs stowed - 820 m above the terrain (Moon)]  ORBIT Moon |
|                                                                   PROGRAM DESCENT  |
|                                                                   [APPROACH]       |
|                     ( terrain, site ring + cross 0.42 km ahead )                  |
|      SPD SRF Moon        .---------.     RDR Moon              THR [|]  58%       |
|        41.2 m/s         /   \  /    \       812 m              TWR 1.79 Moon      |
|      VS  −18.4 m/s     |  --( W )--  |   ALT DATUM  2.41 km    HVR 2m 58s         |
|      HS   36.8 m/s     |    [X-ptr]  |   STOP 342 m [###----]  dv  612 m/s        |
|      TTI    41s         \     x     /    SITE 0.42 km  3 deg    LEGS  o o o o DOWN |
|                          '---------'                                              |
|        HOLD [OFF][STAB][PRO][RETRO][UP]...                     PROG [DESCENT v]   |
+-----------------------------------------------------------------------------------+
```

### 7.2 Instruments

| Element | Data (§12) | Unit / frame | Rule |
|---|---|---|---|
| `RDR` radar altitude | `surface.radar_alt_m` | m, height above the terrain directly below (local vertical) | becomes the **primary** altitude below 3 km on airless bodies (`radar_primary_alt_m`, body data); `ALT DATUM` drops to the secondary line; label flashes once on swap. Replaces the as-built `TER` row (ambiguous name) |
| `VS` | `vertical_speed_mps` | m/s signed, surface frame | `caution` when descending faster than `RDR / 10 s` below 500 m |
| `HS` | `surface.horizontal_speed_mps` | m/s, surface frame | — |
| `TTI` | `surface.time_to_impact_s` | ballistic (no thrust), terrain | `—` when no impact on the path |
| `STOP` + gauge | `surface.stop_height_m` | m: height lost nulling the surface velocity at full throttle, surface-retrograde, from now | gauge fill = STOP / RDR; ≥ 70% `caution` + diamond, ≥ 100% `warning` + square |
| Ignition latest | `surface.ignition_latest_s` | s until STOP = RDR on the coast | in the STOP row as `IGN in 14s` while the engine is off and an impact is predicted |
| Cross-pointer (ADI centre) | `surface.vel_body_fwd_mps`, `_lat_mps` | m/s in body axes | below 500 m RDR: two bars, ±10 m/s full scale (square-root), as the LM's X-pointer; tooltip gives numbers |
| ADI frame | as built | SRF auto below 15 km (Moon) | `RETRO` in SRF = surface retrograde; below 1 m/s surface speed it hands to `UP` with advisory `RETRO hold switched to UP - surface speed below 1 m/s` |
| `UP` hold | `Alt+9` | local vertical | for terminal descent by hand |
| `HVR` hover time | `surface.hover_time_s` | stage propellant / flow at hover throttle | `—` + caution if min throttle > hover throttle: `Cannot hover - minimum throttle gives T/W 1.42 (Moon)` |
| `dv` | current stage Δv | m/s vac | — |
| `SITE` | `site.range_m`, `site.slope_deg` | km/m along surface; deg | slope `caution` > 8°, `warning` > 12° (leg spec, reference §4.3) |
| `LEGS` | `legs[]` {state} | four glyphs in plan view: stowed short tick · deploying ring 50% · down ring · contact filled · bottomed/broken X; word `STOWED`/`DEPLOYING 6s`/`DOWN`/`CONTACT` | `U` deploys / stows |

### 7.3 World and map markers

| Marker | Glyph (vector painter, on terrain, constant px size) | When |
|---|---|---|
| Designated site | ring at the leg footprint's true size (Ø 11 m) + cross, `accent`; label `SITE 0.42 km` | a site exists |
| Reachable footprint | dashed ellipse `line.strong` on terrain | DESCENT in APPROACH |
| Ballistic impact | circled X (HUD-§3.3), `text.secondary` while STOP is safe, `warning` when not | impact predicted |
| Stop point | open circle with a horizontal bar, `marker`; label `STOP` | engine firing below 15 km: where surface speed reaches 0 at full throttle |
| Map | same glyphs on the Moon; ground track of the next revolution (`accent` 1 px) when a site is set; closest pass `crossrange 12.4 km in 1h 02m` | site set |

**Impact alert on airless descent:** the M1 `Impact predicted` warning is replaced below the surface-frame
ceiling by the honest risk: `WARNING Full thrust cannot stop above the terrain - impact in 18s at 64 m/s (Moon)`
when STOP ≥ RDR; otherwise silent (the marker stays).

### 7.4 Landing site (planning in orbit)

Map, focus Moon: click the surface → card `12.41° N 23.07° E` · `elevation −1 240 m` · `slope 4°` (sampled over
the footprint) · **`Sun 9° now, 21° in 1d`** (the lighting rule, reference §1.3) · `[Set as landing site  Y]`.
DESCENT targets it; without a site DESCENT lands **ahead on the current ground track** at the nearest point with
slope ≤ 8° and says so: `No site set - landing on track, 0.8 km beyond the braking point`.

### 7.5 Descent program

| Phase | What it does | What the player sees / can do |
|---|---|---|
| ARMED | waits for powered-descent ignition (PDI) computed for the site | `PDI in 4m 12s`; warp allowed to PDI − 60 s; auto-deploys legs at PDI − 30 s if stowed |
| BRAKING | engine-first gravity turn, near-full throttle | `RDR`, `HS` falling; `pitch-over at 2.5 km` |
| APPROACH | pitches up so the site is in view; follows a quadratic approach to `TERMINAL` gate (150 m RDR, < 3 m/s) | **redesignate:** arrows (flight view) move the site 100 m downrange/crossrange (`Alt` 500 m), or click on terrain; refused outside the footprint: `Site beyond reach - 1.8 km downrange, 1.2 km reachable` |
| TERMINAL | vertical descent at 1.5 m/s to the last 2 m, nulls HS | **throttle keys trim the descent rate** ±0.5 m/s per press (`ROD −1.0 m/s`) without disengaging (Apollo P66; §14.9); attitude keys disengage |
| CONTACT | first pad contact → engine cut | `CONTACT` |
| LANDED | settled | program DONE |

Take-over at any phase: any attitude key, `X`, `Z`, `Space`, a hold or `G` (TERMINAL: throttle keys excepted).
Abort to orbit is M5 (lunar ascent guidance).

### 7.6 Touchdown

| Moment | Response |
|---|---|
| First pad contact | `CONTACT` light: `nominal` chip, word, beside LEGS, within 1 frame; soft structure-borne thud; DESCENT cuts the engine; by hand the hint says `CONTACT - cut the engine (X)` the first time |
| Settled (all pads loaded, speed < 0.05 m/s for 2 s) | state **LANDED**: speed block shows `LANDED`, `TTI —`, warp unlocked to rails; advisory `Touchdown 1.4 m/s vertical, 0.3 m/s horizontal, tilt 3.2 deg - within leg limits (Moon)` |
| Hard | caution `Hard landing 3.6 m/s vertical - above the 3.0 m/s leg limit; leg 2 stroke bottomed` |
| Tip-over | warning `Vehicle tipping - tilt 27 deg, beyond the 24 deg tip angle on this slope` → if it falls, HUD-§2.5 vehicle-lost with cause `Tipped over on a 14 deg slope (Moon)` |
| Over the limit at contact | vehicle-lost cause `Surface impact at 9.4 m/s - leg limit 3.0 m/s (Moon)` |

Limits come from the contact model and leg data, never from UI constants (one home per number).

### 7.7 Camera

- **Ground-relative chase:** below 5 km RDR on an airless body, chase keeps the horizon level (camera up = local
  vertical) and trails the surface velocity heading, not the inertial one; eases over 1 s (reduce-motion: cut).
- **Down-look:** `V` cycle gains `DOWN` below 5 km RDR: from beside the descent stage, looking down past a leg at
  the site — the view a pilot lands by. Camera never goes below the terrain.

## 8. Map view additions

```
+-----------------------------------------------------------------------------------+
| T+ 03:10:41      [ADVISORY ...]                                      FOCUS Earth   |
| ...                                                  [Vehicle|Target|Node|Earth|Moon] |
| WARP x1 000 [...]  next: node 1 in 42m                ORBIT Earth  Ap Pe Inc SOI  |
|                          .  -  -  ( Moon ghost at SOI entry, 2d 14h )            |
|                     .  '      _ - ~ ~ - _   SOI Moon o                            |
|                  .'      _ -              o  Pe 112.4 km (Moon)                   |
|      (Moon now) o      /    dashed planned path                                  |
|                 .     |   .--.                 +-------------------------------+ |
|                  .    |  ( EA )--[+] node 1    | MANOEUVRE 1 of 1  NEXT         | |
|                   '.   \  '--'  112.3°         | ... (§3.4)                     | |
|                      ' - . _ _ _ . - '         +-------------------------------+ |
| |---| 100 000 km                                                                 |
| S3 100% dv 4 091  SPD 7 784.0 m/s ORB  (ADI)  ALT 198.0 km  BURN 1 in 42m  PROG EXEC |
+-----------------------------------------------------------------------------------+
```

| Item | Spec |
|---|---|
| Flight strip (HUD-§3.1) | adds the burn line (`BURN 1 in 42m` / `rem 1 872 m/s`) and the program word with phase; enough to fly EXEC from the map. As built §10 lists no strip: build it with this |
| Focus cycle | `Tab` / `` ` ``: Vehicle → Target → nodes in time order → Earth → Moon (absent items skipped); segmented control top right gains `Target` and `Node` |
| Zoom | `Home` frames the focused object's **whole drawn plan** (LEO + transfer + Moon patch at Earth focus ≈ 9e8 m). Zoom range as HUD-§3.5 |
| Reference grid | `F3`: off → ecliptic → focused body's equator; `line.subtle` polar grid, 30° spokes, labelled rings at 1-2-5 distances; fades above 70° elevation to edge-on. Default off |
| Apsides | `Ap`/`Pe` flags per patch, labelled with the body: `Pe 112.4 km (Moon)`; on planned paths in `text.primary` |
| Clutter | max 12 labels; priority vehicle > impact > selected node > next node > SOI points > CA > Pe at target > Ap/Pe > bodies > AN/DN > other nodes; glyphs within 16 px merge into a stack (`Pe · AN`) that expands on hover; LEO apsis labels hide when the orbit is < 40 px across (glyphs stay) |
| Pause | planning works fully while paused; the clock stays paused |

## 9. Key table additions (defaults, remappable)

Checked against HUD-§5 and the built `InputSystemControls`. `Shift` and `Ctrl` are throttle in flight and map, so
no planning chord uses them; `Alt` is a step modifier only with non-flight keys.

| Action | Key | View | Conflict check |
|---|---|---|---|
| Set / clear target (selected or hovered object) | `Y` | map | free in flight (assembly's `Y` is another map) |
| Add manoeuvre at the hovered/pinned point | `B`, double-click path | map | replaces HUD-§3.4 `N` (reserved: translation) |
| Delete selected node | `Del` (Mac: fn+delete) | map | `Backspace` stays camera reset |
| Node pro / retro · radial out / in | `↑`/`↓` · `→`/`←` | map | free |
| Node normal / anti-normal | `PgUp` / `PgDn` | map | free in flight |
| Node earlier / later (10 s) · −/+ 1 orbit | `[` / `]` · `-` / `=` | map | free |
| Step ×10 / ×0.1 | `Alt` / `Caps Lock` | map | Alt+arrows/brackets unbound; Caps = fine control (shared verb) |
| Warp to next event | `;` | both | free; sits with `,` `.` `/` |
| Hold local vertical (UP) | `Alt+9` | both | Alt+digit holds, 9 was free |
| Program: next selection · engage/disengage | `C` · `G` | both | `G` meaning widened (ascent still on G) |
| Landing legs deploy / stow | `U` | both | free in flight |
| Redesignate landing site | arrows (`Alt` ×5), click terrain | flight view, APPROACH | arrows are map-only elsewhere: one meaning per view |
| Descent rate trim (TERMINAL) | `L Shift` / `L Ctrl` | flight | the throttle keys, same physical sense |
| Map reference grid | `F3` | map | free in flight |
| Hint: dismiss current / show last | `F1` | both | free |
| Commit / cancel a field | `Enter` / `Esc` | map panel | `Esc` layered: field → selection → menu |

Reserved still: `R`, `I J K L H N` (RCS, translation — RCS lands in M4 per reference §7, keys as reserved),
`1`–`9`, `F5`/`F9`. Controller (later): node nudge on the d-pad + shoulders, program on a face button.

## 10. Teaching in the sandbox

**Hint line:** below the alert line, `text.secondary` on `bg.panel`, open `i` glyph + text + `[x]`; one at a
time; each shown **once per save** (flags in settings); setting *Hints on/off* (default on); `F1` dismisses /
recalls the last. Never during a WARNING; delayed while an engine fires unless it concerns the burn. ≤ 100 chars,
no exclamation marks, no second person imperatives where a fact will do.

| Trigger | Text |
|---|---|
| First target (Moon) | `The Moon moves about 13 deg a day. Plan to meet it where it will be in three days.` |
| First node | `Drag a handle to plan a burn. The dashed line is the result; nothing changes until you burn.` |
| First prograde node > 2 km/s from Earth orbit | `A burn raises the far side of the orbit. About 3 150 m/s from low orbit reaches the Moon's distance.` |
| First encounter in a plan | `Encounter: the path enters the Moon's sphere of influence. Pe (Moon) is the closest pass.` |
| First free return in a plan | `Free return: without another burn the Moon's gravity sends you back to Earth.` |
| First countdown | `Ignition comes before the node so that half the burn falls on each side of it.` |
| First SOI change | `Orbit now relative to the Moon. Speeds and altitudes are measured from the Moon.` |
| First hyperbolic arrival at Pe < 1 h | `On this path you pass the Moon and leave. Burn retrograde at Pe to be captured.` |
| First descent below 15 km | `No air to slow you. STOP is the height a full-thrust burn needs; keep it below RDR.` |
| First contact by hand | `CONTACT - cut the engine (X).` |

Glossary lines (hover, 400 ms) for every new label in this spec.

## 11. Not in M4, and hooks for M5

**Out:** docking, rendezvous tools (vehicle targets, `TGT` speed frame, relative-velocity markers), new vessel
switching UI (existing focus switching only), science, EVA, n-body, an automatic transfer/launch-window solver
(the player drags; reference §1.3 step 4), node undo stack, landing on Earth.

| M5 need | Hook left in M4 |
|---|---|
| Lunar ascent | PROG list slot; ASCENT parameterised by body |
| Return / TEI | targets include Earth; RESULT `Return Pe` row |
| Entry corridor | RESULT row becomes `Entry -6.4 deg (corridor -5.2 to -7.4)`; map ghost of the corridor on the Earth patch |
| ENTRY program | PROG slot, phases row format |
| Parachutes | LEGS-style chip row for `CHUTES` (armed, deploy limits) under the landing column slot |

## 12. Read models engineering must supply

All values SI, `double` in the model, formatted by the one formatter. Frames named per field.

| Read model | Fields |
|---|---|
| **Target** | `target.kind` {none, body, site}, `target.id`, `target.name`, `target.distance_m`, `target.rel_inclination_rad`, `target.phase_angle_rad` (nullable), `target.is_ref_body`, `target.rel_an_time_s`, `target.rel_dn_time_s`, `target.plane_change_dv_at_node_mps` |
| **Prediction** (extends M1) | `patches[]` {index, body_id, start_s, end_s, kind (ellipse/hyperbola/impact-ended), is_planned, after_node_index, samples (draw frame chosen by the view)}, `trajectory_sample(t, frame_body)`, `soi_events[]` {time_s, from_body, to_body}, `prediction.is_computing`, `prediction.patch_limit` |
| **Encounter** (per plan and per current path) | `encounter.kind` {soi, ca, none, impact}, `.body_id`, `.time_s`, `.ca_distance_m`, `.pe_alt_m`, `.inclination_rad` (target equator), `.is_retrograde`, `.v_inf_mps`, `.return_pe_alt_m` (nullable), `.is_free_return`, `.target_ghost_pos` (at time_s), `.vehicle_pos_at_ca` |
| **Plan / nodes** | `nodes[]` {id, index, time_s, patch_index, dv_prograde_mps, dv_normal_mps, dv_radial_mps, dv_mps, burn_s, burn_split[] {stage, dv_mps, burn_s}, ignition_lead_s, ignitions_left, finite_burn_loss_mps, burn_period_fraction, state, result {ap_alt_m, pe_alt_m, inc_rad, body_id, v_inf_mps, encounter}}, `plan.dv_available_mps`, `plan.shortfall_mps`, `plan.selected_node_id` |
| **Burn** | `burn.node_id`, `burn.time_to_ignition_s`, `burn.dv_remaining_mps`, `burn.remaining_dir` (ADI marker), `burn.time_left_s`, `burn.attitude_error_rad`, `burn.residual_mps`, `burn.is_firing` |
| **Flight computer** | `fc.selected`, `fc.programs[]` {id, available, refusal {kind, values}}, `fc.active` {id, state (off/armed/active/hold/done/refused), phase, phases[], status {kind, values}} — words from the UI text table, as alerts (HUD-§10) |
| **Surface** | `surface.radar_alt_m`, `surface.horizontal_speed_mps`, `surface.vel_body_fwd_mps`, `.vel_body_lat_mps`, `surface.time_to_impact_s`, `surface.impact_point` {lat_rad, lon_rad}, `surface.stop_height_m`, `surface.stop_point` {lat, lon}, `surface.ignition_latest_s`, `surface.hover_throttle`, `surface.hover_time_s`, `surface.is_airless`, `body.radar_primary_alt_m`, `body.descent_engage_pe_m` |
| **Site** | `site.lat_rad`, `.lon_rad`, `.elevation_m`, `.slope_rad` (footprint mean), `.sun_elevation_rad` now and `at(t)`, `.range_m`, `.bearing_rad`, `.footprint` (ellipse, APPROACH), `.crossrange_next_pass_m`, `.time_next_pass_s` |
| **Legs / contact** | `legs[]` {state (stowed/deploying/down/contact/bottomed/broken), deploy_s_left, stroke_frac}, `contact.first_contact`, `contact.landed`, `touchdown` {v_vert_mps, v_horiz_mps, tilt_rad, slope_rad, within_limits, limit_kind}, `tip.angle_rad`, `tip.limit_rad` |
| **Warp** (extends M1) | `warp.next_event` {kind, time_s, label_values} |

## 13. Edge cases

| Case | Behaviour |
|---|---|
| Paused | full planning; EXEC/DESCENT phases frozen; burn block `PAUSED` |
| Dragging at high warp | allowed; if the dragged node falls inside the lead, warp drops first |
| Node time passes at warp | warp drops at the lead (§3.6); if the player warped past manually: MISSED |
| Earlier edit kills a later node | INVALID state (§3.5), never silently deleted |
| Staging changes Δv | burn time, split, shortfall recompute in the same frame |
| Landed | `[Add manoeuvre]` disabled: `Landed - no trajectory`; target and site kept |
| Vehicle lost | nodes and program cleared; target kept for revert |
| Vehicle splits under a program | continues on the controlled part if conditions hold, else REFUSED with reason |

## 14. Producer defaults (my recommendation; GM may overturn)

1. **Gizmo = rate control** (spring handle) plus wheel/keys/numeric for precision — covers 0.1 to 3 000 m/s.
2. **Patches shown: current + 3** (setting 1–6) — the free return needs three.
3. **Draw frame follows the map focus** — the kink in Earth's frame is the honest patched-conic picture.
4. **Ignition lead = time for half the Δv**, not half the burn time.
5. **One program key**: `G` engages the selected program, `C` selects; default selection by context.
6. **No node undo stack** in M4; `[Reset]` zeroes a node.
7. **EXEC does not auto-stage**: enters `STAGE` and waits for `Space` — staging in this vehicle drops a lander.
8. **Radar altitude is always available** (no radar part check) until the comms/systems pass of M6.
9. **TERMINAL descent-rate trim on the throttle keys** without disengaging (Apollo P66) — lets the pilot land
   with the program as a safety net; all other keys disengage.
10. **Impact warning on airless descent replaced by the STOP-based warning** (§7.3).
11. **Landing site is a target kind**, chosen in the map with Sun elevation shown.
12. **`;` warp-to-next-event** for nodes and SOI; SOI still drops to 1× (design §5).
13. **Hints on by default, each once per save**, `F1`.
14. **Reference grid off by default.**
15. **Slope thresholds:** caution > 8°, warning > 12° (leg spec).
16. **`TER` row renamed `RDR`** and promoted below 3 km.

## 15. Review checklist (gate 6)

1. Plan a TLI from LEO by dragging only: encounter appears; `Pe (Moon)` updates within 100 ms of each drag step.
2. Free return visible at Earth focus (kinked loop) and Moon focus (hyperbola); `Return Pe (Earth)` reads.
3. Every RESULT value has a unit and a body; no `NaN`, `0` for unknown, or code text anywhere.
4. Gizmo handles match the ADI glyphs; fine steps of 0.1 m/s reachable by wheel, keys and typing.
5. Burn countdown starts at half-Δv lead; EXEC orients, settles, burns, trims, reports residual < 0.5 m/s.
6. Any flight key takes over EXEC/DESCENT in the same frame; `Space` in `STAGE` continues the program.
7. Warp to node and to SOI arrives at 1× with no overshoot; ladder shows `next:`.
8. SOI change: tags flip, hyperbolic orbit rows correct, advisory once, camera keeps its framing.
9. Landing column replaces the atmosphere column; nothing new in the top-centre third; the limb is clear.
10. STOP gauge and `IGN in` agree with a hand calculation at 15 km (v, a, g Moon).
11. DESCENT from 100 × 15 km to touchdown with one redesignation; refusal reasons readable.
12. Touchdown report matches the contact model values; hard landing and tip-over name their causes.
13. Map at Earth–Moon scale: ≤ 12 labels, merges expand on hover, nothing drawn through bodies.
14. Colour-blind pass (deuteranopia filter): patches, states, legs and alerts read by shape and word.
15. Reduce-motion: no spring, flash or camera ease; hints dismiss and stay dismissed.

## 16. As built (Sprint 4 T5: §2–§5, §8; T9 review; T6: §4, §6, §7)

- **Planning (T5/T9):** `IPlanningReadModel` re-predicts on a new plan revision, target, body, situation or drag, every 0.25 s
  off rails, or past a patch end or node; tunables on `PlanningSettings.asset`. Map as §3.3/§8 (16 px merge **hides**, no
  stack); gizmo and panel as §3.2/§3.4 (`ign N left`, no `[Pin]`, `Tab` cycles focus). HUD TARGET adds REL AN/DN with the
  plane-change Δv; ORBIT gains `v∞`, `SOI`; ladder `next:`. `KEYS TO FIELD` holds every key in one place (`UiGatedInput`).
  Prediction is synchronous (drag 0.37 ms, move 0.47 ms; `IsComputing` false). Not yet: SOI camera ease, phase arc, glossary.
- **PROG (T6):** chip `PROG [EXEC]` + list (click): each program with Core's refusal worded; `C` steps, `G` engages; the
  choice holds until Core's default changes. PROGRAM block: program, state, phase row (current `[BRACKETED]` + underline),
  status line from `ProgramStatusKind` numbers, refusal/ending with its numbers for 5 s (`HudSettings`), a take-over note
  built from Core's take-over rule (inputs that pass in the phase; trim step from settings); `G` re-engages DESCENT in the
  phase the state calls for (T11), not ARMED.
- **Burn (T6):** the line shows the **planned Δv until the burn begins and Δv to go after** (`BurnDeltaVDisplay`): under EXEC
  Core's to-go is energy-equivalent ((ε_target − ε)/|v|; 3,802 vs 3,160 m/s before the TLI). Burning: bar (to go / planned),
  time left (Core's at thrust), `ERR` (also in the countdown); `STAGE - press SPACE` in EXEC's STAGE; `residual` from EXEC's
  report for 5 s. ADI marker and MNV: Core's remaining vector under EXEC, Core's burn record by hand (a take-over continues the count). Map nodes:
  BURNING accent filled, DONE nominal; node panel `[Execute G]`.
- **Landing (T6):** surface column (HS, TTI) replaces air rows on an airless body below its ceiling or under DESCENT; `TER`
  is now `RDR`, primary below 3 km (`HudSettings`, one value for all airless bodies, not per body). Landing block: STOP +
  gauge (hidden while Core says not applicable: all powered descent; no braking stop cue, by design), `IGN in`, HVR, SITE (slope caution 8°, warning at the contact model's
  limit), LEGS plan-view glyphs + word, CONTACT chip; cross-pointer below 500 m; `U` toggles legs (one step's gear command).
  Alerts: STOP warning replaces impact below the ceiling; legs stowed < 1 km; tipping (live tip angle); touchdown advisory /
  hard landing (first cause + limit, bottomed leg) / tipped. **Not:** tilt in the landing advisory (LANDED line has it),
  `CONTACT - cut the engine` hint, vehicle-lost line naming the leg limit, stop point/impact markers on terrain.
- **Site (T6):** world mark = ring (vehicle's widest part as footprint) + cross + `SITE 0.42 km`, dashed reach ring in
  APPROACH; arrows ±100 m (Alt 500) via Core, adding up to the footprint edge; refusals (and map site edits past ARMED) on the alert line. Map: `SITE` glyph; site
  card (lat/lon, elevation, slope, Sun now/at the pass, range, bearing, crossrange, footprint ±). Sites are data
  (`PlanningSettings` named sites; object card `[Set landing site]`). **Not:** clicking the surface to pick a site, the
  footprint ellipse and ground track on the map.
- **Camera (T6):** below 5 km RDR on an airless body the chase bearing follows the surface heading (1 s ease); `V` adds
  `DOWN`; the camera stays 2 m above the terrain (`CameraRigSettings`). Hints (§10) not built.
