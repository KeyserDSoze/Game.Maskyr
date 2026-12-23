"""Portable checks for the piazza palaces and distinct shop fronts."""
import json
import os
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
FIXTURE=ROOT/"scripts/fixtures/district-v3.json"
DATA=json.loads(Path(os.environ.get("MASKYR_EXPORTED_DISTRICT",FIXTURE)).read_text())

class PalaceTests(unittest.TestCase):
    def test_stair_paths_clear_the_authoritative_collision(self):
        def hits(a,b,box):
            lo,hi=0.,1.
            for axis,radius in ((0,.4),(1,.4),(2,0)):
                c,s=box["center"][axis],box["size"][axis]
                low=c-s/2-radius-(2 if axis==2 else 0)+.0001
                high=c+s/2+radius-.0001
                delta=b[axis]-a[axis]
                if abs(delta)<1e-10:
                    if not low<a[axis]<high:return False
                else:
                    x,y=sorted(((low-a[axis])/delta,(high-a[axis])/delta))
                    lo,hi=max(lo,x),min(hi,y)
                    if lo>hi:return False
            return True
        for number in (1,2):
            up=next(l for l in DATA["links"] if l["from"]==number*10+1 and l["to"]==number*10+2)
            door=next(l for l in DATA["links"] if l["from"]==1 and l["to"]==number*10+1)
            side_x=up["entry"][0]+(-1.9 if number==1 else 1.9)
            side=[side_x,door["exit"][1],0]
            rear=[side_x,up["entry"][1],0]
            approach=[door["exit"],side,rear,up["entry"]]
            for a,b in list(zip(up["path"],up["path"][1:]))+list(zip(approach,approach[1:])):
                for index,box in enumerate(DATA["boxes"]):
                    self.assertFalse(hits(a,b,box),f"Palace {number}, box {index}, segment {a} to {b}")

    def test_checked_in_fixture_matches_exported_palace_geometry(self):
        if "MASKYR_EXPORTED_DISTRICT" not in os.environ:return
        fixture=json.loads(FIXTURE.read_text())
        def compare(a,b):
            if isinstance(a,(float,int)) and isinstance(b,(float,int)):
                self.assertAlmostEqual(a,b,places=4)
            elif isinstance(a,list):
                self.assertEqual(len(a),len(b))
                for x,y in zip(a,b):compare(x,y)
            elif isinstance(a,dict):
                self.assertEqual(a.keys(),b.keys())
                for key in a:compare(a[key],b[key])
            else:self.assertEqual(a,b)
        # Interactive windows split exterior walls and append traversal links.
        # Existing links must remain unchanged; the managed baseline test checks
        # the complete original geometry against the fixture.
        compare(DATA["links"][:len(fixture["links"])],fixture["links"])
        self.assertGreaterEqual(len(DATA["boxes"]),len(fixture["boxes"]))

    def test_central_stairs_connect_street_and_upper_floor(self):
        for number in (1,2):
            ground,upper=number*10+1,number*10+2
            up=next(l for l in DATA["links"] if l["from"]==ground and l["to"]==upper)
            down=next(l for l in DATA["links"] if l["from"]==upper and l["to"]==ground)
            self.assertEqual(len(up["path"]),3)
            self.assertEqual(up["path"],list(reversed(down["path"])))
            a,b=up["path"][:2]
            self.assertAlmostEqual(a[0],b[0])
            self.assertGreater(b[1]-a[1],3.7)
            self.assertAlmostEqual(b[2]-a[2],3)
            # The slab must leave the entire inclined flight open.
            for box in DATA["boxes"]:
                c,s=box["center"],box["size"]
                if abs(c[2]+s[2]/2-3)>.02 or s[2]>.2:continue
                for t in (.15,.35,.55,.75,.9):
                    x=a[0]+(b[0]-a[0])*t
                    z=a[1]+(b[1]-a[1])*t
                    self.assertFalse(abs(c[0]-x)<s[0]/2-.01 and abs(c[1]-z)<s[1]/2-.01,
                        f"Slab covers palace {number} stair")

    def test_palace_dressing_follows_stairs_and_distinguishes_residences(self):
        plan=runpy.run_path(str(ROOT/"scripts/district-palaces.py"))["plan"](DATA)
        self.assertEqual(len(plan),len({p["name"] for p in plan}))
        self.assertTrue(all(not p["collision"] for p in plan))
        for number in (1,2):
            pieces=[p for p in plan if p["palace"]==number]
            self.assertEqual(sum(p["feature"]=="palace-tread" for p in pieces),18)
            self.assertTrue(any(p["feature"]=="palace-crest" for p in pieces))
            self.assertTrue(any(p["feature"]=="palace-handrail" for p in pieces))
        self.assertNotEqual({p["tone"] for p in plan if p["palace"]==1},
                            {p["tone"] for p in plan if p["palace"]==2})

    def test_palaces_have_distinct_noble_hall_wall_furnishings(self):
        plan=runpy.run_path(str(ROOT/"scripts/district-palaces.py"))["plan"](DATA)
        audience={p["feature"] for p in plan if p["palace"]==1}
        study={p["feature"] for p in plan if p["palace"]==2}
        self.assertIn("palace-portrait",audience)
        self.assertIn("palace-library",study)
        self.assertNotIn("palace-library",audience)
        self.assertNotIn("palace-portrait",study)
        for part in plan:
            if part["feature"] in ("palace-portrait","palace-library"):
                self.assertGreater(part["center"][2],3.2)
                self.assertFalse(part["collision"])

    def test_upper_inlays_leave_the_stairwell_open(self):
        plan=runpy.run_path(str(ROOT/"scripts/district-palaces.py"))["plan"](DATA)
        for number in (1,2):
            up=next(l for l in DATA["links"] if l["from"]==number*10+1 and l["to"]==number*10+2)
            cx=up["path"][1][0]
            for p in plan:
                if p["palace"]!=number or p["feature"]!="palace-inlay":continue
                x,z,h=p["center"];w,d,_=p["size"]
                if h<3 or p["rotation"][1]:continue
                self.assertFalse(x+w/2>cx-1.2+.001 and x-w/2<cx+1.2-.001 and
                    z+d/2>21.2+.001 and z-d/2<25.7-.001,p["name"])

    def test_trade_fronts_have_distinct_profiles_and_preserve_doorways(self):
        facade=runpy.run_path(str(ROOT/"scripts/district-facades.py"))["plan"](DATA)
        self.assertLessEqual(len({(p["tone"],p["shape"]) for p in facade["parts"]}),32)
        fronts=[p for p in facade["parts"] if p["feature"]=="trade-profile"]
        self.assertGreaterEqual(len({p["tone"] for p in fronts}),4)
        features={p["feature"] for p in facade["parts"]}
        self.assertTrue({"rustication","pilaster","sgraffito","terracotta-medallion",
                         "shop-display"}.issubset(features))
        for p in fronts:
            for opening in facade["openings"]:
                if (p["building"],p["side"])!=(opening["building"],opening["side"]):continue
                a,b,c,d=p["rect"];e,f,g,h=opening["rect"]
                self.assertFalse(min(b,f)-max(a,e)>1e-5 and min(d,h)-max(c,g)>1e-5)

if __name__=="__main__":unittest.main()

