#!/usr/bin/env python3
"""Exercise report gate with synthetic reports, not Unreal screenshots."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

GATE=Path(__file__).with_name("check-unreal-report.py")
VISUAL=("Overview","Courtyard","Characters","Fountain","Facade","Crowd","Smoke")
NATIVE=("WorldCollision","PracticeWire","ArtStudy","AudioStudy","ViewControls","GatewayFixtures","MenuState","PresentationBenchmark","PrivateFeedback","NavigationGeometry","VerticalWire","SkeletalPose")

def reports(names,prefix):
    return [{"fullTestPath":prefix+n,"state":"Success","errors":0,"warnings":0} for n in names]

class ReportTests(unittest.TestCase):
    def invoke(self,data,kind):
        with tempfile.TemporaryDirectory() as work:
            path=Path(work)/"index.json"
            path.write_text(json.dumps(data),encoding="utf-8")
            return subprocess.run([sys.executable,str(GATE),str(path),kind],capture_output=True).returncode

    def test_exact_native_and_visual_pass(self):
        self.assertEqual(self.invoke({"tests":reports(NATIVE,"Maskyr.Native.")},"native"),0)
        self.assertEqual(self.invoke({"tests":reports(VISUAL,"MaskyrReview_")},"visual"),0)

    def test_visual_new_baseline_warning_fails(self):
        tests=reports(VISUAL,"MaskyrReview_")
        tests[0]["warnings"]=1
        self.assertNotEqual(self.invoke({"tests":tests},"visual"),0)
        tests[0]["warnings"]=0
        self.assertNotEqual(self.invoke({"tests":tests,"succeededWithWarnings":1},"visual"),0)

    def test_missing_failed_duplicate_or_not_run_fails(self):
        tests=reports(VISUAL,"MaskyrReview_")
        self.assertNotEqual(self.invoke({"tests":tests[:-1]},"visual"),0)
        self.assertNotEqual(self.invoke({"tests":tests+[tests[0]]},"visual"),0)
        tests[0]["state"]="NotRun"
        self.assertNotEqual(self.invoke({"tests":tests},"visual"),0)

if __name__=="__main__":
    unittest.main()
