# Year one: your playtest sheet

Play alone, 30–45 minutes. Keep this page next to the keyboard. The game writes its own log, so you don't need to
time or count anything the log can count.

## 1. Before you start

- Launch: main menu → **New company** → Enter at dawn on the pad. Press **F8** any time to type a one-line note
  (on a Mac laptop: **fn + F8**, unless the function keys are set to standard). The Record screen shows where the
  log file is.
- Don't judge: the look, the art, the sound or how polished it feels. That is next sprint. Judge whether the choices
  are worth making.
- If it breaks or you get stuck: write what you were doing on the line below, press F8 if you can, then quit and
  relaunch. Your company autosaves at every stop. If it won't load, say so, and don't count that as the game failing.

Stuck or broke at: ______________________

## 2. While playing (jot only these four, as tally marks or one word)

1. **Stuck.** A tally each time you don't know what to do next.
2. **Wanted.** One word each time you wanted something the game didn't let you do.
3. **Bored.** The clock time you first felt it, e.g. "0:22".
4. **Leaned in.** The clock time you felt it, e.g. "0:12".

## 3. Right after (a line each, before you read the log)

1. Which choice did you think about longest? What was holding you back?
2. Was there a choice you made without really thinking? Which one?
3. Think about the second and third first flights. For each, did you watch it, and why or why not? If you skipped
   one, what were you doing instead?
4. Did you open the design desk without being pointed to it? What were you after? If you never did, what did you do
   instead?
5. What did you try to do and couldn't? (Use your "Wanted" words.)
6. When you were bored, what was on screen and what were you waiting for? When you leaned in, what was on screen and
   what had just happened?
7. Did you reach the end of the year? If not, where did you stop, and why?
8. **The decision.** Pick one and give your reason in a sentence.
   - [ ] Another year: build year two.
   - [ ] Fall back to challenge flights with a light company.
   - [ ] Something else: ______________________

## 4. What the log answers by itself (don't count these)

| Measure | Events |
|---|---|
| 10+ choices you hesitate over in half an hour | `decision_presented` / `decision_made` (seconds, options hovered), first 30 min of play |
| You choose to watch the 2nd and 3rd first flights | `flight_offer` (which first flight, forced or offered), `watch` (choice, seconds watched, left early) |
| You open the design desk unprompted | `desk_open` (prompted or not, seconds, Prove runs, built), `cue_shown`, `refusal`, `proposal` |
| You ask for one more year | `continue_year_two`, `session_end` |

## Events the telemetry writes (JSONL; every line has `t_wall`, `game_date`, `screen`, `event`; flushed per line)

| Event | Fields |
|---|---|
| `session_start` | company, seed, build |
| `session_end` | game_date, record_shown, seconds_total, first_flights_offered, first_flights_watched |
| `decision_presented` | decision_id, kind (sign, decline, proposal, prove, build, manifest order), options[] |
| `decision_made` | decision_id, choice, seconds, options_hovered, pointer_moves |
| `flight_offer` | flight_id, first, first_index, owner, via, forced |
| `watch` | flight_id, first_index, choice (watch / later), seconds_watched, left_early |
| `cue_shown` | cue_id |
| `refusal` | text |
| `desk_open` | prompted, via, seconds, prove_runs, built |
| `proposal` | tag, tuned_after |
| `run` | from_date, to_date, seconds, skipped |
| `continue_year_two` | clicked, seconds_after_year_end |
| `note` | text (F8) |

Differences from UX spec §11: `first_index` and `forced` on flights (the opening flight plays without asking);
`session_end` (a session may stop before the Record); `seconds` and `options_hovered` logged separately so the
hesitation threshold can be set afterwards; `cue_shown` so "unprompted" is not inferred. Left out: `tooltip`, the
per-screen time summary.
