"""Fail closed if a real Unreal Automation JSON report is missing or incomplete."""
import json
import sys
from pathlib import Path

path = Path(sys.argv[1])
kind = sys.argv[2]
if kind not in ("native", "visual", "navigation"):
    raise SystemExit("Unknown Unreal report kind")
report = json.loads(path.read_text(encoding="utf-8-sig"))
tests = report.get("tests")
if not isinstance(tests, list) or not tests:
    raise SystemExit("No Unreal test results")
required = ("Maskyr.Native.WorldCollision", "Maskyr.Native.PracticeWire", "Maskyr.Native.ArtStudy", "Maskyr.Native.AudioStudy", "Maskyr.Native.ViewControls", "Maskyr.Native.GatewayFixtures", "Maskyr.Native.MenuState", "Maskyr.Native.PresentationBenchmark", "Maskyr.Native.PrivateFeedback", "Maskyr.Native.NavigationGeometry", "Maskyr.Native.VerticalWire", "Maskyr.Native.SkeletalPose") if kind == "native" else ("Maskyr.Navigation.AuthoredMap",) if kind == "navigation" else (
    "MaskyrReview_Overview", "MaskyrReview_Courtyard", "MaskyrReview_Characters",
    "MaskyrReview_Fountain", "MaskyrReview_Facade", "MaskyrReview_Crowd", "MaskyrReview_Smoke")
for name in required:
    matches = [t for t in tests if name in str(t.get("fullTestPath", "")) or name in str(t.get("testDisplayName", ""))]
    if len(matches) != 1 or matches[0].get("state") != "Success":
        raise SystemExit(f"Missing, duplicate or unsuccessful test: {name}")
for test in tests:
    if test.get("state") != "Success" or int(test.get("errors", 0)) != 0:
        raise SystemExit(f"Unsuccessful Unreal test: {test.get('fullTestPath')}")
if kind == "visual" and (int(report.get("succeededWithWarnings", 0)) != 0 or
                         any(int(t.get("warnings", -1)) != 0 for t in tests)):
    raise SystemExit("Visual warning or missing warning evidence; inspect and approve ground truth manually")
print(f"Verified {len(tests)} successful Unreal tests ({kind})")
