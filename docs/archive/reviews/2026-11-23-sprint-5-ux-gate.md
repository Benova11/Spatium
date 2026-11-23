# UX gate — M5 "And back" as built (2026-11-23) — not ready for the GM's session

Against `docs/ux/2026-11-23-return-and-entry.md`. Frames: RT = `art-source/review/sprint5/t8/mission_round_trip/`; siblings by folder.
Flyable end to end, read-outs mostly right. Five things block: one Space press can strand the crew; hints fire at the
wrong moments; read-outs contradict themselves in three places; losing the vehicle leaves a dead HUD; the ending is a debug table.

## Verdicts
§3 staging PASS WITH FIXES (B1) · §4 engage-by PASS · §5 surface PASS WITH FIXES (RETURN row missing; pad has no window) ·
§6 lunar ascent PASS WITH FIXES (B5, S9) · §7 return planning PASS WITH FIXES (B6, S10) · §8 PREP PASS WITH FIXES (S1) ·
§9 entry PASS WITH FIXES (B7, S2) · §10 chutes/splash/summary FAIL (B9, S13) · §11 cockpit PASS WITH FIXES (S12) ·
§12 failure/revert FAIL (B8) · §14 hints FAIL (B2).

## Blockers
B1. One Space press can strand the crew. RT 09/12/14 `SPACE separate S9 DESCENT` offered in transit and lunar orbit with
 99 % / 3 460 m/s in the stage, one press acts; RT 25 `SPACE jettison S11 RETURN` in lunar orbit (the only engine home);
 RT 01/23/24/27 the destructive option is the headline prompt in caution orange during every burn
 (`jettison S11 RETURN (firing - press twice)`). Fix: confirm rule for ANY stage holding > 1 % propellant, firing or not —
 first press `SPACE again to drop S9 DESCENT - 3 460 m/s unused` (caution, 2 s window). While a stage burns and its drop
 needs two presses the prompt reads neutral `S11 RETURN burning - 1 590 m/s left` (tertiary); drop text only after press 1.
B2. Hints fire on the wrong trigger and outstay. Drogue hint on the pad (00); 0.05 g hint at Earth lift-off and after
 burn-up; TEI hint on the TLI plan (06); return-coast hint at Moon SOI arrival (12); first-landed hint still up 2 h later
 (21–23). Fix: bind each hint to its exact §14 event (first TEI node = RESULT Moon→Earth; 0.05 g = ENTRY CAPTURE; return
 coast = Earth-bound after TEI; drogue = envelope OK under ENTRY); clear after 20 s, on phase change or on vehicle lost.
B3. `next: impact (Earth/Moon) in …` during powered ascent and under canopy (01–03, 23, 24, 35, 36). Fix: suppress while
 thrust > 0 or ASCENT active; under chutes `next: splashdown est. in 0m 25s`; near entry `next: entry interface in 7m 59s`
 not `Pe (Earth)` (29–32).
B4. Burn block disagrees with the plan at ignition. TLI plan 3 164 m/s · 9m 33s vs block `rem 3 806 m/s · 32m 22s left`
 (06 vs 08); TEI 930 · 1m 02s vs `rem 1 195 m/s · 12m 45s left` (26 vs 27). Fix: rem = Core's remaining Δv along the node
 vector; time left at full-throttle acceleration; gate test rem at ignition = plan ± 1 %.
B5. Lift-off frame says you cannot get home. RT 22 stage row `S11 RETURN 29% 1 079 m/s`; one second later 99 % / 3 403.
 Fix: until release list both rows, compute S11 Δv as if S9 were gone; status `releasing S9 DESCENT at T/W 1.20`.
B6. Map markers stuck in screen space (28: `EI −6.50 deg`, `Splash …` at the same pixels as 26b at another focus). Fix:
 reproject every frame; hide when the body is off-screen or < 8 px.
B7. Bank direction contradicts itself (entry_backup/03: dial `BANK 64 L · cmd 49 L`, PROGRAM block `BANK 64 R`). Fix: one
 formatter on the bank angle (right = +) for dial, PROGRAM block, map strip, cockpit.
B8. Vehicle lost leaves a dead HUD (entry_steep/08–10, entry_apex/08–09): dashes everywhere, stale warp line, lift hint,
 only REVERT TO LAUNCH; apex cause vague (`Burned up in the air at 76 km`) with no §8.2 attitude warning before it. Fix:
 hide the HUD, centred panel — cause line (`Capsule entered apex-first - heat shield 168 deg off the airflow; burned up
 at 76 km (Earth)`), three key numbers (γ at EI, peak heat, bondline), buttons `[Revert to checkpoint: EI − 30 min
 (Earth)  F10]` `[Revert to launch]` `[Return to the hall]`; fire the §8.2 attitude warning when q > 100 Pa.
