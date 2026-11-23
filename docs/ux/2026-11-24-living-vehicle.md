# The Living Vehicle — Power, Life Support, Comms, RCS, Saves, Settings — UX Spec

- **Date:** 2026-11-24 · **Status:** v1 for M6 (Sprint 6 T3 → T6) · **Build:** UI Toolkit, cockpit displays as RenderTextures
- **Designs for** the M6 brief (`docs/specs/2026-11-24-m6-living-vehicle-brief.md`, **B-§n**) with the producer's decisions
  (`docs/plans/2026-11-25-sprint-6-living-vehicle.md`). **Inherits** HUD-§n (`2026-11-20-flight-hud-and-map.md`), PL-§n
  (`…-planning-and-landing.md`), RE-§n (`…-return-and-entry.md`), AS-§n (`…-vehicle-assembly.md`) and the Sprint 5 UX gate
  outcomes (vehicle-lost panel, summary layout, hint rules, ≥ 12 px at 1080p, fixed centre cluster). Every threshold is
  Core data from the brief; the UI holds none. Text uses ASCII `O2`, `CO2`, `H2O` (no subscript glyphs in the token fonts).

## 1. Principles → pillars

One quiet line while healthy, rows only when something needs you (Awe, Serious). Every resource as **time to its
consequence** (Legible). Alerts name cause and fix (Honest). New controls are keys; warp stops before harm (Pilot's
hands). The hall shows whether the systems close for the target (Scales with skill).

## 2. SYSTEMS block (flight HUD and map)

### 2.1 Place — left column, under the clock/warp block

