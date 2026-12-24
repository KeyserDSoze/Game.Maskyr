"""Regression for Unreal's BGRA Python constructor."""
import runpy
import unittest
from pathlib import Path

lighting=runpy.run_path(str(Path(__file__).with_name("district-lighting.py")))

class Color:
    def __init__(self,b=0,g=0,r=0,a=0):
        self.r,self.g,self.b,self.a=r,g,b,a

class LightColors(unittest.TestCase):
    def test_every_lantern_uses_amber_in_unreal(self):
        for feature in ("tabernacle","lamp","lumiera","hearth","candle","devotion"):
            rgb=lighting["lantern"](feature)["color"]
            color=lighting["unreal_color"](Color,rgb)
            self.assertEqual((color.r,color.g,color.b,color.a),(*rgb,255))
            self.assertGreater(color.r,color.b)

    def test_native_generator_uses_the_same_conversion_for_all_lights(self):
        source=(Path(__file__).resolve().parents[1]/"src/unreal/Editor/dress_vertical.py").read_text()
        self.assertEqual(source.count('lighting["unreal_color"](unreal.Color,preset["color"])'),1)
        self.assertNotIn('unreal.Color(*preset["color"]',source)

if __name__=="__main__":
    unittest.main()
