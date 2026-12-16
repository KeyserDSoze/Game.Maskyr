"""Portable acceptance tests for the imported CC0 district presentation."""
import json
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

if __name__=="__main__":unittest.main()
