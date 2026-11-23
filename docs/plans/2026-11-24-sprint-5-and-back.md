# Sprint 5 — And back (M5)

2026-11-21 → · **Goal:** from the lunar surface the player lifts off, plans and flies the return, separates,
re-enters, deploys parachutes and splashes down — by hand or with the flight computer — and can fly any of it from
the cockpit. **GM approval:** standing (2026-11-20). Specs: `docs/specs/2026-11-23-m5-flight-dynamics-brief.md`,
`docs/ux/2026-11-23-return-and-entry.md`.

## Done-when (gate 6)

1. Staging cannot end a mission by accident; the burn program says when it must be engaged.
2. Lunar lift-off into the return plane, TEI planned on the map against the entry corridor, corrections flown.
3. Entry with heating, g-load and a guided or hand-flown bank profile; a wrong attitude or angle fails honestly.
4. Parachutes inside their envelope; splashdown in the ocean near the predicted point; a mission summary.
5. One continuous mission, Earth pad → Moon → Earth, in Core and in the game with the same numbers.
6. The cockpit view at the mood board's bar.

## Board

| # | Task | Owner | State | Gates | Notes |
|---|------|-------|-------|-------|-------|
| T1 | Staging rules in Core (next-action prompt, staging pair, lock-out, confirm to drop a firing stage), stage labels by role, EXEC engage-by, STOP in any regime, the UX review's M4 findings, input hardening | engineer (opus) | merged | 1✅2✅(9)3✅(614)5✅(16) | `sprint5/t1-staging-and-ux-fixes` |
| T2 | Core control: attitude-command rate and acceleration limits (LV-9 breaks at kicks 4.1–4.3° from a steering transient at hand-over; the stock 3.8° peaks at 87 % of failure), stage-level attitude thrusters (ORIENT 18 min → ≤ 3.5 min), budget lines | engineer (opus) | merged | 1✅2✅3✅(564)5✅ in worktree | `sprint5/t2-attitude-control` |
| T3 | Core entry physics: entry read-out for any segment, capsule aero data (trim from a lateral CoM offset), entry attitude mode, Sutton–Graves heating + ablation + shield failure + part heating, parachutes (q and Mach limits, reefing), land/sea mask and water contact | engineer (opus) | merged | 1✅2✅(9)3✅(597)5✅(16) | `sprint5/t3-entry-physics` |
| T4 | Core programs: lunar ASCENT (ignite attached, release at T/W 1.2, plane rule, 15 × 100 km), ENTRY (predictor–corrector on bank, g limiter, reversals, manual and ballistic modes, chute sequence), return planning read-outs (landing point on the rotating Earth), mission record, in-memory checkpoints | engineer (opus) | merged | 1✅2✅(9)3✅(638)5✅(16) | `sprint5/t4-return-programs` |
| T5 | Engine + UI: SURFACE block and windows, TEI corridor gauge and splash marker, entry column and bank indicator, chutes row, splashdown report and mission summary, hints, surface point picking | engineer (opus) | in progress | | `sprint5/t5-return-entry-ui` (T4-fed parts follow) |
| T6 | Cockpit view: interior art (Blender), working displays, head look, lighting modes, entry plasma | art + engineer | merged | 1✅2✅(9)3✅(623)5✅(16) | `sprint5/t6-cockpit` |
| T7 | Look: Earth entry (plasma, heating glow), parachutes, the sea and splashdown, capsule afloat | engineer (opus) | in progress | | `sprint5/t7-entry-look` |
| T8 | Reviews, end-to-end mission Earth → Moon → Earth, gauntlet, status | producer + engineer | todo | | includes the unreviewed final diffs of S4-T11 and S4-T7c |
| T9 | Core fixes from the Sprint 5 gate-4 review and the astrodynamics review (checkpoint restore caches, estimator wind-up, ENTRY re-engage, radiative heating, SPIN/BACKUP modes, loosened tests) | engineer (opus) | in progress | | `sprint5/t9-core-review-fixes` |

## Decisions taken by the producer under the standing approval (GM may overturn)

- UX spec §19 defaults (staging pair and lock-out; ENTRY never jettisons; read-only cockpit; baro chutes with a manual
  key; no blackout cue; in-memory checkpoints).
- Crew limit 12 g (ends the mission, does not destroy the vehicle); splash label "ocean"/"land" only; a survivable
  landing on land completes the mission; capsule land limit 9 m/s.
