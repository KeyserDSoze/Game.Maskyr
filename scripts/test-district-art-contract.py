"""Portable integration wiring checks; not an Unreal render/build."""
from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding="utf-8")
class ContractTests(unittest.TestCase):
    def test_art5_city_details_preserve_surface_and_native_validation_gates(self):
        dress=read("src/unreal/Editor/dress_vertical.py")
        dev=read("scripts/unreal-dev.ps1")
        planner=read("scripts/district-dressing.py")
        self.assertIn("district-surfaces.py",dress)
        self.assertIn("MASKYR_DISTRICT_CC0_MANIFEST",dress)
        self.assertIn('district_folder="/Game/Generated/DistrictSurfaces"',dress)
        self.assertIn('surface["surface_plan"](i,size)',dress)
        self.assertIn('district_materials["Paving" if name=="Paving" else "Masonry"]',dress)
        self.assertIn('"Normal"',read("scripts/district-surfaces.py"))
        self.assertIn('"artRevision":5',dress)
        self.assertIn("cast_shadow",dress)
        self.assertIn('"decorationActors":len(parts)',dress)
        self.assertIn('"batchingDeferred":True',dress)
        self.assertIn('"cityFeatures"',dress)
        self.assertNotIn("StaticMeshEditorSubsystem",dress)
        self.assertNotIn("merge_static_mesh_actors",dress)
        self.assertIn("$e.artRevision -ne 5",dev)
        self.assertIn("nativeReview",dress)
        self.assertIn('"awning-stripe"',planner)
        self.assertIn('"sign-emblem"',planner)
        self.assertIn('"fountain-water"',planner)
        self.assertIn('"TownhouseFacade"',planner)
        self.assertIn("test-district-city.py",read(".github/workflows/test-presentation.yml"))
        self.assertIn("-AllowCommandletRendering",dev.split("'dress-vertical' {")[1].split("'generate-navigation' {")[0])
    def test_sun_connected_to_atmosphere_and_single_capture(self):
        view=read("src/unreal/Source/Maskyr/Private/MaskyrPracticeView.cpp")
        self.assertIn("SetAtmosphereSunLight(true)",view)
        self.assertIn("SetAtmosphereSunLightIndex(0)",view)
        self.assertIn("SetLightSourceAngle(1.5f)",view)
        self.assertEqual(view.count("RecaptureSky()"),1)
if __name__=="__main__":unittest.main()
