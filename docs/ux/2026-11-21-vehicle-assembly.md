# Vehicle Assembly — UX Spec

- **Date:** 2026-11-21 · **Status:** v1 for M3 (Assembly) · **Build:** UI Toolkit (UXML/USS + vector painter) over
  the 3D assembly scene. **Serves:** design §1, §3, §4, §7; ADR-0018. Reference 2560×1440 / 2560×1600, minimum 1080p.
- **Inherits** from `2026-11-20-flight-hud-and-map.md`: §6 tokens and fonts, §7 formatter, §8 accessibility, §10
  as-built scaling (reference 1920×1080, tokens × 0.8). No second style.
- **Every number:** value + unit + conditions (body, pressure) from the `AssemblyViewModel`, never from part
  definitions or Core state directly. **Vehicle frame:** origin on the stack axis at the vehicle's lowest point,
  +Y up the stack, metres. **Open — GM** in §15.

## 1. Principles → pillars

Panels on the edges, nothing over the stack (Awe). Read-outs name their conditions; estimates say `est.`
(Honest). The ghost previews the Δv/TWR change before the click; the checklist names physical causes and
teaches (Legible). Drawing-office language: datum, CoM symbol (Serious). Auto-staging carries a first build;
manual staging, load cases and per-stage conditions serve the expert on the same screen (Scales with skill).

## 2. Screen layout

### 2.1 Wireframe — 16:9

```
+------------------------------------------------------------------------------------------------------+
| LV-1 copy •  [New][Open][Save]  TARGET [LEO 200 km v]  [<-][->]          PARTS 42  [LAUNCH  Ctrl+Enter] |
+--------------------+----------------------------------------------------+------------------------------+
| CATALOGUE          | 60 m-                                              | VEHICLE   conditions [Auto v]|
| [Search  Ctrl+F  ] |    |                        .                       | m  548.2 t wet  41.0 t dry   |
| (1.25)(2.5)(3.7)   | 50 -|                       / \                      | H  54.6 m   D 3.7 m          |
| (5.2) [fits sel.]  |    |                       |   |  <- selected        | dv 9 812 m/s as configured   |
|                    | 40 -|                       |===|  (accent outline)   |    10 064 m/s vac            |
| > COMMAND       2  |    |                       |   |                     | TWR 1.38 lift-off Earth SL   |
| > PROPULSION    5  | 30 -|                       |   |       (o) CoM wet   | BUDGET LEO 200 km est.       |
| v TANKS         4  |    |                       |   |        :            | [====S1=====|==S4==]  +412   |
| +----------------+ | 20 -|                       |   |       (o) CoM dry   | [ascent to LEO  9 400 ]      |
| |[img] TANK 3.7  | |    |                       |   |       (O) CoP       +------------------------------+
| | L16  (3.7 m)   | | 10 -|                       |   |                     | STAGES     auto [ON] [Reset] |
| | 312.4 t wet    | |    |                       |/|\|  ^ CoT              |  S4 ign VACUUM x1      vac   |
| | 18.1 t dry     | |  0 -+-----------------------=====----------- datum   |   dv 6 052 TWR 0.78 2m 06s   |
| +----------------+ |                                                    |  S3 jet FAIRING              |
| > STRUCTURE     6  | +- PART ------------------+     [SYM x1] [ROT 90]  |  S2 sep INTERSTAGE           |
| > PAYLOAD/AERO  2  | | TANK 3.7 L16  S1   [x]  |     [SNAP] [OVERLAYS]  | >S1 ign BOOSTER x9 rel CLAMP |
| > DESCENT       4  | | dry 18.1 t  wet 312.4 t |     legend: CoM CoT CoP |   dv 4 012 TWR 1.38 2m 39s   |
| > POWER/COMMS   3  | | fill LOX/CH4 [=====]100%|                        +------------------------------+
|                    | +-------------------------+                        | CHECKLIST  READY - 1 caution |
+--------------------+----------------------------------------------------+------------------------------+
```

| Zone | Size @1440p | Content |
|---|---|---|
| Top bar | 48 px | name (`•` unsaved), file actions, target (§8), undo/redo, part count, Launch |
| Catalogue | left, 360 px | §3 |
| Work area | centre | 3D view; height ruler on its left edge; part panel docked bottom-left (320 px); tool strip bottom-centre; overlay legend bottom-right |
| Engineering column | right, 420 px | totals → budget strip → stage stack (scrolls) → checklist (pinned, 3 lines, expands up) |

