"""Every room is lit by real windows and period flames, and measured (#274, #276)."""
import json
import math
import os
from pathlib import Path
import runpy
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=Path(os.environ.get("MASKYR_EXPORTED_DISTRICT") or ROOT/"scripts/fixtures/district-v3.json")
DATA=json.loads(LAYOUT.read_text(encoding="utf-8-sig"))

def load(name):return runpy.run_path(str(ROOT/"scripts"/name))

class PeriodLightingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.spaces=load("district-spaces.py")["spaces"](DATA)
        cls.daylight=load("district-daylight.py")
        cls.openings=cls.daylight["openings"](DATA)
        cls.windows=cls.daylight["plan"](DATA)
        cls.flames=load("district-flames.py")["plan"](DATA)
        cls.lighting=load("district-lighting.py")
        cls.piazza=load("piazza-dressing.py")
        cls.street=[{"feature":"tabernacle","position":p["center"]}
                    for p in cls.piazza["plan"](DATA) if p["feature"]=="street-light"]
        cls.lights=cls.lighting["scene_lights"](DATA,cls.street)
        cls.meter=load("district-light-meter.py")

    def test_upper_floor_facade_windows_are_windows_from_inside(self):
        facade=self.daylight["facades"]["plan"](DATA)["parts"]
        inner=[o for o in self.openings if o["kind"]=="impannata"]
        self.assertGreaterEqual(len(inner),120)
        upper={s["key"] for s in self.spaces if s["key"].startswith(("loft-","storey-"))}
        self.assertEqual({o["space"] for o in inner}&upper,upper)
        outside=[((p["rect"][0]+p["rect"][1])/2,p["rect"][2]) for p in facade if p["feature"]=="window"]
        for o in inner:
            self.assertTrue(any(abs(u-o["u"])<1e-6 and abs(h-o["bottom"])<1e-6 for u,h in outside),o)
        features={p["feature"] for p in self.windows}
        self.assertTrue({"impannata","impannata-frame","window-surround","shutter","window-seat"}<=features)
        self.assertEqual(sum(p["feature"]=="impannata" for p in self.windows),len(inner))

    def test_every_room_is_readable_without_blown_spots(self):
        self.assertGreaterEqual(len(self.spaces),46)
        for space in self.spaces:
            mine=[l for l in self.lights if l.get("space")==space["key"]]
            reading=self.meter["measure"](DATA,space,mine,self.lighting["lantern"])
            self.assertGreaterEqual(reading["readable"],.9,(space["key"],reading))
            self.assertTrue(2.<=reading["median"]<=45.,(space["key"],reading))
            self.assertLessEqual(reading["brightest"],160.,(space["key"],reading))

    def test_every_light_has_a_visible_source(self):
        flames=[p for p in self.flames["parts"] if p["tone"]=="Flame"]
        embers=[p for p in self.piazza["plan"](DATA) if p["tone"]=="Flame"]
        palazzo=[p for p in load("district-palazzo.py")["plan"](DATA) if p["tone"]=="Flame"]
        sources=flames+embers+palazzo
        for light in self.lights:
            position=light["position"]
            if "width" in self.lighting["lantern"](light["feature"]):
                self.assertTrue(any(o["space"]==light["space"]
                    and abs(o["u"]-position[1-o["axis"]])<1e-6
                    and 0<(position[o["axis"]]-o["plane"])*o["sign"]<=.5 for o in self.openings),light)
            else:
                self.assertLess(min(math.dist(position,p["center"]) for p in sources),.6,light)

    def test_fittings_never_stand_where_a_body_walks(self):
        floors={s["key"]:s["floor"] for s in self.spaces}
        for p in self.windows+self.flames["parts"]:
            self.assertFalse(p["collision"])
            if "plane" in p:
                reach=(p["center"][p["axis"]]-p["plane"])*p["sign"]+p["size"][p["axis"]]/2
                self.assertLessEqual(reach,.37,p["name"])
            else:
                self.assertGreaterEqual(p["center"][2]-p["size"][2]/2,floors[p["space"]]+2.3,p["name"])

    def test_no_glass_globes_or_lamp_posts_remain(self):
        parts=self.piazza["plan"](DATA)+load("district-palazzo.py")["plan"](DATA)+self.flames["parts"]
        self.assertFalse([p["name"] for p in parts if p["tone"]=="LanternGlass"])
        self.assertFalse([p["name"] for p in parts if p["feature"] in ("lamp-post","lamp")])
        self.assertFalse((ROOT/"scripts/renaissance-lanterns.py").exists())

    def test_street_shrines_keep_clear_of_openings_and_routes(self):
        facades=self.daylight["facades"];sites=self.piazza["tabernacle_sites"](DATA)
        self.assertGreaterEqual(len(sites),4)
        self.assertEqual(len(self.street),len(sites))
        routes=facades["route_segments"](DATA)
        for site in sites:
            (x,z),(nx,nz)=site["wall"],site["normal"]
            self.assertTrue(facades["clear_of_routes"]([x+nx*.4,z+nz*.4,site["base"]+.7],routes,1.1),site)

    def test_shrine_paintings_stand_proud_of_the_facade(self):
        facade=self.daylight["facades"]["plan"](DATA)["parts"]
        parts=self.piazza["plan"](DATA)
        for n,site in enumerate(self.piazza["tabernacle_sites"](DATA)):
            (x,z),(nx,nz)=site["wall"],site["normal"];axis=0 if nx else 1;sign=nx or nz
            reach=lambda p:(p["center"][axis]-(x,z)[axis])*sign+p["size"][axis]/2
            paint=next(p for p in parts if p["name"]==f"Maskyr_City_Tabernacle{n}_Paint")
            for p in facade:
                if all(abs(p["center"][i]-paint["center"][i])<(p["size"][i]+paint["size"][i])/2
                       for i in (1-axis,2)) and abs(p["center"][axis]-(x,z)[axis])<.4:
                    self.assertLess(reach(p),reach(paint),(n,p["name"],p["feature"]))

    def test_the_number_of_lights_stays_bounded(self):
        self.assertLessEqual(len(self.lights),380)
        self.assertGreater(self.lighting["DRAW_DISTANCE"],0)

    def test_flames_are_warmer_than_daylight_and_ordered_by_size(self):
        preset=self.lighting["lantern"]
        flames=("hearth","lumiera","lamp","candle","tabernacle","devotion")
        powers=[preset(f)["intensity"] for f in flames]
        self.assertEqual(powers,sorted(powers,reverse=True))
        day=preset("window-light")["color"]
        for f in flames:
            r,g,b=preset(f)["color"]
            self.assertTrue(r>g>b and b/r<day[2]/day[0],f)

    def test_loft_wardrobes_never_stand_across_a_window(self):
        parts=[];self.piazza["_lofts"](parts,DATA)
        zones=self.daylight["zones"](DATA)
        for p in parts:
            if not p["name"].endswith("_Body"):continue
            loft=int(p["name"].split("_Loft")[1][:2])
            turned=round(p["rotation"][1])%180==90
            x,y,_=p["center"];sx,sy,_=p["size"]
            if turned:sx,sy=sy,sx
            rect=((x-sx/2,x+sx/2),(y-sy/2,y+sy/2))
            for axis,sign,plane,a,b,_,_ in zones[f"loft-{DATA['lofts'][loft]['surface']}"]:
                near,far=sorted((plane,plane+sign*.7))
                self.assertFalse(min(rect[axis][1],far)>max(rect[axis][0],near)
                    and min(rect[1-axis][1],b)>max(rect[1-axis][0],a),p["name"])

if __name__=="__main__":unittest.main()
