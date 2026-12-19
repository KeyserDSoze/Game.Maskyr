"""Portable acceptance tests for the imported CC0 piazza presentation."""
import json
import math
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
S=runpy.run_path(str(Path(__file__).with_name("renaissance-map.py")))
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
FACADES=("WallPlaster","WallWindow","WallDoor","WallBrick","WallBrickWindow","WallWindowFlat","WallWindowThin","WallGrid","WallBrickWindowFlat","WallBrickWindowThin")

class RenaissanceMapTests(unittest.TestCase):
    def test_fixture_is_the_authoritative_v3_contract(self):
        self.assertEqual(LAYOUT["version"],3)
        self.assertEqual(LAYOUT["map"],"hollow-district-v3")
        self.assertEqual(len(LAYOUT["boxes"]),699)
        self.assertEqual(len(LAYOUT["links"]),633)
        self.assertEqual(sum(b["kind"]=="block" for b in LAYOUT["buildings"]),15)
        self.assertEqual(sum(b["kind"]=="house" for b in LAYOUT["buildings"]),2)

    def test_every_chimney_stands_on_a_roof_box_and_is_unique(self):
        stacks=S["chimneys"](LAYOUT)
        self.assertEqual(len(stacks),32)
        self.assertEqual(len({tuple(s["location"]) for s in stacks}),32)
        tops={round(b["height"],2) for b in LAYOUT["buildings"]}
        for stack in stacks:self.assertIn(round(stack["location"][2],2),tops)

    def test_roof_tints_vary_and_kit_palettes_are_valid(self):
        for part in S["plan"](LAYOUT):
            if "palette" in part:self.assertIn(part["palette"],S["PALETTES"])
        self.assertGreaterEqual(len({c["tint"] for c in S["roof_caps"](LAYOUT)}),4)

    def test_market_stalls_stand_on_every_authoritative_stall_prop(self):
        dressing=runpy.run_path(str(Path(__file__).with_name("piazza-dressing.py")))
        tables=[p for p in dressing["plan"](LAYOUT) if "StallTable_" in p["name"]]
        stalls=[p for p in LAYOUT["props"] if p["kind"]=="stall"]
        self.assertEqual(len(tables),len(stalls))
        for prop in stalls:
            self.assertTrue(any(abs(t["center"][0]-prop["x"])<.01 and abs(t["center"][1]-prop["z"])<.01 for t in tables))

    def test_kit_leaves_district_facades_to_procedural_planner(self):
        parts=S["plan"](LAYOUT)
        self.assertFalse(any(p["name"].startswith("Maskyr_Renaissance_B") for p in parts))
        self.assertFalse(any(p["name"].startswith(("Maskyr_Renaissance_West_Front","Maskyr_Renaissance_East_Front")) for p in parts))

    def test_kit_has_no_separate_climb_markers(self):
        self.assertFalse(any(p["category"]=="climb" for p in S["plan"](LAYOUT)))

    def test_kit_does_not_cover_climbable_ledges_with_railings(self):
        self.assertFalse(any(p["name"].startswith("Maskyr_Renaissance_Ledge_") for p in S["plan"](LAYOUT)))

    def test_piazza_rooms_are_furnished_and_lit(self):
        dressing=runpy.run_path(str(Path(__file__).with_name("piazza-dressing.py")))
        parts=dressing["plan"](LAYOUT)
        names={p["name"] for p in parts}
        for k,_ in enumerate(LAYOUT["rooms"]):
            for piece in ("Floor","Counter","ShelfLBoard0","ShelfRBoard0","Lantern","Awning","Sign"):
                self.assertIn(f"Maskyr_City_Room{k:02d}_{piece}",names)
        lights=[p for p in parts if p["feature"]=="interior-light"]
        self.assertEqual(len(lights),len(LAYOUT["rooms"])+2*2)
        self.assertFalse(any(p["feature"] in ("route-course","route-pilaster") for p in parts))
        self.assertEqual(len([p for p in parts if p["name"].startswith("Maskyr_City_BridgeDeck_")]),len(LAYOUT["bridges"]))

    def test_crates_stand_on_every_authoritative_crate_prop(self):
        crates=[p for p in LAYOUT["props"] if p["kind"]=="crate" and p["id"]!=4]
        placed=[p for p in S["plan"](LAYOUT) if p["name"].startswith("Maskyr_Renaissance_Market_Crate_")]
        self.assertEqual(len(placed),4*len(crates))
        for prop in crates:
            near=[p for p in placed if abs(p["location"][0]-prop["x"])<1.1 and abs(p["location"][1]-prop["z"])<1.1]
            self.assertEqual(len(near),4)

    def test_visual_parts_never_collide_and_stay_unique_and_bounded(self):
        parts=S["plan"](LAYOUT)
        names=[p["name"] for p in parts]
        self.assertEqual(len(names),len(set(names)))
        self.assertLessEqual(len(parts),S["BUDGET"])
        for part in parts:
            self.assertIn(part["asset"],S["ASSETS"])
            self.assertIs(part["collision"],False)
            self.assertTrue(-61<=part["location"][0]<=61 and -51<=part["location"][1]<=51)
            self.assertTrue(0<=part["location"][2]<=26)

    def test_kit_facing_points_outward(self):
        for normal in ((0,1),(0,-1),(1,0),(-1,0)):
            yaw=math.radians(S["facing"](normal))
            self.assertAlmostEqual(-math.sin(yaw),normal[0])
            self.assertAlmostEqual(math.cos(yaw),normal[1])

    def test_every_loft_has_a_stair_and_every_tower_a_roof_and_walls(self):
        parts=S["plan"](LAYOUT)
        stairs=[p for p in parts if p["name"].endswith("_Stairs")]
        self.assertEqual(len(stairs),len(LAYOUT["lofts"]))
        for stair,loft in zip(stairs,LAYOUT["lofts"]):
            self.assertAlmostEqual(stair["location"][0],loft["stairFrom"][0],places=3)
            self.assertAlmostEqual(stair["location"][1],loft["stairFrom"][1],places=3)
            self.assertAlmostEqual(stair["scale"][2]*3.02,loft["floor"],places=2)
        self.assertEqual(len(LAYOUT["towers"]),5)
        for n,t in enumerate(LAYOUT["towers"]):
            walls=[p for p in parts if p["name"].startswith(f"Maskyr_Renaissance_Tower{n}_") and p["asset"] in FACADES]
            self.assertGreaterEqual(len(walls),8)
            if t["style"] in (0,1):self.assertEqual(sum(p["name"]==f"Maskyr_Renaissance_Tower{n}_Roof" for p in parts),1)

    def test_lofts_passages_towers_and_roofs_are_dressed_without_collision(self):
        dressing=runpy.run_path(str(Path(__file__).with_name("piazza-dressing.py")))
        parts=dressing["plan"](LAYOUT)
        names={p["name"] for p in parts}
        for k,_ in enumerate(LAYOUT["lofts"]):
            for piece in ("Floor0","Ceiling","WallW_0","Lantern0"):self.assertIn(f"Maskyr_City_Loft{k:02d}_{piece}",names)
            self.assertGreaterEqual(sum(p["name"].startswith(f"Maskyr_City_Loft{k:02d}_F") for p in parts),6,f"furniture in loft {k}")
        self.assertEqual(len([p for p in parts if p["feature"]=="loft-light"]),2*len(LAYOUT["lofts"]))
        for k,_ in enumerate(LAYOUT["passages"]):
            for piece in ("Planks","RoofSlab","LowA","LowB","Lantern"):self.assertIn(f"Maskyr_City_Passage{k}_{piece}",names)
        for n,_ in enumerate(LAYOUT["towers"]):self.assertIn(f"Maskyr_City_Tower{n}_CorniceX",names)
        roofs={p["name"].split("_")[2] for p in parts if p["name"].startswith("Maskyr_City_Roof")}
        self.assertGreaterEqual(len(roofs),9)
        self.assertTrue(all(p["collision"] is False for p in parts))
        for p in parts:self.assertLessEqual(p["center"][2]+p["size"][2]/2,22,p["name"])

    def test_roof_materials_vary_between_buildings(self):
        tones={c["tone"] for c in S["roof_caps"](LAYOUT) if c["kind"]=="block"}
        self.assertGreaterEqual(len(tones),3)

    def test_roof_caps_cover_every_walkable_roof(self):
        caps=S["roof_caps"](LAYOUT)
        self.assertEqual(len(caps),17)
        for cap,b in zip(caps,LAYOUT["buildings"]):
            self.assertAlmostEqual(cap["center"][2],b["height"]+.03)
            self.assertLess(cap["size"][2],.1)

if __name__=="__main__":unittest.main()