The right column, entry column and centre cluster are full; the left column between the warp block (ends y ≈ 138
at 1080p) and STAGES (y ≈ 965) is empty in every `mission_round_trip` frame. SYSTEMS sits there: **x 24,
y = warp block bottom + 12, width 396** (the clock block's), `bg.panel` plate, 8/12 padding. Collapsed 30 px; expanded ≤ 220 px. 16:10: same anchor, the gap below grows.
Ultrawide: inside the 16:9 HUD box. Map: same place (the map keeps clock/warp top left). Type: labels `t.label`,
values `t.value` mono (≥ 12 px at 1080p); rows ≤ 46 mono characters after the label.

### 2.2 Collapsed (default)

```
SYSTEMS  PWR 96%  LiOH 4d 23h  RCS 312 kg  LOW
```

| Field | Shows | Source |
|---|---|---|
| `PWR` | state of charge of the bus, 0 dp; `GND` on ground power; `DEAD` | `power.soc`, `.ground`, `.bus_up` |
| life support | the **first** of O2, water and LiOH to run out: its name and time | `life.first_empty_s`, `.first_kind` |
| `RCS` | propellant of the host now supplying torque | `rcs.active_host.kg` |
| link | tier `HIGH` / `LOW` / `NONE`, or `LOS 32m` (time to AOS) | `comms.tier`, `.aos_in_s` |

Quiet (HUD-§2.4): 40 %. A field at caution/warning takes its colour + shape and never recedes.

### 2.3 Expanded (`F6`, click the header, or pinned rows)

```
SYSTEMS                                         F6
PWR   [#########|-] 96%  +1.24 kW  full in 42m
      SUN  wings 2/2 tracking 4.16 kW  shadow in 12m
CABIN CO2 0.4 kPa  O2 21.0 kPa  2 crew
      O2 15.4 kg 9d 04h      H2O 40.6 kg 6d 18h
      LiOH 15.9 kg 4d 23h    food 19.2 kg 5d 08h
RCS   S11 RETURN 312 kg  10.6 kg/d  DB 2.0
      capsule 60 kg SEALED until separation
COMMS LOW omni  Canberra  LOS in 46m
      light time 1.28 s  HGA STOWED  TRACKED
```

| Row | Variants (exact) | Rule |
|---|---|---|
| PWR bar | 80 px, ticks at the 10 % floor and 20 % restart (B-§1) | fill = SoC; the floor tick teaches "empty" is 10 %, not 0 |
| PWR value | `+1.24 kW  full in 42m` · `−1.30 kW  min 84% this orbit` · `−1.60 kW  empty in 3h 40m` · `ground power` · `DEAD  restarts at 20% in sunlight` | net = generation − load. **`empty` = the 10 % floor (bus dead)**, from Core's sun/shadow segment walk (B-§1), never the current rate. At ≥ 1 000×: `min 84% / orbit` (no strobing) |
| Source | `SUN  wings 2/2 tracking 4.16 kW  shadow in 12m` · `SHADOW (Moon)  sunrise in 34m` · `wings STOWED` · `wings DEPLOYING 18s` · `wings STOWING 22s` · `Sun 8 deg off the wings  0.29 kW` · surface `Sun 12 deg  wings 0.79 of 4.16 kW` | `off the wings` when sin ψ < 0.5: the edge-on lesson |
| CABIN | `CO2 0.4 kPa  O2 21.0 kPa  2 crew` | cabin partial pressures, kPa 1 dp; CO2 is the clock that kills first (B-§2) |
| Pools | `O2`, `H2O`, `LiOH`, `food`: kg + time to empty | include sealed capsule reserves (they open for life support, B-§2); hover splits them |
| RCS | `<host> <kg>  <rate> kg/d  DB <deg>`; line 2 the sealed capsule | Core's hold rate at this dead-band and mass (B-§5); `slewing` during a slew |
| COMMS | `HIGH HGA` / `LOW omni` / `LOS  behind the Moon  AOS in 32m` / `LOS  no station in view  AOS in 1h 12m`; line 2 `light time 1.28 s`, HGA state, `TRACKED`/`ONBOARD` | tiers only (B-§3); no data rate: nothing is gated on it |

HGA states: `STOWED` · `DEPLOYING 12s` · `ACQUIRING 22s` · `TRACKING` · `Earth outside HGA field - omni`.

### 2.4 Pinning (auto-expand without clutter)

Collapsed stays the default; a **row** (not the whole block) pins under the collapsed line when:

| Condition | Pins | For |
|---|---|---|
| Any field at caution or warning | its row | while true (never recedes) |
| Shadow entry / exit, warp ≤ 100× | PWR source row | 10 s |
| LOS / AOS, warp ≤ 100× | COMMS row | 10 s |
| Wings / HGA moving · dead-band change | that row | until done · 10 s |

`F6` expands all; a second `F6` collapses (pinned rows stay).

### 2.5 By regime

| Regime | SYSTEMS |
|---|---|
| Pad | `PWR GND`; COMMS `PAD umbilical` (§17.3); no alerts |
| Ascent to TLI cut-off | collapsed; `wings STOWED` is expected, not a caution (§5.1 actionability rule) |
| Coasts, Earth and lunar orbit | collapsed + pins; at ≥ 1 000× per-orbit minimum |
| Landed (Moon) | as coast; the source row reads Sun elevation and the wings' share (heading lesson, §13) |
| Entry (EI − 30 min → splashdown) | **collapsed line only; only warnings pin.** The entry column is untouched; capsule RCS stays in the stage row (`S13 CAPSULE · no main engine · RCS 54 kg`, gate S7) |
| Map | collapsed line + pins, same place |
| Cockpit | hidden (right display, §9) unless the bus is dead or a warning is active |

### 2.6 Formatter additions (one home, extends HUD-§7 / AS-§14)

Power kW 2 dp signed; energy kWh 1 dp; SoC % 0 dp; consumable mass < 100 kg 1 dp; partial pressure kPa 1 dp;
propellant rate kg/d 1 dp (kg/h 1 dp ≥ 24 kg/d); dead-band deg 1 dp; light time s 2 dp; design endurance `12.2 d`
(1 dp, hall only). Times use the existing time-to family.

## 3. Map

| Element | Drawing | Rule |
|---|---|---|
| Shadow arc | a **side rail** 5 px inside the path (toward the body), 3 px solid `line.strong` | Earth and Moon shadow (B-§1 cylinder) on the current path and the planned path; the path keeps its own style |
| LOS arc | side rail 5 px outside the path, 1.5 px dotted 2/4 `text.secondary` | Moon occultation and no-station spans (B-§3) |
| Shadow entry / exit | half-filled circle 10 px | label only on the next one: `Shadow in 12m` / `Sunrise in 34m` |
| LOS / AOS | small flag glyph, word inside | label only on the next one: `LOS in 4m` / `AOS in 32m` |
| ORBIT block header | `ORBIT Moon · TRACKED` / `· ONBOARD` | B-§4 label; hover: `TRACKED: measured from the ground. ONBOARD: own navigation. Same accuracy here.` |
| Node panel | advisory row `Ignition in LOS (behind the Moon) and in shadow - flown on board` | when the ignition falls in an arc |

Labels rank below Ap/Pe, above bodies (PL-§8). Rail hover: `In shadow 46m 30s (Moon) · battery 96% → 84%`.

**Next-event line** (warp block, PL-§5.1): earliest event as today; if the earliest is not a warp stop and a resource
stop (§7) exists, a second clause names it: `next: eclipse (Moon) in 12m · stop: battery empty in 1h 12m`. Phrases:
`eclipse (Earth|Moon)`, `sunrise`, `LOS`, `AOS`, `battery empty`, `bus restart`, `LiOH empty`, `O2 supply empty`,
`water empty`, `CO2 2.0 kPa`, `cabin O2 15 kPa`, `S11 RETURN RCS 25%`. ≤ 60 characters; the first clause drops if over.

## 4. Controls

Every letter is bound or reserved (HUD-§5, PL-§9, RE-§13, `InputSystemControls`), so new controls take `Alt` + a
**non-flight** letter (never with W S A D Q E Z X T G) or an F-key.

| Action | Key | Prompt / tooltip | Check |
|---|---|---|---|
| Solar wings deploy / stow | `Alt+U` | `Alt+U  deploy solar wings` / `stow solar wings` | `U` = legs: the deployables family; Alt+U unbound |
| High-gain antenna deploy / stow | `Alt+H` | `Alt+H  deploy high-gain antenna` | `H` stays reserved for translation; the chord is free |
| Dead-band cycle AUTO → 0.5 → 0.1 TIGHT → 5.0 WIDE → AUTO | `Alt+B` | chip `DB AUTO 2.0` | `B` adds a node in the map; Alt+B unbound in both views |
| SYSTEMS expand / collapse | `F6` | header `F6` | free in flight and map (F6 is an assembly overlay: other view) |
| Quicksave · load latest save | `F5` · `F9` | §11 | the reserved pair |

- **Dead-band chip** in the hold row after the holds: `DB AUTO 2.0` (coasting) / `DB AUTO 0.5` (ORIENT, EXEC, any held
  marker during a burn, B-§5), `DB 0.5`, `DB 0.1 TIGHT` (`caution` diamond: it is a cost), `DB 5.0 WIDE`. Click = `Alt+B`.
  Hover: `Dead-band: drift allowed before the thrusters fire. 0.1 deg costs about 20 times 2 deg.`
- **Deploy refusals** (advisory, alert line): `Solar wings stay stowed - 0.88 g above their 0.5 g limit` ·
  `Solar wings cannot move - no power (bus dead)` · `High-gain antenna stays stowed - 0.88 g above its limit`.
- **Not provided** (no control that cannot change an outcome): *HGA pointing* — it locks by itself and HIGH gates
  nothing (B-§3); *power saving* — no switchable loads in the brief; stowing the HGA (120 W) is the only shed, its
  tooltip says so; *RCS enable/isolation* — hold OFF (`Alt+0`) already stops all use; the capsule seal is §17.1.

## 5. Alerts

Levels and shapes as HUD-§2.5; ≤ 72 characters; numbers from Core.

### 5.1 Rules

1. **Actionability:** a power caution posts only when the player can act (thrust 0 and acceleration under the wing
   limit, or wings deployed). During ascent and burns the row turns caution without an alert-line post.
2. **Relevance:** from EI − 30 min to splashdown, cautions whose consequence falls after splashdown + 4 h (the
   brief's recovery margin) stay in the row; warnings always post.
3. **Leads:** cautions at 24 h before a consequence, warnings at 1 h (B-§2 warp drops). A consequence first predicted
   inside a lead posts at once at that lead's level.

### 5.2 Power

| Case | Level | Text |
|---|---|---|
| Bus dead < 24 h, wings stowed | Caution | `Battery empty in 3h 40m - solar wings stowed; deploy them (Alt+U)` |
| … wings edge-on | Caution | `Battery empty in 3h 40m - Sun 8 deg off the wings; turn across it` |
| … load above generation | Caution | `Battery empty in 5h 12m - load 2.55 kW, wings give 2.10 kW` |
| … capsule alone | Caution | `Capsule battery empty in 3h 50m - no wings; entry in 1h 12m` |
| < 1 h (any cause) | Warning | `Battery empty in 52m - then no RCS, engines or CO2 removal` |
| Bus dead | Warning, sticky | `Bus dead - battery 10%; RCS, engines, programs, comms off` |
| Bus restored | Advisory | `Bus restored at 20% - RCS and programs available, plans kept` |
| Wings deployed, thrust would exceed limit | Caution (node panel + at ignition) | `Solar wings out - burn peaks 0.88 g, limit 0.5 g; stow or 35% thrust` |
| Over the limit now | Warning | `Solar wings at 0.62 g - limit 0.5 g; stow (Alt+U) or throttle down` |
| Wing lost (Core's outcome, §17.4) | Caution | `Solar wing 2 torn off at 0.62 g - generation now 2.08 kW` |

**Bus dead, what the player sees** (B-§1 list): holds row greyed `NO POWER`; PROGRAM block `EXEC HALTED - no power ·
plan kept`; throttle refused with the flash `NO POWER`; stage prompt `SPACE  no power - pyros only` (separation
pyros and chutes keep their own batteries); cockpit displays and lamps dark (§9); SYSTEMS pins PWR and CABIN.
The HUD itself stays: it is the player's instrument, not the crew's (§20.3).

### 5.3 Life support

| Case | Level | Text |
|---|---|---|
| LiOH / O2 / water empty < 24 h | Caution | `LiOH runs out in 23h 10m - CO2 then rises 0.6 kPa an hour` · `Oxygen runs out in 22h 40m - cabin O2 then falls 0.65 kPa an hour` · `Water runs out in 21h - crew impaired a day later` |
| … < 1 h | Warning | same words, `in 52m` |
| Food runs out (outside entry) | Advisory, once | `Food runs out in 20h - no effect for weeks` |
| CO2 removal stopped | Caution | `CO2 removal stopped - bus dead; cabin CO2 rising 0.6 kPa an hour` / `- LiOH exhausted; …` |
| CO2 1.0 kPa | Caution | `Cabin CO2 1.0 kPa - symptoms; crew incapacitated at 8.0 in 11h 36m` |
| CO2 2.0 / 4.0 kPa | Warning | `Cabin CO2 2.0 kPa - crew impaired; incapacitated in 9h 56m` · `Cabin CO2 4.0 kPa - severe; crew incapacitated in 6h 36m` |
| O2 supply empty | Caution | `Oxygen supply empty - cabin O2 21.0 kPa, falling 0.65 kPa an hour` |
| Cabin O2 15 kPa | Warning | `Cabin O2 15 kPa - crew impaired; incapacitated in 7h 41m` |
| Water empty / 1 day | Caution / Warning | `Water supply empty - crew impaired in 1 day, lost in 3` · `No water for a day - crew impaired; lost in 2 days` |
| Capsule reserve opened | Advisory | `Service oxygen empty - capsule reserve opened, 5.0 kg (2d 23h)` |
| Skip-out with a short consumable | Caution | `Capsule LiOH lasts 22h - next entry in 1d 06h; CO2 rises first` |

Thresholds: CO2 1 / 2 / 4 / 8 kPa, cabin O2 15 / 10 kPa, water 1 / 3 d (B-§2 consequences table).

### 5.4 RCS (replaces RE-§8.2's 20 % row with B-§5's 25 % / 10 %)

| Case | Level | Text |
|---|---|---|
| Host 25 % | Caution | `S11 RETURN RCS 25% - 100 kg, 9d 10h at 10.6 kg/d (DB 2.0)` |
| Host 10 % | Warning | `S11 RETURN RCS 10% - 40 kg; holds stop when it is empty` |
| Host empty | Warning | `S11 RETURN RCS empty - no attitude control; holds released` |
| Capsule 25 % | Caution | `Capsule RCS 25% - 15 kg; bank control will run short` |
| Dead-band change | Advisory | `Dead-band 0.1 deg - 212 kg/d from S11 RETURN (2.0 deg: 10.6)` |
| … empties before the next planned event | Caution | `Dead-band 0.1 deg empties S11 RETURN RCS in 1d 14h - EI in 2d 16h` |

### 5.5 Comms (crewed: informational only)

- **No nagging:** an advisory only for the **first** LOS and AOS per body per flight, never above 100×; after that
  row pin, map rails, cockpit stamp. `Loss of signal - Earth behind the Moon; AOS in 46m` ·
  `Signal acquired - Madrid, light time 1.28 s` · `Loss of signal - no station in view; AOS in 1h 12m`.
- Entry blackout: only if Core supplies it (B-§3 Rec.); row `LOS  plasma blackout`, no alert.

## 6. The three named failures, as the player meets them

### 6.1 Wings left stowed or edge-on after TLI (B-§8 case 1)

| When | Sees | Can still |
|---|---|---|
| TLI cut-off (T+ ≈ 2h, SoC ≈ 68 %) | hint #1; PWR `−1.60 kW  empty in 3h 40m`; the §5.2 caution; warp stops | `Alt+U`: full recovery (100 % in 2 h) |
| Edge-on variant | `Sun 8 deg off the wings  0.29 kW`; caution `… turn across it` | turn so the Sun is across the booms |
| bus dead − 1 h | Warning `Battery empty in 1h 00m - …`; warp stops | deploy; after this the deploy may not finish |
| T+ 5h 33m bus dead | sticky warning; cockpit goes dark; RCS off, slow tumble; `CO2 removal stopped - bus dead …` | **stowed: nothing** (a stowed wing cannot deploy). Edge-on: the bus restarts at 20 % if the tumble brings the Sun across the wings |
| +1 h / +2.6 h / +6 h | CO2 1 / 2 / 4 kPa alerts, warp stops at each | load a save |
| T+ ≈ 18h | crew-lost panel (§6.4) | load, revert |

### 6.2 Separating too early (case 2)

The jettison confirm (gate B1: any stage with > 1 % propellant asks twice) carries the capsule's power verdict from
Core (`capsule_alone.bus_dead_before_ei`, `.recovery_soc`):

| Separation | Second-press prompt | Level |
|---|---|---|
| EI − 1h 50m or later | `SPACE again to drop S11 RETURN - 660 m/s unused` | caution (B1) |
| EI − 4h 00m … − 1h 50m | `SPACE again to drop S11 RETURN - capsule power short of 4 h recovery` | caution |
| Before EI − 4h 00m | `SPACE again to drop S11 RETURN - capsule power ends 1h 10m before EI` | warning |

After: §5.2 capsule alerts; nothing restores power (the wings left with S11). Bus dead before EI: no bank control,
lift vector frozen; the skip-out or over-g cues follow and the end panel names the chain: `… - capsule bus failed 22m before EI (separated at EI − 4h 22m)`.

### 6.3 Tight dead-band at warp (case 3)

| When | Sees | Can still |
|---|---|---|
| `Alt+B` to 0.1 on the return coast | chip `DB 0.1 TIGHT` caution; RCS row pins `212 kg/d`; caution `Dead-band 0.1 deg empties S11 RETURN RCS in 1d 14h - EI in 2d 16h` | `Alt+B` again |
| warp | `next: … · stop: S11 RETURN RCS 25% in 22h`; stops at 25 %, 10 % | widen to 2.0 or 5.0, or hold OFF |
| empty | warning, holds released; capsule stays sealed (§17.1) | drift to EI; capsule RCS intact for entry |
| On the capsule alone | `65.0 kg/h`; caution `… empties capsule RCS in 55m - EI in 1h 10m` | widen; RCS for bank control saved |

### 6.4 Crew-lost panel (sibling of the gate's vehicle-lost panel)

HUD hides; centred panel, same size, type and buttons as vehicle lost; the world runs at 1×; the vehicle stays intact.

```
CREW LOST                                              LV-9 · capsule, 2 crew
Cabin CO2 reached 8.0 kPa at T+ 18h 09m - removal stopped when the bus
failed at T+ 5h 33m; the solar wings were stowed
BUS DEAD  T+ 5h 33m      CO2 8.0 kPa (limit)      LAST SAVE  TLI cut-off, 16h ago
[Load latest save: TLI cut-off  F9]  [Load…]  [Revert to launch  F10]  [Return to the hall]
```

| Cause | Cause line (Core supplies the chain) |
|---|---|
| CO2, bus | `Cabin CO2 reached 8.0 kPa at T+ … - removal stopped when the bus failed at T+ …; <bus cause>` |
| CO2, LiOH | `Cabin CO2 reached 8.0 kPa - LiOH ran out at T+ …; nothing removed CO2 for 12h 36m` |
| O2 | `Cabin oxygen fell to 10 kPa - the oxygen supply ran out at T+ …` |
| Water | `Three days without water - the supply ran out at T+ …` |

Bus causes: `the solar wings were stowed` · `the wings were edge-on to the Sun` · `load exceeded generation` · `the capsule
was on its battery alone`. Line wraps at the panel width (≤ 2 lines, gate S14). Vehicle destroyed and crew lost at once:
vehicle lost wins.

## 7. Warp

**Stops** (Core events, B Finding 1; the clock clamps, never overshoots):

| Consequence | Stops at |
|---|---|
| Bus dead | 24 h, 1 h, at; bus restart |
| O2 / water / LiOH empty | 24 h, 1 h, at |
| CO2 | 1 / 2 / 4 kPa; 1 h before 8 kPa |
| Cabin O2 | 15 kPa; 1 h before 10 kPa |
| Water consequence | 1 d after empty; 1 h before 3 d |
| RCS per host | 25 %, 10 %, empty |
| Food, shadow, sunrise, LOS, AOS | **no stop** (would stop every orbit) |

- **Reason text** under the ladder for 5 s after a stop, in the alert's colour and shape: `warp stopped - battery empty
  in 1h 00m` · `warp stopped - LiOH empty in 23h 59m` · `warp stopped - cabin CO2 2.0 kPa` · `warp stopped - S11 RETURN
  RCS 25%`. Then the next-event line.
- **`;`** targets resource stops like any event, arriving at 1× at the stop; pass-through events are not targets.
- **Never silent:** every crew-lost consequence has a 1 h stop with a warning first. Wings or HGA moving cap warp at
  4× (`max 4x - solar wings deploying`).

## 8. Assembly hall

### 8.1 SYSTEMS section (engineering column, between BUDGET and STAGES; collapsible, rows ≤ 40 characters)

Stock LV-9, target `Lunar landing and return`:

```
SYSTEMS  2 crew · target 7.0 d          READY
POWER  wings 4.16 kW · load 1.60 kW
       battery 10.5 kWh · 5h 36m alone
       longest shadow 47m (LLO): −12%
       stowed to TLI: lowest 68%
       capsule alone: 45% after recovery
LIFE   13.7 d (water first) · need 7.0
       O2 16.1  H2O 13.7  LiOH 14.1  food 12.2
RCS    S4 CORE 300 · S7 TLI 150 kg
       S11 RETURN 400 · capsule 60 kg
COMMS  omni + HGA · Moon: LOW / HIGH
```

- Crew = command seats (ADR-0017). Endurance = min(O2, water, LiOH); food apart (no consequence in a slice mission).
  Duration and phases (stowed to TLI cut-off, separation EI − 15 min, 4 h recovery: B-§8) are target data. Stage labels
  as built (brief S2 = `S4 CORE`, S3 = `S7 TLI`: engineer to confirm). Hover: each row's formula in words. Targets
  without a duration: endurance only.

### 8.2 Checklist items (AS-§9; none blocks launch — the sandbox lets a player fly a short design)

| Check | Level | Text |
|---|---|---|
| Endurance < target duration | Caution | `Life support lasts 5.4 d (LiOH first) - the target takes 7.0 d` |
| Endurance < duration + 30 % (§20.4) | Advisory | `Life support margin 1.2 d over the 7.0 d target (LiOH first)` |
| Generation < the target's worst orbit | Caution | `Solar wings give 2.10 kW; lunar orbits need 2.76 kW - battery drains` |
| No generation, target longer than the battery | Caution | `No solar wings - the battery lasts 5h 36m; the target takes 7.0 d` |
| Longest shadow exceeds the battery | Caution | `Longest shadow (LLO, 47m) needs 1.30 kWh - battery holds 0.9 kWh` |
| Lowest SoC to TLI < 20 % | Caution | `On battery to TLI: lowest 12% - the bus fails at 10%` |
| Capsule dead before 4 h of recovery | Caution | `Capsule power ends 1h 10m into recovery (separated at EI − 15 min)` |
| Thrusters with no MMH/NTO | Caution | `S11 RETURN thrusters have no MMH/NTO - no attitude control on it` |
| Crewed, no transceiver | Advisory | `No transceiver - no ground contact; the crew flies on` |
| Uncrewed, no link at the target | Caution | `No antenna reaches the Moon - the vehicle cannot be commanded there` |

LV-9 shows `READY` with none of these.

## 9. Cockpit (read-only, RE-§11.6)

- **Right display:** `SYSTEMS` in coasts and landed; `TELEMETRY` in burns, ascent, descent; entry page from EI − 30 min.
  A systems caution brings SYSTEMS forward except in burns and entry. No page keys.

```
SYSTEMS
PWR   96%  +1.24 kW  full 42m
SUN   wings 2/2  shadow in 12m
CO2   0.4 kPa   O2 21.0 kPa
LS    LiOH 4d 23h first
RCS   S11 312 kg  DB 2.0
COMM  LOW Canberra  LOS 46m
[BUS] [CO2] [O2] [H2O] [RCS] [COMM]
```

- **Annunciators** on the display's last line (no new geometry): dark grey when clear, `caution` + diamond or
  `warning` + square when lit. `MASTER CAUTION` / `MASTER ALARM` light with any caution / warning (RE-§11.2).
- **LOS:** COMMS line `LOS · AOS in 22m` (RE-§21 hook); crewed data is never stale.
- **Bus dead:** all three displays, lamps and the event timer go dark; only the windows remain. The minimal overlay
  then adds the SYSTEMS block and alert line.

## 10. Mission summary additions (gate B9 layout)

Three lines after `EARTH`; the panel grows 520 → 600 px, bottom-anchored (top y ≈ 456 at 1080p). ≤ 100 characters:

```
POWER  lowest 66% (T+ 1h 52m) · 88% at splashdown · 45% after 4 h of recovery (est.)
LIFE   left at splashdown O2 5.0 · H2O 10.0 · LiOH 3.2 kg · cabin CO2 peak 0.6 kPa
RCS    S11 RETURN 102 of 400 kg used · capsule 14 of 60 kg used · contact 91% of the flight
```

From the mission record; on `MISSION ENDED` they show what was left at the end.

## 11. Quicksave and load

### 11.1 Decision: persistent saves **replace** the in-memory checkpoints (RE-§12.1)

One mechanism, one mental model: the checkpoint moments become **autosaves** on disk; the lost panels offer the
latest save (never older than a checkpoint was). Revert to launch (`F10`) stays.

### 11.2 Kinds and keys

| Kind | Made by | Kept |
|---|---|---|
| QUICK | `F5`, anywhere in flight | newest + previous (F5 never asks; the previous survives) |
| AUTO | orbit reached (Earth), TLI cut-off, lunar orbit insertion done, lunar touchdown, lunar orbit after ascent, TEI − 10 min, EI − 30 min; leaving the flight; every 10 min of wall time in a coast | last 10 milestone + last 3 periodic |

As built (S6 T6b): Core's one table (`CheckpointRules`) takes launch, orbit reached, every program-engaged node burn's cut-off (TLI, LOI, also a
course correction and TEI), 10 min before a burn from a closed orbit about another body than the launch's (TEI; not TLI, not LOI), touchdown on
an airless body, orbit after ascent, ENTRY PREP (EI − 30 min). Periodic: 10 min of running (unpaused) wall time since the flight's last save, at
the first coasting or landed frame. Leaving: EXIT and REVERT TO ASSEMBLY write it first. Quit from the OS is not caught.
| NAMED | the save screen | until deleted |

- **`F9` = load the newest save of this flight** (quick or auto), with a confirm: first press `F9 again to load
  quicksave (T+ 3d 01:49) - 14m of flight since` (caution, 2 s window, the gate-B1 pattern); no key press alone ends
  a flight. Under the vehicle-lost / crew-lost panel one press acts (nothing to lose).
- **Saving is allowed anywhere** — warp, burn, entry, canopy (B-§7 round-trips peak heating and the mains), at the
  next step boundary. Refused: `Nothing to save - the flight has ended`; silently during a scene change.
- **Indicator:** caption `SAVED  quicksave` / `SAVED  entry prep` at the right of the UTC line, `text.tertiary`, 4 s.
  No alert line. A failure posts Caution `Could not save - disk full; the flight continues, nothing was overwritten`.
- **After load:** **paused** at 1×, advisory `Loaded quicksave - T+ 3d 01:49, lunar orbit (Moon)`; full HUD refresh
  (gate S11); hint flags travel with the save. Mac laptops need `fn` for F-keys: the key reference says so.

### 11.3 Save / load screen (flight menu `SAVE…` / `LOAD…`; entry screen `CONTINUE` / `LOAD…`)

```
LOAD                                                        This flight [v] / All
  KIND   NAME                  MET           SITUATION                        SAVED
> QUICK  quicksave             T+ 3d 01:49   Lunar orbit 108 x 112 km (Moon)  today 14:02
  AUTO   lunar orbit insertion T+ 3d 01:12   Lunar orbit 108 x 312 km (Moon)  today 13:58
  NAMED  before PDI            T+ 3d 19:40   Lunar orbit 15 x 108 km (Moon)   yesterday 22:10
  [thumbnail]  LV-9 · 2 crew · 2031-03-29 03:04 UTC · build 0.5.2
[Load  Enter]   [Delete  Del]   [Close  Esc]
```

- Situation from Core (`Translunar coast`, `Landed (Moon)`, `Entry (Earth)`); local real time; newest first.
- SAVE screen: the same list with `Name [__________]  [Save  Enter]` on top; picking a NAMED row fills the field;
  saving over it asks `Overwrite "before PDI" (T+ 3d 19:40)?  [Overwrite] [Cancel]`. Delete asks `Delete "before
  PDI"? This cannot be undone.`
- Entry screen: `CONTINUE  LV-9 · lunar orbit · T+ 3d 01:49` above the gate's primary button when a save exists.
- Leaving a flight now autosaves: `Leave this flight? It is saved; CONTINUE resumes it.` Menu footer: `Saves are kept
  on disk.` (replaces `Checkpoints are kept until you quit.`).

### 11.4 Load failures (exact)

| Case | Text | Actions |
|---|---|---|
| Newer format | `This save was made by a newer version of Spatium. It cannot be loaded here.` | `[Close]` |
| Older format | migrates silently; advisory after load `Save updated from an earlier version` | — |
| Unknown part | `This save uses a part this version does not have ("antenna_hga_mk2"). It cannot be loaded.` | `[Close]` |
| Changed part definitions | `3 parts changed since this save. It loads, but the flight may not continue as it would have.` | `[Load anyway] [Cancel]` |
| Other build or platform | list tag `other build` · hover `Made by build 0.5.1 (Windows). Continues, but not step-for-step identically.` | loads |
| Damaged file | `This save could not be read - the file is damaged. Other saves are not affected.` | `[Delete] [Close]` |

Writes go to a temporary file, then replace (no half-written save).

As built (S6 T6b): list columns KIND · NAME · VEHICLE · MET · SITUATION · SAVED · STATE (`other build`, `newer version`, `damaged`); autosave
names are moments (`entry prep (Earth)`, `burn 3 done (Moon)`); situation `Orbit 108 x 112 km (Moon)`, `Leaving (Earth)`, `In flight (Earth)`,
`Landed (Moon)` (no "translunar": the summary has no target). Damaged files list in both filters. Unknown part / changed parts name the first
record (`… ("capsule_2m5" and others)`); a damaged file's details line gives the field, line and position; `Busy` and `NotFound` have their own
line. Any load closes the menu and arrives paused; the advisory is `Loaded …` for the player's loads, `Restored - <moment>` for reverts (the
loader records the route). CONTINUE starts a session whose start loads the save before the first frame (`ResumeFlightCommand`); its `launch`
save section makes the loaded launch the session's request (revert to launch without the launch autosave rebuilds that pad; the hall reopens
a copy of the blueprint). A failed CONTINUE opens LOAD over the paused pad; closing it returns to the entry screen. The checkpoint-taken
advisory is gone: the `SAVED` indicator says it.

## 12. Settings (minimal for the slice)

Entry screen and flight menu (paused). Everything applies at once. `[Reset to defaults]` per section.

```
SETTINGS
DISPLAY    HUD scale            [ 80 ... 100% ... 150 ]
           Cockpit overlay      [Minimal | Full | None]
           Reduce motion        [Off | On]
           High-contrast panels [Off | On]
           Hints                [On | Off]   [Show hints again]
GRAPHICS   Quality              [Low | Medium | High]
AUDIO      Master / Effects / Ambience   [ 0 ... 100 ] each
CONTROLS   Key reference (read-only)   Pitch down / up  W / S  ...  Quicksave / load  F5 / F9
```

- Key reference: every binding, **physical names in the current layout**, grouped Flight / Map / Cockpit / Assembly.
  No remapping in the slice. Not offered: units (SI), time format (UTC), locale numbers.
- As built (S6 T6b): one versioned JSON file (`Settings/settings.json` under the save root, so `SPATIUM_SAVE_ROOT` isolates headless runs);
  defaults on a missing, damaged or newer file. HUD scale scales the HUD (and the entry screen) inside the panel; menus and pages stay at 100 %. Reduce motion: HUD
  fades, the chase camera's ground swing, cockpit shake, plasma flicker, the splash ease. Quality Low/Medium/High are tier assets: shadows and
  clouds change at once, terrain detail on the next flight. Volumes: master on the listener, effects on world + interface, ambience on cabin
  (a headless run's mute still wins). `Show hints again` clears this flight's given hints.

## 13. Teaching (hint line, PL-§10 format; bound to the event; 20 s; cleared on phase change or loss; once per save)

| # | Trigger (exact) | Text |
|---|---|---|
| 1 | First coast with wings stowed: thrust 0, acceleration < wing limit, after lift-off | `Solar wings stay stowed under load. Deploy them now (Alt+U); the battery lasts hours.` |
| 2 | First shadow entry | `In the Earth's shadow the wings give nothing. The battery carries the load until sunrise.` (body named) |
| 3 | First LOS behind the Moon | `No line to Earth behind the Moon. The crew flies on; nothing on board needs the ground.` |
| 4 | First dead-band change | `A tighter dead-band holds attitude closer and fires more often: 0.1 deg costs 20 times 2 deg.` |
| 5 | First landed on the Moon with wings under half their output | `The Sun is low. Wings along its direction see little; land with them across it.` |
| 6 | First CO2 removal stopped | `Without fans or LiOH, CO2 builds up about 0.6 kPa an hour. It is the first limit, not oxygen.` |
| 7 | First autosave (orbit reached) | `F5 saves, F9 loads the latest save. Esc lists every save.` |
| 8 | First jettison confirm earlier than EI − 1h 50m | `The capsule has no wings. On its battery alone it lasts about 4 hours.` |

Site planning (PL-§7.4) gains one card row before descent: `Sun az 094 - wings across it: land on heading 004 or 184`.

## 14. Uncrewed active vehicle (sandbox; B-§3 signal delay)

Active vehicle with a command part and no crew: chip `DELAY 1.28 s` in the hold row; values are 1.28 s old (`DATA 1.28 s
old` under the clock); inputs act at send + τ (caret at once, fill follows); chips read `SENT` until executed. No link:
Caution `No link to <name> - commands wait; last mode kept (AOS in 32m)`; flight keys flash `NO LINK`. Never on crewed.

## 15. Read models (as built, S6 T6)

Core: `IPowerReadouts` (+ `Shortfall`, the dead-cause rule), `ILifeSupportReadouts` (+ cabin rates), `ICommsReadouts`,
`IAttitudePropellantReadouts`, `IAppendageReadouts` (family state, refusal), `ISystemStopReadouts` (next warp stop),
`ISeparationPowerReadouts` (§6.2 verdict), `IPartStageReadouts` (an RCS tank's stage), `IVehicleSystemsAnalysis` (hall), mission record
`Systems` + `EndCauseChain()`. Gameplay: `ISystemsReadModel` (graded by `SystemsLevelRules`, the one threshold table), `ISystemsPins`,
`IWarpStopReason`, `ICrewLostModel`, `ISeparationVerdictModel`, `IMissionSystemsSummary`. Not in Core, so not shown: HGA `ACQUIRING`,
entry blackout, the RCS `slewing` word. Saves and settings (§11–§12, S6 T6b): Meta `ISaveCatalogue`, `IFlightSaver`, `IFlightLoader` (+ `LastRoute`),
`ISaveActivity`, `SaveSituation`, `AutosaveSchedule`; Services `IUserSettings`/`IUserSettingsWriter`, `IKeyReference`; Gameplay `IFlightResume`.

## 16. Edge cases

| Case | Behaviour |
|---|---|
| Paused | frozen; `F5`, `F9`, `Alt+U/H/B` act (deploys start on un-pause, `queued`) |
| Burning | nothing modal; save allowed; deploy refused above the g limit with the reason |
| Bus dead under chutes | chutes still fire (own batteries); entry panel unchanged |

## 17. Model changes this spec needs (smallest)

1. **Capsule RCS sealed until separation**, no automatic opening when the service host empties (B-§2 opens it): that
   turns a coast mistake into lost entry control behind the player's back. Life-support reserves keep auto-opening.
2. **Battery `empty` from the segment walk**, not the current rate (B-§1 steps 1–3).
3. **Pad link:** an umbilical until lift-off, like ground power; else the pad reads `NONE`.
4. **Wings and HGA over their g limit:** the brief gives 0.5 g but no outcome; recommend torn off, part lost.
5. **Mission record** gains the systems fields of §15 and the end-cause chain.
6. Target data gains `duration_d` and phase times (stowed until TLI, separation EI − 15 min, 4 h recovery).

## 18. Review checklist (gate 6)

1. LV-9 nominal: one quiet SYSTEMS line all mission but shadow/LOS pins; no caution posts.
2. Wings stowed after TLI: caution at cut-off, stops at 1 h and bus dead, cockpit dark, crew lost ≈ T+ 18h with the
   §6.4 line; `Alt+U` before bus dead recovers.
3. Early jettison at EI − 5 h: two presses with the warning wording; the end panel names the chain.
4. 0.1° dead-band on the return coast: advisory with kg/d, caution names EI, warp stops at 25 %/10 %; capsule stays 60 kg.
5. LLO at 1 000×: PWR `min … / orbit`, no flicker, no LOS/AOS advisories after the first.
6. Map: shadow and LOS rails on current and planned paths; LOI node shows `Ignition in LOS …`.
7. Every alert ≤ 72 characters, level word + shape; no colour-only meaning (colour-blind pass).
8. Hall: LV-9 rows as §8.1 within rounding; a design with LiOH removed shows the caution.
9. Cockpit: SYSTEMS page in coast, annunciators match the alert levels, ≥ 18 px.
10. `F5` mid-entry, `F9` twice: identical continuation (hash), paused on load; one `F9` press alone does nothing.
11. Load failures produce §11.4 texts; a damaged file does not hide other saves.
12. Settings apply at once; the key reference shows layout-correct names; reduce motion removes every motion listed.
13. Summary shows the three systems lines inside 1 040 × 600.

## 19. Hooks for later

Thermal balance (B-§6); switchable loads; HGA pointing if rate ever gates something; clickable switches (RE-§11.6);
remapping and controller; n-body arcs via the same sampler; plasma blackout from Core.

## 20. Open — GM decisions (recommended default in bold)

1. Capsule RCS automatic opening: **no — sealed until separation** (§17.1), or the brief's auto-open?
2. `F9`: **two presses** (no single key ends a flight), or the genre's one-press quickload?
3. Bus dead: **HUD stays, cockpit goes dark** (the HUD is the player's, not the crew's), or the HUD loses vehicle data too?
4. Hall life-support margin: **caution below the target duration, advisory below +30 %**, as data on the target.
5. Station names: **Goldstone, Madrid, Canberra** (the real sites the brief places), or fictional names at 120°?
6. Load arrives **paused**, or running at 1×?
7. Saving mid-entry and under canopy: **allowed** (honest, bit-exact), or coasts only?
