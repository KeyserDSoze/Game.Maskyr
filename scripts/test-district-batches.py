"""Portable acceptance checks for collision-free district instance grouping."""
import json
from pathlib import Path
import runpy
import subprocess
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]
B=runpy.run_path(str(ROOT/"scripts/district-batches.py"))
P=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())

class BatchTests(unittest.TestCase):
    def test_groups_preserve_every_visual_transform(self):
        parts=B["district_parts"](LAYOUT)
        groups=B["group"](parts)
        self.assertEqual(groups,B["group"](parts))
        flattened=[p for g in groups for p in g["parts"]]
        self.assertEqual(sorted(parts,key=lambda p:p["name"]),sorted(flattened,key=lambda p:p["name"]))
        self.assertLessEqual(len(groups),B["MAX_BATCHES"])
        self.assertGreaterEqual(len(groups),B["MIN_BATCHES"])

    def test_complete_district_report_matches_boundaries_and_budget(self):
        parts=B["district_parts"](LAYOUT)
        report={"primitiveDecorations":len(parts),"primitiveBatches":len(B["group"](parts))}
        B["validate_report"](LAYOUT,report)
        with self.assertRaises(ValueError):
            B["validate_report"](LAYOUT,{**report,"primitiveBatches":report["primitiveBatches"]-1})

    def test_cli_rejects_stale_report_with_count_details(self):
        parts=B["district_parts"](LAYOUT)
        report={"primitiveDecorations":len(parts),"primitiveBatches":len(B["group"](parts))}
        with tempfile.TemporaryDirectory() as folder:
            path=Path(folder)/"report.json"
            command=[sys.executable,str(ROOT/"scripts/district-batches.py"),
                     str(ROOT/"scripts/fixtures/district-v3.json"),str(path)]
            path.write_text(json.dumps(report))
            self.assertEqual(subprocess.run(command,capture_output=True,text=True).returncode,0)
            report["primitiveBatches"]-=1
            path.write_text(json.dumps(report))
            result=subprocess.run(command,capture_output=True,text=True)
            self.assertNotEqual(result.returncode,0)
            self.assertIn("primitiveBatches",result.stderr)
            self.assertIn("expected",result.stderr)

    def test_facade_evidence_uses_the_current_layout(self):
        expected=B["facade_evidence"](LAYOUT)
        B["validate_facade_report"](LAYOUT,expected)
        for field in expected:
            with self.subTest(field=field), self.assertRaisesRegex(ValueError,field):
                B["validate_facade_report"](LAYOUT,{**expected,field:expected[field]-1})

    def test_cli_validates_facade_evidence_without_a_fixed_instance_minimum(self):
        parts=B["district_parts"](LAYOUT)
        report={"primitiveDecorations":len(parts),"primitiveBatches":len(B["group"](parts)),
                **B["facade_evidence"](LAYOUT)}
        with tempfile.TemporaryDirectory() as folder:
            path=Path(folder)/"report.json"
            command=[sys.executable,str(ROOT/"scripts/district-batches.py"),
                     str(ROOT/"scripts/fixtures/district-v3.json"),str(path),"--facades"]
            path.write_text(json.dumps(report))
            self.assertEqual(subprocess.run(command,capture_output=True,text=True).returncode,0)
            report["facadeInstances"]-=1
            path.write_text(json.dumps(report))
            result=subprocess.run(command,capture_output=True,text=True)
            self.assertNotEqual(result.returncode,0)
            self.assertIn("facadeInstances",result.stderr)
            launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
            self.assertIn("$layout $result --facades",launcher)

    def test_groups_share_render_settings(self):
        parts=P["plan"](LAYOUT)
        for group in B["group"](parts):
            for part in group["parts"]:
                self.assertEqual(B["key"](part),group["key"])
                self.assertFalse(part["collision"])

    def test_collision_is_rejected(self):
        with self.assertRaises(ValueError):B["group"]([{"collision":True}])

    def test_lantern_glass_does_not_block_its_light(self):
        glass={'shape':'Sphere','tone':'LanternGlass','size':[.42,.42,.42],
               'center':[0,0,3.75],'collision':False}
        self.assertFalse(B['key'](glass)[-1])

if __name__=="__main__":
    unittest.main()