- Radiative heating stays unmodelled (stated); default return 2.7 d; lunar ascent prograde; stage-level attitude
  thrusters added now; budget lines: TLI 3,240, deorbit 22, lunar ascent 1,850, TEI 950, corrections 30.

## Cut order if it runs long

Bank reversals → heating of non-shield parts (exposure rule instead) → reefing → mask resolution → predictor–corrector
(constant bank + manual instruments) → automatic plane targeting. Never cut: the release rule at lunar lift-off, trim
from the CoM offset with the entry attitude mode, Sutton–Graves + ablation + shield failure, the general entry
read-out, parachute limits, the ocean/land outcome, the attitude-command rate limit.

## Log

- 2026-11-21 — Planned from the M5 brief and UX spec (both also reviewed M4). T1–T3 dispatched.
- 2026-11-22 — All three engineers stopped on the account's weekly usage limit (resets 2026-11-22 17:00 Asia/Jerusalem). T1 has two commits plus a WIP commit on `sprint5/t1-staging-and-ux-fixes` (staging rules partly written, not compiled); T2 and T3 had written nothing yet. Resume each agent with its brief once the limit resets; nothing from Sprint 5 is on `development`.
- 2026-11-22 — Limit reset; T1–T3 resumed on their branches. Gate-4 review of the unreviewed S4 diffs (T11, T7c, T8) dispatched.
- 2026-11-22 — T6 (cockpit) dispatched. Gate-4 on the S4 diffs (T11, T7c, T8): REQUEST CHANGES, no blockers; T11's claimed fixes all present. Routed — **T4:** APPROACH re-entry ignores horizontal speed (`DescentAvailability`/`DescentEngagement`: refuse when v_h²/(2·g·tan θmax) exceeds distance + uprange); hand-flown node credit has no closing window (`NodeBurnRecorder`, `NodeExecutionStatus`: descent Δv counted against a flown deorbit node), ignition times cached per plan revision. **T7:** `TerrainPresenter._rebuilding` leaks on four exits (horizons stop rebuilding) and failed rebuilds retry every frame; Sun illuminance set in `InitializeSkyCommand`. **T8:** one home for the mission solvers (`MoonMissionPlanner` vs `LunarMission.Planning`). To M6 polish: `SurfaceReadouts.TryGet` cost, re-seat by lowest pad, key names from bindings, `AlertFeed` 655 and `PlanningReadModel` 524 lines.
- 2026-11-22 — **Paused at the GM's request; resume only on his word.** All work saved as commits, nothing on `development`. T1 `sprint5/t1-staging-and-ux-fixes` (far along: staging rules, STOP, UX items, input hardening, captures; last commit WIP, was waiting on capture runs). T2 `sprint5/t2-attitude-control` (clean tree; slew/acceleration limits, stage thrusters, LV-9 kick now 3.2°, budget lines; was updating sweep acceptance windows). T3 `sprint5/t3-entry-physics` (aero, heating, chutes, land/sea mask, entry LongRuns; last commit WIP, was debugging a trim/CoM-offset issue). T6 built on `sprint5/t6-cockpit`; merged with generated content on `sprint5/t6-integration` (gauntlet 1✅2✅3✅ 562, 5✅ 16; captures `cockpit_pad/orbit/moon` and `descent` still to take and judge). To resume: message each engineer to continue from its branch tip; finish T6 from the integration branch.
- 2026-11-22 — Resumed on the GM's word: T1–T3 engineers continuing; T6 integration continuing on `development`.
- 2026-11-22 — T6 first integration: setup clean, gauntlet 1✅2✅3✅(562)5✅, but the in-game captures fail the bar (interior mesh mostly not drawn, displays blown out, lighting modes identical, no window in the default view). Merge withdrawn; sent back with leave to verify headlessly in its worktree; forward windows to be enlarged on capsule exterior and interior.
- 2026-11-22 — **T2 merged.** Hand-over break-up gone (joints ≤ 68 % across kicks 2.5–4.2°), TLI ORIENT 1,071 s → 123 s, TLI residual 146 → 49 mm/s, return margin +0.27 t on the new lines. Producer decisions (GM may overturn): LV-9 stock kick 3.8° → 3.2° and the window is now 2.5–4.2° (4.3–4.5° too flat) because the kick is flown crisply instead of with ~2° lag. Captures on the merged build still owed. T3 reported complete (440 Core, 35 LongRun, entry 8.0 g / 2.77 MW/m² / splash 8.6 m/s) and is merging `development`; with it: EXEC steers along remaining Δv, land limits per hull, capsule land-landing load spike.
- 2026-11-23 — **T3 merged** after merging T2: gauntlet 1✅2✅(9)3✅(597)5✅(16). Entry (unguided, 65° bank): 8.0 g, 2.76 MW/m², 23 kg ablator, chutes 7.0/3.0 km, splash 8.6 m/s; reversal 130° in 12.8 s; EXEC steers along remaining Δv (residuals 5–25 mm/s); hull limits per part (capsule land 4/9, water 11/15 m/s); LV-9 13th stage = chutes. Owed: content rebuild (two assets hand-merged; mirror tests pass), `mission_moon` in game on T2+T3. The machine's headless-Unity slot is contended by another project's test runs (waits of 40 min+).
- 2026-11-23 — `mission_moon` flown in the game on T2+T3 (474 s wall): landed 26.7 m from the site at 1.00 m/s, descent 2,045.8 m/s, return stage 12.23 t. Forced content rebuild: only reference-id churn and the new CoM fields at 0 (reverted) — the hand-merged assets match. T4 dispatched.
- 2026-11-23 — **T1 merged**: gauntlet 1✅2✅(9)3✅(614)5✅(16); `mission_moon` in game on T1+T2+T3 (476 s): TLI 3,229.3 (vector residual 5 mm/s), MCC 14.2, LOI 901.9, deorbit 21.3, descent 2,045.8, landed 26.7 m at 1.00 m/s, return stage 12.23 t (3,424 m/s); the lift-off prompt reads `ignite S11 RETURN, release S9 DESCENT`. To T5: landing block SITE row clipped at the right edge; the `descent` scenario starts with an empty return stage. To T7: at PDI (Sun below the horizon) the ground is black with blown-out lit peaks and a speckle pattern; a lighter disc seam near the lander. Gate 4 not re-run on T1 after the merges (T8). Not driven by hand.
- 2026-11-23 — **T6 merged** (cockpit v2: closed lit cabin, Earth in the forward windows, readable displays; root causes were bare metas importing the FBX 100× and textures as cube maps, and emissive overflow under daylight exposure). **T4 merged** (Core): Earth→Moon→Earth LongRun twice bit-identical — lunar ascent 1,834 (1,850), TEI 930 at 2.9 d (950), return MCCs 0.3, guided entry 7.4 g / 2.48 MW/m² / miss 2.6 km / 6 reversals, splash 8.58 m/s Indian Ocean, return stage +0.45 t over reserve. Producer decisions: TEI proposal offers the cheapest return within budget (2.7 d costs 982 on the mission date); BALLISTIC is labelled an emergency mode (≈17 g). Open for T8/astrodynamicist: TEI table 4–5 m/s under the brief; descent engine relights ~0.3 s at lunar lift-off; state copier under IL2CPP. T7 dispatched (entry plasma, sea, splash, canopy look, cockpit look pass 2, terrain review fixes, terminator exposure). T5 told to merge and build the T4-fed UI.
- 2026-11-23 — Gauntlet on T1–T4+T6: 1✅2✅(9)3✅(638)5✅(16); `mission_moon` in game unchanged (26.7 m, 1.00 m/s, 486 s wall).
- 2026-11-23 — **Gate 4 on Sprint 5 (two passes) and the astrodynamics review: REQUEST CHANGES.** Core: 1 blocker (revision-keyed caches stale after a checkpoint restore → replay diverges), should-fix: checkpoint-phase memory not snapshotted, press counters not re-seeded on restore (phantom stage), disturbance estimator wind-up on the ground and across staging, ENTRY re-engage restarts at PREP, bank jump on mode switch, release T/W computed three ways, nine loosened tests. Engine: 1 blocker (capsule shell returns over the cockpit camera after staging), display RenderTextures duplicated across bundles (black in a player), cockpit Pe rule, duplicated rules in presenters, scope and HUD presenter over size. Astro: physics reproduced to ~1 %; the brief's TEI table was 4–5 m/s high (planner right); 17 g BALLISTIC is a too-slow spin and was asserted from the code's own output. Routed: Core + astro → **T9**; cockpit → T7; HUD/restore presenters/craft test → T5; `SandboxLifetimeScope` split (483 lines) → T8. Producer decisions (GM may overturn): radiative heating in now at 0.5 × Tauber–Sutton with a per-material flux limit (10 MW/m²) replacing the 5.7 rule; BALLISTIC → SPIN (20°/s, honest > 12 g) + BACKUP (constant-bank procedure, 8 g); reversal band 2° + 4°; RCS propellant draw deferred to M6 (stated).
