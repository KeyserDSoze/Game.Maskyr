"""Portable checks for the original street-front paving."""
from pathlib import Path
import json
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
P=runpy.run_path(str(ROOT/"scripts/district-street-paving.py"))

class StreetPavingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.parts=P["plan"](LAYOUT)

    def test_deterministic_bounded_and_noncolliding(self):
        self.assertEqual(self.parts,P["plan"](LAYOUT))
        self.assertGreater(len(self.parts),100)
        self.assertLess(len(self.parts),3000)
        self.assertEqual(len(self.parts),len({p["name"] for p in self.parts}))
        self.assertEqual({p["tone"] for p in self.parts},{"Paving","Sandstone","Limestone"})
        for p in self.parts:
            self.assertFalse(p["collision"])
            self.assertTrue(all(v>0 for v in p["size"]))
            self.assertLessEqual(p["center"][2]+p["size"][2]/2,.018001)

    def test_stones_avoid_the_plaza_and_buildings(self):
        for p in self.parts:
            r=p["rect"]
            self.assertFalse(P["overlaps"](r,(-17.1,17.1,-19.1,19.1)))
            for b in LAYOUT["buildings"]:
                a,c=b["min"];d,e=b["max"]
                self.assertFalse(P["overlaps"](r,(a,d,c,e)),p["name"])

    def test_edges_and_staggered_stones_share_each_frontage(self):
        by={}
        for p in self.parts:by.setdefault(p["building"],set()).add(p["feature"])
        self.assertGreaterEqual(len(by),6)
        for features in by.values():self.assertEqual(features,{"street-stone","street-edge"})

    def test_native_evidence_is_wired(self):
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
        self.assertIn('"streetPavingSourceSha256"',editor)
        self.assertIn("streetPavingSourceSha256",launcher)

if __name__=="__main__":unittest.main()
