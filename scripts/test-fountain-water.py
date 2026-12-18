"""Portable checks for the original fountain normal map."""
import math
from pathlib import Path
import runpy
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]
W=runpy.run_path(str(ROOT/"scripts/fountain-water.py"))
S=runpy.run_path(str(ROOT/"scripts/district-surfaces.py"))

class FountainWaterTests(unittest.TestCase):
    def test_wave_is_periodic(self):
        for x,y in ((0,0),(19,83),(207,101)):
            self.assertAlmostEqual(W["height"](x,y),W["height"](x+W["SIZE"],y))
            self.assertAlmostEqual(W["height"](x,y),W["height"](x,y+W["SIZE"]))

    def test_normal_map_is_valid_and_subtle(self):
        for x in range(0,256,19):
            for y in range(0,256,19):
                r,g,b=W["normal"](x,y)
                self.assertGreater(b,235)
                self.assertTrue(all(0<=v<=255 for v in (r,g,b)))
        with tempfile.TemporaryDirectory() as d:
            S["inspect_png"](W["prepare"](Path(d)).read_bytes())

    def test_editor_uses_animated_material(self):
        graph=(ROOT/"src/unreal/Editor/fountain_water_material.py").read_text()
        dress=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        self.assertIn("MaterialExpressionPanner",graph)
        self.assertIn('if name=="Water":',dress)
        self.assertIn('parent=water_material',dress)
        self.assertIn('water_graph["ensure"]',dress)

if __name__=="__main__":
    unittest.main()
