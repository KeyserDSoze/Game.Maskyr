#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
: "${UNITY_EDITOR:?Set UNITY_EDITOR to the licensed Unity executable}"
target="${1:-StandaloneLinux64}"
case "$target" in
  StandaloneWindows64) file="Maskyr.exe"; cli=Win64;;
  StandaloneLinux64) file="Maskyr.x86_64"; cli=Linux64;;
  StandaloneOSX) file="Maskyr.app"; cli=OSXUniversal;;
  *) echo "Unsupported desktop build target." >&2; exit 2;;
esac
mkdir -p TestResults/Unity
"$UNITY_EDITOR" -batchmode -quit -nographics -buildTarget "$cli" -standaloneBuildSubtarget Player -projectPath "$PWD/src/unity" \
  -executeMethod Maskyr.Editor.NetworkBuild.BuildClient -logFile "$PWD/TestResults/Unity/NetworkBuild.log"
test -e "src/unity/Builds/NetworkClient/$target/$file"
printf 'Preview build: %s\n' "src/unity/Builds/NetworkClient/$target/$file"
