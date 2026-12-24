"""Floors, ceilings and walls as in a Florentine Renaissance house (#275)."""
import json
import os
from pathlib import Path
import runpy
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=Path(os.environ.get("MASKYR_EXPORTED_DISTRICT") or ROOT/"scripts/fixtures/district-v3.json")
DATA=json.loads(LAYOUT.read_text(encoding="utf-8-sig"))

def load(name):return runpy.run_path(str(ROOT/"scripts"/name))

def overlap(a,b,margin=.001):
    return min(a[1],b[1])-max(a[0],b[0])>margin and min(a[3],b[3])-max(a[2],b[2])>margin

def rect(part):
    (x,z,_),(sx,sz,_)=part["center"],part["size"]
    return (x-sx/2,x+sx/2,z-sz/2,z+sz/2)

class FlorentineInteriorTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.S=load("district-spaces.py");cls.spaces=cls.S["spaces"](DATA)
        cls.ceilings=load("district-ceilings.py");cls.ceiling=cls.ceilings["plan"](DATA)

    def test_terracotta_floors_leave_stairwells_open(self):
        floors=load("district-floorboards.py")
        regions=floors["regions"](DATA);parts=floors["plan"](DATA)
        self.assertEqual({p["tone"] for p in parts},{"Cotto"})
        self.assertEqual({(p["level"],p["room"]) for p in parts},set(regions))
        self.assertEqual({k[0] for k in regions},{"room","loft","storey","palazzo","house"})
        for p in parts:
            hole=regions[(p["level"],p["room"])]["hole"]
            self.assertFalse(hole and floors["overlaps"](p["rect"],hole),p["name"])

    def test_every_room_has_joists_and_tiles_under_its_slabs(self):
        for space in self.spaces:
            mine=[p for p in self.ceiling if p["space"]==space["key"]]
            self.assertTrue({"joist","ceiling-tiles"}<={p["feature"] for p in mine},space["key"])
            along=self.ceilings["joist_axis"](DATA,space)
            # Slabs, not the thin lintels that also sit at ceiling height.
            slabs=[r for r,c,s in (((c[0]-s[0]/2,c[0]+s[0]/2,c[1]-s[1]/2,c[1]+s[1]/2),c,s) for c,s in
                ((b["center"],b["size"]) for b in DATA["boxes"])) if abs(c[2]-s[2]/2-space["ceiling"])<.03
                and all(min(r[2*i+1],space["max"][i])-max(r[2*i],space["min"][i])>1 for i in (0,1))]
            covered=lambda x,z:any(a-.01<=x<=b+.01 and c-.01<=z<=d+.01 for a,b,c,d in slabs)
            # Stair openings in the ceiling stay open: tiles only lie under real slabs.
            tiles=[rect(p) for p in mine if p["feature"]=="ceiling-tiles"]
            for a,b,c,d in tiles:
                for i in range(9):
                    for j in range(9):
                        self.assertTrue(covered(a+(b-a)*(i+.5)/9,c+(d-c)*(j+.5)/9),(space["key"],a,b,c,d))
            # And every slab over the room is tiled, also above the hole in its own floor.
            lo,hi=space["min"],space["max"]
            for i in range(40):
                for j in range(40):
                    x=lo[0]+(hi[0]-lo[0])*(i+.5)/40;z=lo[1]+(hi[1]-lo[1])*(j+.5)/40
                    if covered(x,z):
                        self.assertTrue(any(a-.06<=x<=b+.06 and c-.06<=z<=d+.06 for a,b,c,d in tiles),
                            (space["key"],x,z))
            for p in mine:
                self.assertFalse(p["collision"])
                self.assertLessEqual(p["center"][2]+p["size"][2]/2,space["ceiling"]+.001)
                if p["feature"]=="joist":
                    self.assertLess(p["size"][1-along],.1)

    def test_nothing_hides_the_terracotta_floors_or_the_tiled_ceilings(self):
        tops={"shop":.048,"loft":.038,"storey":.038,"palazzo":.014,"house":.014}
        names=("piazza-dressing.py","district-upper-interiors.py","district-ground-interiors.py",
            "district-storeys.py","district-shop-interiors.py","district-storey-furniture.py",
            "district-palazzo.py","district-residential-details.py")
        for name in names:
            for p in load(name)["plan"](DATA):
                if p["size"][2]>.1 or p["size"][0]*p["size"][1]<2 or "rug" in p["name"].lower():continue
                low,high=p["center"][2]-p["size"][2]/2,p["center"][2]+p["size"][2]/2
                for space in self.spaces:
                    lo,hi=space["min"],space["max"]
                    if not overlap(rect(p),(lo[0],hi[0],lo[1],hi[1]),1.):continue
                    top=tops[space["key"].split("-")[0]]
                    floor,ceiling=space["floor"],space["ceiling"]
                    self.assertFalse(-.01<high-floor<.1 and high>floor+top,(name,p["name"],space["key"]))
                    self.assertFalse(ceiling-.1<low<ceiling-.017,(name,p["name"],space["key"]))

    def test_living_rooms_are_painted_and_workshops_are_limewashed(self):
        hangings=load("district-room-ornaments.py")["plan"](DATA)
        painted={s["key"] for s in self.spaces if s["kind"] in ("hall","chamber","household")}
        self.assertEqual({p["room"] for p in hangings if p["feature"]=="cloth"},painted)
        self.assertTrue({"cloth","fold","hook","rod","fringe","frieze"}<={p["feature"] for p in hangings})
        zones=load("district-daylight.py")["zones"](DATA)
        for p in hangings:
            axis=p["axis"];u=p["center"][1-axis];half=p["size"][1-axis]/2
            h=p["center"][2];tall=p["size"][2]/2
            for other,sign,plane,a,b,low,high in zones.get(p["room"],()):
                if other!=axis or sign!=p["sign"] or abs(plane-p["plane"])>=.15:continue
                self.assertFalse(min(u+half,b)-max(u-half,a)>.04 and min(h+tall,high)>max(h-tall,low),p["name"])

    def test_every_dwelling_has_a_devotional_image_with_its_lamp(self):
        flames=load("district-flames.py")["plan"](DATA)
        lit={l["space"] for l in flames["lights"] if l["feature"]=="devotion"}
        dwellings={s["key"] for s in self.spaces if s["kind"] in self.S["DWELLING"]}
        self.assertEqual(lit,dwellings)
        self.assertEqual({p["space"] for p in flames["parts"] if p["feature"]=="devotion-paint"},dwellings)

    def test_herringbone_maps_repeat_and_are_valid(self):
        floor=load("interior-surfaces.py")
        n=floor["SIZE"]
        for x,y in ((0,0),(17,200),(130,64)):
            self.assertAlmostEqual(floor["height"](x,y),floor["height"](x+n,y+n))
        # Each brick covers exactly two square cells.
        bricks={}
        for x in range(0,n,8):
            for y in range(0,n,8):
                origin,_,_,w,_=floor["brick"](x,y)
                bricks[(origin,w)]=bricks.get((origin,w),0)+1
        self.assertEqual(len(set(bricks.values())),1)
        inspect=load("district-surfaces.py")["inspect_png"]
        with tempfile.TemporaryDirectory() as work:
            files=floor["prepare"](Path(work))
            self.assertEqual(set(files),{"CottoColor","CottoNormal","CottoRoughness"})
            for path in files.values():inspect(path.read_bytes())

if __name__=="__main__":unittest.main()
