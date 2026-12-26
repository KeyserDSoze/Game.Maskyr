"""Check the Piazza del Pavone dressing plan against the exported C# layout (#317).

MASKYR_PIAZZA_LAYOUT points at the export; without it the test makes one with the
harness. The editor script also runs against a stand-in `unreal` module, which cannot
prove the engine calls but executes every planner, material, batch and light path.
"""
import collections
import hashlib
import json
import math
import os
from pathlib import Path
import re
import runpy
import shutil
import subprocess
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]
DRESS=runpy.run_path(str(ROOT/"scripts/pavone-dressing.py"))
SHAPES={"Cube","Cylinder","Sphere","Cone"}


def export():
    path=os.environ.get("MASKYR_PIAZZA_LAYOUT")
    if path:return Path(path)
    path=Path(tempfile.mkdtemp())/"piazza.json"
    subprocess.run(["dotnet","run","--project",str(ROOT/"src/tools/MatchHarness"),"-c","Release","--",
                    "--vertical-layout-piazza",str(path)],check=True,capture_output=True)
    return path


def extent(part):
    """Half sizes of a part's axis-aligned bounds after its (pitch, yaw, roll) rotation."""
    p,y,r=map(math.radians,part["rotation"])
    cp,sp,cy,sy,cr,sr=math.cos(p),math.sin(p),math.cos(y),math.sin(y),math.cos(r),math.sin(r)
    axes=((cp*cy,cp*sy,sp),(sr*sp*cy-cr*sy,sr*sp*sy+cr*cy,-sr*cp),(-(cr*sp*cy+sr*sy),cy*sr-cr*sp*sy,cr*cp))
    return [sum(abs(axis[i])*part["size"][k]/2 for k,axis in enumerate(axes)) for i in range(3)]


def bounds(part):
    half=extent(part)
    return [(part["center"][i]-half[i],part["center"][i]+half[i]) for i in range(3)]


def overlaps(a,b):
    return all(a[i][0]<b[i][1] and b[i][0]<a[i][1] for i in range(3))


class PavoneDressingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.path=export()
        cls.data=json.loads(cls.path.read_bytes())
        cls.plan=DRESS["plan"](cls.data)
        cls.parts=cls.plan["parts"]

    def test_every_furniture_kind_is_modelled_inside_its_footprint(self):
        kinds={f["kind"] for f in self.data["piazza"]["furniture"]}-{"fountain"}
        self.assertFalse(kinds-set(DRESS["MODELS"]),"furniture without a model")
        for item in self.data["piazza"]["furniture"]:
            if item["kind"]=="fountain":continue
            canvas=DRESS["Canvas"]()
            one=dict(self.data,piazza=dict(self.data["piazza"],furniture=[item]))
            DRESS["furniture_pieces"](one,canvas)
            self.assertTrue(canvas.parts,item["kind"])
            for part in canvas.parts:
                box=bounds(part)
                over=max(item["x"]-item["size"][0]/2-box[0][0],box[0][1]-item["x"]-item["size"][0]/2,
                         item["z"]-item["size"][1]/2-box[1][0],box[1][1]-item["z"]-item["size"][1]/2)
                # Crowns and canopies may spread, but only above a person's waist.
                if over>.12:self.assertGreaterEqual(box[2][0]-item["height"],.95,(item["kind"],part))

    def test_parts_are_finite_collision_free_and_use_known_tones(self):
        self.assertGreater(len(self.parts),50000)
        self.assertLess(len(self.parts),160000)
        for part in self.parts:
            self.assertIn(part["shape"],SHAPES)
            self.assertIn(part["tone"],self.plan["tones"])
            self.assertIs(part["collision"],False)
            self.assertTrue(all(math.isfinite(v) for v in part["center"]+part["size"]+part["rotation"]),part)
            self.assertTrue(all(v>0 for v in part["size"]),part)
        self.assertLess(len({(p["shape"],p["tone"],p["shadow"],p["cull"]) for p in self.parts}),600)

    def test_every_collision_box_is_drawn_or_replaced_by_a_model(self):
        boxes=self.plan["boxes"]
        self.assertEqual(len(boxes),len(self.data["boxes"]))
        hidden=collections.Counter(self.data["piazza"]["roles"][i].partition(":")[0] for i,t in enumerate(boxes) if t is None)
        self.assertEqual(set(hidden),{"furniture","rail","column","canopy","peacock","boundary"})
        self.assertTrue(all(t is None or t in self.plan["tones"] for t in boxes))

    def test_houses_do_not_look_alike(self):
        walls={self.plan["boxes"][i] for i,r in enumerate(self.data["piazza"]["roles"]) if r.startswith("wall:")}
        self.assertEqual(len(walls),8)
        self.assertEqual(len({tuple(self.plan["tones"][w][1]) for w in walls}),8)

    def test_every_indoor_room_has_its_own_light(self):
        lights=[l["position"] for l in self.plan["lights"] if l["feature"]=="room"]
        for room in self.data["piazza"]["rooms"]:
            if room["use"] in DRESS["OPEN_ROOMS"]|{"Loggia","Balcony"}:continue
            (x0,y0),(x1,y1)=room["min"],room["max"]
            self.assertTrue(any(x0<=x<=x1 and y0<=y<=y1 and room["height"]<z<room["ceiling"] for x,y,z in lights),room)

    def test_no_start_and_no_street_is_left_in_the_dark(self):
        outdoor=[l for l in self.plan["lights"] if l["feature"] in ("torch","street","fountain","square")]
        def nearest(x,y):return min(math.dist((x,y),l["position"][:2]) for l in outdoor)
        piazza=self.data["piazza"]
        self.assertEqual(len(piazza["spawns"]),8)
        for x,y in piazza["spawns"]:self.assertLess(nearest(x,y),9.5,(x,y))
        houses=[(b["min"],b["max"]) for b in piazza["buildings"]]
        closed=[bounds_of for bounds_of,role in zip(self.data["boxes"],piazza["roles"]) if role in ("backdrop","boundary")]
        dark=[]
        for x in range(-78,79):
            for y in range(-62,63):
                # A street is the ground within a few steps of a house; the open square has the sky.
                gap=min(math.hypot(max(a[0]-x,0,x-c[0]),max(a[1]-y,0,y-c[1])) for a,c in houses)
                if not 0<gap<=5:continue
                if any(abs(x-b["center"][0])<b["size"][0]/2 and abs(y-b["center"][1])<b["size"][1]/2 for b in closed):continue
                if nearest(x,y)>11:dark.append((x,y))
        self.assertEqual(dark,[])

    def test_every_torch_reaches_past_the_street_it_stands_in(self):
        torches=[l for l in self.plan["lights"] if l["feature"]=="torch"]
        self.assertGreater(len(torches),60)
        self.assertTrue(all(l["radius"]>=1000 and l["color"][0]>l["color"][2] for l in torches))
        self.assertEqual(sum(p["tone"]=="Flame" and p["feature"]=="torch" for p in self.parts),len(torches))

    def test_doors_bridges_and_leaps_stay_clear(self):
        solid=[(bounds(p),p) for p in self.parts if max(p["size"])>=.25]
        buckets=collections.defaultdict(list)
        for box,part in solid:
            for i in range(int(box[0][0]//8),int(box[0][1]//8)+1):
                for j in range(int(box[1][0]//8),int(box[1][1]//8)+1):buckets[i,j].append((box,part))
        for opening in self.data["piazza"]["openings"]:
            x,y,base=opening["x"],opening["z"],opening["height"]
            along=opening["width"]/2-.12
            half=(along,.5) if opening["alongX"] else (.5,along)
            space=[(x-half[0],x+half[0]),(y-half[1],y+half[1]),
                   (base+opening["bottom"]+.3,base+min(opening["top"]-.15,opening["bottom"]+2.4))]
            found={p["feature"] for box,p in buckets[int(x//8),int(y//8)] if overlaps(box,space)}
            self.assertFalse(found,(opening,found))

    def test_every_flight_has_something_underfoot_up_to_the_floor_it_reaches(self):
        walkable=[bounds(p) for p in self.parts if p["feature"] in ("stair-tread","stair-landing")]
        walkable+=[[(c[i]-s[i]/2,c[i]+s[i]/2) for i in range(3)]
                   for c,s,role in ((b["center"],b["size"],r) for b,r in zip(self.data["boxes"],self.data["piazza"]["roles"]))
                   if role.startswith(("floor:","roof:"))]
        flights=self.data["piazza"]["flights"]
        self.assertGreater(len(flights),40)
        for flight in flights:
            (bx,by,low),(rx,ry,high),(lx,ly,_)=flight["bottom"],flight["rim"],flight["landing"]
            run=math.hypot(rx-bx,ry-by);whole=run+math.hypot(lx-rx,ly-ry)
            ux,uy=(rx-bx)/run,(ry-by)/run
            across=flight["halfWidth"]*.7
            for side in (-across,0.,across):
                s=.3
                while s<=whole:
                    x,y=bx+ux*s-uy*side,by+uy*s+ux*side
                    height=low+(high-low)*min(1.,s/run)
                    self.assertTrue(any(a[0]-.001<=x<=a[1]+.001 and b[0]-.001<=y<=b[1]+.001 and abs(c[1]-height)<=.125
                                        for a,b,c in walkable),
                                    f"flight {flight['link']}: nothing under ({x:.2f},{y:.2f}) at {height:.2f}")
                    s+=.1

    def test_no_stair_vault_shows_through_the_floor_it_stands_on(self):
        flights=self.data["piazza"]["flights"]
        vaults=[p for p in self.parts if p["feature"]=="stair-frame" and p["shape"]=="Cube"]
        self.assertEqual(len(vaults),len(flights))
        for flight,vault in zip(flights,vaults):
            length,_,thick=vault["size"];pitch=math.radians(vault["rotation"][0])
            lowest=vault["center"][2]-(abs(math.sin(pitch))*length+abs(math.cos(pitch))*thick)/2
            # The slab a flight stands on is 0.2 m thick.
            if flight["bottom"][2]>1:self.assertGreaterEqual(lowest,flight["bottom"][2]-.21,f"flight {flight['link']}")

    def hanging_room(self,edge,low,high,near,far):
        """The space in front of a face below a top edge, shrunk a little at its ends."""
        (ax,ay,z),(bx,by,_)=edge["a"],edge["b"]
        nx,ny=edge["outward"]
        out=sorted((near,far),key=lambda o:(nx or ny)*o)
        if nx:return [tuple(ax+nx*o for o in out),(min(ay,by)+.1,max(ay,by)-.1),(z+low,z+high)]
        return [(min(ax,bx)+.1,max(ax,bx)-.1),tuple(ay+ny*o for o in out),(z+low,z+high)]

    def test_every_hold_is_a_moulding_under_the_hands(self):
        mouldings=[bounds(p) for p in self.parts if p["feature"]=="hold"]
        holds=[e for e in self.data["hangEdges"] if e.get("hold")]
        self.assertGreater(len(holds),100)
        for edge in holds:
            (ax,ay,z),(bx,by,_)=edge["a"],edge["b"]
            nx,ny=edge["outward"]
            length=math.hypot(bx-ax,by-ay)
            for k in range(int(length/.3)+1):
                t=min(1.,k*.3/length)
                point=(ax+(bx-ax)*t+nx*.05,ay+(by-ay)*t+ny*.05,z-.05)
                self.assertTrue(any(all(m[i][0]-.001<=point[i]<=m[i][1]+.001 for i in range(3)) for m in mouldings),
                                f"no moulding at {point}")

    def test_nothing_hangs_out_where_a_climber_hangs(self):
        # A washing line two centimetres thick is no obstacle.
        in_the_way=[(p,bounds(p)) for p in self.parts
                    if p["feature"] in ("sign","lantern","flowers","laundry","eaves") and max(p["size"][:2])>.03]
        found=collections.Counter()
        for edge in self.data["hangEdges"]:
            room=self.hanging_room(edge,-1.6,-.08,.24,.6)
            for part,box in in_the_way:
                if overlaps(room,box):found[part["feature"]]+=1
        self.assertFalse(found)

    def test_peacocks_keep_their_ground_around_the_fountain(self):
        header=(ROOT/"src/unreal/Source/Maskyr/Public/MaskyrPiazzaBirds.h").read_text()
        block=header.split("PeacockOffsets{{",1)[1].split("}}",1)[0]
        offsets=[tuple(map(float,p)) for p in re.findall(r"\{(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)\}",block)]
        self.assertEqual(len(offsets),10)
        fx,fy=self.data["piazza"]["fountain"]
        low=[((b["center"][0],b["size"][0]),(b["center"][1],b["size"][1]),(b["center"][2],b["size"][2])) for b in self.data["boxes"]]
        low+=[tuple((p["center"][i],2*extent(p)[i]) for i in range(3)) for p in self.parts]
        for u,v in offsets:
            x,y=fx+u,fy+v
            for (cx,w),(cy,d),(cz,h) in low:
                if cz+h/2<=.1 or cz-h/2>1.3:continue
                self.assertGreaterEqual(math.hypot(max(abs(x-cx)-w/2,0),max(abs(y-cy)-d/2,0)),1.4,((u,v),(cx,cy,cz),(w,d,h)))

    def test_editor_script_dresses_the_generated_map(self):
        stand=runpy.run_path(str(ROOT/"scripts/test-dress-vertical-run.py"))
        unreal=stand["editor"](self.data)
        raw=self.path.read_bytes()
        with tempfile.TemporaryDirectory() as work:
            evidence=Path(work)/"geometry.json";result=Path(work)/"dressing.json"
            evidence.write_text(json.dumps({"layoutSha256":hashlib.sha256(raw).hexdigest(),
                "boxes":len(self.data["boxes"]),"links":len(self.data["links"])}))
            values={"MASKYR_VERTICAL_LAYOUT":str(self.path),"MASKYR_VERTICAL_REPORT":str(evidence),
                    "MASKYR_DRESS_REPORT":str(result)}
            saved={k:os.environ.get(k) for k in (*values,"MASKYR_DISTRICT_CC0_MANIFEST")}
            previous=sys.modules.get("unreal")
            try:
                os.environ.update(values);os.environ.pop("MASKYR_DISTRICT_CC0_MANIFEST",None)
                sys.modules["unreal"]=unreal
                # The stand-in batch holds whatever it is configured with.
                counts=[]
                class Batch(stand["Fake"]):pass
                unreal.MaskyrFacadeBatch=Batch
                spawn=unreal.get_editor_subsystem(None).spawn_actor_from_class
                def spawn_batch(cls,location,rotation=None):
                    actor=spawn(cls,location,rotation)
                    if cls is Batch:
                        def configure(mesh,material,transforms,shadow,actor=actor):
                            counts.append(len(transforms))
                            actor.component.get_instance_count=lambda n=len(transforms):n
                        actor.configure=configure
                    return actor
                unreal.get_editor_subsystem(None).spawn_actor_from_class=spawn_batch
                runpy.run_path(str(ROOT/"src/unreal/Editor/dress_piazza.py"))
                report=json.loads(result.read_text())
            finally:
                if previous is None:sys.modules.pop("unreal",None)
                else:sys.modules["unreal"]=previous
                for key,value in saved.items():
                    if value is None:os.environ.pop(key,None)
                    else:os.environ[key]=value
        self.assertEqual(report["parts"],len(self.parts))
        self.assertEqual(sum(counts),len(self.parts))
        self.assertEqual(report["lights"],len(self.plan["lights"]))
        self.assertEqual(report["canonicalBoxes"],len(self.data["boxes"]))
        self.assertTrue(report["collisionFree"])
        self.launcher_accepts(report)

    def launcher_accepts(self,report):
        """The checks unreal-dev.ps1 applies to the evidence, where PowerShell is available."""
        if not shutil.which("pwsh"):return
        lines=(ROOT/"scripts/unreal-dev.ps1").read_text(encoding="utf-8-sig").splitlines()
        def find(start,text):return next(i for i in range(start,len(lines)) if text in lines[i])
        start=find(find(0,"src/unreal/Editor/dress_piazza.py"),"$e=Get-Content $result -Raw")
        end=find(start,"Stale Pavone dressing evidence")+3
        for change,accepted in ({},True),({"parts":12},False),({"layoutSha256":"0"},False),({"sourceSha256":{}},False):
            with tempfile.TemporaryDirectory() as work:
                result=Path(work)/"dressing.json";result.write_text(json.dumps(dict(report,**change)))
                script=Path(work)/"gates.ps1"
                script.write_text("\n".join(["$ErrorActionPreference='Stop'",f"$root='{ROOT}'",
                    f"$exported='{self.path.resolve()}'",f"$result='{result}'",*lines[start:end]]))
                run=subprocess.run(["pwsh","-NoProfile","-File",str(script)],capture_output=True,text=True,timeout=300,
                                   env=dict(os.environ,HOME=os.environ.get("HOME") or work))
            self.assertEqual(run.returncode==0,accepted,(change,run.stdout+run.stderr))


if __name__=="__main__":unittest.main()
