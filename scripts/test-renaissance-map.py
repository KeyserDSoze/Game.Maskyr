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
        self.assertEqual(len(LAYOUT["boxes"]),611)
        self.assertEqual(len(LAYOUT["links"]),609)
        self.assertEqual(sum(b["kind"]=="block" for b in LAYOUT["buildings"]),15)
        self.assertEqual(sum(b["kind"]=="house" for b in LAYOUT["buildings"]),2)

    def test_every_chimney_stands_on_a_roof_box_and_is_unique(self):
        stacks=S["chimneys"](LAYOUT)
        self.assertEqual(len(stacks),32)
        self.assertEqual(len({tuple(s["location"]) for s in stacks}),32)
        tops={round(b["height"],2) for b in LAYOUT["buildings"]}
        for stack in stacks:self.assertIn(round(stack["location"][2],2),tops)

    def test_palette_cycles_and_adjacent_blocks_differ(self):
        used=[S["palette_for"](i) for i in range(15)]
        self.assertEqual(set(used),set(S["PALETTES"]))
        self.assertTrue(all(a!=b for a,b in zip(used,used[1:])))
        for part in S["plan"](LAYOUT):
            if "palette" in part:self.assertIn(part["palette"],S["PALETTES"])
        caps=S["roof_caps"](LAYOUT)
        self.assertGreaterEqual(len({c["tint"] for c in caps}),4)

    def test_market_stalls_stand_on_every_authoritative_stall_prop(self):
        dressing=runpy.run_path(str(Path(__file__).with_name("piazza-dressing.py")))
        tables=[p for p in dressing["plan"](LAYOUT) if "StallTable_" in p["name"]]
        stalls=[p for p in LAYOUT["props"] if p["kind"]=="stall"]
        self.assertEqual(len(tables),len(stalls))
        for prop in stalls:
            self.assertTrue(any(abs(t["center"][0]-prop["x"])<.01 and abs(t["center"][1]-prop["z"])<.01 for t in tables))

    def test_every_room_doorway_has_a_door_module_exactly_there(self):
        parts=S["plan"](LAYOUT)
        doors=[p for p in parts if p["asset"]=="WallDoor"]
        for room in LAYOUT["rooms"]:
            near=[p for p in doors if abs(p["location"][0]-room["door"][0])<.9 and abs(p["location"][1]-room["door"][1])<.9]
            self.assertEqual(len(near),1,f"room {room['block']}")

    def test_every_ledge_has_a_front_and_two_side_rails(self):
        parts=S["plan"](LAYOUT)
        rails=[p for p in parts if p["name"].startswith("Maskyr_Renaissance_Ledge_")]
        self.assertEqual(len(rails),3*len(LAYOUT["ledges"]))
        self.assertTrue(all(p["asset"]=="Balcony" and p["collision"] is False for p in rails))

    def test_piazza_rooms_are_furnished_and_lit(self):
        dressing=runpy.run_path(str(Path(__file__).with_name("piazza-dressing.py")))
        parts=dressing["plan"](LAYOUT)
        names={p["name"] for p in parts}
        for k,_ in enumerate(LAYOUT["rooms"]):
            for piece in ("Floor","Counter","ShelfLBoard0","ShelfRBoard0","Lantern","Awning","Sign"):
                self.assertIn(f"Maskyr_City_Room{k:02d}_{piece}",names)
        lights=[p for p in parts if p["feature"]=="interior-light"]
        self.assertEqual(len(lights),len(LAYOUT["rooms"])+2*2)
        self.assertEqual(len([p for p in parts if p["feature"]=="route-course"]),len(LAYOUT["handholds"]))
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

    def test_every_dressed_street_face_has_continuous_modules(self):
        parts=S["plan"](LAYOUT)
        for index,b in enumerate(x for x in LAYOUT["buildings"] if x["kind"]=="block"):
            floors=max(2,round(b["height"]/S["STOREY"]))
            for side,_,lo,hi,coord in S["_sides"](b):
                if not S["visible"](side,coord):continue
                count=sum(p["name"].startswith(f"Maskyr_Renaissance_B{index:02d}_{side}_0_") and p["asset"] in FACADES for p in parts)
                self.assertEqual(count,max(1,int(round((hi-lo)/2))))
                top=sum(p["name"].startswith(f"Maskyr_Renaissance_B{index:02d}_{side}_{floors-1}_") and p["asset"] in FACADES for p in parts)
                self.assertEqual(top,count)

    def test_finished_faces_point_outward_after_unreal_axis_flip(self):
        self.assertAlmostEqual(S["facing"]((0,1)),0)
        self.assertAlmostEqual(S["facing"]((0,-1)),180)
        self.assertAlmostEqual(S["facing"]((1,0)),-90)
        self.assertAlmostEqual(S["facing"]((-1,0)),90)
        blocks=[x for x in LAYOUT["buildings"] if x["kind"]=="block"]
        for part in S["plan"](LAYOUT):
            if part["asset"] not in FACADES or not part["name"].startswith("Maskyr_Renaissance_B"):continue
            index=int(part["name"].split("_")[2][1:]);b=blocks[index]
            yaw=math.radians(part["rotation"][1]);exterior=(-math.sin(yaw),math.cos(yaw))
            centre=((b["min"][0]+b["max"][0])/2,(b["min"][1]+b["max"][1])/2)
            x,y=part["location"][:2]
            self.assertGreater(exterior[0]*(x-centre[0])+exterior[1]*(y-centre[1]),0,part["name"])

    def test_neighbouring_blocks_use_different_facade_families_and_every_family_appears(self):
        styles=[S["style_for"](i) for i in range(15)]
        self.assertEqual(set(styles),set(S["STYLES"]))
        self.assertTrue(all(a!=b for a,b in zip(styles,styles[1:])))
        used={p["asset"] for p in S["plan"](LAYOUT)}
        for asset in ("WallGrid","WallWindowFlat","WallWindowThin","WallBrickWindowThin","ShuttersClosed","ShuttersFlat","BalconyCross"):
            self.assertIn(asset,used)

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