B9. The ending is not worthy (38, 39). No splashdown moment (38 = 37; no SPLASHDOWN state; γ `−89.92 deg`; PRED stuck).
 Summary: 720 px debug table, ~13 px type, 10 px buttons; no crew line, BUDGET, total or margin; `Lunar ascent 19 / 1 834`
 (circularise node leaked into PLANNED), `Mid-course (return) 0 / 0`; lowercase `deorbit`, `descent`; no surface time.
 Layout: panel 1 040 × 520 px in the lower third (horizon and capsule above), header 22 px, body 16 px, tabular numbers:
```
MISSION COMPLETE                                        LV-9 · capsule, 2 crew
Earth → Moon → Earth   2031-03-26 01:15 UTC → 2031-04-01 22:53 UTC   6d 21h 37m
LEG                    PLANNED     FLOWN       Δ   STAGE
Ascent to orbit        8 926 est.  8 924      −2   S1 BOOST, S4 CORE
TLI (free return)      3 164       3 230     +66   S4 CORE, S7 TLI
Mid-course (out)          14          14       0   S9 DESCENT
Lunar orbit insertion    898         902      +4   S9 DESCENT
Deorbit                   21          21       0   S9 DESCENT
Powered descent        2 0xx est.  2 046     ...   S9 DESCENT
Lunar ascent           1 890 est.  1 834     −56   S11 RETURN
Circularise               19          19       0   S11 RETURN
TEI                      930         930       0   S11 RETURN
TOTAL                 17 0xx      17 220 m/s   of 20 097 · 660 m/s left at jettison
MOON   0.70 N 23.50 E · 27 m from the site · 2h 00m on the surface · Sun 12 deg
ENTRY  −6.50 deg at EI (corridor −5.2 … −7.4) · peak 7.4 g (limit 12) · 3.70 MW/m² · shield 145/170 kg
EARTH  21.11 S 98.46 E, ocean · 3.7 km from the predicted point · 8.6 m/s (limit 12)
          [View the flight on the map  M]        [Return to the hall  Enter]
```
 Rules: omit a leg with nothing planned and nothing flown; PLANNED = node Δv or the program's prediction at engage
 (`est.`), never another leg's; sentence case; one `m/s` header. Splash moment: `CONTACT` chip, speed block
 `SPLASHDOWN 8.6 m/s`, entry column collapses to `CHUTES · MAIN DEPLOYED`, hide γ/PRED/ORBIT, camera eases to a 3/4 view
 of capsule and canopy for 4 s, then the summary.

## Should fix
S1. PREP block (29–32): `jettison the return stageSPACE` (key column collides — right-align keys in 56 px); header
 `ENTRY ARMED` while phase `[PREP]` (header shows the phase); `γ —` above a gauge reading −6.50 (feed from the entry
 prediction); use stage names (`S11 RETURN`).
S2. Layout jumps by mode (entry_spin/03, entry_backup/03): fixed 440 px centre cluster, mode line ≤ 2 lines, side columns
 anchored absolutely.
S3. Launch values carried into entry: `MAX-Q 29.6 kPa`, `peak 4.0` g (29–32); `Max-Q passed - 41.7 kPa` mid-entry (34).
 Reset peaks at EI; `PEAK Q` under ENTRY; advisory `Peak dynamic pressure 41.7 kPa (entry)`.
S4. Stale warp reason (`max 4x - turning to the held attitude` through the entry 32–36; `Warp limited to 4x…` at
 ×100 000, 28). Recompute every frame; retire the advisory when the limit clears.
S5. Chute rows wrap mid-value; one line ≤ 44 chars `DROGUE  auto 7.0 km · safe < 10 kPa, M 0.9`; in vacuum
 `OUTSIDE - no air` reads as a fault — show the auto line in tertiary.
S6. Values differ between panels (33): PRED `+6 443 m long` vs `+4 493 m long`; XR `30.8 km L` vs `4 106 m R` (37); RNG
 switches km/m. One source; km with 1 decimal ≥ 1 km, m below.
S7. Empty stage block after jettison (`STAGES Δv 0 m/s vac`, 31–37): row `S13 CAPSULE · no main engine · RCS 64 kg`.
S8. Pe in caution amber for the whole planned return (29–34): amber only when not IN CORRIDOR, else `37.8 km (entry)`;
 under canopy collapse the ORBIT block to its header below 20 km in the atmosphere (35).
