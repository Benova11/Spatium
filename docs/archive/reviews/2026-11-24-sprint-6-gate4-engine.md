# Sprint 6 — gate 4, engine side (Gameplay, UI, App, Services, EditorTools), 69432b82..ba7d5f09

Reviewer: unity-reviewer, 2026-11-24. Verdict: **changes required** — one blocker. Paths under `Assets/_Project/Code/`.

## Blocker

- **B1 Leaving the flight says "saved" when the save failed.** `UI/Hud/FlightMenuPresenter.cs:269-283` discards
  `AutosaveAsync`'s result and moves on; `UI/Hud/SaveText.cs:17` promises "It is saved; CONTINUE resumes it." With
  `StorageFailed` or `CanSave != None` the flight since the last save is lost. Fix: check the result; on refusal offer
  Leave anyway / Stay; word the prompt from `CanSave`.

## Should-fix

- **S1** Save indicator and periodic autosave infer "a save happened" from catalogue diffs
  (`UI/Saves/SaveStatusPresenters.cs:69-81,126-131`): deleting the newest save or loading another flight shows `SAVED …`
  and resets the autosave timer. Fix: the saver exposes a completed-writes serial and the last entry.
- **S2** `Gameplay/Session/LaunchSaveSection.cs:34-44,158-178` throws on a malformed launch section after `FlightSwap`
  has restored the roots → half-swapped flight; on CONTINUE it aborts session start-up. Fix: validate, `ResetToDefault()`.
- **S3** `Gameplay/Vehicles/ExhaustColumnPresenter.cs:107-112,166-168,216-224` + `ExhaustColumnView.cs:55-61`: full mesh
  rebuild and upload every firing frame. Fix: rewrite the head's two vertices; rebuild on `Append` only.
- **S4** `Gameplay/Vehicles/IExhaustColumnViews.cs:24-35`: view instantiated on first ignition. Fix: warm in
  `WarmVehicleViewsCommand`.
- **S5** (a) `App/Installers/SaveScreenInstaller.cs:63-72` repeats `SaveInstaller.cs:31-45` — one helper. (b) Reverts
  read and decode a save on the main thread (`Gameplay/Session/RevertCommands.cs:43-55` → Meta `AutosaveCheckpoints.cs:60`).
- **S6** Per-frame string building under warp: `UI/Hud/NextEventLinePresenter.cs:104-131`, `PadWindowPresenter.cs:67-75`.
- **S7** `UI/Saves/SaveScreenPresenter.cs` 526 lines; button words inline (:122, :365-385, :404, :431, :447) not in `SaveText`.
- **S8** `App/Installers/SaveScreenInstaller.cs:27-29,62`: live input maps built and enabled only to list key bindings.
- **S9** (to check) Enter in the save name field may raise and answer the overwrite question in one frame
  (`SaveScreenView.cs:243-249`, `SaveScreenPresenter.cs:93-103`).
- **S10** (to check) Exhaust column reset only when the clock goes backwards (`ExhaustColumnPresenter.cs:87-92`).
- **S11** (to check) `Gameplay/Hud/MissionClock.cs:43-50` keeps the previous flight's launch time after a load.

## Notes

- `UI/Saves/MenuPages.cs:94-96,119-121`: `ISaveScreenHost.Loaded()` is a no-op twice; `EntrySaveHost.LoadAsync`
  (:113-117) reports loaded when the flow's guard dropped the resume.
- `UI/Hud/FlightHudView.cs:182-187` `SafeMargin = 24f` copies `hud.uss --margin-safe`.
- Collaborators `new`ed in presenters: `SystemsBlockPresenter.cs:44`, `SaveStatusPresenters.cs:110`,
  `NextEventLinePresenter` (`SystemsStopText`), `WarpBlockPresenter.cs:32`.
- View-event subscriptions never removed: `SystemsBlockPresenter.cs:58-59`, `WarpBlockPresenter.cs:53`, `AlertLinePresenter.cs:41`.
- `Gameplay/Hud/Systems/SystemsReadouts.cs:17-19` takes 12 dependencies.
- `Gameplay/Hud/Systems/SystemsReadModel.cs:186-191`: PWR "stowed until TLI" grading rule in a read model.
- `App/EntryLifetimeScope.cs:36`: `EntryScreenPresenter` `.AsSelf()` exposing `ContinueSlot` for captures.
- Tests restating formatting: `PassPeakTests.Reset_forgets_the_flight`, `SaveScreenRulesTests.An_autosave_name_carries_its_node`,
  `The_situation_follows_the_summary`.

## Player-build risks (T7)

1. `Gameplay/Vehicles/VehicleViewFactory.cs:120` `Shader.Find("HDRP/Lit")` — use a serialized placeholder material.
2. `Services/Storage/FileTextStore.cs` `File.Replace` on the macOS IL2CPP player; only IO/UnauthorizedAccess caught.
3. Reflection save codec: closed generics via `Activator.CreateInstance` (Meta `StateGraphReader.cs:159,219`) — AOT smoke
   test: save/load a mission save in the player.
4. `managedStrippingLevel` at Minimal; VContainer reflection injection and the codec rely on it.
5. `UserSettingsStore.Flush` is fire-and-forget; a change just before Quit may not reach disk.
6. `Application.buildGUID` per build → earlier saves list as OtherBuild (by design).
7. `LaunchCloudView` compute shader and FX shader keywords through the Addressables build.
8. Clean: no `UnityEditor` outside guards, dev starts in EditorTools, no `Resources.Load`, settings file via `JObject`.

## Checked and fine

DI wiring and start-up lists; assembly direction; passive views; cancellation; Esc layering; file I/O off the main
thread for F5/F9/load; look-pass presenters allocation-free; MessagePipe brokers and disposal; T11 engine side; the
essential tests.
