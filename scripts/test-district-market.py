"""Red/green checks for deterministic, collision-free Hollow District shopfronts."""
import importlib.util
import math
from pathlib import Path
import unittest
spec=importlib.util.spec_from_file_location("dressing",Path(__file__).with_name("district-dressing.py"))
dressing=importlib.util.module_from_spec(spec);spec.loader.exec_module(dressing)
spec=importlib.util.spec_from_file_location("fixtures",Path(__file__).with_name("test-district-dressing.py"))
fixtures=importlib.util.module_from_spec(spec);spec.loader.exec_module(fixtures)

class MarketTests(unittest.TestCase):
    def test_market_detail_budget_and_visual_contract(self):
        data=fixtures.layout()
        parts=dressing.plan(data)
        again=dressing.plan(data)
        self.assertEqual(parts,again)
        props=[p for p in parts if p.get("assembly") in dressing.MARKET_ASSEMBLIES]
        awnings=[p for p in props if p["assembly"]=="awning-stripe"]
        brackets=[p for p in props if p["assembly"]=="awning-bracket"]
        signs=[p for p in props if p["assembly"]=="sign-panel"]
        frames=[p for p in props if p["assembly"]=="sign-frame"]
        emblems=[p for p in props if p["assembly"]=="sign-emblem"]
        self.assertEqual(len(awnings),20)  # Four awnings, five fabric bands each.
        self.assertEqual([p["tone"] for p in awnings],(["Terracotta","Ochre"]*2+["Terracotta"])*4)
        self.assertEqual(len(brackets),8)
        self.assertEqual(len(signs),2)
        self.assertEqual(len(frames),8)
        self.assertEqual(len(emblems),2)
        self.assertEqual(len(props),40)
        self.assertEqual({p["tone"] for p in signs},{"Sage","Ochre"})
        self.assertLessEqual(len(parts),640)
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        for p in parts:
            self.assertFalse(p["collision"])
            self.assertTrue(all(math.isfinite(v) for v in p["center"]+p["size"]))
            self.assertTrue(all(v>0 for v in p["size"]))
            self.assertTrue(dressing.valid_part(p,data["boxes"][p["box"]],data))
        low,high=dressing.transformed_bounds(awnings[0])
        self.assertGreater(high[2]-low[2],awnings[0]["size"][2])
        self.assertEqual(data,fixtures.layout())

    def test_only_known_prop_assemblies_are_allowed(self):
        data=fixtures.layout()
        parts=dressing.plan(data)
        p=next(x for x in parts if x.get("assembly")=="awning-stripe")
        for field,value in (("assembly","unapproved"),("rotation",(90,0,0)),("collision",True)):
            bad={**p,field:value}
            self.assertFalse(dressing.valid_part(bad,data["boxes"][p["box"]],data))
        for field,value in (("assembly",["invalid"]),("tone",["unknown"])):
            bad={**p,field:value}
            self.assertFalse(dressing.valid_part(bad,data["boxes"][p["box"]],data))
        outside={**p,"center":[41,0,2.5]}
        self.assertFalse(dressing.valid_part(outside,data["boxes"][outside["box"]],data))
        ordinary=next(x for x in parts if "assembly" not in x)
        self.assertFalse(dressing.valid_part({**ordinary,"collision":True},data["boxes"][ordinary["box"]],data))
        self.assertFalse(dressing.valid_part({**ordinary,"center":[float("nan"),0,0]},data["boxes"][ordinary["box"]],data))
        self.assertFalse(dressing.valid_part(None,data["boxes"][0],data))

    def test_unreal_installs_props_without_unverified_mesh_merging(self):
        root=Path(__file__).resolve().parents[1]
        script=(root/"src/unreal/Editor/dress_vertical.py").read_text()
        self.assertIn('a.set_actor_rotation(rotator(rotation),False)',script)
        self.assertIn("NO_COLLISION",script)
        self.assertIn("can_ever_affect_navigation",script)
        self.assertIn('"batchingDeferred":True',script)
        self.assertNotIn("StaticMeshEditorSubsystem",script)
        self.assertNotIn("merge_static_mesh_actors",script)
        workflow=(root/".github/workflows/test-presentation.yml").read_text()
        self.assertIn('plan=facade["plan"](data)',workflow)
        self.assertIn('all(p["collision"] is False for p in plan["parts"]+parts)',workflow)
        self.assertIn("python3 scripts/test-district-market.py",workflow)

if __name__=="__main__":unittest.main()
