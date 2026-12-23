"""Portable checks for the district lighting presentation."""
from pathlib import Path
import ast
import json
import math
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
        self.assertTrue(0<lights[0]["intensity"]<lights[1]["intensity"]<lights[2]["intensity"])
        for light in lights:
            self.assertTrue(0<light["intensity"]<=2500)
            self.assertTrue(0<light["radius"]<=600)

    def test_every_window_lets_daylight_into_its_room(self):
        root=Path(__file__).resolve().parents[1]
        data=json.loads((root/"scripts/fixtures/district-v3.json").read_text())
        lights=S["window_lights"](data)
        self.assertEqual(len(lights),len(data["windows"])+len(data["palazzo"]["panes"]))
        openings=data["windows"]+data["palazzo"]["panes"]
        for opening,light in zip(openings,lights):
            preset=S["lantern"](light["feature"])
            self.assertGreater(preset["color"][0],preset["color"][2])
            self.assertTrue(0<preset["intensity"]<=2500 and 0<preset["radius"]<=600)
            nx,nz=opening["normal"]
            depth=(opening["x"]-light["position"][0])*nx+(opening["z"]-light["position"][1])*nz
            self.assertGreater(depth,.25)
            yaw=math.radians(light["yaw"])
            self.assertAlmostEqual(math.cos(yaw),-nx,places=6)
            self.assertAlmostEqual(math.sin(yaw),-nz,places=6)
            self.assertLess(light["pitch"],0)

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

    def test_interior_sources_are_below_the_fixture(self):
        lamp={'feature':'interior-light','center':[2,3,2.5],'size':[.36,.36,.36]}
        x,z,h=S['source_position'](lamp)
        self.assertEqual((x,z),(2,3))
        self.assertLess(h,2.5-.36/2)
        street=dict(lamp,feature='street-light')
        self.assertEqual(S['source_position'](street),street['center'])

    def test_all_indoor_lights_are_occluded_and_have_limited_reach(self):
        room=S["lantern"]("interior-light")
        loft=S["lantern"]("loft-light")
        self.assertTrue(room["shadows"] and loft["shadows"])
        self.assertLessEqual(room["radius"],240)
        self.assertLessEqual(loft["radius"],190)
        self.assertLessEqual(loft["intensity"],450)
        self.assertLessEqual(room["intensity"],700)

    def test_window_and_water_finishes_are_muted(self):
        root=Path(__file__).resolve().parents[1]
        editor=(root/"src/unreal/Editor/dress_vertical.py").read_text()
        tones=__import__("runpy").run_path(str(root/"scripts/district-dressing.py"))["TONES"]
        self.assertLess(tones["Water"][2],.2)
        self.assertIn('"WindowGlass":(.045,.034,.024)',editor)
        self.assertIn('GlowStrength",.24',editor)
        self.assertEqual(S["VERSION"],10)
        self.assertEqual(editor.count('"use_temperature",False'),3)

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
