# Sprint 6 — the GM's hands-on session (gate 6)

What only Ben can verify: real keys, real ears, a real window. Everything else is covered by the gauntlet, the scripted
captures and the reviews (`docs/archive/reviews/2026-11-24-sprint-6-*.md`). Verdict goes in the Sprint 6 plan.

## Before you start

- Build and run the player at the machine (the screen must be unlocked): `tools/player/build-player.sh`, then open
  `Builds/macOS/Spatium.app`. For the frame cost at 1440p: `tools/player/build-player.sh --smoke` and
  `tools/player/smoke-player.sh` — it prints mean / p95 / p99 frame time on the pad, in ascent and in orbit.
- Or in the editor: open `Boot.unity`, Play.

## Fly (keys: `Space` stage, `G` program, `M` map, `,` `.` `/` warp, `;` warp to event, `F5`/`F9` save/load, `F10` revert)

1. Each two-press confirm (S7 disposal after TLI, S9 at lunar lift-off, S11 in lunar orbit and at EI − 15 min): one
   press must do nothing destructive.
2. `F5` anywhere, then `F9` twice (with `fn` on the laptop): arrives paused; a single `F9` does nothing.
3. `Alt+U` wings, `Alt+H` antenna, `Alt+B` dead-band, `F6` SYSTEMS: a visible response at once; refusals say why.
4. At the TLI plan, click `< > ×` on the node panel under the PROGRAM header. Is anything clipped or unreachable?
5. Fly powered descent by hand: does `STOP` fall steadily from the start of braking, and is it believable? Does the
   terrain warning fire only when you are really in trouble?
6. Warp towards a power stop: warp stops at 24 h and 1 h and says why for 5 s.
7. Land with the wings stowed and warp: a caution within seconds of touchdown.
8. At TLI and TEI cut-off with the wings still stowed: a caution posts.
9. During entry compare the `next:` line (drogue, mains, splashdown) with what happens.
10. Lose the vehicle and lose the crew (stow the wings after TLI and warp): does the panel say what happened and what to
    do, and do its buttons act on one press?
11. Quit from the menu, then CONTINUE. Quit from the OS (Cmd+Q): no autosave is expected — is that acceptable?
12. Coast 10 minutes unpaused: the periodic autosave appears in the list.
13. Force a failed save and EXIT (`chmod a-w ~/Library/Application\ Support/benefrat/Spatium/Saves`, `chmod u+w` after):
    the question appears, Esc and Enter mean STAY.
14. Settings: HUD scale 130 % and 150 % in flight and on the map (overlaps are known at 130 %), high contrast, reduce
    motion (no camera shake, no splash ease), the three quality tiers — a visible difference?
15. Camera: the night ascent keeps the rocket in frame; the splash moment.

## Listen (audio v0 has never been heard — synthesised placeholders, `Assets/_Project/Audio/PROVENANCE.md`)

| Sound | When | Listen for |
|---|---|---|
| `ignition` | every engine start | level against the loop that follows; no click |
| `engine_booster_loop` | first-stage burn | follows throttle and spool-down; loop seam; fades with air density |
| `engine_vacuum_loop` | upper stages, lander | only the structure-borne part in vacuum — is it too quiet or too present? |
| `wind_loop` | ascent through max-q, entry | rises with dynamic pressure, gone in vacuum |
| `stage_separation` | each staging | audible over the engines |
| `ui_alert` | a new caution or warning | one chime per alert, not per frame; never ducked by warp or the map |
| ducking | open the map; engage rails warp | world sound ducks on the map and goes silent under rails warp, comes back cleanly |
| volume sliders | Settings | master, world and UI each change what they say |

Not wired yet (files exist, nothing plays them): `ui_tick` (no HUD click hook), `rcs_loop`, `cabin_loop`. Not made yet:
entry plasma, parachute deployment, splash, touchdown, alert tones per level. Say which of these the slice needs.

## Decisions waiting on you (the producer went ahead on its recommendation; overturn any)

- Cabin free volume 8 → 3 m³ (the capsule's whole envelope is 6.87 m³): CO₂ reaches the loss level in 4.7 h without
  removal, the wings-stowed failure loses the crew at about T+10.4 h (was 18.25).
- "Crew lost" on oxygen stays at 10 kPa (conservative; 8 kPa is defensible).
- Gravity-gradient torque is not modelled: a big stack holding attitude in low Earth orbit should burn roughly 14 kg/h
  more than it does. Stated, to model later.
- Earlier ones still open: status doc, Open items 1.
