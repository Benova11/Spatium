# Sprint 6 — UX gate re-run on the 2026-11-24 captures

Reviewer: ux-designer, 2026-11-24. **Verdict: not passed** — five blockers, all in read-model rules, formatting and
layout. Frames under `art-source/review/sprint6/2026-11-24/`: RT = `mission_round_trip/`, PM = `pad_mission/`,
SL = `save_load/`, ST = `settings/`.

## Sprint 5 gate blockers

| # | Status | Evidence |
|---|---|---|
| B1 one press strands the crew | fixed (residual: should-fix 9) | RT 14b, 30b; RT 09a does not show the S7 confirm |
| B2 hints on the wrong trigger | mostly fixed | PM 01, RT 13, 19, 26, 33; hint #1 (wings) never shows (RT 05, 09) |
| B3 next-event wording | partly fixed | RT 29 right; RT 02 `next: sunrise … stop: battery empty`; none under chutes; stale after splash (RT 37) |
| B4 burn block vs plan | fixed in BURN, broken beside it | RT 08, 27; PROGRAM block `0m 42s left` (blocker 5) |
| B5 lift-off stage row | fixed | RT 22 |
| B6 map markers stuck | fixed | RT 26b, 26c |
| B7 bank direction | fixed | RT 33, 34 |
| B8 dead HUD on vehicle lost | fixed (T6 frames); button wording after T6b not captured | `t6/systems_early_separation/37_lost`, `t6/systems_wings_stowed/90_crew_lost_panel` |
| B9 ending | mostly fixed | RT 37b, 39; should-fix 11, 12 |

## Blockers

1. **False terrain WARNING in nominal braking** (RT 16b; RT 16): `WARNING Full thrust cannot stop above the terrain -
   impact in 2m 02s at 980.9 m/s` and a red `STOP 20.9 km` with THR 90 %, margin +695 m/s, VS −33 m/s at 13.9 km. Model:
   stop distance from total speed against height, ballistic time to impact. Fix: full-thrust retrograde propagation, fire
   only if velocity reaches zero below the terrain; show `STOP +9.8 km above terrain`, red only when negative.
2. **Power caution tells the player to deploy wings the procedure needs stowed** (RT 21; amber RT 16–18, 22–25, 27):
   `Battery empty in 5h 18m - solar wings stowed; deploy them (Alt+U)` before a lift-off reaching 0.81 g (wing limit
   0.5 g). Fix: with ASCENT/DESCENT engaged or an EXEC burn within 30 min peaking above the wing limit, stowed is
   expected — neutral row `wings STOWED for ascent - peaks 0.81 g, limit 0.5 g`; caution only if empty-in < phase end + 1 h;
   post at once after cut-off if still stowed.
3. **Capsule battery caution through every nominal entry, numbers contradict Core** (RT 31–37 vs 39): empty-in 3h 52m →
   2h 59m → 2h 50m → 7h 08m after splash; summary says 43 % after 4 h. Fix: one estimator (the summary's) for the alert;
   post only if empty < splashdown + 4 h; from EI − 30 min consequences beyond splash + 4 h are neutral (LiOH 23 h).
4. **TLI plan: PROGRAM block drawn over the node panel** (RT 06). Fix: collapse a DONE program block to its header when
   the node panel is open; anchor the node panel below the right-column stack + 12 px, never overlapping.
5. **Two burn times at TLI ignition** (RT 08): BURN `9m 34s left`, PROGRAM `0m 42s left`. Fix: same read model; if the
   short time is the current stage's, label it (`S4 CORE 0m 42s · then S7 TLI`).

## Should-fix (ranked)

1. 130 % HUD scale overlaps (ST 05: SPD box over the STAGES Δv total); test 150 %.
2. Capsule RCS two values (RT 31–37): stage row `RCS 229 kg` vs SYSTEMS `59.1 kg` — one source, the active host.
3. LOS reads as a fault at lift-off (PM 06, RT 01): three DSN stations only. Model: launch-range tracking to insertion;
   interim wording: `LINK none (DSN out of view)` neutral in Earth orbit, pin LOS only for lunar occultation; label the
   collapsed `NONE`/`LOW` as `LINK LOW`.
4. Next-event line by phase: ASCENT `next: orbit in …`, DESCENT `next: touchdown est. in …`, ENTRY `next: drogue est.` then
   `splashdown est.`; hidden after splashdown; `stop:` only when before phase end + 1 h.
5. Quiet HUD fades the prompt a program or hint is waiting on (RT 30, PM 02–03).
6. Stale stage-lock text (RT 04, 07, 09) — build from the current event.
7. `Pe 755.7 km (entry)` on the outbound coast (RT 11) — tag only below the EI altitude.
8. SYSTEMS caution by colour only (RT 31–34) — always the shape and the pinned row.
9. Lunar-orbit jettison wording where the capsule alone cannot return (RT 25) — warning level.
10. Overruns and mid-number wraps (RT 07, 14c, 16c, 19, 21, 22, 35; SL 04, 05) — non-breaking spaces in values.
11. Summary totals compare unlike things (RT 39); add `CREW 2 recovered`; group digits.
12. Splash camera far (RT 37b). 13. Hint #1 never shown — trigger at TLI cut-off, queue hints.
14. Two site distances (RT 16c). 15. Settings panel see-through over the entry menu (ST 02, 03).
16. Three staging texts at once (RT 07).

## Polish

Bare `;` key (PM 01); `CA … in –`, `shadow in —`; pins at ×100 000+; map lines over panels (RT 26c, 28); corridor
marker over `−6.5`; `cmd 0` and `DROGUE FILLING 0.00` without units; `[x] jettison return stage` unnamed; `max 4x`
reason wording; `TEI budget 950 m/s` undefined; `BURN 1` vs `burn 9 done`; TTI while climbing; ORBIT block while landed;
save list (truncated vehicle, MET without seconds, confirm buttons without key hints, empty STATE on a damaged save);
CONTINUE in mono; RCS drains on the pad 399 → 394 kg (holds firing on the clamps); `Periapsis 38 km` caution on a
planned entry (to verify).

## Done-when read

1 not met (blockers 1, 4, 5; single-press safety met) · 2 met (panel wording after T6b unverified) · 3 met on the
player's path (night scripted run is a look debt) · 4 margins run, undermined by blockers 2 and 3 · 5 met.

## GM's by-hand checklist

1. Each 2 s double press (S7 disposal, S9 at lunar lift-off, S11 in lunar orbit and at EI − 15 min): one press does nothing destructive.
2. `F5` anywhere, `F9` twice (with `fn` on a laptop): arrives paused; one `F9` does nothing.
3. `Alt+U`, `Alt+H`, `Alt+B`, `F6`: response within 100 ms; refusals give a reason.
4. Edit the TLI node with the mouse: controls reachable under the PROGRAM block?
5. Fly powered descent by hand: when does the terrain warning fire, does STOP make sense?
6. Warp to a power stop: stops at 24 h and 1 h with `warp stopped - …` for 5 s.
7. Audio: alert tones per level, three volume sliders, plasma and splash.
8. Camera: night ascent keeps the rocket in frame; reduce motion removes shake, splash ease, map transitions.
9. HUD scale 130 % and 150 % in flight and on the map.
10. Quit from the menu → CONTINUE; quit from the OS → no autosave expected.
11. Lose the vehicle and the crew: panel buttons say `Load latest save … F9` and act on one press.
12. Coast 10 min unpaused for the periodic autosave; switch quality tiers.
