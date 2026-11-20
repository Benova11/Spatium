# tools/sim — headless mission runs

The `mission-runner` agent (ADR-0015) runs scripted missions through the pure `Spatium.Core` simulation with fixed
seeds and reports conservation, parity and performance.

**Not written yet.** `run-mission.sh` is built with the first simulation phases: it leaves a request file in
`Library/sim/`, runs the `Spatium.Tests.EditMode.Sim.MissionRunTests` fixture (category `LongRun`) through the
`unity` CLI with the editor closed, and writes CSV/JSON per run to `Library/sim/`. The gauntlet deliberately
excludes that fixture.