S9. Ascent HUD keeps the landing column (`HVR … SITE 27 m · LEGS none`, 23–24); `CLR 31 m@ 0 m` malformed; program line
 `ALT −1 913 m · used 21 m/s`. Per §6.1: `CLR 424 m in 14s`, `ORBIT in 2m 52s`, `togo 1 290 m/s`,
 `target 15 x 100 km (Moon)`.
S10. 26: advisory `return 2d 21h 36m` vs RESULT `2d 21h 50m from the burn`; `budget 950 m/s` undefined → both read one
 return duration; `S11 RETURN has 1 591 m/s`. 19: SURFACE `elev −1 945 m` vs ALT DATUM `−1 938 m`; `(datum)` wraps;
 build the RETURN row (`TEI ≈ 930 · ascent 1 890 · have 3 424 m/s OK`).
S11. Three staging texts at once (07) — program and burn blocks echo the staging prompt verbatim. Checkpoint menu
 (checkpoint_revert/03): `Revert to checkpoint - 10 min before burn 1 (Moon) · T+ 3d 23:38`; rename `EXIT TO ENTRY` →
 `EXIT TO MAIN MENU`; footer `Checkpoints are kept until you quit.`; after restore do a full refresh (S3 RETURN row,
 ORBIT Inc/Per missing in 04) and post `Restored - 10 min before burn 1 (Moon)`.
S12. Cockpit: event timer `T+ —`; `S1 TLI Δv4 091` glued; `THR 0` no unit; `HDG 070.6 PIT +52.2 ROL` crowded; bezel
 labels dark-on-dark and `SYSTEMS` over a `TELEMETRY` screen; ORBIT diagram a filled disc with no orbit line; the
 stage-prompt overlay covers MASTER ALARM (move to top centre in the cockpit).
S13. Land ending mislabelled (entry_land/09: `MISSION COMPLETE`, `Splashdown`, `land · entry 0.00 deg`) →
 `Landed on land 8.6 m/s at 22.65 N 12.51 W - within the 9 m/s capsule limit`; `entry —` when not recorded; never 0.00
 for a missing number.
S14. Text < 12 px / low contrast: hint line (~11 px grey on sky), warp reason, stage prompt, chute rows, summary buttons
 (10 px). 12 px minimum at 1080p; 14 px hint and stage prompt; hint on a 60 % panel plate. MISSION ENDED
 (entry_spin/10): cause line overruns the panel; hide empty tables.
S15. `TWR 4.99 local` at 205 Mm (07): `—` beyond one body radius; label the body.

## Nits
N1 hyphen/en-dash mix in advisories. N2 `PAUSED` with `WARP ×0`. N3 site label clipped at the screen edge
(checkpoint_revert/03). N4 entry screen `v1.0` → `Early Access 0.5`. N5 the chase camera loses the vehicle (03, 05, 07,
08, 27 near-black with a few-pixel smudge): keep the vehicle ≥ 80 px tall, framed against the limb when in view.

## The first 30 seconds
Black screen with a small menu (ASSEMBLE / FLY A STOCK VEHICLE: LV-1 / QUIT), no picture, no goal → the pad with the HUD
at its emptiest (`T+ —`, dashes, a drogue hint, no target, no window) → a 10 px `SPACE ignite S1 BOOST` → bloom whiteout
hides the rocket (01–02), then black (03), while `next: impact (Earth)`, `press twice` in orange and a parachute hint
show. Fixes (UX): entry screen with a live sky/Earth backdrop, primary `FLY TO THE MOON AND BACK - LV-9`, then ASSEMBLE
and FREE FLIGHT, one line `A crewed lunar landing and return, about 30-40 minutes with time warp.`; pad: Moon set as
target, §5.3 `WINDOW Moon in 8d 10h 35m · [Warp to window ;]` in place of the ORBIT dashes; clock `PAD · T− 8d 10h 35m`;
one hint `G engages ASCENT. SPACE lights the engines. ; warps to the launch window.`; launch camera frames the vehicle;
assembly opens on the mission target (`Moon - land and return`), advisory wall collapsed to a count.

## Top 10 for the GM's first session
1 B1 staging safety · 2 B8 vehicle-lost panel · 3 B9 splash moment + summary · 4 B2 hints · 5 B3 next-event wording ·
6 B4 + B5 burn block and lift-off stage row · 7 B7 + S2 bank formatter, fixed centre cluster · 8 first 30 seconds ·
9 B6 + S1 map markers, PREP block · 10 S3 + S4 + S5 peaks, warp reason, chute rows.