**16:10:** +160 px to catalogue and stage stack. **Ultrawide:** columns on the edges, work area widens. **1080p:**
columns 288/336 px. Panels on `bg.panel`; the work area's centre third holds only the vehicle and overlays.

### 2.2 Hall and stand

Integration hall: concrete floor, 1 m grid (10 m lines `line.strong`), neutral light, the vehicle on an
**integration stand** at the datum. **Height ruler:** 1 m ticks, 10 m labels (`t.caption`, `text.secondary`);
dotted `line.subtle` at the clear height `HALL 120 m`. Scale from ruler and grid — no figures (ADR-0017).

## 3. Catalogue

| Element | Spec |
|---|---|
| Categories | collapsible, counted, from part data: Command · Propulsion · Tanks · Structure · Payload & aero · Descent · Control · Power & comms · Ground |
| Search | `Ctrl+F` (Cmd on macOS): name, category, tags, propellant, diameter (`2.5`) |
| Diameter chips | `1.25` `2.5` `3.7` `5.2` m, multi-select; a disc of relative size + number |
| `Fits selection` | with a free node selected: only parts with a compatible node |
| Part card | generated 3/4 thumbnail, name, diameter badge (`3.7 m`; `RADIAL`; adapters `3.7 → 2.5 m`), two numbers: engine thrust vac kN · Isp vac s; tank wet t · dry t; decoupler/adapter mass t · axial limit kN; command mass t · seats; others mass t + their one key number |
| Hover a card | part panel (§10), read-only, tagged `CATALOGUE` |
| Pick | click or drag → ghost (§4). A placed part dropped on the catalogue is deleted |

## 4. Placing parts

### 4.1 Flow

1. **Pick** → ghost under the cursor within 1 frame, 50% opacity; the card keeps an `accent` outline meanwhile.
2. **Move:** compatible free nodes show (§7). Within **24 px** of one the ghost snaps, the node fills `accent`, and
   the top bar previews the result: `+18.1 t · S1 dv 4 012 → 3 744 m/s · TWR 1.38 → 1.29`. Sound: soft latch tick.
3. **Incompatible node:** outline stays, ghost edges `caution` + diamond, line under the cursor
   `2.5 m part on a 3.7 m node - needs an adapter (3.7 → 2.5 m)` + `[Show adapters]`. No snap (§15.1).
4. **Rotate / mirror / symmetry** (§5) while the ghost is live; preview in the same frame.
5. **Place:** left click. Snapped → attached, auto-staging updates, firmer latch sound. Unsnapped → the part lies
   **loose** on the floor beside the stand (§13). `Shift+click` keeps the ghost for another copy.
6. **Cancel:** right click (no drag) or `Esc`; nothing changed.

### 4.2 Snap rules

| Node (art `node_<kind>_*`) | Accepts | Rule |
|---|---|---|
| `stack_top` / `stack_bottom` | the opposite stack kind | equal standard diameter (±2 mm); only roll about the axis is free |
| `radial` band (tanks, structure) | radial parts, radial decouplers | height snaps 0.25 m, angle 15° (`C` toggles angle snap) |
| `engine` (mount positions) | engines of the mount's class | dropping on one position fills **every free position of that ring** (centre and outer ring are separate); `Alt` = this position only |

**Root** = the first part placed (any part), tagged `ROOT`. `[Make root]` (part panel) re-parents the tree;
nothing moves, no number changes.

### 4.3 Editing placed parts

| Action | Input | Result |
|---|---|---|
| Hover / select | — / left click | `line.strong` 1.5 px + name / `accent` 3 px, symmetry siblings 1.5 px; part panel opens |
| Move / re-attach | left-drag a part | lifts it **with everything on its far side from the root** as a ghost; snaps as §4.1 |
| Break out of symmetry · duplicate | `Alt`+drag · `Ctrl+D` | moves one part alone · copies the sub-assembly onto the cursor |
| Delete | `Del`, or drop on catalogue | sub-assembly + symmetry siblings; `Deleted 6 parts - Ctrl+Z restores` |
| Undo / redo | `Ctrl+Z` / `Ctrl+Shift+Z`, `Ctrl+Y` | unlimited per session: placement, tweakables, staging, root, rename — not file operations |

