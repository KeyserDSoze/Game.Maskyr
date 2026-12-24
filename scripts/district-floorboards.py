"""Terracotta floors for the district's inhabited rooms, laid over the canonical slabs."""

from pathlib import Path
import runpy
stairs=runpy.run_path(str(Path(__file__).with_name("district-stair-paths.py")))
spaces=runpy.run_path(str(Path(__file__).with_name("district-spaces.py")))["spaces"]

VERSION=5
THICKNESS=.006
# The herringbone pattern comes from the material, which follows world position.
TONE="Cotto"

def overlaps(a,b):
    return min(a[1],b[1])-max(a[0],b[0])>1e-8 and min(a[3],b[3])-max(a[2],b[2])>1e-8

def subtract(rect,hole):
    if not hole or not overlaps(rect,hole):return [rect]
    a,b,c,d=rect;x,y,z,w=hole
    x=max(a,x);y=min(b,y);z=max(c,z);w=min(d,w)
    return [r for r in ((a,x,c,d),(y,b,c,d),(x,y,c,z),(x,y,w,d))
            if r[1]-r[0]>.08 and r[3]-r[2]>.08]

def regions(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    result={}
    for i,r in enumerate(data["rooms"]):
        x,z=r["door"];nx,nz=r["normal"];tx,tz=-nz,nx;w=r["width"]/2-.08
        points=[(x+tx*u-nx*v,z+tz*u-nz*v) for u in (-w,w) for v in (.64,8.4)]
        rect=(min(p[0] for p in points),max(p[0] for p in points),min(p[1] for p in points),max(p[1] for p in points))
        result[("room",i)]={"rect":rect,"hole":None,"top":.048}
    for i,l in enumerate(data["lofts"]):
        x0,z0=l["min"];x1,z1=l["max"];well=stairs["loft_well"](l)
        result[("loft",i)]={"rect":(x0,x1,z0,z1),"hole":well,"top":l["floor"]+.038}
    for floor in data.get("storeys",[]):
        x0,z0=floor["min"];x1,z1=floor["max"]
        well=stairs["storey_well"](data,floor)
        result[("storey",floor["surface"])]={"rect":(x0,x1,z0,z1),"hole":well,"top":floor["floor"]+.038}
    house=data["palazzo"]
    (x0,z0),(x1,z1)=house["min"],house["max"]
    for level,(height,hole) in enumerate(((0,None),(house["upper"],tuple(house["lowerStairwell"])))):
        result[("palazzo",level)]={"rect":(x0+.2,x1-.2,z0+.2,z1-.2),"hole":hole,"top":height+.014}
    for space in spaces(data):
        if not space["key"].startswith("house-"):continue
        (x0,z0),(x1,z1)=space["min"],space["max"]
        hole=tuple(space["holes"][0]) if space["holes"] else None
        result[("house",int(space["key"][-1]))]={"rect":(x0,x1,z0,z1),"hole":hole,"top":space["floor"]+.014}
    return result

def plan(data):
    parts=[]
    for (level,index),region in regions(data).items():
        for piece,(u,v,y,w) in enumerate(subtract(region["rect"],region["hole"])):
            parts.append({"name":f"Cotto_{level}_{index}_{piece}",
                "level":level,"room":index,"rect":(u,v,y,w),"tone":TONE,"collision":False,
                "center":[(u+v)/2,(y+w)/2,region["top"]-THICKNESS/2],
                "size":[v-u,w-y,THICKNESS],"rotation":[0,0,0]})
    return parts
