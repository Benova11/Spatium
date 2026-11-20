#!/usr/bin/env bash
# Fast loop for the pure simulation: build Spatium.Core + its engine-free tests (Tests/EditMode/Core and
# Tests/EditMode/Sim) with the .NET SDK and run them. No Unity, no editor, safe in any worktree, ~10 s.
# Usage: tools/sim/core-test.sh [dotnet test args, e.g. --filter "FullyQualifiedName~Kepler"]
# LongRun-category fixtures are skipped unless you pass your own --filter.
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
ARGS=("$@")
case " $* " in *" --filter "*) ;; *) ARGS+=(--filter "TestCategory!=LongRun") ;; esac
exec dotnet test "$ROOT/tools/sim/core-tests/CoreTests.csproj" --nologo -v q "${ARGS[@]}"
