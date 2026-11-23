# Gate-4 review — Sprint 5 engine side (2b1348d..development) — REQUEST CHANGES

## Blocker
E1. `Gameplay/Cockpit/CockpitInteriorPresenter.cs:56` — shell only hidden when `_hiddenShell != _seat.Part`. On staging `VehiclesPresenter.Rebuild` (121-127) releases/acquires all parts; pool is LIFO per id (`VehicleViewFactory.cs:51`) so the same capsule PartView returns, `AcquirePart` calls `SetExteriorVisible(true)`; presenter never re-hides → camera inside capsule back faces after any staging/break-up in cockpit view. Fix: while interior shown call `_seat.Part.SetExteriorVisible(false)` every frame (PartView skips unchanged), or a rebuild generation stamp.

## Should-fix
E2. `EditorTools/Content/CockpitContentBuilder.cs:95-121,321-333` — four `display_*.renderTexture` not addressable; referenced by PanelSettings in addressable `Sandbox.unity` AND display materials of addressable `Interiors/*` prefabs → duplicated per bundle in a player build → black displays in player (editor fine). Fix: mark RTs addressable in the interior's group, or create at runtime in one service handing them to panel and material, released on dispose.
E3. `UI/Cockpit/OrbitDisplayPage.cs:49-52` vs `UI/Hud/FlightHudPresenter.cs:275-288` — "never a negative apsis" rule (`Pe — (suborbital)`) lives in HUD presenter; cockpit shows `Pe −5 800 km`. Fix: rule into read model (`IFlightHudModel.PeriapsisShown/Suborbital`) or one shared `OrbitText`.
E4. Rules in presenters, duplicated: "EXEC engaged" at `Gameplay/Hud/EngageAlerts.cs:28` and `UI/Hud/PlanningHudPresenter.cs:278`; "program running" (`Armed||Active||Hold`) at `UI/Hud/FlightHudPresenter.cs:350`, `UI/Map/MapOverlayPresenter.cs:508`, `UI/Hud/ProgramText.cs:171`; touchdown-vs-impact classification in `UI/Hud/PlanningHudPresenter.cs:101`. Fix: one home each (`ProgramStatus.IsRunning`, `IsEngaged(FlightProgramId)`, a `NextEventKind.Touchdown` decision in the read model).
E5. `UI/Cockpit/TelemetryDisplayPage.cs:69`, `UI/Hud/FlightHudPresenter.cs:359` — `ProgramText.Chip` allocates a string every frame. Fix: key on (Program, Phase, State, Selection) as `MapOverlayPresenter.cs:510`, or precomputed table in `ProgramText`.
E6. `Gameplay/Cockpit/CockpitSettings.cs:89,92`; `HeadLook.cs:70`; `Cameras/CockpitCameraMode.cs:66` — reduce-motion and overlay mode are user preferences stored in a tunables SO; `ShakeAmplitude(..., bool reduceMotion)` is a bool flag. Fix: injected user-options reader (default impl for now); camera mode skips shake; drop the flag.
E7. `Gameplay/Cockpit/CockpitInteriorPresenter.cs:41` — interior stays "shown" while the map is open: displays keep updating, F4 cycles unseen (`CockpitInstrumentsPresenter.cs:73`), `CockpitExposureBand.Active` stays true so `SkyPresenter` clamps exposure (check whether it affects the map image). Fix: camera strategy exposes whether its view is shown; removes `CameraMode.Cockpit` enum checks in `CockpitInteriorPresenter:41` and `CockpitOverlayPresenter:41`.
E8. `App/SandboxLifetimeScope.cs:142-341` — 483 lines; `RegisterSimulation` ~200 lines, `RegisterPresentation` ~107. Split: contact/rails/warp → `ContactInstaller`; descent phases/table → `DescentInstaller`; attitude/atmosphere → `FlightPhysicsInstaller`; keep only the three written-out orders. `ThermalSettings.Default` (line 300) is the only Core tunable not mapped from an asset → add to `SimulationSettingsAsset`.
E9. `UI/Hud/FlightHudPresenter.cs` 618 lines — extract stage stack/stage action (`PresentStages`, `PresentStageEngines`, `PresentStageAction`) and the orbit block into own presenters.
E10. `Meta/Crafts/CraftStageRecord.cs:13`, `CraftFileSerializer.cs:116,233` — craft `role` field has no save round-trip test. Add to `Tests/EditMode/Meta/CraftFileTests.cs`: with role, without, older file without `role` reads default.

## Nits
- `Gameplay/Sky/SkyPresenter.cs:41` 8 ctor deps: extract `ExposureOperator(ISkyRenderer, SkySettings, IExposureBand)`.
- `Services/Input/InputSystemControls.cs:78` stale comment (CameraReset also recentres cockpit head).
- "SRF"/"ORB" written in three places (`TelemetryDisplayPage.cs:46`, `FlightHudPresenter.cs:313`, `MapOverlayPresenter.cs:490`).
- `CockpitInstrumentsPresenter.cs:63` `_gPeak` not reset on focus switch.
- `CockpitInteriorFactory.cs:29` interior instantiated lazily → hitch on first V; warm in start order.
- `LandingHudPresenter.cs` sun change-detection key can collide (rate ≥ 1000 hundredths overlaps azimuth digits).
- `OrbitDisplayPage.cs:57-60` reads `IUniverseReader`/`IBodyCatalog` for body radius → add radius to `IFlightHudModel`.
- `DisplayPageRuleTests.In_flight_…` and `Every_page_belongs_to_one_display` restate the table — remove; keep fallback and `PhaseOf` tests.
- `PlayCapture.Cockpit.cs:78` ignores `TryGetVehicle` result (NRE with no active vehicle).
