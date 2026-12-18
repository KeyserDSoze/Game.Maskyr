"""Portable test-first checks for original decorative district geometry."""
import importlib.util
from pathlib import Path
import unittest
import math
spec=importlib.util.spec_from_file_location("dress",Path(__file__).with_name("district-dressing.py"))
dress=importlib.util.module_from_spec(spec);spec.loader.exec_module(dress)

def layout():
    boxes=[]
    def box(x,y,z,w,d,h):boxes.append({"center":[x,y,z],"size":[w,d,h]})
    box(0,0,-.2,80,60,.4)
    box(-40,0,9,.4,60.4,18);box(40,0,9,.4,60.4,18)
    box(0,-30,9,80.4,.4,18);box(0,30,9,80.4,.4,18)
    for c in (-10,10):
        box(c-4,0,3,.2,8.2,6);box(c+4,0,3,.2,8.2,6)
        box(c,4,3,7.8,.2,6)
        box(c-2.55,-4,3,2.7,.2,6);box(c+2.55,-4,3,2.7,.2,6)
        box(c,-4,4.25,2.4,.2,3.5)
        for h in (3,6):
            box(c-2.6,0,h-.1,2.8,8,.2);box(c+2.6,0,h-.1,2.8,8,.2)
            box(c,-2.6,h-.1,2.4,2.8,.2);box(c,2.6,h-.1,2.4,2.8,.2)
    return {"version":2,"map":"hollow-district-v2-study","boxes":boxes}

class DressingTests(unittest.TestCase):
    def test_deterministic_bounded_surface_details(self):
        data=layout()
        before=repr(data)
        parts=dress.plan(data)
        self.assertEqual(parts,dress.plan(data))
        self.assertEqual(before,repr(data))
        self.assertGreater(len(parts),120)
        self.assertLessEqual(len(parts),640)
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        self.assertGreaterEqual(len({p["tone"] for p in parts}),6)
        for part in parts:
            self.assertFalse(part["collision"])
            self.assertTrue(all(math.isfinite(n) for n in part["center"]+part["size"]))
            self.assertTrue(all(n>0 for n in part["size"]))
            self.assertTrue(dress.valid_part(part,data["boxes"][part["box"]],data))
    def test_rejects_bad_geometry(self):
        for bad in ({"version":1}, {**layout(),"boxes":[]}, {**layout(),"map":"elsewhere"}):
            with self.assertRaises(ValueError):dress.plan(bad)
        bad=layout();bad["boxes"][5]["size"][0]=float("nan")
        with self.assertRaises(ValueError):dress.plan(bad)

if __name__=="__main__":unittest.main()
