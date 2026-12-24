"""Portable checks for the noble house presentation."""
import json
import os
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
FIXTURE=ROOT/"scripts/fixtures/district-v3.json"
DATA=json.loads(Path(os.environ.get("MASKYR_EXPORTED_DISTRICT",FIXTURE)).read_text())
PLAN=runpy.run_path(str(ROOT/"scripts/district-palazzo.py"))["plan"]
BOUNDS=runpy.run_path(str(ROOT/"scripts/district-dressing.py"))["transformed_bounds"]
HOUSE=DATA["palazzo"]
INDEX=next(i for i,b in enumerate(DATA["buildings"]) if b["kind"]=="palazzo")
WINDOWS=[w for w in DATA["windows"] if w["block"]==INDEX]

def overlaps(part,lo,hi):
    low,high=BOUNDS(part)
    return all(low[i]<hi[i]-1e-4 and high[i]>lo[i]+1e-4 for i in range(3))

class PalazzoTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.parts=PLAN(DATA)

    def feature(self,name):
        return [p for p in self.parts if p["feature"]==name]

    def test_parts_are_unique_visual_and_around_the_house(self):
        self.assertEqual(self.parts,PLAN(DATA))
        self.assertEqual(len({p["name"] for p in self.parts}),len(self.parts))
        self.assertLess(len(self.parts),4000)
        (x0,z0),(x1,z1)=HOUSE["min"],HOUSE["max"]
        for p in self.parts:
            self.assertFalse(p["collision"])
            low,high=BOUNDS(p)
            self.assertTrue(low[0]>x0-1.5 and high[0]<x1+1.5 and low[1]>z0-1.5 and high[1]<z1+1.5
                and low[2]>-.25 and high[2]<HOUSE["roof"]+4,p["name"])

    def test_the_house_reads_as_a_noble_residence(self):
        for feature in ("rustication","portal","crest","pediment","shutter","grille","eaves",
                "pitched-roof","roof-tile","balcony","parapet","hanging","rug","door-case"):
            self.assertTrue(self.feature(feature),feature)
        for stair in ("grand","narrow"):
            self.assertEqual(len(self.feature(stair+"-tread")),18)
            self.assertTrue(self.feature(stair+"-baluster") and self.feature(stair+"-handrail"))
        self.assertGreaterEqual(len([p for p in self.parts if p["tone"]=="Flame"]),8)

    def test_iron_lanterns_hang_at_both_front_corners_above_head_height(self):
        (x0,z0),(x1,_)=HOUSE["min"],HOUSE["max"]
        lanterns=[p for p in self.feature("wall-lantern") if "cornerLantern" in p["name"]]
        for corner in (x0,x1):
            near=[p for p in lanterns if abs(p["center"][0]-corner)<.45 and p["center"][1]<z0]
            self.assertGreaterEqual(len(near),8,corner)
            self.assertGreater(min(BOUNDS(p)[0][2] for p in near),2.3)

    def test_every_window_stays_open(self):
        for w in WINDOWS:
            nx,nz=w["normal"];axis=0 if nz else 1
            lo=[0,0,w["floor"]+.82];hi=[0,0,w["floor"]+2.88]
            lo[axis]=(w["x"] if nz else w["z"])-.72;hi[axis]=lo[axis]+1.44
            plane=w["z"] if nz else w["x"];sign=nz if nz else nx
            lo[1-axis],hi[1-axis]=sorted((plane+sign*.25,plane-sign*.4))
            for p in self.parts:
                self.assertFalse(overlaps(p,lo,hi),f"window {w['id']}: {p['name']}")

    def test_the_ground_floor_has_daylit_windows(self):
        self.assertGreaterEqual(len(HOUSE["panes"]),6)
        solid={"inner-wall","rustication","plaster"}
        for n,pane in enumerate(HOUSE["panes"]):
            nx,nz=pane["normal"];along=0 if nz else 1
            lo=[0,0,pane["sill"]+.02];hi=[0,0,pane["sill"]+pane["height"]-.02]
            lo[along]=pane["x" if nz else "z"]-pane["width"]/2+.02;hi[along]=lo[along]+pane["width"]-.04
            plane=pane["z" if nz else "x"];sign=nz if nz else nx
            lo[1-along],hi[1-along]=sorted((plane+sign*.4,plane-sign*.5))
            inside=[p for p in self.parts if overlaps(p,lo,hi)]
            self.assertFalse([p["name"] for p in inside if p["feature"] in solid],f"pane {n}")
            self.assertTrue([p for p in inside if p["tone"]=="WindowDaylight"],f"pane {n}")
            self.assertTrue([p for p in inside if p["feature"]=="grille"],f"pane {n}")

    def test_no_ornament_stands_in_a_route(self):
        # The feet and floor finishes are meant to be touched.
        walked={"floor","terrace","rug","grand-tread","grand-riser","grand-runner","grand-stringer",
            "narrow-tread","narrow-riser","narrow-stringer"}
        parts=[p for p in self.parts if p["feature"] not in walked]
        surfaces={11,12,13}|{w["balcony"] for w in WINDOWS}
        links=[l for l in DATA["links"] if l["from"] in surfaces or l["to"] in surfaces]
        self.assertGreater(len(links),20)
        for link in links:
            # Drops follow the same line as their climb, head first over the rim.
            if link["kind"]=="drop":continue
            for a,b in zip(link["path"],link["path"][1:]):
                for step in range(25):
                    x,z,h=(a[i]+(b[i]-a[i])*step/24 for i in range(3))
                    lo=[x-.22,z-.22,h+.25];hi=[x+.22,z+.22,h+1.6]
                    for p in parts:
                        self.assertFalse(overlaps(p,lo,hi),
                            f"link {link['id']} at {x:.2f},{z:.2f},{h:.2f}: {p['name']}")

    def test_every_hanging_has_a_wall_behind_it(self):
        def solid(point):
            return any(all(abs(point[i]-b["center"][i])<=b["size"][i]/2 for i in range(3)) for b in DATA["boxes"])
        frames=[p for p in self.feature("hanging") if p["name"].rsplit("_",1)[0].endswith("_frame")]
        self.assertGreaterEqual(len(frames),8)
        for p in frames:
            low,high=BOUNDS(p);a=0 if p["size"][0]<p["size"][1] else 1;t=1-a
            samples=[]
            for u in (.02,.5,.98):
                for v in (.02,.5,.98):
                    point=[0,0,low[2]+(high[2]-low[2])*v];point[t]=low[t]+(high[t]-low[t])*u
                    samples.append(point)
            self.assertTrue(any(all(solid([face if i==a else s[i] for i in range(3)]) for s in samples)
                for face in (low[a]-.1,high[a]+.1)),p["name"])

    def test_furniture_stays_inside_its_collision(self):
        for n,f in enumerate(HOUSE["furniture"]):
            pieces=[p for p in self.parts if p["name"].startswith(f"Palazzo_furniture{n}_{f['kind']}_")]
            self.assertTrue(pieces,f["kind"])
            for p in pieces:
                low,high=BOUNDS(p)
                for i in range(2):
                    self.assertGreaterEqual(low[i],f["center"][i]-f["size"][i]/2-.03,p["name"])
                    self.assertLessEqual(high[i],f["center"][i]+f["size"][i]/2+.03,p["name"])

if __name__=="__main__":unittest.main()
