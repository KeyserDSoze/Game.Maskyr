import importlib.util
from pathlib import Path
import tempfile
import unittest
import hashlib
spec=importlib.util.spec_from_file_location("portraits",Path(__file__).with_name("character-portraits.py"))
p=importlib.util.module_from_spec(spec);spec.loader.exec_module(p)
class PortraitTests(unittest.TestCase):
    def test_eight_distinct_portraits_and_repeatability(self):
        with tempfile.TemporaryDirectory() as work:
            files=p.generate(Path(work))
            self.assertEqual(len(files),8)
            self.assertEqual(set(files),{"T_Look_"+n for n in p.NAMES})
            self.assertEqual(len({hashlib.sha256(f.read_bytes()).digest() for f in files.values()}),8)
            first=files["T_Look_noble"].read_bytes()
            self.assertEqual(first[:8],b"\x89PNG\r\n\x1a\n")
            self.assertEqual(int.from_bytes(first[16:20],"big"),p.WIDTH)
            self.assertEqual(int.from_bytes(first[20:24],"big"),p.HEIGHT)
            self.assertEqual(first,p.render("noble"))
    def test_reject_unknown(self):
        with self.assertRaises(ValueError):p.render("unknown")
if __name__=="__main__":unittest.main()
