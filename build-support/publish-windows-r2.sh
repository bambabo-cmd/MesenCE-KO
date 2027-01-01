#!/usr/bin/env bash
set -euo pipefail

# Build a self-contained Windows x64 UI against the unchanged, verified 2.2.1 core.
# Usage: DOTNET=/path/to/dotnet bash publish-windows-r2.sh source-root output-dir [NuGet-source]
MESEN_R2_SOURCE="$(cd -- "${1:?source-root is required}" && pwd)"
MESEN_R2_OUTPUT="${2:?output-dir is required}"
MESEN_R2_FEED="${3:-https://api.nuget.org/v3/index.json}"
MESEN_R2_DOTNET="${DOTNET:-dotnet}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export AVALONIA_TELEMETRY_OPTOUT=1
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
export DOTNET_CLI_USE_MSBUILD_SERVER=0
export MSBUILDDISABLENODEREUSE=1

python3 "$MESEN_R2_SOURCE/build-support/verify_dependencies.py" "$MESEN_R2_SOURCE/build-support/Dependencies.zip"
python3 "$MESEN_R2_SOURCE/build-support/verify_librashader.py" --platform windows

"$MESEN_R2_DOTNET" publish "$MESEN_R2_SOURCE/UI/UI.csproj" \
  -c Release -r win-x64 --self-contained true \
  -p:PublishAot=false -p:PublishSingleFile=false -p:OptimizeUi=true \
  -p:UseSharedCompilation=false -p:RestoreDisableParallel=true -m:1 \
  -p:RestoreSources="$MESEN_R2_FEED" \
  -p:SolutionDir="$MESEN_R2_SOURCE/" \
  -p:CustomAfterMicrosoftCommonTargets="$MESEN_R2_SOURCE/build-support/PortableWin.targets" \
  -p:MesenDependenciesArchive="$MESEN_R2_SOURCE/build-support/Dependencies.zip" \
  -o "$MESEN_R2_OUTPUT"

mkdir -p "$MESEN_R2_OUTPUT/shaders" "$MESEN_R2_OUTPUT/THIRD_PARTY_NOTICES"
cp -R "$MESEN_R2_SOURCE/shaders/." "$MESEN_R2_OUTPUT/shaders/"
cp -R "$MESEN_R2_SOURCE/THIRD_PARTY_NOTICES/." "$MESEN_R2_OUTPUT/THIRD_PARTY_NOTICES/"
for MESEN_R2_NATIVE_FILE in librashader.dll msvcp140.dll vcruntime140.dll vcruntime140_1.dll D3DX9_43.dll D3DCompiler_43.dll dxcompiler.dll dxil.dll; do
  cp "$MESEN_R2_SOURCE/build-support/native/windows/$MESEN_R2_NATIVE_FILE" "$MESEN_R2_OUTPUT/$MESEN_R2_NATIVE_FILE"
done
cp "$MESEN_R2_SOURCE/LICENSE" "$MESEN_R2_SOURCE/SOURCE_NOTICE_KO.txt" "$MESEN_R2_OUTPUT/"
for MESEN_R2_NOTICE in README_KO_R2.txt QA_KO_R2.txt; do
  if [ -f "$MESEN_R2_SOURCE/$MESEN_R2_NOTICE" ]; then
    cp "$MESEN_R2_SOURCE/$MESEN_R2_NOTICE" "$MESEN_R2_OUTPUT/"
  fi
done
if [ ! -f "$MESEN_R2_OUTPUT/settings.json" ]; then
  cp "$MESEN_R2_SOURCE/build-support/default-settings.json" "$MESEN_R2_OUTPUT/settings.json"
fi
