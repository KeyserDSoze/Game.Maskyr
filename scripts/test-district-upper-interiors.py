"""Portable checks for upper-storey wainscot and cornices."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
P=runpy.run_path(str(ROOT/"scripts/district-upper-interiors.py"))

class UpperInteriorTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.parts=P["plan"](LAYOUT)

    def test_deterministic_bounded_and_each_floor_has_decoration(self):
        self.assertEqual(self.parts,P["plan"](LAYOUT))
        self.assertLess(len(self.parts),10000)
        self.assertEqual(len(self.parts),len({p["name"] for p in self.parts}))
        self.assertEqual({p["surface"] for p in self.parts},{f["surface"] for f in LAYOUT["storeys"]})
        self.assertTrue(all(not p["collision"] and min(p["size"])>0 for p in self.parts))
        self.assertEqual({"skirting","dado","dado-panel","dado-inset","cornice"},{p["feature"] for p in self.parts})

    def test_every_piece_is_supported_by_a_canonical_wall_or_ceiling(self):
        floors={f["surface"]:f for f in LAYOUT["storeys"]}
        for p in self.parts:
            box=LAYOUT["boxes"][p["support"]];c=box["center"];s=box["size"]
            axis=p["axis"];sign=p["sign"];q=p["center"];t=p["size"]
            self.assertIn(sign,(-1,1))
            self.assertLessEqual(t[axis],.101)
            # Rotated inlays are tested using their conservative square bounds.
            extent=p.get("extent",t)
            face=c[axis]+sign*s[axis]/2
            distance=sign*(q[axis]-face)
            self.assertGreaterEqual(distance-t[axis]/2,-.00001,p["name"])
            self.assertLessEqual(distance+t[axis]/2,.101,p["name"])
            for i in range(3):
                if i!=axis:
                    self.assertLessEqual(abs(q[i]-c[i])+extent[i]/2,s[i]/2+.0001,p["name"])
            f=floors[p["surface"]]
            if axis==2:
                self.assertEqual(sign,-1)
                self.assertAlmostEqual(face,f["ceiling"],places=3)
            else:
                self.assertGreaterEqual(q[2]-extent[2]/2,f["floor"]-.001)
                self.assertLessEqual(q[2]+extent[2]/2,f["ceiling"]+.001)

    def test_rejects_wrong_layout_and_has_native_evidence(self):
        with self.assertRaises(ValueError):P["plan"]({"version":2})
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
        for token in ("upperInteriorSourceSha256","upperInteriorInstances"):
            self.assertIn(token,editor)
            self.assertIn(token,launcher)
        self.assertIn("$e.upperInteriorInstances",launcher)

if __name__=="__main__":unittest.main()
