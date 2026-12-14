#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
: "${UNITY_EDITOR:?Set UNITY_EDITOR to the licensed Unity executable}"
target="${1:-StandaloneLinux64}"
case "$target" in
  StandaloneWindows64) file="MaskyrServer.exe"; cli=Win64;;
  StandaloneLinux64) file="MaskyrServer.x86_64"; cli=Linux64;;
  *) echo "Unsupported dedicated target." >&2; exit 2;;
esac
mkdir -p TestResults/Unity
"$UNITY_EDITOR" -batchmode -quit -nographics -buildTarget "$cli" -standaloneBuildSubtarget Server -projectPath "$PWD/src/unity" \
  -executeMethod Maskyr.Editor.DedicatedBuild.BuildServer -logFile "$PWD/TestResults/Unity/DedicatedBuild.log"
test -f "src/unity/Builds/DedicatedServer/$target/$file"
printf 'Dedicated worker: %s\n' "$PWD/src/unity/Builds/DedicatedServer/$target/$file"
