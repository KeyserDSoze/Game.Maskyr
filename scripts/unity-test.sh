#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
: "${UNITY_EDITOR:?Set UNITY_EDITOR to the licensed Unity executable}"
mkdir -p TestResults/Unity
for mode in EditMode PlayMode; do
  rm -f "$PWD/TestResults/Unity/$mode.xml"
  "$UNITY_EDITOR" -batchmode -nographics -projectPath "$PWD/src/unity" -runTests -testPlatform "$mode" -testResults "$PWD/TestResults/Unity/$mode.xml" -logFile "$PWD/TestResults/Unity/$mode.log"
done
python3 scripts/check-unity-tests.py
