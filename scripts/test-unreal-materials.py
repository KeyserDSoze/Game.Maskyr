"""Portable procedural texture contract; no engine or third-party assets."""
import importlib.util
from pathlib import Path
import tempfile
import unittest
import struct
import zlib

spec=importlib.util.spec_from_file_location("material",Path(__file__).with_name("unreal-materials.py"))
m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)

class TextureTests(unittest.TestCase):
    def test_deterministic_rgb_png_maps(self):
        with tempfile.TemporaryDirectory() as first,tempfile.TemporaryDirectory() as second:
            a=m.generate(Path(first));b=m.generate(Path(second))
            self.assertEqual(set(a),{"DetailColor","DetailRoughness","DetailNormal"})
            for name in a:
                raw=a[name].read_bytes()
                self.assertEqual(raw,b[name].read_bytes())
                self.assertEqual(raw[:8],b"\x89PNG\r\n\x1a\n")
                self.assertEqual(struct.unpack(">II",raw[16:24]),(128,128))
                self.assertEqual(raw[24:26],bytes([8,2]))
                self.assertGreater(len(raw),100)
            self.assertNotEqual(a["DetailColor"].read_bytes(),a["DetailNormal"].read_bytes())

    def test_periodic_height_and_bounded_normal(self):
        for x,y in [(0,0),(23,67),(127,127)]:
            self.assertAlmostEqual(m.height(x,y),m.height(x+128,y))
            self.assertAlmostEqual(m.height(x,y),m.height(x,y+128))
            self.assertTrue(all(0<=v<=255 for v in m.normal(x,y)))
            self.assertGreater(m.normal(x,y)[2],127)

if __name__=="__main__":
    unittest.main()
