import importlib.util
from pathlib import Path
import unittest
spec=importlib.util.spec_from_file_location("look",Path(__file__).with_name("character-materials.py"))
m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
class MaterialTests(unittest.TestCase):
    def test_imported_slot_names_and_unambiguous_mapping(self):
        for name in m.NAMES:
            source=m.palette(name)
            self.assertEqual(len(source),8)
            self.assertEqual(source["outercloth"]["family"],"Textile")
            self.assertEqual(source["innercloth"]["family"],"Textile")
            self.assertEqual(source["linen"]["family"],"Textile")
            self.assertEqual(source["trimandhardware"]["metallic"],.55)
            self.assertEqual(m.slot_key([name+"_Outer_cloth","Material"],source),"outercloth")
            self.assertEqual(m.slot_key(["slot",name+" Inner cloth"],source),"innercloth")
        with self.assertRaises(ValueError):m.slot_key(["unknown"],m.palette("noble"))
        with self.assertRaises(ValueError):m.slot_key(["Outer cloth","Inner cloth"],m.palette("noble"))
    def test_palettes_remain_distinct(self):
        self.assertEqual(len({tuple(m.palette(n)["outercloth"]["color"]) for n in m.NAMES}),8)
if __name__=="__main__":unittest.main()
