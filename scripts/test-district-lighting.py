"""Portable checks for the district lighting presentation."""
from pathlib import Path
import ast
import runpy
import unittest

S=runpy.run_path(str(Path(__file__).with_name("district-lighting.py")))

class LightingTests(unittest.TestCase):
    def test_every_preset_uses_explicit_lumens_and_bounded_reach(self):
        for feature in S["PRESETS"]:
            light=S["lantern"](feature)
            self.assertEqual(light["units"],"Lumens")
            self.assertTrue(light["shadows"],feature)
            self.assertTrue(0<light["intensity"]<=900,feature)
            self.assertTrue(0<light["radius"]<=1100,feature)

    def test_flames_are_warm_and_small_flames_stay_local(self):
        for feature in ("hearth","lumiera","lamp","candle","tabernacle","devotion"):
            r,g,b=S["lantern"](feature)["color"]
            self.assertTrue(r>g>b,feature)
        for feature in ("candle","tabernacle","devotion"):
            self.assertLessEqual(S["lantern"](feature)["radius"],450)

    def test_unknown_light_is_rejected(self):
        with self.assertRaises(ValueError):S["lantern"]("sun")

    def test_native_scene_uses_the_daylight_profile(self):
        root=Path(__file__).resolve().parents[1]
        view=(root/'src/unreal/Source/Maskyr/Private/MaskyrPracticeView.cpp').read_text()
        for value in ('SkyIntensity','SkyRed','SkyGreen','SkyBlue','SunRed','SunPitch','WhiteTemperature','ShadowBlue','BloomThreshold','ExposureBias'):
            self.assertIn('MaskyrDaylight::'+value,view)

    def test_sky_fill_and_window_surfaces_limit_blue_reflections(self):
        root=Path(__file__).resolve().parents[1]
        profile=(root/'src/unreal/Source/Maskyr/Public/MaskyrDaylight.h').read_text()
        self.assertIn('SkyBlue=.34f',profile)
        dressing=(root/'src/unreal/Editor/dress_vertical.py').read_text()
        self.assertIn('roughness=.95 if tone=="WindowGlass"',dressing)
        self.assertIn('"Metallic",0.',dressing)

    def test_window_and_water_finishes_are_muted(self):
        root=Path(__file__).resolve().parents[1]
        editor=(root/"src/unreal/Editor/dress_vertical.py").read_text()
        tones=__import__("runpy").run_path(str(root/"scripts/district-dressing.py"))["TONES"]
        self.assertLess(tones["Water"][2],.2)
        self.assertIn('"WindowGlass":(.045,.034,.024)',editor)
        self.assertIn('GlowStrength",.24',editor)
        self.assertEqual(S["VERSION"],11)
        self.assertEqual(editor.count('"use_temperature",False'),1)

    def test_timber_and_canonical_surfaces_are_not_pale(self):
        root=Path(__file__).resolve().parents[1]
        tree=ast.parse((root/"src/unreal/Editor/dress_vertical.py").read_text())
        def color(name):
            return next(ast.literal_eval(n.value) for n in tree.body if isinstance(n,ast.Assign)
                        and any(isinstance(t,ast.Name) and t.id==name for t in n.targets))
        wood=color("WOOD_COLOR")
        self.assertLessEqual(max(wood),.4)
        self.assertTrue(wood[0]>wood[1]>wood[2])
        self.assertLess(max(color("CANONICAL_MASONRY")),.65)
        self.assertLess(max(color("CANONICAL_PAVING")),.65)
        floor=color("FLOOR_TINT")
        self.assertLess(max(floor["PiazzaPale"]),.68)
        self.assertGreater(sum(floor["PiazzaPale"]),sum(floor["PiazzaShade"]))

if __name__=="__main__":
    unittest.main()
