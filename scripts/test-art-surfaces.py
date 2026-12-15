import importlib.util
import math
from pathlib import Path
import tempfile
import unittest
import hashlib
spec=importlib.util.spec_from_file_location("surfaces",Path(__file__).with_name("art-surfaces.py"))
s=importlib.util.module_from_spec(spec);spec.loader.exec_module(s)
class SurfaceTests(unittest.TestCase):
    def test_periodic_distinct_height_fields(self):
        for kind in s.KINDS:
            for x,y in ((0,0),(19,31),(-1,17),(255,255)):
                h=s.height(kind,x,y)
                self.assertTrue(math.isfinite(h))
                self.assertAlmostEqual(h,s.height(kind,x+s.SIZE,y),places=9)
                self.assertAlmostEqual(h,s.height(kind,x,y+s.SIZE),places=9)
                n=s.normal(kind,x,y)
                self.assertEqual(len(n),3)
                self.assertTrue(all(0<=v<=255 for v in n))
        self.assertEqual(len(s.KINDS),3)
        self.assertEqual(len({tuple(s.height(k,x,17) for x in range(16)) for k in s.KINDS}),3)
    def test_deterministic_pngs(self):
        with tempfile.TemporaryDirectory() as a,tempfile.TemporaryDirectory() as b:
            first=s.generate(a);second=s.generate(b)
            self.assertEqual(len(first),9)
            self.assertEqual(set(first),set(second))
            for name in first:
                raw=first[name].read_bytes()
                self.assertEqual(raw[:8],b"\x89PNG\r\n\x1a\n")
                self.assertEqual(raw,second[name].read_bytes())
                self.assertEqual(int.from_bytes(raw[16:20],"big"),s.SIZE)
            self.assertEqual(len({hashlib.sha256(p.read_bytes()).digest() for p in first.values()}),9)
if __name__=="__main__":unittest.main()
