#!/usr/bin/env bash
set -euo pipefail

# Usage: DOTNET=/path/to/dotnet ./publish-windows.sh source-root output-dir Dependencies.zip
# Requires .NET 8 SDK. The matching native core is verified by
# extract_official_dependencies.py before this script is used.
MESEN_BUILD_SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
MESEN_SOURCE_DIR="$(cd -- "${1:?source-root is required}" && pwd)"
MESEN_OUTPUT_DIR="${2:?output-dir is required}"
MESEN_DEPENDENCIES_ARG="${3:?Dependencies.zip path is required}"
MESEN_DEPENDENCIES="$(cd -- "$(dirname -- "$MESEN_DEPENDENCIES_ARG")" && pwd)/$(basename -- "$MESEN_DEPENDENCIES_ARG")"
DOTNET="${DOTNET:-dotnet}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
export DOTNET_CLI_USE_MSBUILD_SERVER=0
export MSBUILDDISABLENODEREUSE=1

python3 "$MESEN_BUILD_SCRIPT_DIR/verify_dependencies.py" "$MESEN_DEPENDENCIES"

"$DOTNET" publish "$MESEN_SOURCE_DIR/UI/UI.csproj" \
  -c Release -r win-x64 --self-contained true \
  -p:PublishAot=false -p:PublishSingleFile=false -p:OptimizeUi=true \
  -p:UseSharedCompilation=false \
  -p:RestoreSources=https://api.nuget.org/v3/index.json \
  -p:SolutionDir="$MESEN_SOURCE_DIR/" \
  -p:CustomAfterMicrosoftCommonTargets="$MESEN_BUILD_SCRIPT_DIR/PortableWin.targets" \
  -p:MesenDependenciesArchive="$MESEN_DEPENDENCIES" \
  -o "$MESEN_OUTPUT_DIR"

cp -R "$MESEN_SOURCE_DIR/shaders" "$MESEN_OUTPUT_DIR/"
cp "$MESEN_SOURCE_DIR/LICENSE" "$MESEN_SOURCE_DIR/README_KO_R1.txt" "$MESEN_SOURCE_DIR/QA_KO_R1.txt" "$MESEN_SOURCE_DIR/SOURCE_NOTICE_KO.txt" "$MESEN_OUTPUT_DIR/"
cp -R "$MESEN_SOURCE_DIR/THIRD_PARTY_NOTICES" "$MESEN_OUTPUT_DIR/"
if [ ! -f "$MESEN_OUTPUT_DIR/settings.json" ]; then
  cp "$MESEN_BUILD_SCRIPT_DIR/default-settings.json" "$MESEN_OUTPUT_DIR/settings.json"
fi
