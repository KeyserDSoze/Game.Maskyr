"""Period flame fittings: oil lamps, candle crowns, hearth fire and devotional lamps.

Daylight does most of the work. Fixed flames stand where a Florentine house kept
them; the rest are placed one at a time where the light meter still finds a dark
spot. Wall fittings stay within a body's reach of the wall and hanging ones stay
above head height, so nobody walks through them.
"""
import math
import runpy
from pathlib import Path

HERE=Path(__file__).parent
S=runpy.run_path(str(HERE/"district-spaces.py"))
DAY=runpy.run_path(str(HERE/"district-daylight.py"))
METER=runpy.run_path(str(HERE/"district-light-meter.py"))
LIGHTING=runpy.run_path(str(HERE/"district-lighting.py"))
PIAZZA=runpy.run_path(str(HERE/"piazza-dressing.py"))
# Stop adding flames once this share of a room is readable, and never accept less than MINIMUM.
TARGET=.93
MINIMUM=.9
MAX_FLAMES=14
CROWN=2.35

def _face(box,axis,sign):
    return box["center"][axis]+sign*box["size"][axis]/2

def wall_runs(data,space):
    """Faces of walls and partitions that look into a space, as (axis, sign, plane, lo, hi)."""
    lo,hi=space["min"],space["max"];floor=space["floor"]
    for box in data["boxes"]:
        c,s=box["center"],box["size"]
        if c[2]-s[2]/2>floor+.12 or c[2]+s[2]/2<floor+2.45:continue
        for axis in (0,1):
            tangent=1-axis
            if s[axis]>.7 and not (s[axis]>1 and s[tangent]>1):continue
            for sign in (-1,1):
                plane=_face(box,axis,sign)
                # The face must look into the room, not out of it.
                if not lo[axis]-.05<=plane<=hi[axis]+.05:continue
                if not lo[axis]+.3<plane+sign*.5<hi[axis]-.3:continue
                a=max(lo[tangent],c[tangent]-s[tangent]/2)+.2
                b=min(hi[tangent],c[tangent]+s[tangent]/2)-.2
                if b-a>=.5:yield axis,sign,plane,a,b

def free(data,space,zones,axis,sign,plane,u,half,low,high,depth=.35):
    """Whether a shallow fitting fits on a wall without covering an opening or furniture."""
    tangent=1-axis
    for other_axis,other_sign,other_plane,a,b,z0,z1 in zones.get(space["key"],()):
        if (other_axis==axis and other_sign==sign and abs(other_plane-plane)<.15
                and u+half>a and u-half<b and high>z0 and low<z1):return False
    near,far=sorted((plane+sign*.02,plane+sign*depth))
    for box in data["boxes"]:
        c,s=box["center"],box["size"]
        if (min(c[axis]+s[axis]/2,far)-max(c[axis]-s[axis]/2,near)>.01
                and min(c[tangent]+s[tangent]/2,u+half)-max(c[tangent]-s[tangent]/2,u-half)>.01
                and min(c[2]+s[2]/2,high)-max(c[2]-s[2]/2,low)>.01):return False
    return True

class Fittings:
    def __init__(self):
        self.parts=[];self.lights=[]
    def part(self,space,fitting,feature,center,size,tone,shape="Cube",**more):
        self.parts.append(dict({"name":f"Flame_{len(self.parts)}","space":space,"fitting":fitting,
            "feature":feature,"center":center,"size":size,"tone":tone,"shape":shape,
            "rotation":[0,0,0],"collision":False},**more))
    def light(self,space,fitting,feature,position):
        self.lights.append({"space":space,"fitting":fitting,"feature":feature,"position":position})

def _on_wall(out,space,fitting,axis,sign,plane,u,feature):
    """A helper placing boxes by distance from the wall, along it and above the floor."""
    def put(part_feature,along,height,width,tall,offset,depth,tone,shape="Cube"):
        center=[0.,0.,height];size=[0.,0.,tall]
        center[axis]=plane+sign*(offset+depth/2);size[axis]=depth
        center[1-axis]=u+along;size[1-axis]=width
        out.part(space["key"],fitting,part_feature,center,size,tone,shape,axis=axis,sign=sign,plane=plane)
    def flame(offset,height):
        put("flame",0,height+.055,.04,.11,offset-.02,.04,"Flame","Cone")
        position=[0.,0.,height+.09]
        position[axis]=plane+sign*(offset+.04);position[1-axis]=u
        out.light(space["key"],fitting,feature,position)
    return put,flame

def lucerna(out,space,axis,sign,plane,u):
    """A brass oil lamp on an iron arm."""
    put,flame=_on_wall(out,space,f"lamp{len(out.lights)}",axis,sign,plane,u,"lamp")
    h=space["floor"]+1.9
    put("lamp-iron",0,h-.06,.13,.24,0,.02,"Iron")
    put("lamp-iron",0,h-.09,.025,.025,.02,.17,"Iron")
    put("lamp-brass",0,h-.05,.13,.05,.13,.13,"Ochre","Cylinder")
    put("lamp-brass",0,h-.01,.09,.07,.15,.09,"Ochre","Sphere")
    flame(.195,h+.02)

