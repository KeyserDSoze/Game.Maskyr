"""Portable geometry checks for the terracotta interior floors."""
import json
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/"scripts/fixtures/district-v3.json").read_text())
F=runpy.run_path(str(ROOT/"scripts/district-floorboards.py"))

class FloorboardTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.parts=F["plan"](LAYOUT)

    def test_floors_are_deterministic_terracotta_slabs(self):
        self.assertEqual(self.parts,F["plan"](LAYOUT))
        self.assertEqual(len(self.parts),len({p["name"] for p in self.parts}))
        self.assertLess(len(self.parts),400)
        self.assertEqual({p["tone"] for p in self.parts},{"Cotto"})
        self.assertTrue(all(not p["collision"] and min(p["size"])>0 for p in self.parts))
        self.assertEqual({p["room"] for p in self.parts if p["level"]=="room"},set(range(len(LAYOUT["rooms"]))))
        self.assertEqual({p["room"] for p in self.parts if p["level"]=="loft"},set(range(len(LAYOUT["lofts"]))))

    def test_boards_stay_inside_floor_and_out_of_stair_wells(self):
        regions=F["regions"](LAYOUT)
        for p in self.parts:
            rect=p["rect"];region=regions[(p["level"],p["room"])]
            a,b,c,d=rect;x,y,z,w=region["rect"]
            self.assertTrue(x<=a<b<=y and z<=c<d<=w)
            hole=region["hole"]
            self.assertFalse(hole and F["overlaps"](rect,hole))
            self.assertAlmostEqual(p["center"][2]+p["size"][2]/2,region["top"])
            if p["level"]=="room":self.assertLess(region["top"],.06)

    def test_upper_floors_leave_their_stairwells_open(self):
        regions=F["regions"](LAYOUT)
        for floor in LAYOUT["storeys"]:
            key=("storey",floor["surface"])
            self.assertIn(key,regions)
            boards=[p for p in self.parts if (p["level"],p["room"])==key]
            self.assertTrue(boards)
            self.assertTrue(all(not F["overlaps"](p["rect"],regions[key]["hole"]) for p in boards))

    def test_floorboards_and_loft_decks_leave_the_full_stair_width_open(self):
        loft_parts=[]
        piazza=runpy.run_path(str(ROOT/"scripts/piazza-dressing.py"))
        piazza["_lofts"](loft_parts,LAYOUT)
        regions=F["regions"](LAYOUT)
        for level,items in (("loft",LAYOUT["lofts"]),("storey",LAYOUT["storeys"])):
            for index,floor in enumerate(items):
                if level=="loft":
                    a,b=floor["stairFrom"],floor["stairTo"]
                else:
                    link=next(l for l in LAYOUT["links"] if l["to"]==floor["surface"] and l["kind"]=="climb")
                    a,b=link["path"][1:3]
                dx,dz=b[0]-a[0],b[1]-a[1]
                length=(dx*dx+dz*dz)**.5
                tx,tz=-dz/length,dx/length
                key=(level,index if level=="loft" else floor["surface"])
                for fraction in (.2,.5,.8):
                    for side in (-1.1,0,1.1):
                        x=a[0]+dx*fraction+tx*side
                        z=a[1]+dz*fraction+tz*side
                        probe=(x-.025,x+.025,z-.025,z+.025)
                        self.assertTrue(F["overlaps"](probe,regions[key]["hole"]),key)
                        if level=="loft":
                            for p in loft_parts:
                                if not p["name"].startswith(f"Maskyr_City_Loft{index:02d}_Floor"):continue
                                c,s=p["center"],p["size"]
                                rect=(c[0]-s[0]/2,c[0]+s[0]/2,c[1]-s[1]/2,c[1]+s[1]/2)
                                self.assertFalse(F["overlaps"](probe,rect),p["name"])

    def test_loft_ceiling_does_not_cover_the_next_stairwell(self):
        parts=runpy.run_path(str(ROOT/"scripts/district-ceilings.py"))["plan"](LAYOUT)
        regions=F["regions"](LAYOUT)
        for i,loft in enumerate(LAYOUT["lofts"]):
            above=next((s for s in LAYOUT["storeys"] if s["block"]==loft["block"]
                        and abs(s["floor"]-loft["floor"]-3.6)<.01),None)
            if not above:continue
            hole=regions[("storey",above["surface"])]["hole"]
            ceiling=[p for p in parts if p["space"]==f"loft-{loft['surface']}"]
            self.assertTrue(ceiling)
            for p in ceiling:
                c,s=p["center"],p["size"]
                rect=(c[0]-s[0]/2,c[0]+s[0]/2,c[1]-s[1]/2,c[1]+s[1]/2)
                inset=(hole[0]+.001,hole[1]-.001,hole[2]+.001,hole[3]-.001)
                self.assertFalse(F["overlaps"](rect,inset),p["name"])

    def test_slabs_of_one_floor_never_overlap(self):
        for i,a in enumerate(self.parts):
            for b in self.parts[i+1:]:
                if (a["level"],a["room"])==(b["level"],b["room"]):
                    self.assertFalse(F["overlaps"](a["rect"],b["rect"]),a["name"])

    def test_native_dressing_checks_source_evidence(self):
        editor=(ROOT/"src/unreal/Editor/dress_vertical.py").read_text()
        launcher=(ROOT/"scripts/unreal-dev.ps1").read_text()
        self.assertIn('"floorboardSourceSha256"',editor)
        self.assertIn('"floorboardInstances"',editor)
        self.assertIn("floorboardSourceSha256",launcher)

if __name__=="__main__":unittest.main()

