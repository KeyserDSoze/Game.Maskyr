"""Portable checks for the district lighting presentation."""
from pathlib import Path
import runpy
import unittest

S=runpy.run_path(str(Path(__file__).with_name("district-lighting.py")))

class LightingTests(unittest.TestCase):
    def test_lanterns_are_warm_and_local(self):
        for kind in ("interior-light","loft-light"):
            light=S["lantern"](kind)
            r,g,b=light["color"]
            self.assertGreater(r,g)
            self.assertGreater(g,b)
            self.assertTrue(0<light["radius"]<=450)
            self.assertTrue(0<light["intensity"]<=1500)

    def test_loft_lights_have_tighter_falloff(self):
        room=S["lantern"]("interior-light")
        loft=S["lantern"]("loft-light")
        self.assertLess(loft["radius"],room["radius"])
        self.assertTrue(room["shadows"])

    def test_street_lantern_is_warm_and_uses_bounded_light(self):
        light=S["lantern"]("street-light")
        r,g,b=light["color"]
        self.assertTrue(r>g>b)
        self.assertTrue(0<light["radius"]<=600)
        self.assertTrue(0<light["intensity"]<=2500)
        self.assertFalse(light["shadows"])

    def test_presets_use_explicit_lumens_and_scale_with_coverage(self):
        lights=[S["lantern"](kind) for kind in ("loft-light","interior-light","street-light")]
        self.assertTrue(all(light["units"]=="Lumens" for light in lights))
        self.assertTrue(500<lights[0]["intensity"]<lights[1]["intensity"]<lights[2]["intensity"])
        for light in lights:
            self.assertTrue(0<light["intensity"]<=2500)
            self.assertTrue(0<light["radius"]<=600)

    def test_unknown_light_is_rejected(self):
        with self.assertRaises(ValueError):S["lantern"]("sun")

if __name__=="__main__":
    unittest.main()