def devotion(out,space,axis,sign,plane,u):
    """A painted Madonna in a gilded frame with its lamp on a shelf below."""
    put,flame=_on_wall(out,space,f"devotion{len(out.lights)}",axis,sign,plane,u,"devotion")
    f=space["floor"]
    put("devotion-frame",0,f+2.0,.62,.8,0,.035,"Ochre")
    put("devotion-paint",0,f+2.0,.52,.7,.035,.008,"Azzurrite")
    put("devotion-figure",0,f+2.14,.25,.25,.043,.008,"Ochre","Sphere")
    put("devotion-figure",0,f+2.13,.14,.17,.051,.02,"PlasterCream","Sphere")
    put("devotion-figure",0,f+1.87,.34,.4,.043,.035,"Azzurrite","Cone")
    put("devotion-figure",0,f+1.9,.17,.26,.075,.012,"Terracotta","Cone")
    put("devotion-figure",.08,f+1.94,.09,.1,.085,.02,"PlasterCream","Sphere")
    put("devotion-frame",0,f+2.43,.72,.06,0,.06,"Ochre")
    put("devotion-shelf",0,f+1.5,.52,.05,0,.2,"Timber")
    put("lamp-brass",0,f+1.56,.09,.07,.09,.09,"Ochre","Cylinder")
    flame(.135,f+1.59)

def lumiera(out,space,x,z):
    """An iron candle crown hung on a chain."""
    name=f"crown{len(out.lights)}";key=space["key"]
    h=min(space["ceiling"]-.45,space["floor"]+CROWN+.5)
    top=space["ceiling"]
    out.part(key,name,"crown-chain",[x,z,(h+top)/2],[.025,.025,top-h],"Iron","Cylinder")
    out.part(key,name,"crown-iron",[x,z,h],[.74,.74,.035],"Iron","Cylinder")
    out.part(key,name,"crown-iron",[x,z,h+.01],[.7,.03,.03],"Iron")
    out.part(key,name,"crown-iron",[x,z,h+.01],[.03,.7,.03],"Iron")
    for i in range(6):
        angle=math.tau*i/6;cx=x+.34*math.cos(angle);cz=z+.34*math.sin(angle)
        out.part(key,name,"candle",[cx,cz,h+.11],[.035,.035,.18],"PlasterCream","Cylinder")
        out.part(key,name,"flame",[cx,cz,h+.245],[.035,.035,.09],"Flame","Cone")
    out.light(key,name,"lumiera",[x,z,h+.3])

def _fire(out,data,rooms):
    """Light the hearths and table candles the noble house already furnishes."""
    house=data["palazzo"]
    cx=(house["min"][0]+house["max"][0])/2
    for n,f in enumerate(house["furniture"]):
        (x,z,h),(sx,sz,sh)=f["center"],f["size"];base=h-sh/2
        space=next((s for s in rooms if s["kind"]=="noble" and s["floor"]-.1<=base<s["ceiling"]),None)
        if not space:continue
        if f["kind"] in ("hearth","fireplace"):
            axis=0 if sz>sx else 1
            wall=-1 if x>cx else 1
            position=[x,z,base+.32]
            position[axis]+=wall*(f["size"][axis]/2+.08)
            out.light(space["key"],f"hearth{n}","hearth",position)
        elif f["kind"] in ("banquet_table","desk"):
            out.light(space["key"],f"table{n}","candle",[x,z,base+sh+.62])

def _loft_furniture(out,data,rooms):
    """Light the raised cooking hearths, and report every loft piece as an obstacle."""
    parts=[];PIAZZA["_lofts"](parts,data)
    boxes=[]
    for p in parts:
        if "_F" not in p["name"]:continue
        turned=round(p["rotation"][1])%180==90
        x,z,h=p["center"];sx,sz,sh=p["size"]
        boxes.append({"center":[x,z,h],"size":[sz,sx,sh] if turned else [sx,sz,sh]})
        if p["name"].endswith("_Ember1"):
            loft=int(p["name"].split("_Loft")[1][:2])
            key=f"loft-{data['lofts'][loft]['surface']}"
            out.light(key,p["name"],"hearth",[x,z,h+.22])
    return boxes

def _wall_candidates(data,space,zones):
    for axis,sign,plane,lo,hi in wall_runs(data,space):
        count=max(1,int((hi-lo)/2.4))
        for i in range(count):
            u=lo+(hi-lo)*(i+.5)/count
            if free(data,space,zones,axis,sign,plane,u,.2,space["floor"]+1.75,space["floor"]+2.15,.3):
                yield axis,sign,plane,u

