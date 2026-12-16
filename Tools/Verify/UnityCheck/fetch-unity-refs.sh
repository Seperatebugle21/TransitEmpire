#!/usr/bin/env bash
# Downloads Unity reference assemblies (public NuGet packages) used to type-check the
# Unity-facing code without a Unity installation. Output: Tools/Verify/out/unityrefs
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="$here/../out/unityrefs"
tmp="$(mktemp -d)"
mkdir -p "$out"
curl -sfL https://api.nuget.org/v3-flatcontainer/unityengine.modules/2021.3.33/unityengine.modules.2021.3.33.nupkg -o "$tmp/mods.zip"
curl -sfL https://api.nuget.org/v3-flatcontainer/unity3d.sdk/2021.1.14.1/unity3d.sdk.2021.1.14.1.nupkg -o "$tmp/sdk.zip"
(cd "$tmp" && unzip -qo mods.zip -d mods && unzip -qo sdk.zip -d sdk)
# NuGet archives can carry owner-only permissions; make the extracted files readable.
chmod -R u+rwX,go+rX "$tmp"
cp "$tmp"/mods/lib/net45/*.dll "$out/"
cp "$tmp"/sdk/lib/UnityEditor.dll "$out/"
rm -rf "$tmp"
echo "Unity reference assemblies in $out"