## 5. Keys and mouse (defaults, all remappable)

Own input map. **Shared verbs keep their flight keys** (camera, rotation axes, fine control, `Esc`, `F2`, `Home`,
`Backspace`). **`Space`, `Z`, `X`, `/`, `F10` do nothing here** — flight reflexes neither launch nor delete. `Ctrl`
= `Cmd` on macOS. `1`–`9`, `F5`/`F9`, `R`, `I J K L H N` stay unbound (flight reserves).

| Action | Key / mouse | | Action | Key / mouse |
|---|---|---|---|---|
| Ghost pitch / yaw / roll ±90° | `W`/`S` · `A`/`D` · `Q`/`E` | | Camera orbit | right-drag (trackpad two-finger drag) |
| Fine step 15° | `Caps Lock` (flight fine control) | | Pan | middle-drag / `Ctrl`+right-drag |
| Reset ghost rotation | `Ctrl+Backspace` | | Zoom / fast zoom | wheel, pinch / `Alt`+wheel |
| Symmetry ×1→2→3→4→6→8 / back | `Y` / `Shift+Y` | | Camera up / down the stack | `PgUp` / `PgDn` |
| Mirror ghost | `U` | | Frame selection / vehicle | `F` / `Home` |
| Angle snap | `C` | | Reset camera | `Backspace` |
| Place / place and keep | click / `Shift`+click | | Overlays centres / loads / nodes / symmetry | `F3` / `F4` / `F6` / `F7` |
| Cancel ghost | right click / `Esc` | | Hide UI | `F2` |
| Duplicate / delete | `Ctrl+D` / `Del` | | New / open / save / save as | `Ctrl+` `N` / `O` / `S` / `Shift+S` |
| Undo / redo | `Ctrl+Z` / `Ctrl+Shift+Z` | | Search | `Ctrl+F` |
| Staged item up / down a stage | `Alt+↑` / `Alt+↓` (stack focus) | | Launch | `Ctrl+Enter` |
| New empty stage | `N` (stack focus; no `Ins` on Macs) | | Menu | `Esc` (layered: ghost → selection → menu) |

Rotation keys act on the ghost, else on a selected radial part. Tooltips show keys; every input answers within 100 ms.

## 6. Staging editor

### 6.1 Stage stack

Listed **bottom = S1 = first**, `S<n>` numbered by activation as in flight. A row group:

```
 S4  ign VACUUM ×1                           [vac v]
     dv 6 052 m/s   TWR 0.78 Earth   2m 06s
     m 54.3 → 12.1 t
```

