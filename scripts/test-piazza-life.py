"""Contracts for architectural routes and the public speaking scene."""
import json
import math
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
DRESS=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))
KIT=runpy.run_path(str(ROOT/"scripts/renaissance-map.py"))

class PiazzaLifeTests(unittest.TestCase):
    def test_routes_do_not_add_separate_grip_markers(self):
        parts=DRESS["plan"](LAYOUT)
        self.assertFalse(any(p["feature"] in ("handhold","route-course","route-pilaster") for p in parts))

    def test_ledges_have_floors_and_brackets_without_duplicate_cornices(self):
        parts=DRESS["plan"](LAYOUT)
        names={p["name"] for p in parts}
        for i,_ in enumerate(LAYOUT["ledges"]):
            self.assertIn(f"Maskyr_City_LedgeFloor_{i:03d}",names)
            for side in (-1,1):
                self.assertIn(f"Maskyr_City_LedgeBracket_{i:03d}_{side}",names)
                self.assertIn(f"Maskyr_City_BalconyCap_{i:03d}_{side}",names)
                for post in range(2):self.assertIn(f"Maskyr_City_Baluster_{i:03d}_{side}_{post}",names)
        self.assertFalse(any(p["feature"]=="storey-cornice" for p in parts))


    def test_fountain_has_open_water_and_rim_within_its_authoritative_footprint(self):
        parts=DRESS["plan"](LAYOUT)
        stone=[p for p in parts if p["feature"]=="fountain-stone"]
        trim=[p for p in parts if p["feature"]=="fountain-trim"]
        water=[p for p in parts if p["feature"]=="fountain-water"]
        self.assertEqual([p["shape"] for p in stone],["FountainStone"])
        self.assertEqual([p["shape"] for p in trim],["FountainTrim"])
        self.assertEqual(len(water),2)
        self.assertTrue(all(p["center"][:2]==[0,0] for p in stone+trim+water))
        self.assertTrue(all(p["size"]==[1,1,1] and not p["collision"] for p in stone+trim))

    def test_piazza_inlay_is_made_of_separate_stones(self):
        parts=DRESS["plan"](LAYOUT)
        stones=[p for p in parts if p["feature"]=="piazza-inlay"]
        self.assertGreaterEqual(len(stones),80)
        self.assertTrue(all(p["shape"]=="Cube" and p["size"][2]<=.02 for p in stones))
        self.assertFalse(any("PiazzaRing_" in p["name"] for p in parts))
        for p in stones:
            x,y,z=p["center"]
            self.assertTrue(3.2<math.hypot(x,y)<7.1)
            self.assertGreater(z+p["size"][2]/2,.024)
            self.assertLessEqual(z+p["size"][2]/2,.05)

    def test_fountain_replacement_hides_the_entire_collision_column(self):
        fountain=next(p for p in LAYOUT["props"] if p["kind"]=="fountain")
        column=next(b for b in LAYOUT["boxes"] if b["center"][:2]==[fountain["x"],fountain["z"]]
                    and b["size"]==[.6,.6,3])
        self.assertTrue(DRESS["hidden_canonical_box"](column,LAYOUT,False))
        unrelated={**column,"center":[column["center"][0]+5,*column["center"][1:]]}
        self.assertFalse(DRESS["hidden_canonical_box"](unrelated,LAYOUT,False))

    def test_cut_stone_paving_is_staggered_and_clears_the_inlays(self):
        parts=DRESS["plan"](LAYOUT)
        stones=[p for p in parts if p["feature"]=="piazza-cut-stone"]
        self.assertGreater(len(stones),400)
        self.assertEqual(len({p["tone"] for p in stones}),3)
        rows={}
        for p in stones:
            x,z,h=p["center"];w,d,t=p["size"]
            self.assertGreaterEqual(math.hypot(abs(x)+w/2,abs(z)+d/2),2.6)
            self.assertLess(h+t/2,.035)
            self.assertFalse(p["collision"])
            rows.setdefault(round(z,3),[]).append(round(x,3))
        self.assertGreater(len({round(min(xs),1) for xs in rows.values()}),1)
        self.assertLessEqual(len(parts),12000)

    def test_plaza_planters_use_leaves_and_flowers(self):
        parts=DRESS["plan"](LAYOUT)
        leaves=[p for p in parts if p["feature"]=="plaza-leaves"]
        flowers=[p for p in parts if p["feature"]=="plaza-flowers"]
        soil=[p for p in parts if p["feature"]=="plaza-soil"]
        self.assertEqual(len(leaves),8)
        self.assertEqual(len(flowers),8)
        self.assertEqual(len(soil),8)
        self.assertTrue(all(p["shape"]=="WindowFoliage" for p in leaves))
        self.assertTrue(all(p["shape"]=="WindowFlowers" for p in flowers))
        self.assertFalse(any("PlanterFoliage" in p["name"] for p in parts))

    def test_drainage_is_flush_and_outside_the_fountain(self):
        grates=[p for p in DRESS["plan"](LAYOUT) if p["feature"]=="piazza-drain"]
        self.assertGreaterEqual(len(grates),40)
        for p in grates:
            self.assertLessEqual(p["center"][2]+p["size"][2]/2,.065)
            self.assertGreater(math.hypot(*p["center"][:2]),10)
            self.assertFalse(p["collision"])

    def test_speaking_platform_reuses_an_existing_supported_prop(self):
        parts=DRESS["plan"](LAYOUT)
        stage=[p for p in parts if p["feature"]=="speaker-platform"]
        prop=next(p for p in LAYOUT["props"] if p["id"]==4)
        self.assertGreater(len(stage),4)
        for p in stage:
            self.assertLessEqual(abs(p["center"][0]-prop["x"])+p["size"][0]/2,prop["size"][0]/2+.03)
            self.assertLessEqual(abs(p["center"][1]-prop["z"])+p["size"][1]/2,prop["size"][1]/2+.03)
            self.assertLessEqual(p["center"][2]+p["size"][2]/2,prop["height"]+.01)
        self.assertTrue(any(p["feature"]=="speaker-lectern" for p in parts))
        self.assertFalse(any(p["name"].startswith("Maskyr_Renaissance_Market_Crate_2_") for p in KIT["plan"](LAYOUT)))

    def test_market_stalls_have_distinct_goods_and_cloth_edges(self):
        parts=DRESS["plan"](LAYOUT)
        goods=[p for p in parts if p["feature"]=="stall-goods"]
        edges=[p for p in parts if p["feature"]=="stall-canvas"]
        self.assertGreaterEqual(len(goods),16)
        self.assertEqual(len(edges),8)
        self.assertEqual(sum(p["shape"]=="CanvasPrimary" for p in edges),4)
        self.assertEqual(sum(p["shape"]=="CanvasSecondary" for p in edges),4)
        self.assertTrue(all(p["size"]==[1,1,1] and not p["collision"] for p in edges))
        self.assertGreaterEqual(len({p["tone"] for p in goods}),4)

if __name__=="__main__":unittest.main()
