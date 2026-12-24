"""Check supported ground-floor frieze placement."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())

class GroundInteriorTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.plan=staticmethod(runpy.run_path(str(ROOT/"scripts/district-ground-interiors.py"))["plan"])
        cls.parts=cls.plan(LAYOUT)

    def test_coverage_and_budget(self):
        self.assertEqual(self.parts,self.plan(LAYOUT))
        self.assertEqual(len(self.parts),len({p["name"] for p in self.parts}))
        self.assertLess(len(self.parts),4000)
        for i,_ in enumerate(LAYOUT["rooms"]):
            room=[p for p in self.parts if p["room"]==i]
            self.assertEqual({"frieze","frieze-moulding","frieze-inlay"},{p["feature"] for p in room})
            self.assertEqual({p["face"] for p in room if p["feature"]=="frieze"},
                             {"left","right","back"})
        with self.assertRaises(ValueError):self.plan({"version":2})

    def test_every_piece_is_supported_and_outside_the_walls(self):
        for p in self.parts:
            b=LAYOUT["boxes"][p["support"]];c,s=b["center"],b["size"]
            axis,sign=p["axis"],p["sign"]
            pos,size=p["center"],p["size"]
            extent=p.get("extent",size)
            face=c[axis]+sign*s[axis]/2
            distance=sign*(pos[axis]-face)
            self.assertGreaterEqual(distance-size[axis]/2,-.0001,p["name"])
            self.assertLessEqual(distance+size[axis]/2,.13,p["name"])
            for i in range(3):
                if i!=axis:
                    self.assertLessEqual(abs(pos[i]-c[i])+extent[i]/2,s[i]/2+.0001,p["name"])
            self.assertFalse(p["collision"])
            self.assertGreater(min(size),0)

    def test_native_dressing_and_evidence(self):
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
        self.assertIn("district-ground-interiors.py",editor)
        self.assertIn("groundInteriorInstances",editor)
        self.assertIn("groundInteriorSourceSha256",launcher)

if __name__=="__main__":unittest.main()
