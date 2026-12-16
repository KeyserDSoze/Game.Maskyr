"""Portable integration wiring checks; not an Unreal render/build."""
from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding="utf-8")
class ContractTests(unittest.TestCase):
    def test_art3_is_in_package_path_and_not_always_cooked(self):
        dress=read("src/unreal/Editor/dress_vertical.py")
        dev=read("scripts/unreal-dev.ps1")
        self.assertIn("district-surfaces.py",dress)
        self.assertIn("MASKYR_DISTRICT_CC0_MANIFEST",dress)
        self.assertIn('district_folder="/Game/Generated/DistrictSurfaces"',dress)
        self.assertIn('surface["surface_plan"](i,size)',dress)
        self.assertIn('"artRevision":3',dress)
        self.assertIn("cast_shadow",dress)
        self.assertIn("$e.artRevision -ne 3",dev)
        self.assertIn("-AllowCommandletRendering",dev.split("'dress-vertical' {")[1].split("'generate-navigation' {")[0])
    def test_sun_connected_to_atmosphere_and_single_capture(self):
        view=read("src/unreal/Source/Maskyr/Private/MaskyrPracticeView.cpp")
        self.assertIn("SetAtmosphereSunLight(true)",view)
        self.assertIn("SetAtmosphereSunLightIndex(0)",view)
        self.assertIn("SetLightSourceAngle(1.5f)",view)
        self.assertEqual(view.count("RecaptureSky()"),1)
if __name__=="__main__":unittest.main()
