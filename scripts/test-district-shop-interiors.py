"""The visible trade equipment replaces exactly its authoritative collision."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
DATA=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
PLAN=runpy.run_path(str(ROOT/"scripts/district-shop-interiors.py"))["plan"]
HIDDEN=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))["hidden_canonical_box"]

class ShopInteriors(unittest.TestCase):
    def test_each_fixture_has_visible_details_and_matching_hidden_collision(self):
        parts=PLAN(DATA)
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        for i,f in enumerate(DATA["shopFixtures"]):
            self.assertTrue(any(p["name"].startswith(f"Maskyr_City_ShopFixture{i}_") for p in parts))
            self.assertTrue(any(b["center"]==f["center"] and b["size"]==f["size"] and HIDDEN(b,DATA,False) for b in DATA["boxes"]))
        self.assertTrue(all(not p["collision"] for p in parts))

    def test_house_furniture_collision_is_hidden_beneath_detailed_objects(self):
        indices=DATA["houseFurnitureBoxes"]
        self.assertGreaterEqual(len(indices),10)
        for i in indices:
            self.assertTrue(HIDDEN(DATA["boxes"][i],DATA,False),i)

    def test_trade_specific_details(self):
        names=[p["name"] for p in PLAN(DATA)]
        for detail in ("Trestle","Mug","Jar","Mortar","Warp","Bolt","Wheel","KilnMouth","Bowl"):
            self.assertTrue(any(detail in n for n in names),detail)

if __name__=="__main__":unittest.main()
