# Flight HUD, Map View and Time Warp — UX Spec

- **Date:** 2026-11-20 · **Status:** v1 for M1 (Orbit) · **Build:** UI Toolkit (UXML/USS + vector painter)
- **Serves:** design spec §1, §5, §6, §7. Reference 2560×1440 (16:9) and 2560×1600 (16:10).
- **Every number:** value + unit + frame + reference body, from a read model (never `UniverseState`), formatted
  by the one formatter service. **Open — GM** items are listed in §9.

## 1. Principles → pillars

Dark cockpit: grey and quiet when all is well, colour only when something needs you
(Awe, Serious). Top-centre third stays clear but for one alert line; the limb is never covered (Awe). Orbit drawn
before it is written (Legible). Alerts name the physical cause and body (Honest). Every flight control on a key,
nothing modal in a burn, `/` always 1× (Pilot's hands). Detail on hover/expand, one screen for novice and expert
(Scales with skill).

## 2. Flight HUD (external view)

### 2.1 Wireframe — 16:9

```
+-----------------------------------------------------------------------------------+
| T+ 00:12:41        [CAUTION Periapsis 42 km - inside the atmosphere (Earth)]  ORBIT Earth |
| 2027-03-14 09:12:41 UTC                                            Ap  412.3 km |
| WARP x1 000 [1 2 4 | 10 50 100 (1k) 10k 100k 1M]                    in 23m 10s |
|                                                                     Pe  198.0 km |
|                                                                   in 1h 08m 44s |
|                                                                   Inc 28.62 deg |
|                       ( vehicle and world: kept clear )           Per 1h 31m 02s |
|                                                                                 |
| STAGES  dv 3 412 m/s vac                                                        |
|  S3 VAC ENG [#########-] 100%  2 104 m/s  6m 12s                                |
| >S1 BOOSTER [####------]  38%  1 308 m/s  0m 54s                                |
|  SPACE  separate S1                                                             |
|      SPD ORB Earth      .---------.      ALT ASL Earth        THR [|] 64%       |
|      7 712.4 m/s       /  +  ^ o   \     412 301 m            TWR 1.42 local    |
|      VS +12.6 m/s     |  --( W )--  |    TER  —               ACC 0.87 g        |
|                        \     x     /                                            |
|   HDG 091.2  PIT +04.3  '---------'  ROL -000.4   frame [SRF|ORB]               |
|        HOLD [OFF][STAB][PRO][RETRO][NRM][ANRM][RAD+][RAD-]                      |
+-----------------------------------------------------------------------------------+
```

- **Safe area:** HUD lives in a centred 16:9 box, 24 px margins. **16:10:** +160 px height; top and bottom groups
  stay anchored, the centre gap grows. **Ultrawide:** box stays centred; setting *HUD width 16:9 / full*.
- **Flight cluster** bottom centre, ADI 240 px at 1440p: speed left / attitude centre / altitude right, the
  primary-flight-display convention, under the vehicle where the eye already is.

### 2.2 Attitude reference — decision: **attitude sphere (ADI ball)**

A spacecraft points anywhere: a 2D pitch ladder breaks at ±90° and loses markers behind you. A ball has no
visible singularity and carries every direction marker on one instrument — why the Shuttle and Soyuz flew ball
ADIs. Nose fixed at centre (waterline `W`); the ball rotates behind it.

| Element | Drawing (shape carries meaning) | Token |
|---|---|---|
| Hemispheres away / toward body | Flat fills; horizon 2 px; pitch rings every 10° (label 30°); meridians every 30° | `adi.sky`/`adi.ground`, `line.strong` |
| Vehicle reference | Fixed W waterline + roll pointer on rim | `accent` |
| Prograde / retrograde | Circle with three ticks / circle with X | `marker` |
| Normal / anti-normal | Triangle / triangle with centre dot | `marker` |
| Radial out / in | Circle with spokes outward / inward | `marker` |
| Manoeuvre (M4) · Target (later) | Open square with crosshair · diamond | `accent` · `marker` |
| Off-ball marker | Half glyph clamped to the rim with an arrow — never lost | same |
| Held marker | 3 px ring around the glyph | `accent` |

- Under the ball: `HDG` 0–360° from north, `PIT` ±90°, `ROL` ±180°; deg, 1 dp.
- **Frame `[SRF|ORB]`** (key `F`): SRF = velocity relative to the rotating body; ORB = inertial velocity about the
  reference body. **One frame drives both the ball markers and the speed read-out**, so they always agree.
- **Auto-switch:** SRF while `altitude_asl_m < body.surface_frame_ceiling_m`, else ORB; 2 km hysteresis. Body
  data defaults: Earth 100 km, Moon 15 km. A manual switch holds until the next crossing. On switch: frame tag
  flashes once + advisory (reduce-motion: no flash).
- Render with the vector painter (orthographic sphere projection); a RenderTexture only if pixel-exact.

### 2.3 Element list (view-model map)

| Element | Data source | Unit / frame | Interaction |
|---|---|---|---|
| Mission clock | `mission_elapsed_s` (`T+ —` before launch) | T+ d hh:mm:ss | hover: launch UTC |
| UTC date | `sim_utc` | UTC | — |
| Warp | `warp_rate`, `warp_max_allowed`, `warp_limit_reason`, `clock_paused` | × | click rung |
| Alert line | `alerts[]` {level, text, sticky} | — | click: log (last 20) |
| Orbit block | `ref_body_name`, `apoapsis_alt_m`, `periapsis_alt_m`, `time_to_ap_s`, `time_to_pe_s`, `inclination_rad`, `period_s` | above datum of ref body; inc to its equator | hover: glossary line |
| Speed | `speed_surface_mps` / `speed_orbital_mps`, `speed_frame` | m/s, tag + body | click tag: frame |
| Vertical speed | `vertical_speed_mps` | m/s signed, ref body | — |
| Altitude | `altitude_asl_m`, `datum_label` (Earth `ASL`, Moon `DATUM`) | m/km | — |
| Terrain alt. | `altitude_terrain_m`; shown < 10 km, else `—` | m | — |
| ADI | `attitude_q` (vehicle→local), `prograde_dir`, `normal_dir`, `radial_dir`, `heading_rad`, `pitch_rad`, `roll_rad` | deg | — |
| Throttle | `throttle_cmd` (caret), `throttle_actual` (fill) | % | drag |
| TWR | `twr_local` = thrust / (mass × local g) | ratio | hover: TWR at sea level |
| Acceleration | `proper_accel_mps2` | g (g0 9.80665) | — |
| Hold row | `hold_mode`, `hold_available[]` | — | click / keys |
| Stage stack | `stages[]` {id, label, prop_frac, dv_mps, burn_s}, `dv_total_mps`, `staging_locked` | Δv m/s vac (M1); burn at full throttle | hover: mass, Isp, thrust |

### 2.4 Recede

States: **Quiet** (no input 6 s, throttle 0, no caution/warning) · **Active** (flight input, throttle > 0, warp
change, cursor on HUD) · **Alert** (caution/warning).

| Element | Quiet | Active / Alert |
|---|---|---|
| Clock, warp rate, alert line | 100% | 100% |
| Orbit block | 40%, Ap/Pe only | 100% |
| Flight cluster, throttle/TWR/ACC | 40%, hold row hidden | 100% |
| Stage stack | one line: current stage + total Δv | full |

Fade in 120 ms (starts within 1 frame), out 600 ms; reduce-motion instant. **Never recedes:** anything in
caution/warning colour; the whole HUD while an engine fires. `F2` hides all HUD; a warning re-shows the alert line.

### 2.5 Alert line

One line, top centre, ≤ 72 chars, level word + shape (never colour alone): `WARNING` (red, filled square),
`CAUTION` (amber, filled diamond), `ADVISORY` (accent, open circle). Warnings persist while true; advisories
expire after 5 s; more alerts show a `+2` badge.

| M1 alert | Level | Text |
|---|---|---|
| Impact predicted | Warning | `Periapsis −1 240 km - surface impact in 12m 40s (Earth)` |
| Pe in atmosphere | Caution | `Periapsis 42 km - inside the atmosphere (Earth)` |
| Propellant out | Caution | `S1 propellant depleted - thrust 0 kN` |
| Warp refused | Advisory | `Warp limited to 4x - engine firing` |
| SOI change | Advisory | `Entered Moon sphere of influence - orbit now relative to Moon` |
| Vehicle lost | Warning, sticky | `Vehicle destroyed - surface impact at 1 840 m/s (Earth)` + [Revert to launch] [Quickload (M6)] |

### 2.6 Edge cases

| Case | Behaviour |
|---|---|
| Paused (`P`) | Clock shows `PAUSED`; values frozen; map and camera live; flight keys ignored (they flash `PAUSED`) |
| High warp | Values update every frame; time-to keeps seconds |
| During a burn | Nothing takes focus; `Esc` pauses the sim before the menu opens |
| Vehicle lost | Read-outs `—`, sticky warning with actions, camera holds |
| First launch | Everything visible from the start; hovering any label shows its glossary line (design §7) |

### 2.7 Growth without redesign

| Milestone | Lands in |
|---|---|
| M2 atmosphere, max-Q | Speed block adds `Q 32.4 kPa` (caution near part limit); alert names the part (`... above limit (S2 interstage)`) |
| M2 many stages, engines | Stack shows current + next 4, scrolls; Δv in current conditions, vac/ASL on hover; throttle caret vs fill shows spool-up |
| M4 manoeuvres, flight computer | ADI manoeuvre marker; **burn block** under orbit block `Burn in 4m 12s · dv 842 m/s · 1m 31s`; hold row adds `MNV`, `TGT`, `FC` (orient → wait → burn → cut-off, state in burn block) — appear when first available |
| M5 heating | **Systems strip** under orbit block: `TEMP` hottest part, % of limit |
| M6 life support, power, comms | Systems strip rows `PWR`, `O2/H2O/FOOD` (time left), `COMM` (link, delay); collapses to `SYSTEMS NOMINAL` when quiet; on LOS values stay, stamped `LOS - data 12s old` |

## 3. Map view

### 3.1 Wireframe — 16:9

```
+-----------------------------------------------------------------------------------+
| T+ 00:12:41      [ADVISORY Entered Moon sphere of influence ...]     FOCUS Vehicle |
| 2027-03-14 09:12:41 UTC                                       [Vehicle|Earth|Moon] |
| WARP x1 000 [1 2 4 | 10 50 100 (1k) 10k 100k 1M]               ORBIT Earth  ...  |
|                 . - - - - - .   (Moon orbit, grey)                                |
|              .     Ap 412.3 km   .        o MOON                                  |
|            .     .----^----.       .                                              |
|            .    /           \ >  (vehicle chevron)                                |
|            .   |    EARTH    | AN  .       +-----------------------------+        |
|             .   \           /     .        | T+ 00:42:13   in 18m 04s     |        |
|               .  '----v----'    .          | ALT 287.4 km ASL Earth       |        |
|                    Pe 198.0 km   DN        | SPD 7 718.0 m/s ORB Earth    |        |
| |---| 10 000 km                            | [Pin]                        |        |
| S1 38% dv 1 308 / 3 412 m/s   SPD 7 712.4 m/s ORB  (mini ADI)  ALT 412.3 km  THR 64%  HOLD PRO |
+-----------------------------------------------------------------------------------+
```

**Stays in map:** clock, warp, alert line (same places); orbit block (under the focus selector); a bottom **flight
strip** — speed, mini ADI 120 px, altitude, throttle, hold mode, current stage — enough to fly a burn from the map
(design §6). Full stack hidden; hold row opens from the strip.

### 3.2 Lines

| Object | Style |
|---|---|
| Own orbit | `accent` 2 px solid; ahead 100%, behind fading to 35% over half an orbit (direction of travel) |
| Segment in atmosphere | `caution`, ticked every 20 px |
| Segment below surface | not drawn; ends at impact marker (circled X, `warning`) + time-to |
| After an SOI change | `accent` 2 px dashed 8/6 at 70% brightness; patch point = small open circle |
| Planned (M4) | `text.primary` 2 px dashed 4/4 |
| Body orbits | `line.strong` 1.5 px, 60% |
| Other vehicles, debris | `text.tertiary` 1 px; beyond 20 objects only on hover/selection |
| SOI boundary | `line.subtle` 1 px dotted, when the trajectory crosses it |

Constant screen-space widths at every zoom; anti-aliased, no glow; occluded by bodies (never drawn through).

### 3.3 Markers and labels

| Marker | Glyph | Label | Hover |
|---|---|---|---|
| Ap / Pe | Flag pointing away from / toward the body | `Ap 412.3 km` / `Pe 198.0 km` | time-to, speed there |
| AN / DN | Open triangle up / down | `AN` / `DN` | rel. inclination, time-to; plane = ref body equator (M1), target plane later |
| Vehicle | Chevron along velocity, `accent` | name when focused | — |
| Body | True-scale sphere; < 6 px → 6 px dot | name, caps | radius, distance |
| Impact | Circled X, `warning` | `Impact in 12m 40s` | lat/long |

Collision priority: vehicle > impact > Pe > Ap > body > AN/DN; hidden labels return on hover.

### 3.4 Hover along the orbit

Cursor within 10 px of any trajectory snaps a ghost dot; card shows **time** (`T+`, `in …`), **altitude** (above
datum, ref body), **speed** (orbital, ref body), from `trajectory_sample(t)` in the prediction read model. Click
pins (several allowed; `Del` removes). Pinned actions: **Warp to** (arrive at 1× 10 s before), and in M4
**Add manoeuvre here** (`N`).

### 3.5 Focus and zoom

- **Focus:** `Tab` / `Shift+Tab` cycles Vehicle → Earth → Moon; double-click an object; segmented control top
  right. 0.6 s transition interpolating log-distance (reduce-motion: cut). The vehicle orbit stays drawn.
- **Zoom:** wheel, logarithmic, ×1.25 per notch (Shift ×2), damped 120 ms. Range 50 m (vehicle) or 1.02 × body
  radius up to 1e13 m — over 10 orders. About the cursor over empty space, else about focus. `Home` frames the
  focused orbit. Scale bar bottom left, 1-2-5 rounding.
- **Rotate:** right-drag about focus, elevation clamped ±89°, default up = ecliptic north.

## 4. Time warp

Ladder: physics `1× 2× 4×` | rails `10× 50× 100× 1 000× 10 000× 100 000× 1 000 000×` (90-min LEO at 1 000× = 5.4 s;
3-day lunar coast at 100 000× = 2.6 s). Keys: `.` up, `,` down, **`/` = 1× from any state**; click a rung.

| Limit | Max | Advisory |
|---|---|---|
| Engine firing | 4× | `Warp limited to 4x - engine firing` |
| In atmosphere (< `atmosphere_ceiling_m`) | 4× | `Warp limited to 4x - in the atmosphere (Earth)` |
| Near surface | per-body altitude table (body data) | `Warp limited to 100x - 38 km above the Moon` |

- Rungs above the limit dimmed with a limit tick, reason printed under the ladder. A refused press flashes the
  tick + advisory; rate unchanged.
- Throttle input on rails drops to 1× first, then applies (same frame, no lost input).
- **Auto-drop to 1× at:** planned burn − 60 s (M4, setting) · SOI crossing · atmosphere ceiling · 60 s before
  predicted impact · pinned "Warp to" − 10 s. The clock clamps steps to the event time, so warp never overshoots;
  the read-out steps down the rungs over 0.3 s so the drop is seen (reduce-motion: jump).

## 5. Key bindings (defaults, all remappable)

| Action | Key | | Action | Key |
|---|---|---|---|---|
| Pitch down / up | `W` / `S` | | Map toggle | `M` |
| Yaw left / right | `A` / `D` | | Map focus next / prev | `Tab` / `` ` `` |
| Roll left / right | `Q` / `E` | | Map frame orbit | `Home` |
| Fine control (25%) | `Caps Lock` | | Camera mode (chase/free/orbit; cockpit M5) | `V` |
| Throttle up / down | `L Shift` / `L Ctrl` (50%/s) | | Camera orbit / zoom / fast zoom / reset | right-drag / wheel / `Alt`+wheel / `Backspace` |
| Throttle full / cut | `Z` / `X` | | Warp up / down / 1× | `.` / `,` / `/` |
| Stage / staging lock | `Space` / `Alt+L` | | Pause / menu (pauses) | `P` / `Esc` |
| Stability hold toggle | `T` | | Hide HUD | `F2` |
| Hold pro / retro | `Alt+1` / `Alt+2` | | ADI frame SRF/ORB | `F` |
| Hold normal / anti-normal | `Alt+3` / `Alt+4` | | Reserved M2: RCS, translation | `R`; `I J K L H N` |
| Hold radial out / in | `Alt+5` / `Alt+6` | | Reserved M3+: action groups | `1`–`9` |
| Hold manoeuvre / target | `Alt+7` / `Alt+8` | | Reserved M6: quicksave / load | `F5` / `F9` |
| Hold off | `Alt+0` (attitude keys override while held) | | Guidance: ascent program on / off | `G` |
| | | | Revert to launch | `F10` |

No key does two things in one view; `W` = nose down is the aviation stick convention. Holds use `Alt` (Option on
macOS) to keep the number row for action groups. Every on-screen control shows its key in its tooltip. `Shift` is
throttle only: fast zoom takes `Alt` (Alt+wheel never meets Alt+digit) and focus-previous takes `` ` ``. Revert sits on
`F10`, away from the flight keys (`Ctrl+R` would neighbour throttle-down). Any flight key pressed while the ascent
program flies — attitude, throttle, `Z`/`X`, `Space`, `T`, a hold — disengages it and acts in the same frame. While
paused, warp keys step the rate that resumes on un-pause; the clock stays paused.

## 6. Visual language

**Fonts (SIL OFL 1.1):** **IBM Plex Sans** for labels and alerts, **IBM Plex Mono** for every number — UI Toolkit
has no OpenType tabular-figure switch, so numerics use the mono face and columns never jitter.

| Type token | px @1440p | Use |
|---|---|---|
| `t.caption` | 11 Regular, caps, +4% tracking | units, frame tags, rungs |
| `t.label` | 13 Medium, caps | block titles, alert level words |
| `t.value` | 16 Mono Regular | secondary values |
| `t.clock` | 18 Mono Regular | clock, UTC |
| `t.primary` | 22 Mono Medium | speed, altitude, warp rate |

UI scale 80–150%, scaling with screen height; minimum rendered size 10 px.

| Colour token | Hex | Use |
|---|---|---|
| `bg.panel` | `#0B0F14` @ 70% (90% high-contrast) | behind every text block — no blur exists; this keeps contrast over a sunlit limb |
| `line.subtle` / `line.strong` | `#2A333D` / `#5A6775` | hairlines / ADI rings, body orbits |
| `text.primary` / `.secondary` / `.tertiary` | `#E6EAEE` / `#9AA5B1` / `#5F6B78` | values / labels, units / disabled |
| `accent` (the one accent) | `#5BC2CF` | own vehicle and orbit, selection, engaged control, advisory |
| `marker` | `#D8DEE4` | ADI direction markers |
| `nominal` | `#7DBB94` | engaged/armed chips only, always with a word |
| `caution` / `warning` | `#E3A63B` / `#E5554D` | semantic levels, always with shape + word |
| `adi.sky` / `adi.ground` | `#36506A` / `#5A4733` | ball hemispheres (desaturated mood-board blue/umber) |

**Geometry:** spacing unit 4 px (padding 8/12, block gap 16); lines 1 px hairline, 1.5 px secondary, 2 px primary,
3 px selection; corner radius 2 px on panels, 0 on bars; only shadow: 1 px `#000` @ 60% under values over the world.

## 7. Number formatting (formatter service)

| Quantity | Rule | Example |
|---|---|---|
| Distance, altitude | < 10 km: m 0 dp · < 100 000 km: km 1 dp (0 dp ≥ 10 000 km) · above: Mm 1 dp | `8 412 m`, `412.3 km`, `384.4 Mm` |
| Speed | m/s 1 dp below 10 000 m/s, else km/s 2 dp | `7 712.4 m/s` |
| Δv | always m/s 0 dp | `3 412 m/s` |
| Time-to | `12m 40s` · `1h 08m 44s` · `2d 04h 13m` | |
| Clock | `T+ hh:mm:ss`, `T+ 2d 04:13:09`; `YYYY-MM-DD hh:mm:ss UTC` | |
| Angles | deg; 1 dp attitude, 2 dp inclination | `HDG 091.2` |

Thousands separator U+202F (narrow no-break space), decimal `.`; true minus U+2212; explicit `+` only on signed
rates (VS, PIT, ROL). Unit switches up at the threshold, down at 95% (no flicker). Fixed-width right-aligned
fields. Unknown or not applicable: `—`, never `0` or `NaN`.

## 8. Accessibility

UI scale; high-contrast panels; reduce-motion (no fades, no camera interpolation); shape + word for every
semantic colour; every control on a key; tooltips after 400 ms with the glossary line.

## 9. Open — GM decisions

1. Surface-frame ceilings Earth 100 km / Moon 15 km — recommend, defined in body data.
2. Top rung 1 000 000× — recommend yes (needed for Mars later), under the same limits.
3. Locale number formats — recommend fixed SI style for the slice.
4. Auto-drop lead before a planned burn — recommend a setting, default 60 s.

## 10. As built (Sprint 1 T8, M1 column)

- **Type and size:** the panel's reference is 1920×1080, *scale with screen size, expand* (16:10 grows taller,
  ultrawide wider, with the HUD held to a centred 16:9 box). Tokens are the §6 sizes × 0.8, floored at
  10 px, so 1080p meets the minimum and 1440p renders at about the §6 sizes (ADI 196 → 261 px).
