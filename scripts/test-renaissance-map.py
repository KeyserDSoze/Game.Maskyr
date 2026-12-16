"""Portable acceptance tests for the imported CC0 district presentation."""
import json
import math
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
S=runpy.run_path(str(Path(__file__).with_name("renaissance-map.py")))
LAYOUT=json.loads((ROOT/"src/unreal/Content/Maskyr/Training/district.json").read_text())

class RenaissanceMapTests(unittest.TestCase):
    def test_preserves_canonical_authority(self):
        original=LAYOUT["boxes"]
        parts=S["plan"](LAYOUT)
        self.assertEqual(len(original),33)
        self.assertEqual(len(LAYOUT["links"]),16)
        self.assertTrue(all(p["collision"] is False for p in parts))

    def test_placements_are_bounded_and_unique(self):
        parts=S["plan"](LAYOUT)
        names=[p["name"] for p in parts]
        self.assertEqual(len(names),len(set(names)))
        self.assertLessEqual(len(parts),720)
        for part in parts:
            self.assertIn(part["asset"],S["ASSETS"])
            self.assertTrue(all(-46<=part["location"][i]<=46 for i in range(2)))
            self.assertGreaterEqual(part["location"][2],0)
            self.assertLess(part["location"][2],15)

    def test_two_accessible_houses_and_connected_facades(self):
        parts=S["plan"](LAYOUT)
        self.assertEqual(sum(p["name"].endswith("_Roof") for p in parts),2)
        self.assertEqual(sum(p["asset"]=="RoofFacade" for p in parts),56)
        self.assertEqual(sum(p["category"]=="climb" for p in parts),8)
        self.assertEqual(len(S["asset_files"]()),len(set(S["asset_files"]())))

    def test_finished_faces_point_outward_after_unreal_axis_flip(self):
        self.assertAlmostEqual(S["facing"]((0,1)),0)
        self.assertAlmostEqual(S["facing"]((0,-1)),180)
        self.assertAlmostEqual(S["facing"]((1,0)),-90)
        self.assertAlmostEqual(S["facing"]((-1,0)),90)
        for part in S["plan"](LAYOUT):
            if part["asset"] not in ("WallPlaster","WallWindow","WallDoor","WallBrick","WallBrickWindow"):continue
            yaw=math.radians(part["rotation"][1]);exterior=(-math.sin(yaw),math.cos(yaw))
            x,y=part["location"][:2]
            tokens=part["name"].removeprefix("Maskyr_Renaissance_").split("_")
            if tokens[1].isdigit():
                # Street frontages face the piazza centre, never the void behind the district.
                self.assertGreater(-exterior[0]*x-exterior[1]*y,0,part["name"])
            else:
                cx=-10 if tokens[0]=="West" else 10
                self.assertGreater(exterior[0]*(x-cx)+exterior[1]*y,3.5,part["name"])

if __name__=="__main__":unittest.main()
