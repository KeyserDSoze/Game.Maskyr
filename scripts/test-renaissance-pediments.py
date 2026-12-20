from pathlib import Path
import json
import math
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
F=runpy.run_path(str(ROOT/"scripts/district-facades.py"))
DATA=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())

class PedimentTests(unittest.TestCase):
    def test_pitched_lintels_are_paired_and_clear_of_openings(self):
        plan=F["plan"](DATA)
        parts=[p for p in plan["parts"] if p["feature"]=="pediment-rake"]
        self.assertGreater(len(parts),30)
        self.assertEqual(len(parts)%2,0)
        self.assertTrue(any(p["rotation"][0]!=0 for p in parts))
        self.assertTrue(any(p["rotation"][2]!=0 for p in parts))
        for p in parts:
            self.assertFalse(p["collision"])
            self.assertTrue(p["rotation"][0] or p["rotation"][2])
            angle=math.radians(p["rotation"][0] or p["rotation"][2])
            length=p["size"][0] if p["side"] in ("S","N") else p["size"][1]
            width=(length*abs(math.cos(angle))+p["size"][2]*abs(math.sin(angle)))/2
            height=(length*abs(math.sin(angle))+p["size"][2]*abs(math.cos(angle)))/2
            self.assertAlmostEqual(p["rect"][1]-p["rect"][0],2*width)
            self.assertAlmostEqual(p["rect"][3]-p["rect"][2],2*height)
            for o in plan["openings"]:
                if (p["building"],p["side"])==(o["building"],o["side"]):
                    self.assertFalse(F["intersects"](p["rect"],o["rect"]))
    def test_gable_profile_is_symmetric_and_peaks_at_center(self):
        h=F["pediment_height"]
        self.assertAlmostEqual(h(-.5,.8,.5),h(.5,.8,.5))
        self.assertAlmostEqual(h(0,.8,.5),.4)
        self.assertAlmostEqual(h(.8,.8,.5),0.)

if __name__=="__main__":
    unittest.main()
