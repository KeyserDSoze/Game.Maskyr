"""Portable checks for upper-storey painted walls and coffered ceilings."""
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
        self.assertTrue({"dado","fresco","frame","inlay","ceiling-rib"} <= {p["feature"] for p in self.parts})
        self.assertIn("fresco-arcade",{p["feature"] for p in self.parts})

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

    def test_ceiling_ribs_do_not_bridge_stair_openings(self):
        floors={f["surface"]:f for f in LAYOUT["storeys"]}
        for p in self.parts:
            if p["feature"]!="ceiling-rib":continue
            b=LAYOUT["boxes"][p["support"]];c=p["center"];s=p["size"]
            for i in (0,1):
                self.assertLessEqual(abs(c[i]-b["center"][i])+s[i]/2,b["size"][i]/2+.0001)
            axis,beams=P["beam_positions"](floors[p["surface"]])
            self.assertTrue(all(abs(c[axis]-beam)>=s[axis]/2+.09 for beam in beams))

    def test_lanterns_are_mounted_on_slabs_and_clear_beams(self):
        floors={f["surface"]:f for f in LAYOUT["storeys"]}
        lamps=P["lanterns"](LAYOUT)
        self.assertEqual(len(lamps),2*len(floors))
        for lamp in lamps:
            floor=floors[lamp["surface"]];box=LAYOUT["boxes"][lamp["support"]]
            self.assertAlmostEqual(lamp["center"][2],box["center"][2]-box["size"][2]/2,places=3)
            for i in (0,1):
                self.assertLess(abs(lamp["center"][i]-box["center"][i])+.15,box["size"][i]/2)
            axis,beams=P["beam_positions"](floor)
            self.assertTrue(all(abs(lamp["center"][axis]-b)>.4 for b in beams))
        fixtures=P["fixtures"](LAYOUT)
        self.assertEqual(len(fixtures),11*len(lamps))
        self.assertTrue(all(not p["collision"] for p in fixtures))
        self.assertTrue(all(p["center"][2]-p["size"][2]/2>
            floors[int(p["name"].split("_")[1])]["floor"]+2. for p in fixtures))

    def test_painted_arcades_stay_inside_their_fields(self):
        fields=[p for p in self.parts if p["feature"]=="fresco"]
        for stroke in (p for p in self.parts if p["feature"]=="fresco-arcade"):
            axis=stroke["axis"];extent=stroke.get("extent",stroke["size"])
            self.assertTrue(any(f["surface"]==stroke["surface"] and f["support"]==stroke["support"]
                and f["axis"]==axis and f["sign"]==stroke["sign"]
                and all(abs(stroke["center"][i]-f["center"][i])+extent[i]/2<=f["size"][i]/2+.0001
                        for i in range(3) if i!=axis) for f in fields),stroke["name"])

    def test_rejects_wrong_layout_and_has_native_evidence(self):
        with self.assertRaises(ValueError):P["plan"]({"version":2})
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
        for token in ("upperInteriorSourceSha256","upperInteriorInstances"):
            self.assertIn(token,editor)
            self.assertIn(token,launcher)
        self.assertIn("+$e.upperInteriorLights",launcher)

if __name__=="__main__":unittest.main()
