#!/usr/bin/env bash
# Headless verification without Unity:
#  1. compiles the engine-free assemblies (warnings as errors),
#  2. runs the simulation/art/audio test suite,
#  3. type-checks the Unity game layer against Unity reference assemblies + package stubs,
#     with and without the Input System define,
#  4. type-checks the editor tooling (APIs newer than the 2021.1 editor reference are listed).
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
cd "$here"
fail=0
if [ ! -f out/unityrefs/UnityEngine.CoreModule.dll ]; then ./UnityCheck/fetch-unity-refs.sh || { echo "Could not fetch Unity reference assemblies"; exit 1; }; fi

echo "== Core assemblies"; dotnet build Core -nologo -v q || fail=1
echo "== Tests (in a UTC+1 zone, so time-zone mistakes show)"; TZ=Europe/Brussels dotnet run --project Tests -c Release -- tests || fail=1
echo "== Game layer (Input System)"; dotnet build UnityCheck -nologo -v q || fail=1
echo "== Game layer (legacy input)"; dotnet build UnityCheck -nologo -v q -p:InputSystem=false || fail=1
echo "== Editor tooling"
log="$(dotnet build EditorCheck -nologo -v q 2>&1)"
unexpected="$(echo "$log" | grep -E "error CS" | grep -vE "NamedBuildTarget|'NET_Standard'" | sort -u)"
if [ -n "$unexpected" ]; then echo "$unexpected"; fail=1; else echo "OK (only APIs newer than the 2021.1 editor reference were reported)"; fi

[ $fail -eq 0 ] && echo "ALL CHECKS PASSED" || echo "CHECKS FAILED"
exit $fail
