"""Test-first contract for the first playable Renaissance market square."""
import importlib.util
import math
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location("dressing",Path(__file__).with_name("district-dressing.py"))
dressing=importlib.util.module_from_spec(spec);spec.loader.exec_module(dressing)
spec=importlib.util.spec_from_file_location("fixtures",Path(__file__).with_name("test-district-dressing.py"))
fixtures=importlib.util.module_from_spec(spec);spec.loader.exec_module(fixtures)

class CityTests(unittest.TestCase):
    def test_square_streets_facades_and_landmarks_are_deterministic(self):
        data=fixtures.layout();before=repr(data)
        parts=dressing.plan(data)
        self.assertEqual(parts,dressing.plan(data))
        self.assertEqual(data["version"],2)
        self.assertEqual(data["map"],"hollow-district-v2-study")
        self.assertEqual(len(data["boxes"]),33)
        city=[p for p in parts if p.get("zone")=="piazza-del-mercato"]
        self.assertEqual(len([p for p in city if p.get("feature")=="StreetSurface"]),4)
        self.assertEqual(len([p for p in city if p.get("feature")=="StreetCurb"]),8)
        self.assertEqual(len([p for p in city if p.get("feature")=="PiazzaBorder"]),8)
        facades=[p for p in city if p.get("feature")=="TownhouseFacade"]
        self.assertEqual(len(facades),4)
        self.assertEqual(len({p.get("building") for p in facades}),4)
        self.assertEqual({p.get("tone") for p in facades},{"PlasterCream","PlasterOchre","PlasterRose","PlasterSage"})
        self.assertEqual(len([p for p in city if p.get("feature")=="TownhouseWindow"]),16)
        self.assertEqual(len([p for p in city if p.get("assembly")=="window-frame"]),48)
        self.assertEqual(len([p for p in city if p.get("feature")=="TownhouseDoor"]),4)
        self.assertEqual(len([p for p in city if p.get("assembly")=="fountain-basin"]),1)
        self.assertEqual(len([p for p in city if p.get("assembly")=="fountain-water"]),1)
        self.assertEqual(len([p for p in city if p.get("assembly")=="lamp-post"]),4)
        self.assertTrue({"Cylinder","Sphere","Cone"}.issubset({p.get("shape") for p in city}))
        self.assertEqual(len(parts),640)
        self.assertLessEqual(len(parts),640)
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        for part in city:
            self.assertIs(part.get("collision"),False)
            self.assertTrue(dressing.valid_part(part,data["boxes"][part["box"]],data))
            low,high=dressing.transformed_bounds(part)
            self.assertTrue(all(math.isfinite(v) for v in low+high))
            self.assertTrue(all(a<=b for a,b in zip(low,high)))
        self.assertEqual(before,repr(data))

    def test_city_contract_rejects_bad_shapes_bounds_and_collision(self):
        data=fixtures.layout()
        parts=dressing.plan(data)
        basin=next(p for p in parts if p.get("assembly")=="fountain-basin")
        for field,value in (("shape","ImportedAsset"),("collision",True),("center",[41,0,1])):
            with self.subTest(field=field):
                self.assertFalse(dressing.valid_part({**basin,field:value},data["boxes"][basin["box"]],data))

    def test_plan_validator_rejects_duplicate_malformed_and_colliding_visuals(self):
        data=fixtures.layout();parts=dressing.plan(data)
        self.assertTrue(dressing.valid_plan(parts,data))
        for invalid in (
            parts+[dict(parts[0])],
            [{**parts[0],"shape":"ImportedAsset"}],
            [{**parts[0],"collision":True}],
            [{**parts[0],"center":[80,0,1]}]
        ):
            with self.subTest(invalid=invalid[-1].get("name")):
                self.assertFalse(dressing.valid_plan(invalid,data))

    def test_editor_uses_engine_primitives_and_reports_native_review_gate(self):
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text(encoding="utf-8")
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text(encoding="utf-8")
        workflow=(ROOT/".github/workflows/test-presentation.yml").read_text(encoding="utf-8")
        self.assertIn("/Engine/BasicShapes/Cylinder.Cylinder",editor)
        self.assertIn("/Engine/BasicShapes/Sphere.Sphere",editor)
        self.assertIn("/Engine/BasicShapes/Cone.Cone",editor)
        self.assertIn('"nativeReview":"pending"',editor)
        self.assertIn('"windowFrames":sum(p.get("assembly")=="window-frame" for p in parts)',editor)
        self.assertIn("$e.artRevision -ne 5",launcher)
        self.assertIn("$e.cityFeatures.windowFrames -ne 48",launcher)
        self.assertIn("test-district-city.py",workflow)

if __name__=="__main__":unittest.main()
