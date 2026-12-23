"""Portable acceptance tests for the district's architectural presentation."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
F=runpy.run_path(str(ROOT/"scripts/district-facades.py"))

class FacadeTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.plan=F["plan"](LAYOUT)

    def test_every_visible_face_is_dressed_without_external_assets(self):
        faces=self.plan["faces"]
        self.assertEqual(len(faces),len({(f["building"],f["side"]) for f in faces}))
        self.assertGreater(len(faces),40)
        # The palazzo is faced by its own planner.
        self.assertEqual({f["building"] for f in faces},
            {i for i,b in enumerate(LAYOUT["buildings"]) if b["kind"]!="palazzo"})
        for f in faces:
            pieces=[p for p in self.plan["parts"] if (p["building"],p["side"])==(f["building"],f["side"])]
            self.assertTrue(any(p["feature"]=="plaster" for p in pieces))
            self.assertTrue(any(p["feature"]=="window" for p in pieces))

    def test_openings_are_preserved_by_every_surface_and_ornament(self):
        self.assertEqual(len(self.plan["openings"]),len(LAYOUT["rooms"])+1+2*len(LAYOUT["passages"]))
        for o in self.plan["openings"]:
            for p in self.plan["parts"]:
                if (p["building"],p["side"])!=(o["building"],o["side"]):continue
                a,b,c,d=p["rect"]
                x,y,z,w=o["rect"]
                self.assertFalse(min(b,y)-max(a,x)>1e-5 and min(d,w)-max(c,z)>1e-5,p["name"])

    def test_window_boxes_have_plants_and_keep_routes_clear(self):
        parts=self.plan["parts"]
        boxes=[p for p in parts if p["feature"]=="window-box"]
        leaves=[p for p in parts if p["feature"]=="window-foliage"]
        self.assertGreater(len(boxes),5)
        self.assertEqual(2*len(leaves),len(boxes))
        self.assertTrue(all(p["shape"]=="WindowFoliage" for p in leaves))
        flowers=[p for p in parts if p["feature"]=="window-flower"]
        self.assertTrue(flowers)
        self.assertTrue(all(p["shape"]=="WindowFlowers" for p in flowers))
        for p in boxes+leaves:
            self.assertTrue(F["route_clear"](p["center"],LAYOUT))
            self.assertGreater(p["rect"][2],2.5)

    def test_grips_are_part_of_continuous_stone_courses(self):
        courses=[p for p in self.plan["parts"] if p["feature"]=="grip-course"]
        self.assertGreater(len(courses),20)
        for h in LAYOUT["handholds"]:
            nx,nz=h["normal"];u=h["x"] if nz else h["z"]
            matches=[p for p in courses if abs(p["rect"][3]-h["height"])<.002
                and p["rect"][0]-.01<=u<=p["rect"][1]+.01
                and abs(p["center"][0]-h["x"] if nx else p["center"][1]-h["z"])<.5]
            self.assertTrue(matches,h)
        self.assertTrue(all(not p["collision"] for p in courses))

    def test_shopfronts_frame_real_street_entrances_without_covering_routes(self):
        parts=self.plan["parts"]
        fronts=[p for p in parts if p["feature"]=="shop-fascia"]
        self.assertGreaterEqual(len(fronts),6)
        for p in fronts:
            self.assertEqual(p["tone"],"ShutterBrown" if p["building"]%2 else "ShutterGreen")
            self.assertFalse(p["collision"])
            self.assertTrue(any(o["building"]==p["building"] and o["side"]==p["side"] and
                0==o["rect"][2] and p["rect"][2]>=o["rect"][3]
                for o in self.plan["openings"]))
        for feature in ("shop-pilaster","shop-cornice","shop-corbel","shop-medallion"):
            self.assertEqual(len([p for p in parts if p["feature"]==feature]),
                len(fronts)*(2 if feature in ("shop-pilaster","shop-corbel") else 1))
        for feature in ("shop-panel","shop-inlay"):
            self.assertEqual(len([p for p in parts if p["feature"]==feature]),2*len(fronts))
        for p in fronts:
            a,b,c,d=p["rect"]
            for other in parts:
                if (other["building"],other["side"])!=(p["building"],p["side"]):continue
                if other["feature"] not in ("glass","grip-course"):continue
                x,y,z,w=other["rect"]
                self.assertFalse(min(b,y)-max(a,x)>1e-5 and min(d,w)-max(c,z)>1e-5,other["name"])

    def test_corner_stones_and_ground_floor_grilles(self):
        parts=self.plan["parts"]
        corners=[p for p in parts if p["feature"]=="corner-stone"]
        grilles=[p for p in parts if p["feature"]=="grille"]
        self.assertGreater(len(corners),100)
        self.assertGreater(len(grilles),20)
        self.assertTrue(all(p["rect"][3]<3.4 for p in grilles))
        self.assertGreater(len({round(p["rect"][1]-p["rect"][0],2) for p in corners}),1)

    def test_architectural_heads_vary_between_buildings(self):
        features={p["feature"] for p in self.plan["parts"]}
        self.assertIn("arch",features)
        self.assertIn("keystone",features)
        self.assertIn("lintel",features)

    def test_arches_use_curved_metric_meshes_on_every_orientation(self):
        parts=self.plan["parts"]
        arches=[p for p in parts if p["shape"]=="ArchStone"]
        glass=[p for p in parts if p["shape"]=="ArchGlass"]
        self.assertGreater(len(arches),10)
        self.assertEqual(len(arches),len(glass))
        self.assertEqual({p["side"] for p in arches},{"S","N","W","E"})
        for p in arches+glass:
            self.assertEqual(p["size"],[1,1,1])
            self.assertEqual(p["rotation"],[0,90 if p["side"] in ("W","E") else 0,0])

    def test_every_bridge_has_two_open_ends(self):
        elevated=[o for o in self.plan["openings"] if o["rect"][2]>0]
        self.assertEqual(len(elevated),2*len(LAYOUT["passages"]))

    def test_houses_have_upper_storey_windows(self):
        for i,b in enumerate(LAYOUT["buildings"]):
            if b["kind"]=="house":
                self.assertTrue(any(p["building"]==i and p["feature"]=="glass" and p["rect"][2]>3 for p in self.plan["parts"]))

    def test_parts_are_deterministic_bounded_and_noncolliding(self):
        self.assertEqual(self.plan,F["plan"](LAYOUT))
        parts=self.plan["parts"]
        self.assertEqual(len(parts),len({p["name"] for p in parts}))
        self.assertLess(len(parts),20000)
        for p in parts:
            self.assertFalse(p["collision"])
            self.assertTrue(all(v>0 for v in p["size"]))
            self.assertIn(p["shape"],("Cube","Sphere","ArchStone","ArchGlass","WindowFoliage","WindowFlowers"))
            self.assertTrue(all(abs(v)<150 for v in p["center"]))
        self.assertGreater(len({p["tone"] for p in parts if p["feature"]=="plaster"}),3)

    def test_optional_kit_does_not_duplicate_building_facades(self):
        kit=runpy.run_path(str(ROOT/"scripts/renaissance-map.py"))
        for p in kit["plan"](LAYOUT):
            self.assertFalse(p["name"].startswith("Maskyr_Renaissance_B"),p["name"])
            self.assertFalse(p["name"].startswith(("Maskyr_Renaissance_West_Front","Maskyr_Renaissance_East_Front")),p["name"])

if __name__=="__main__":
    unittest.main()
