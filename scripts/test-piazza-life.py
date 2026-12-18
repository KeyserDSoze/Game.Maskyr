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
    def test_routes_have_continuous_stonework_instead_of_isolated_pegs(self):
        parts=DRESS["plan"](LAYOUT)
        self.assertFalse(any(p["feature"]=="handhold" for p in parts))
        courses=[p for p in parts if p["feature"]=="route-course"]
        pilasters=[p for p in parts if p["feature"]=="route-pilaster"]
        self.assertEqual(len(courses),len(LAYOUT["handholds"]))
        self.assertGreater(len(pilasters),0)
        for h in LAYOUT["handholds"]:
            self.assertTrue(any(abs(p["center"][2]-h["height"])<.001 and
                abs(p["center"][0]-h["x"])<.35 and abs(p["center"][1]-h["z"])<.35 for p in courses))
        self.assertTrue(all(not p["collision"] for p in courses+pilasters))

    def test_ledges_have_floors_and_brackets_without_duplicate_cornices(self):
        parts=DRESS["plan"](LAYOUT)
        names={p["name"] for p in parts}
        for i,_ in enumerate(LAYOUT["ledges"]):
            self.assertIn(f"Maskyr_City_LedgeFloor_{i:03d}",names)
            for side in range(2):self.assertIn(f"Maskyr_City_LedgeBracket_{i:03d}_{side}",names)
        self.assertFalse(any(p["feature"]=="storey-cornice" for p in parts))


    def test_fountain_has_open_water_and_rim_within_its_authoritative_footprint(self):
        parts=DRESS["plan"](LAYOUT)
        rim=[p for p in parts if p["feature"]=="fountain-rim"]
        water=[p for p in parts if p["feature"]=="fountain-water"]
        self.assertEqual(len(rim),12)
        self.assertTrue(water)
        self.assertTrue(all(abs(p["center"][0])<.001 and abs(p["center"][1])<.001 for p in water))
        self.assertTrue(all(1.3<(p["center"][0]**2+p["center"][1]**2)**.5<1.8 for p in rim))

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
        edges=[p for p in parts if p["feature"]=="stall-valance"]
        self.assertGreaterEqual(len(goods),16)
        self.assertGreaterEqual(len(edges),20)
        self.assertGreaterEqual(len({p["tone"] for p in goods}),4)

if __name__=="__main__":unittest.main()