| Field | Meaning |
|---|---|
| Item chips | glyph + verb + label + `×n`: `ign` engine, `sep` decoupler, `jet` fairing, `rel` clamp, `dep` chute — never glyph alone |
| Conditions chip | `SL` / `vac` / `Moon`; **Auto** = `Earth ascent` for stages fired on the pad (as built, T7; was `Earth SL`), `vac` otherwise; header `[Auto v]` sets all |
| `dv` | burn from this activation to the next: rocket equation, flow-weighted Isp at the chip's pressure, thrust limiters applied |
| `TWR` | thrust at chip pressure / (mass at ignition × the chip body's surface g); hover: at burnout |
| Burn time | full throttle to depletion of the lit engines |
| `m a → b t` | vehicle mass at ignition → burnout; hover: the stage's own wet/dry |
| Non-burning stage | one line, items only |

- **Hover a stage:** its parts outline `accent` 1.5 px; the CoM track marks its span.
- **Drag** a chip to another stage or a gap (new stage); drag a header to reorder. Drop line 2 px `accent`; empty
  stages vanish.
- **Unstaged tray** on top, only when non-empty: activatable parts in no stage, `caution` diamond.

### 6.2 Auto-staging (default ON)

Segments = parts between decouplers; depth = distance from the command part.

1. **S1:** ignite engines in every segment with no decoupler beyond it (core and strap-ons); release clamps.
2. Each decoupler set, **deepest first** (a symmetry set shares a stage): `sep` + `ign` for the engines of the
   segment it leaves at the bottom.
3. Fairings: own stage right after the first stack separation.
4. Last: capsule separation, then parachutes. Legs and panels are not staged (toggled in flight).

In a stage the sim runs **ignite → release clamps → separate → jettison → deploy** (delays: engineering, M2
staging). A manual drag sets **auto OFF** (`[Reset to auto]` restores); new parts then land in the unstaged tray.

### 6.3 Staging checks

| Mistake | Level | Text |
|---|---|---|
| Engine below a decoupler lit in its stage | Caution | `S2 ignites BOOSTER ×1 below the decoupler it fires - the engine is dropped as it lights` |
| Engine above a decoupler lit earlier (interstage not vented) | Caution | `S1 ignites VACUUM above the S2 decoupler - it fires into the stage below` |
| Chutes before capsule separation | Caution | `Parachutes deploy in S5, before the capsule separates in S6` |
| Chutes before a jettisoned heat shield goes | Caution | `Parachutes deploy in S6 with the heat shield still attached` |
| Fairing in the lift-off stage | Caution | `Fairing jettisons at lift-off - payload exposed through max-Q` |
| Activatable part unstaged | Caution | `Parachute ×3 in no stage - it will never deploy` |
| Clamps unstaged | Blocker | `Launch clamps are in no stage - the vehicle stays held to the pad` |

## 7. Engineering overlays (3D view)

Vector painter, constant widths, no glow, on top with the 1 px `#000` @ 60% halo. Toggles: tool strip and
`F3`/`F4`/`F6`/`F7`; the legend lists what is on, glyph + word.

| Overlay | Glyph | Token | Detail |
|---|---|---|---|
| CoM wet / dry | quartered circle 16 px (drawing-office symbol), filled / outline | `marker` | `CoM 22.4 m` |
| CoM track | dotted wet → dry, tick per stage burnout `S1`, `S4` | `text.secondary` | |
| CoT + thrust line | small circle + arrow along net thrust | `marker` | `caution` if the line misses the CoM by more than gimbal range |
| CoP | open circle with two opposed side chevrons | `marker`, `caution` when ahead of CoM without authority | `CoP 31.0 m` at the §9 aero case |
| Nodes (`F6`) | free stack node: disc outline at true diameter; radial band outline; engine positions small circles | `line.strong`; ghost-compatible `accent` | hover: kind, diameter, occupant |
| Loads (`F4`) | ring at each connection, width by utilisation | < 70% `line.strong`; 70–99% `caution` + diamond + `%`; ≥ 100% `warning` + filled square + `%` + dashed | hover `S2 interstage · bending 118% of limit · max-Q` |
| Symmetry (`F7`) | stack axis dashed, spokes per set | `line.subtle` | |

**Load case** (legend, with `F4`): `[Worst][Pad][Lift-off][Max-Q][Peak accel]`; Worst (default) shows each
connection's highest utilisation and names its case. Computed by `IStructuralModel` (ADR-0018) on §9's cases.

## 8. Target — a goal without missions

Top bar `TARGET`: `None` · `LEO 200 km` · `Lunar landing and return` · `Custom Δv [_____ m/s]`. Feeds the budget
strip and the Δv check.

```
BUDGET  Lunar landing and return  est.        short 1 240 m/s
[ascent 9 400 |TLI 3 150|LOI 850|desc 1 900|asc 1 850|TEI 900]   required
[====== S1 ======|=== S4 ===|== S5 ==|= S6 =|////////////////]   stages as configured
```

Legs to scale, stage bars under them in staging order: the player sees **which stage flies which leg** and where
it runs short (gap hatched `caution`). Hover a leg: from/to, glossary; Earth return costs no Δv (aerobraking).
Legs are **estimates** incl. typical losses, in one data asset valued by the `astrodynamicist` (placeholders above).

## 9. Validity checklist

Header `READY` (`nominal` chip + word), `READY - 2 cautions` or `2 BLOCKERS`. A click on a line frames its parts
and turns on the overlay showing the cause. **Blockers disable Launch** (tooltip names them); cautions are listed
once in a sheet `Launch with 2 cautions?` `[Launch]` `[Back]`.

| Check | Level | Text (example) |
|---|---|---|
| No command part | Blocker | `No command part - the vehicle cannot be controlled` |
| No engine lit in S1 | Blocker | `No engine ignites in S1 - nothing lifts the vehicle` |
| Lift-off TWR < 1 | Blocker | `Lift-off TWR 0.86 (Earth SL) - thrust below weight, the vehicle stays on the pad` |
| Loose parts | Blocker | `3 parts not connected to the vehicle` `[Delete loose]` |
| No stages · clamps unstaged | Blocker | `Staging is empty - nothing can be activated` · §6.3 |
| Δv short of target | Caution | `dv 8 572 m/s - 828 m/s short of LEO 200 km (est.)` |
| CoP ahead, gimbal holds | Advisory | `CoP 4.2 m ahead of CoM at S1 burnout - unstable, held by engine gimbal` |
| CoP ahead, no authority | Caution | `CoP 4.2 m ahead of CoM - unstable, and S1 has no gimbal to hold it` |
| Connection over limit | Caution | `S2 interstage: bending 118% of limit at max-Q (predicted)` |
| Connection ≥ 90% | Advisory | `S1 tank joint: axial 93% of limit at peak acceleration` |
| Staging mistakes | Caution | §6.3 |

Real launchers are often aerodynamically unstable and fly on gimbal: the CoP check judges **control authority**
(Honest). **Reference cases** (data asset, `astrodynamicist`): Pad (1 g, clamped); Lift-off
(full thrust, Earth SL); Max-Q (q 35 kPa, AoA 3°, Mach 1.2, full thrust); Peak accel (each stage at burnout); CoP
at AoA 3°, Mach 0.8.

## 10. Part panel

Bottom-left of the work area, 320 px; opens on selection (catalogue hover: read-only); `[x]`/`Esc` closes.

| Section | Content |
|---|---|
| Identity | name, category, diameter(s), `ROOT`, stage (`S1`), symmetry `×9` |
| Mass, size | dry / wet, CoM in part; length, diameter |
| Modules | engine: thrust SL/vac kN, Isp SL/vac s, mass flow kg/s, throttle range %, gimbal ±deg, restarts; tank: capacity per resource; decoupler: impulse N·s; chute: deploy pressure kPa, descent rate m/s |
| Resources | per resource mass and volume m³; **fill slider** 0–100% (1%, `Shift` 10%) |
| Structural limits | per node: axial compression/tension kN, shear kN, bending kN·m; worst utilisation % + case |
| Thermal limits | `—` until M5 (row reserved) |
| Tweakables | fill · thrust limiter 40–100% · `[Move to stage v]` for decouplers/fairings · `Preview deployed` for legs/panels/chutes (visual only, not saved) · `[Make root]` |

Edits apply to the symmetry set (`Alt`: this part). One undo step per change; read-outs follow sliders live.

## 11. Craft files

| Action | Behaviour |
|---|---|
| New / Open / Save / Save as | `Ctrl+N` / `Ctrl+O` (list) / `Ctrl+S` (first save asks a name) / `Ctrl+Shift+S` (new id) |
| Duplicate · Delete · Rename | in the list: `<name> copy` · confirm sheet naming it, not undoable · click the name in the top bar |

- **List:** cards sorted by **last edited**: thumbnail (captured on save, fixed 3/4 camera, hall light), name,
  parts, height, lift-off mass, Δv vac, edited (UTC). Search by name.
- **Stock row first** (`STOCK`): **LV-1**, **lunar mission vehicle**; read-only, open = `Open as copy` (unsaved).
- **Name:** 1–48 chars, unique (`Name in use`), default `Untitled vehicle n`.
- **Unsaved changes** on New, Open, Exit, Quit: `Save changes to "LV-1 copy"?` `[Save]` `[Don't save]` `[Cancel]`.
  Autosave of the working vehicle 5 s after each command; after a crash `Restored unsaved vehicle from 14:02 UTC`.
- **Missing part definition on load:** grey placeholder with its mass; blocker `Part "x" no longer exists - replace or delete it`.

**Record (JSON, Newtonsoft):** `format_version`, `craft_id` (GUID), `name`, `created_utc`, `edited_utc`,
`game_version`, `root_index`, `parts[]` {`index`, `part_def_id` (stable string), `parent_index`, `parent_node_id`,
`own_node_id`, `radial` {`height_m`, `angle_rad`}, `rotation` (quaternion in the parent node frame), `mirrored`,
`symmetry_group`, `tweakables`}, `loose_roots[]`, `staging` {`auto`, `stages[]` {`part_indices[]`, `conditions`}},
`target`. Sidecar PNG thumbnail. Positions are derived from nodes on load, never stored.

## 12. Flow in and out

```
ENTRY:    Continue -> last scene of the sandbox save
          Assemble -> ASSEMBLY (last edited vehicle, or empty hall)
          Fly a stock vehicle -> LV-1 / lunar mission vehicle -> PAD
          Settings, Quit
ASSEMBLY: Launch -> blockers? stay, checklist header pulses once
                 -> cautions? sheet [Launch] -> snapshot "as launched"
                 -> pad occupied? sheet `Pad occupied by LV-1 - replace it?`
                 -> ROLL-OUT (4 s shot at the pad, any key skips) -> FLIGHT HUD (T+ —)
FLIGHT:   Esc menu: Revert to launch (F10) -> PAD with the snapshot
                    Revert to assembly -> `Discard this flight since launch?` -> ASSEMBLY with the snapshot
                    Return to assembly (on the pad before ignition, no confirm)
```

Launch does not save the file; both reverts restore the snapshot. Revert to assembly also sits beside `[Revert to
launch]` on the vehicle-lost alert. Other vehicles stay (design §3). Reduce-motion: roll-out is a cut.

## 13. States and edge cases

| Case | Behaviour |
|---|---|
| Empty hall | stand, ruler, grid; one line `text.secondary`: `Pick a part from the catalogue. The first part placed is the root.` Read-outs `—` |
| Loose parts | on the floor beside the stand, `caution` outline, out of every read-out, blocker; they keep their sub-tree (build a booster aside, then attach it) |
| Taller than the hall | allowed, roof fades; advisory `Vehicle 138 m - above the hall's 120 m clear height` |
| Part limit | at 300 placing is refused: `Part limit 300 reached` |
| Slow recompute | async; values change ≤ 100 ms or dim to `text.tertiary` + `computing`; the 3D view never waits |
| Not applicable | `—`, never `0` |
| Save error | top-bar alert `Could not save - disk full`; vehicle kept in memory |
| Accessibility | as flight §8; loads carry width + glyph + %; glossary tooltips on Δv, TWR, Isp, CoM, CoT, CoP, max-Q |

## 14. Element → data source (`AssemblyViewModel`)

| Element | Fields (units in the names; positions in the vehicle frame) |
|---|---|
| Craft | `craft.name`, `craft.is_dirty`, `craft.is_stock` |
| Totals | `vehicle.part_count`, `vehicle.part_limit`, `vehicle.mass_wet_kg`, `vehicle.mass_dry_kg`, `vehicle.height_m`, `vehicle.max_diameter_m`, `vehicle.delta_v_as_configured_mps`, `vehicle.delta_v_vac_mps`, `vehicle.liftoff_twr` |
| Ghost | `ghost.snap_node_id`, `ghost.compatibility` {ok, wrong_kind, wrong_diameter}, `ghost.reason`, `ghost.delta_mass_kg`, `ghost.delta_dv_mps`, `ghost.delta_twr` |
| Stages | `stage[i].number`, `stage[i].items[]` {part_ids, action, label, symmetry_count}, `stage[i].delta_v_vac_mps`, `.delta_v_asl_mps`, `.delta_v_ref_mps`, `.twr_ignition`, `.twr_burnout`, `.burn_time_s`, `.mass_start_kg`, `.mass_end_kg`, `.stage_wet_kg`, `.stage_dry_kg`, `.conditions` {body, pressure_pa, g_mps2, is_auto}; `staging.auto`, `staging.unstaged[]` |
| Target | `target.kind`, `target.legs[]` {name, delta_v_mps, covered_by_stage[], shortfall_mps}, `target.required_mps`, `target.margin_mps`, `target.is_estimate` |
| Checklist | `checks[]` {level, kind, part_ids, values}, `checks.blocker_count`, `checks.caution_count`; text from the UI text table (as flight §10) |
| Centres | `com_wet_m`, `com_dry_m`, `com_track[]` {stage, position_m}, `cot_m`, `thrust_dir`, `thrust_line_offset_rad`, `cop_m`, `cop_case` {mach, aoa_rad}, `cop_margin_m` (+ = behind CoM), `control_authority_ok` |
| Loads | `connections[]` {id, parent_part, child_part, position_m, utilisation, governing, case}, `load_case_selected` |
| Nodes | `nodes[]` {id, part, kind, diameter_m, position_m, occupied, compatible_with_ghost} |
| Part panel | `selection.part_def_id`, `.mass_dry_kg`, `.mass_wet_kg`, `.length_m`, `.diameters_m[]`, `.modules[]` {kind, values}, `.resources[]` {name, mass_kg, volume_m3, fill}, `.limits[]` {node, axial_n, shear_n, bending_nm, worst_utilisation, case}, `.tweakables[]`, `.is_root`, `.symmetry_count` |
| Catalogue, files | `catalogue[]` {id, name, category, diameters_m[], card_values[], thumbnail, fits_selection}; `crafts[]` {id, name, thumbnail, edited_utc, part_count, height_m, mass_wet_kg, delta_v_vac_mps, is_stock} |

**As built (Sprint 3 T1, `Spatium.Core.Assembly` / `Spatium.Meta.Crafts`; the view model maps these):**
- **Frame:** Core vehicle frame, +Z up the stack, origin at the root part's origin; heights = `z − DesignGeometry.DatumZ`.
- **Totals:** `DesignReadout.PartCount/PartLimit`, `Performance.MassWet/MassDry/DeltaVAsConfigured/DeltaVVacuum/LiftOffTwr`, `Geometry.Height/MaxDiameter`.
- **Ghost:** `IPlacementPreview` → `Check` (`AttachCompatibility` adds `Occupied`, `Cycle`, `UnknownNode`), `DeltaMass`, `AffectedStage`, `DeltaV/Twr` before and after (the UI takes the difference).
- **Stages:** `StageReadout` (`DeltaV` = `delta_v_ref` under `Condition`, `DeltaVVacuum`, `DeltaVSeaLevel`, `TwrIgnition/TwrBurnout`, `BurnTime`, `MassAtIgnition/AtBurnout`, `StageWetMass/DryMass`, `Propellant`, `PressureAtBurnout`, `Items` with `Action`, `PartId`, `Count`); `Condition` = `ResolvedCondition` {`Body`, `AmbientPressure`, `SurfaceGravity`, `IsAuto`}; `staging.unstaged` = `Performance.Unstaged`.
- **Auto on the pad is `Earth ascent`, not `Earth SL` (T7):** Δv = vacuum Δv − ∫A·p(t)/m(t) dt along `ReferenceAscent` (LV-1's flown altitude-time path through the atmosphere model); TWR at ignition at sea level, at burnout at the ascent's pressure then. LV-1 S1 4,986 m/s (flown back-pressure 69, estimate 69). A fairing/shroud jettisoned inside a burn (shared-plane decoupler, no engine, before the next ignition) is taken at that burn's ignition by the flight `StageStack` — the HUD's Δv too.
- **Target:** `DeltaVBudget` (`Legs[]` = `LegCoverage` {`Leg`, `CoveredBy[]` {stage, Δv share}, `Shortfall`}, `Required`, `Margin`, `IsEstimate`). `MissionTargetCatalog` is built from the launch site, launch body and the ascent program's orbit and azimuth: ascent leg = √(μ/(R+h)) − ωR·cos φ·sin A + 1,550 m/s (gravity + steering + drag, the stock vehicles' flown mean) = 8,926 m/s to 200 km from 28.5° N due east; estimates agree with the flown LV-1/LV-9 margins within 100 m/s.
- **Checklist:** `DesignChecklist.Items` (`ChecklistItem` {`Id`, `Severity` incl. `Advisory`, `PartInstanceIds`, `Values` keyed by `CheckValueKeys`, `Staging`}); counts for blockers, cautions, advisories. Connections: caution over the design limit (`ConnectionPrediction.WorstDesignLimitUtilisation` ≥ 1, i.e. failure / `StructuralLimitRules.UltimateFactor` 1.4) and over failure; no separate 90 % advisory. Advisory `ConnectionHeldByAccelerationLimit`: `S1 interstage: compression exceeds its design limit above 4.75 g at S1 burnout - the ascent program limits it to 4.00 g`. Unbalanced thrust is judged only with an engine lit in S1.
- **Centres:** `CentresReadout` (`ComTrack` at each propulsive stage's burnout; `CopCase` carries q; adds `AeroMomentAtMaxQ`, `GimbalMomentAvailable`, `ControlMargin`; max-Q judged on the lift-off mass).
- **Loads:** `ConnectionPrediction` {`ChildInstanceId` = id, `ParentInstanceId`, `Position`, `PerCase[]` parallel to `DesignReadout.LoadCases` (Pad, Lift-off, Max-Q, each stage's burnout), `WorstUtilisation`, `Governing`, `WorstCase`, `Headroom`}. A burnout case is evaluated at min(full thrust, the ascent program's acceleration limit — `FlightControlSettings`, 4 g) and says so (`LoadCase.IsAccelerationLimited`); no gimbal steering in it, so it reads a few points under flown peaks (LV-1 84 % of design vs 94 % flown).
- **Nodes:** `DesignGeometry.Nodes` (`DesignNode`: occupancy per facing — a node holds one end-to-end and one shared-plane attachment, as LV-1's fairing needs); compatibility by `IAttachmentRules`.
- **Auto-staging:** one action kind per activation (LV-1: ign, rel, sep, ign, jet) until the simulation has in-stage delays.
- **Placement (§4, §10):** the ghost and the click share one `DesignPlacement` (part, engine ring, sub-assembly; symmetry and roll included; the modifiers held each frame, so `Alt` previews one engine) → `IPlacementPreview.Preview` and `IVehicleDesignEditor.Place`: one edit, one undo step. Auto-staging keeps a stage's condition by its parts, not its index. A blueprint opened as a design gets the symmetry groups the editor would have made (engine rings; evenly spaced radial sets).
- **Launch (§12):** `ILaunchReadiness` is the one rule (no root, or checklist blockers, refuse), judged from the screen's checklist (one analysis per edit); `IAssemblySessionCommands.Launch()` returns its `LaunchVerdict` for the button and `Ctrl+Enter` alike.
- **Flight menu (§12):** also offers Exit to entry, behind its own confirm (`Leave this flight for the entry screen? It is not saved.`) — leaving discards the flight as Revert to assembly does, so it asks the same way.
- **Threading (§13 recompute):** the analysis graph (`DesignAnalysis`, `DesignStagePerformance`, `StageStack`, `DesignVehicleBuilder`, `DesignGeometryService`, `ReferenceAerodynamics`) and the part catalogue are main-thread only; "async" recompute means spread over frames, not threads. The craft library's `…Async` forms put only file I/O on the thread pool; deserializing and registering missing parts happen on the main thread. Unreadable files are listed with their error.
- **Craft record:** §11 names, but `roll_steps` (15°) and `radial` {`angle_rad`, `height_m`} replace `rotation`; adds `description`, `dry_mass_kg`, `next_index`, `next_symmetry_group`, `summary`; no `mirrored`; the deployed preview is not saved.

**Formatter additions (extend flight §7, one home):** mass < 1 000 kg kg 0 dp, else t (2 dp < 100 t, 1 dp above);
thrust kN 0 dp, MN 2 dp ≥ 10 000 kN; Isp s 0 dp; TWR 2 dp; length m 2 dp < 10 m, else 1 dp; diameter as the
standard value; pressure kPa 1 dp; load % 0 dp (N, kN·m on hover); mass flow kg/s 1 dp.

## 15. Open — GM decisions

1. **Mismatched stack diameters never connect** (adapters required) — recommend: teaches real interfaces.
2. **Hall of 120 m clear height,** taller allowed — recommend; open-air stand as fallback.
3. **Part limit 300** — recommend; revisit with frame times in a built player.
4. **No key for Revert to assembly** (menu and vehicle-lost alert only) — recommend: rare and destructive.
5. **Lift-off TWR < 1 is a blocker** — recommend, as nothing useful can follow.
6. **Target budgets and reference load cases** are data assets valued by the `astrodynamicist` before build.
7. **LV-1 must carry a command part** to pass the checklist — confirm.