def _crown_candidates(data,space,drop):
    lo,hi=space["min"],space["max"]
    # Candle crowns belong to halls and great rooms, not to shops or small chambers.
    great=space["kind"] in ("hall","noble") or (hi[0]-lo[0])*(hi[1]-lo[1])>=200
    if not great or space["ceiling"]-space["floor"]<CROWN+drop:return
    counts=[max(1,int((hi[i]-lo[i])/3.5)) for i in (0,1)]
    for i in range(counts[0]):
        for j in range(counts[1]):
            x=lo[0]+(hi[0]-lo[0])*(i+.5)/counts[0]
            z=lo[1]+(hi[1]-lo[1])*(j+.5)/counts[1]
            if any(a-.5<x<b+.5 and c-.5<z<d+.5 for a,b,c,d in space["holes"]):continue
            if any(abs(x-b["center"][0])<b["size"][0]/2+.45 and abs(z-b["center"][1])<b["size"][1]/2+.45
                    and b["center"][2]-b["size"][2]/2<space["ceiling"]-.1
                    and b["center"][2]+b["size"][2]/2>space["floor"]+CROWN-.1 for b in data["boxes"]):continue
            yield x,z

FEATURE={"lamp":"lamp","crown":"lumiera"}

def _central_first(space,candidates):
    """Prefer the longest free wall nearest the middle of the room."""
    middle=[(space["min"][i]+space["max"][i])/2 for i in (0,1)]
    return sorted(candidates,key=lambda c:abs(c[3]-middle[1-c[0]]))

def plan(data):
    rooms=S["spaces"](data);zones=DAY["zones"](data);out=Fittings()
    daylight=DAY["lights"](data)
    _fire(out,data,rooms)
    # Wall fittings never go behind loft furniture.
    furnished=dict(data,boxes=data["boxes"]+_loft_furniture(out,data,rooms))
    for space in rooms:
        key=space["key"];walls=list(_wall_candidates(furnished,space,zones))
        if space["kind"]=="shop":
            # The bottega keeps a lamp at the back, far from the open front.
            door=next(o for o in DAY["openings"](data) if o["space"]==key and o["kind"]=="door")
            back=[c for c in walls if c[0]==door["axis"] and c[1]==-door["sign"]] or walls
            for chosen in _central_first(space,back)[:1]:lucerna(out,space,*chosen)
        if space["kind"] in S["DWELLING"]:
            for axis,sign,plane,u in _central_first(space,walls):
                if free(furnished,space,zones,axis,sign,plane,u,.4,space["floor"]+1.45,space["floor"]+2.48,.22):
                    devotion(out,space,axis,sign,plane,u)
                    zones.setdefault(key,[]).append((axis,sign,plane,u-.6,u+.6,
                        space["floor"]+1.3,space["floor"]+2.55))
                    walls=[c for c in walls if not (c[0]==axis and c[2]==plane and abs(c[3]-u)<1.2)]
                    break
        _fill(out,data,space,walls,[l for l in daylight if l["space"]==key])
    return {"parts":out.parts,"lights":out.lights}

def _fill(out,data,space,walls,daylight):
    boxes=METER["occluders"](data,space);points=METER["samples"](space,boxes)
    preset=LIGHTING["lantern"]
    present=daylight+[l for l in out.lights if l["space"]==space["key"]]
    def lux(light):
        setting=preset(light["feature"])
        return [METER["illuminance"](p,light,setting,boxes) for p in points]
    start=[METER["bounce"](space,present,preset)]*len(points)
    for light in present:
        start=[a+b for a,b in zip(start,lux(light))]
    lamps=[]
    for axis,sign,plane,u in walls:
        position=[0.,0.,space["floor"]+2.0]
        position[axis]=plane+sign*.24;position[1-axis]=u
        lamps.append(("lamp",(axis,sign,plane,u),lux({"feature":"lamp","position":position})))
    readable=METER["READABLE"]
    def choose(drop):
        """Greedy placement; returns the fittings and the share of readable spots they reach."""
        values=list(lamps)
        for x,z in _crown_candidates(data,space,drop):
            height=min(space["ceiling"]-.45,space["floor"]+CROWN+.5)+.3
            values.append(("crown",(x,z),lux({"feature":"lumiera","position":[x,z,height]})))
        total=list(start);chosen=[]
        while len(chosen)<MAX_FLAMES and points and sum(v>=readable for v in total)<TARGET*len(points):
            def gain(entry):
                added=entry[2]
                fixed=sum(a<readable<=a+b for a,b in zip(total,added))
                return fixed,sum(min(b,readable-a) for a,b in zip(total,added) if a<readable)
            best=max(values,key=gain,default=None)
            if best is None or gain(best)[1]<=.01:break
            values.remove(best);chosen.append(best)
            total=[a+b for a,b in zip(total,best[2])]
        lift=METER["bounce"](space,[{"feature":FEATURE[kind]} for kind,_,_ in chosen],preset)
        return chosen,sum(v+lift>=readable for v in total)/len(points) if points else 1.
    chosen,share=choose(.5)
    # A crown hung low is the last resort where wall lamps cannot reach the middle.
    if share<MINIMUM:
        lower,better=choose(.4)
        if better>share:chosen=lower
    for kind,place,_ in chosen:
        if kind=="lamp":lucerna(out,space,*place)
        else:lumiera(out,space,*place)
