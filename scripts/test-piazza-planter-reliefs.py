"""Check relief placement on both long faces of the piazza planters."""
import json
import math
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
DRESS=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))

class PlanterReliefTests(unittest.TestCase):
    def test_reliefs_are_bounded_and_present_on_both_faces(self):
        parts=DRESS["plan"](LAYOUT)
        bases=[p for p in parts if p["name"].startswith("Maskyr_City_PlanterBase_")]
        relief=DRESS["planter_reliefs"]()
        self.assertEqual(len(bases),8)
        self.assertEqual(len(relief),8*2*6)
        self.assertEqual(relief,DRESS["planter_reliefs"]())
        for p in relief:
            x,z,h=p["center"]
            base=next(b for b in bases if abs(x-b["center"][0])<.9 and abs(z-b["center"][1])<.45)
            bx,bz,_=base["center"]
            self.assertLessEqual(abs(x-bx)+p["size"][0]/2,.94)
            self.assertGreaterEqual(abs(z-bz)-p["size"][1]/2,.37)
            self.assertLess(abs(z-bz)+p["size"][1]/2,.46)
            self.assertGreater(h,.24)
            self.assertLess(h,.60)
            self.assertFalse(p["collision"])

    def test_diamond_bounds_fit_the_panel(self):
        diamonds=[p for p in DRESS["planter_reliefs"]() if p["name"].startswith("Maskyr_City_PlanterDiamond_")]
        self.assertEqual(len(diamonds),8*2*3)
        for p in diamonds:
            pitch=math.radians(p["rotation"][0])
            height=abs(math.sin(pitch))*p["size"][0]+abs(math.cos(pitch))*p["size"][2]
            self.assertLess(height,.18)

    def test_native_evidence_and_batches_include_reliefs(self):
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
        self.assertIn('planner["planter_reliefs"]()',editor)
        self.assertIn("planterReliefInstances",editor)
        self.assertIn("planterReliefInstances",launcher)
        batches=runpy.run_path(str(ROOT/"scripts/district-batches.py"))["group"](DRESS["planter_reliefs"]())
        self.assertEqual(sum(len(b["parts"]) for b in batches),96)

if __name__=="__main__":unittest.main()
