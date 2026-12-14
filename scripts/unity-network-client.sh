#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
: "${UNITY_EDITOR:?Set UNITY_EDITOR to the licensed Unity executable}"
target="${1:-StandaloneLinux64}"
case "$target" in
  StandaloneWindows64) file="Maskyr.exe";;
  StandaloneLinux64) file="Maskyr.x86_64";;
  StandaloneOSX) file="Maskyr.app";;
  *) echo "Unsupported desktop build target." >&2; exit 2;;
esac
mkdir -p TestResults/Unity
"$UNITY_EDITOR" -batchmode -quit -nographics -buildTarget "$target" -projectPath "$PWD/src/unity" \
  -executeMethod Maskyr.Editor.NetworkBuild.BuildClient -logFile "$PWD/TestResults/Unity/NetworkBuild.log"
test -e "src/unity/Builds/NetworkClient/$target/$file"
printf 'Preview build: %s\n' "src/unity/Builds/NetworkClient/$target/$file"
