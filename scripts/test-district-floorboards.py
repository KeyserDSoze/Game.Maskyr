"""Portable geometry checks for original interior floorboards."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
F=runpy.run_path(str(ROOT/"scripts/district-floorboards.py"))

class FloorboardTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.parts=F["plan"](LAYOUT)

    def test_boards_are_deterministic_bounded_and_batched_by_tone(self):
        self.assertEqual(self.parts,F["plan"](LAYOUT))
        self.assertEqual(len(self.parts),len({p["name"] for p in self.parts}))
        self.assertLess(len(self.parts),20000)
        self.assertEqual({p["tone"] for p in self.parts},{"FloorOakLight","FloorOak","FloorOakDark"})
        self.assertTrue(all(not p["collision"] and min(p["size"])>0 for p in self.parts))
        self.assertEqual({p["room"] for p in self.parts if p["level"]=="room"},set(range(len(LAYOUT["rooms"]))))
        self.assertEqual({p["room"] for p in self.parts if p["level"]=="loft"},set(range(len(LAYOUT["lofts"]))))

    def test_boards_stay_inside_floor_and_out_of_stair_wells(self):
        regions=F["regions"](LAYOUT)
        for p in self.parts:
            rect=p["rect"];region=regions[(p["level"],p["room"])]
            a,b,c,d=rect;x,y,z,w=region["rect"]
            self.assertTrue(x<=a<b<=y and z<=c<d<=w)
            hole=region["hole"]
            self.assertFalse(hole and F["overlaps"](rect,hole))
            self.assertAlmostEqual(p["center"][2]+p["size"][2]/2,region["top"])
            if p["level"]=="room":self.assertLess(region["top"],.06)

    def test_staggered_joints_and_small_gaps(self):
        boards=[p for p in self.parts if p["level"]=="room" and p["room"]==0]
        self.assertGreater(len(boards),20)
        self.assertGreater(len({round(p["rect"][0],2) for p in boards}),5)
        self.assertTrue(all(min(p["size"][:2])<=.41 for p in boards))

    def test_upper_floors_leave_their_stairwells_open(self):
        regions=F["regions"](LAYOUT)
        for floor in LAYOUT["storeys"]:
            key=("storey",floor["surface"])
            self.assertIn(key,regions)
            boards=[p for p in self.parts if (p["level"],p["room"])==key]
            self.assertTrue(boards)
            self.assertTrue(all(not F["overlaps"](p["rect"],regions[key]["hole"]) for p in boards))

    def test_boards_have_varied_tones_and_are_separated(self):
        boards=[p for p in self.parts if p["level"]=="room" and p["room"]==0]
        self.assertEqual(len({p["tone"] for p in boards}),3)
        # Compare neighboring rectangles in each row without a quadratic loft scan.
        for i,a in enumerate(boards):
            for b in boards[i+1:]:
                self.assertFalse(F["overlaps"](a["rect"],b["rect"]))
        self.assertTrue(all(p["size"][2]==F["THICKNESS"] for p in boards))

    def test_native_dressing_checks_source_evidence(self):
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
        self.assertIn('"floorboardSourceSha256"',editor)
        self.assertIn('"floorboardInstances"',editor)
        self.assertIn("floorboardSourceSha256",launcher)

if __name__=="__main__":unittest.main()