- **Alerts are data:** the alert feed carries kind, level, subject and values; the UI's alert-text table writes §2.5's
  words. Added one advisory for §2.2's frame switch. Vehicle-lost carries [Revert to launch] (also `F10`; it reloads the
  sandbox scene through the game flow); quickload waits for M6.
- **Ascent program:** it hands over by itself once the orbit is reached (periapsis at target, engines spooled down)
  with `ADVISORY Ascent program complete - orbit Ap 306 km / Pe 210 km (Earth)`.
- **Frame hysteresis:** ORB from the ceiling up, back to SRF below ceiling − 2 km.
- **Stage labels:** `S<activation> <ENGINE>` (e.g. `S1 BOOSTER`, `S3 VACUUM`), numbered by activation as in §2.1.
- **Plates:** UI Toolkit blends in linear light, so `bg.panel` is 92 % (`bg.panel` strong 97 %) to read as the
  spec's 70 % / 90 % over a sunlit limb; Quiet dims a block's contents, not its plate.
- **Low periapsis:** the impact and atmosphere alerts (and Pe's colour) hold off on the ground, while climbing
  under thrust below the surface-frame ceiling and while the ascent program is engaged; underground periapsis markers
  are not drawn on the map.
- **Not yet:** hover read-outs and glossary tooltips, chevron along velocity, Ap/Pe flags oriented to the body
  (they point up/down), the log of the last 20 alerts, reduce-motion and high-contrast settings.
