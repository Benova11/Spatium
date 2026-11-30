# Sprint 8 gate 4 — the screens (T3, T5, T6)

2026-11-30. Two `unity-reviewer` passes on `development` at `e167b29b`. Both: **changes required**. Fixes go to T10.

## A. T3 company in the app + T5 Design desk (`ba73892e..9d1db041`)

No blockers; no data race; nothing reaches the company after its scope is gone.

| # | Finding | Where | Fix |
|---|---------|-------|-----|
| A-S1 | Cancel on the desk either does not stop the proof (it joined a run) or stops every other proof (it started the run) | `Desk/DeskProving.cs:154,203`, `ProofService.cs:102-113` | run on the service's life only; callers' tokens detach; `Withdraw(ticket)` cancels one flight |
| A-S2 | Undo removes `WithdrawProof` / system `RequestProof` (tagged Player): a cancelled proof comes back, or Undo seems to do nothing | `CompanyCommands.cs:94,111`, `ProofService.cs:159` | a non-decision source, or Undo skips them |
| A-S3 | Proof results never autosave (`_session.Apply` bypasses `ICompanyCommands.Do`) | `ProofService.cs:88,159,209` | request the autosave after accepts, once per run |
| A-S4 | One thrown reading freezes the desk's readings for the scene | `DeskWorker.cs:62-65`, `DeskReadings.cs:117,139,148` | failure callback clears the flags |
| A-S5 | Board manifest rebuilt on every rehearsal, even hidden | `BoardPresenter.cs:84-88,289-306`, `BoardView.cs:251-275` | re-word the one status label; only when the Board shows |
| A-S6 | Whole desk rebuilt on every rehearsal | `DeskProving.cs:288`, `DesignDesk.cs:101`, `DeskPanels.cs:85` | a proof version that only calls `SetProof` |
| A-S7 | Hidden Board refreshes all read models on every revision | `BoardPresenter.cs:75-81` | defer until shown |
| A-S8 | `BoardPresenter` takes the concrete `BoardView` | `BoardPresenter.cs:30,44` | `IBoardView` |

Nits: N1 a refusal string used as a control signal (`ProofService.cs:91`); N2 `FitState`→tone written twice,
`PerformanceBasis` category tests scattered; N3 two number formats (`DeskText` vs `ICompanyFormatter`); N4
`ThreadedDeskWorker.Dispose` still runs queued jobs and never disposes its collection; N5 `ProvePending` after
dispose throws `ObjectDisposedException`; N6 tab indices as magic numbers; N7 two designs with identical sheets share
one proof record, so the second shows no rehearsals.

## B. T6 Watch (`9d1db041..e167b29b`)

Clean: proofs unchanged without a loss plan; the Test Range composition is a faithful move; the child-scope link is
right; the planner is deterministic.

| # | Finding | Where | Fix |
|---|---------|-------|-----|
| B-1 (blocker) | A refused plan strands the player on Watch; the go is never booked | `Watch/WatchDesk.cs:314,390` | on Refused, conclude: book the go, return to the Board |
| B-2 (blocker) | The go is previewed at `Go` and re-applied at `Conclude` on a later state: a proof landing in between changes the booked record; a refused re-apply still files a satellite | `WatchDesk.cs:240,322-323` | book at `Go`, defer only the reveal and the registry write |
| B-3 | Filing: can stick for the year; quitting before the plan lands loses the records; the opening is re-offered when its record did not reach orbit | `WatchDesk.cs:229,247,284` | "watched/filed" in company state; clear on Refused; unwatched paths file too |
| B-4 | The flight scene throws every frame while unloading (`WatchPartCatalog.Current` after `Clear`) | `WatchDesk.cs:332`, `WatchSession.cs:93` | capture once, or close the gate before `Clear` |
| B-5 | The strip rebuilds ~12 strings every frame | `WatchPresenter.cs:317` | one key per element |
| B-6 | Frame rotation done inline in Gameplay | `WatchDesk.cs:191-192` | into Core with an analytic test (quarter sidereal day → 90°) |
| B-7 | Additive scene handles leak or go stale across company sessions | `Services/Assets/AssetService.cs`, `WatchSceneStage.Run` | clear and release on single-mode loads |

Nits: registry lift-off time off by the lift-off delay; tunables outside `WatchSettings` (skip steps, cut timings,
0.92/1.08); wasted plan flights at the clamp; `WatchSceneStage` (`_backdrop` unchecked, duplicate summary); a
non-first flight's go now says nothing on the Board (ask UX); presenter-side vehicle edits (`ReleasePayload`,
`LoseEngines`) are candidates for queued simulation commands.

## C. T10 (fixes) and T4 (Board, Jobs, Record) — second pass, `development` at `96e8f3a6`

T10: every claim closed except A-S7 (partly: under Design or Record the Board still reads the company, factory and
designs each revision for the top bar — cheap). No new bug. T4: stepping months gives the same state and log as the
instant run; stops are neither skipped nor repeated; no per-frame cost; presenters hold no rules; disposal clean.
**Verdict: changes required** — one blocker, then approve with nits. Fixes go to T7.

| # | Finding | Where | Fix |
|---|---------|-------|-----|
| C-B1 (blocker) | A signed job on a Manifest flight dated after its deadline gets no warning; it is charged the penalty and can go to the rival (UX §2.6 stop 1 has no rule in the model) | `Company/Rules/Lookahead.cs:66-67`, `JobMarket.cs:108-122` | `Lookahead.Scan` warns when the planned flight is after the deadline; a late flag on `ManifestRowView`; the row amber; a golden test |
| C-S1 | `TimeRun` relies on `BoardPresenter` to stop it on a screen change; one more month can end in that frame | `BoardPresenter.cs:84-88` | `TimeRun.Tick` reads the screen itself |

Nits: N1 `WatchFiling.TakeUp` matches a plan to a flight by number only (wrong after an Undo of a go — fix before Undo
ships); N2 a filing plan can run beside the pad's; N3 the strip's keys copy the formatter's 10 km threshold; N4 two
scopes can write the save slot at once; N5 the wire's rotation resets every refresh so it never turns while time runs;
N6 `BoardMap.Draw` computes apsides inline (behind `IOrbitMath`); N7 tab indices still magic numbers, two
`CompanyInputFrame` constructors. Note: the Record opens on a second Enter after the year-end stop, not by itself.
