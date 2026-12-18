"""Checks for the original seamless plaster maps."""
import math
from pathlib import Path
import runpy
import tempfile
import unittest

S=runpy.run_path(str(Path(__file__).with_name("facade-surfaces.py")))

class PlasterTests(unittest.TestCase):
    def test_height_wraps_in_both_axes(self):
        n=S["SIZE"];h=S["height"]
        for x,y in ((0,0),(11,93),(200,30)):
            self.assertAlmostEqual(h(x,y),h(x+n,y))
            self.assertAlmostEqual(h(x,y),h(x,y+n))

    def test_maps_are_deterministic_valid_pngs(self):
        inspect=runpy.run_path(str(Path(__file__).with_name("district-surfaces.py")))["inspect_png"]
        with tempfile.TemporaryDirectory() as a,tempfile.TemporaryDirectory() as b:
            first=S["prepare"](Path(a));second=S["prepare"](Path(b))
            self.assertEqual(set(first),{"PlasterColor","PlasterNormal","PlasterRoughness"})
            for key,path in first.items():
                self.assertEqual(path.read_bytes(),second[key].read_bytes())
                inspect(path.read_bytes())

    def test_plaster_normals_remain_near_flat(self):
        for x in range(0,256,17):
            for y in range(0,256,17):
                r,g,b=S["sample"]("Normal",x,y)
                self.assertGreater(b,245)
                self.assertTrue(all(0<=v<=255 for v in (r,g,b)))

if __name__=="__main__":
    unittest.main()
