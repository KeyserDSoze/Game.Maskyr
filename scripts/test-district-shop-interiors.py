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

    def test_each_trade_has_a_distinct_wall_emblem_clear_of_the_door(self):
        parts=PLAN(DATA)
        motifs=("Tankard","Mortar","Spindle","Vase")
        for room in DATA["rooms"]:
            prefix=f"Maskyr_City_TradeEmblem{room['block']}_"
            emblem=[p for p in parts if p["name"].startswith(prefix)]
            self.assertTrue(any(motifs[room["kind"]] in p["name"] for p in emblem))
            for p in emblem:
                dx=p["center"][0]-room["door"][0]
                dz=p["center"][1]-room["door"][1]
                nx,nz=room["normal"]
                u=-nz*dx+nx*dz
                v=-(nx*dx+nz*dz)
                self.assertGreater(abs(u),1.3)
                self.assertTrue(.45<=v<=.8)
                self.assertFalse(p["collision"])

    def test_repeated_trades_have_different_working_details(self):
        signatures={
            "communal_table":("BreadBoard","WineCarafe"),
            "preparation_table":("HerbBundle","Alembic"),
            "cutting_table":("ThreadSpools","Shears"),
            "pottery_wheel":("ClayBowl","ClayJar"),
        }
        parts=PLAN(DATA)
        seen={kind:set() for kind in signatures}
        for i,f in enumerate(DATA["shopFixtures"]):
            kind=f["kind"]
            if kind not in signatures:continue
            variant=(f["block"]//4)%2
            prefix=f"Maskyr_City_ShopFixture{i}_"
            self.assertTrue(any(p["name"].startswith(prefix) and signatures[kind][variant] in p["name"]
                                for p in parts),(f["block"],kind))
            seen[kind].add(variant)
        self.assertTrue(all(v=={0,1} for v in seen.values()))

    def test_palace_consoles_and_storage_match_collision(self):
        piazza=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))
        parts=[]
        piazza["_house_interiors"](parts,DATA)
        boxes=[DATA["boxes"][i] for i in DATA["houseFurnitureBoxes"]]
        for name in ("House0_Console","House1_Console","House0_Chest","House1_Wardrobe"):
            part=next(p for p in parts if p["name"]=="Maskyr_City_"+name)
            x,z=part["center"][:2];w,d=part["size"][:2]
            self.assertTrue(any(abs(b["center"][0]-x)<.001 and abs(b["center"][1]-z)<.001 and
                abs(b["size"][0]-w)<.001 and abs(b["size"][1]-d)<.001 for b in boxes),name)

if __name__=="__main__":unittest.main()
