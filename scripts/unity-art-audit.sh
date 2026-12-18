#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
: "${UNITY_EDITOR:?Set UNITY_EDITOR to the licensed Unity executable}"
mkdir -p TestResults/Unity
rm -f TestResults/Unity/ArtAudit.log
"$UNITY_EDITOR" -batchmode -quit -nographics -projectPath "$PWD/src/unity" \
  -executeMethod Maskyr.Editor.NetworkArtAudit.Run -logFile "$PWD/TestResults/Unity/ArtAudit.log"
grep -q 'Maskyr art structure audit passed' TestResults/Unity/ArtAudit.log
