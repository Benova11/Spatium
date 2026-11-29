# tools/sim — headless simulation loops

The `mission-runner` agent (ADR-0015) runs scripted missions through the pure `Spatium.Core` simulation with fixed
seeds and reports conservation, parity and performance.

- `core-test.sh` — Spatium.Core + its engine-free tests on the plain .NET SDK, ~10 s, no Unity. LongRun missions
  (the pure LV-1 mirror and the test launcher) with `--filter "TestCategory=LongRun"`. `*.Unity.cs` fixtures are
  excluded (they load assets). Then Spatium.Company + `Tests/EditMode/Company` from `company-tests/CompanyTests.csproj`: a sibling
  project that compiles the company game without Core, so a reference to Core fails the build (ADR-0025).
  The company's flight adapter (`Code/Gameplay/Company/Proving`, engine-free: Core + Company) and its tests
  (`Tests/EditMode/Gameplay/Company`) compile into the Core project; its UniTask proof service is checked by `engine-check.sh`.
- `engine-check.sh` — compile check of the engine-side code without Unity.
- `run-mission.sh` — the LongRun missions inside Unity, including the shipping LV-1 built from its assets
  (`Sim/Lv1AssetMissionTests.Unity.cs`): leaves `Library/sim/run-request.json` (the gate `Sim/LongRunGate` opens only
  while it exists; the gauntlet deletes it, so its run skips them), runs `unity test` with the editor closed and after
  other headless runs (`tools/art/unity-wait.sh`), prints each mission's report; results in `Library/sim/missions.xml`.
