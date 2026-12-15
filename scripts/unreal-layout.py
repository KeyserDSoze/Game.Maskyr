"""Convert canonical C# collision layout from metres to Unreal centimetres."""
import math
import json
from pathlib import Path
import sys

def require(ok):
    if not ok:raise ValueError("Invalid canonical layout")
def cm(value,lo,hi):
    require(type(value) in (float,int) and math.isfinite(value) and lo<=value<=hi)
    return round(value*100,4)
def plan(value):
    require(isinstance(value,dict) and set(value)=={"version","map","obstacles","spawns"} and
            type(value["version"]) is int and value["version"]==1 and value["map"]=="hollow-courtyard-v1")
    require(isinstance(value["obstacles"],list) and len(value["obstacles"])==11 and
            isinstance(value["spawns"],list) and len(value["spawns"])==4)
    boxes=[]
    for b in value["obstacles"]:
        require(isinstance(b,dict) and set(b)=={"x","z","width","depth","height"})
        x,z=cm(b["x"],-12,12),cm(b["z"],-10,10)
        w,d,h=cm(b["width"],.1,24.4),cm(b["depth"],.1,20.4),cm(b["height"],.1,10)
        box={"center":[x,z,h/2],"size":[w,d,h]}
        require(box not in boxes and abs(x)+w/2<=1220.01 and abs(z)+d/2<=1020.01)
        boxes.append(box)
    spawns=[]
    for p in value["spawns"]:
        require(isinstance(p,dict) and set(p)=={"x","z"})
        x,z=cm(p["x"],-11.6,11.6),cm(p["z"],-9.6,9.6)
        require(not any(abs(x-b["center"][0])<=b["size"][0]/2+40 and
                        abs(z-b["center"][1])<=b["size"][1]/2+40 for b in boxes))
        point=[x,z,110]
        require(point not in spawns);spawns.append(point)
    return {"map":value["map"],"boxes":boxes,"spawns":spawns,
            "floor":{"center":[0,0,-20],"size":[2440,2040,40]}}
if __name__=="__main__":
    print(json.dumps(plan(json.loads(Path(sys.argv[1]).read_text(encoding="utf-8-sig")))))
