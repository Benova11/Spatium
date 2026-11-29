#!/usr/bin/env bash
# Fast loop for the pure assemblies: build Spatium.Core + its engine-free tests (Tests/EditMode/Core and
# Tests/EditMode/Sim), then Spatium.Company + its tests (Tests/EditMode/Company, a sibling project that compiles the company
# game WITHOUT Core), with the .NET SDK and run them. No Unity, no editor, safe in any worktree.
# Usage: tools/sim/core-test.sh [dotnet test args, e.g. --filter "FullyQualifiedName~Kepler"]
# LongRun-category fixtures are skipped unless you pass your own --filter.
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
ARGS=("$@")
case " $* " in *" --filter "*) ;; *) ARGS+=(--filter "TestCategory!=LongRun") ;; esac
STATUS=0
dotnet test "$ROOT/tools/sim/core-tests/CoreTests.csproj" --nologo -v q "${ARGS[@]}" || STATUS=$?
dotnet test "$ROOT/tools/sim/company-tests/CompanyTests.csproj" --nologo -v q "${ARGS[@]}" || STATUS=$?
exit $STATUS
