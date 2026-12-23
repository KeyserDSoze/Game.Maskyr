"""Check enclosed flights against their authored rise and usable width."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
DATA=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
PLAN=runpy.run_path(str(ROOT/"scripts/district-stair-enclosures.py"))

class EnclosureTests(unittest.TestCase):
    def test_only_selected_stairs_are_enclosed(self):
        parts=PLAN["plan"](DATA)
        self.assertTrue(parts)
        self.assertTrue(all(p["surface"]%3==0 for p in parts))
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        self.assertEqual({"wall","ceiling"},{p["feature"] for p in parts})
        for surface in {p["surface"] for p in parts}:
            self.assertEqual({"wall","ceiling"},{p["feature"] for p in parts if p["surface"]==surface})

    def test_stair_finishes_vary_between_flights(self):
        for source,feature in (("district-interior-stairs.py","tread"),("district-storeys.py","stair-tread")):
            plan=runpy.run_path(str(ROOT/"scripts"/source))["plan"]
            treads=[p for p in plan(DATA) if p["feature"]==feature]
            self.assertGreaterEqual(len({p["tone"] for p in treads}),2)

    def test_enclosures_leave_the_walking_lane_and_headroom(self):
        parts=PLAN["plan"](DATA)
        for p in parts:
            self.assertFalse(p["collision"])
            self.assertGreater(min(p["size"]),0)
            if p["feature"]=="wall":self.assertGreaterEqual(p["size"][2],2.4)
            else:self.assertLessEqual(p["size"][2],.1)

if __name__=="__main__":unittest.main()
