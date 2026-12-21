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
            self.assertTrue(0<light["radius"]<=320)
            self.assertTrue(0<light["intensity"]<=950)

    def test_loft_lights_have_tighter_falloff(self):
        room=S["lantern"]("interior-light")
        loft=S["lantern"]("loft-light")
        self.assertLess(loft["radius"],room["radius"])
        self.assertTrue(room["shadows"])

    def test_street_lantern_is_warm_and_uses_bounded_light(self):
        light=S["lantern"]("street-light")
        r,g,b=light["color"]
        self.assertTrue(r>g>b)
        self.assertTrue(0<light["radius"]<=320)
        self.assertTrue(0<light["intensity"]<=950)
        self.assertTrue(light["shadows"])

    def test_presets_use_explicit_lumens_and_scale_with_coverage(self):
        lights=[S["lantern"](kind) for kind in ("loft-light","interior-light","street-light")]
        self.assertTrue(all(light["units"]=="Lumens" for light in lights))
        self.assertTrue(500<lights[0]["intensity"]<lights[1]["intensity"]<lights[2]["intensity"])
        for light in lights:
            self.assertTrue(0<light["intensity"]<=2500)
            self.assertTrue(0<light["radius"]<=600)

    def test_unknown_light_is_rejected(self):
        with self.assertRaises(ValueError):S["lantern"]("sun")

    def test_native_scene_uses_the_daylight_profile(self):
        root=Path(__file__).resolve().parents[1]
        view=(root/'src/unreal/Source/Maskyr/Private/MaskyrPracticeView.cpp').read_text()
        for value in ('SkyIntensity','SkyRed','SkyGreen','SkyBlue','ShadowBlue','BloomThreshold','ExposureBias'):
            self.assertIn('MaskyrDaylight::'+value,view)

    def test_sky_fill_and_window_surfaces_limit_blue_reflections(self):
        root=Path(__file__).resolve().parents[1]
        profile=(root/'src/unreal/Source/Maskyr/Public/MaskyrDaylight.h').read_text()
        self.assertIn('SkyIntensity=.22f',profile)
        dressing=(root/'src/unreal/Editor/dress_vertical.py').read_text()
        self.assertIn('"Roughness",.9 if tone=="WindowGlass"',dressing)
        self.assertIn('"Metallic",0.',dressing)

    def test_interior_sources_are_below_the_fixture(self):
        lamp={'feature':'interior-light','center':[2,3,2.5],'size':[.36,.36,.36]}
        x,z,h=S['source_position'](lamp)
        self.assertEqual((x,z),(2,3))
        self.assertLess(h,2.5-.36/2)
        street=dict(lamp,feature='street-light')
        self.assertEqual(S['source_position'](street),street['center'])

if __name__=="__main__":
    unittest.main()
