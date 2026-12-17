"""Deterministic piazza dressing for layout v3: paving, fountain, arcades, lamps and market stalls.

Everything here is visual only; the authoritative boxes remain the collision contract.
"""
import math
import runpy
from pathlib import Path

TONES=runpy.run_path(str(Path(__file__).with_name("district-dressing.py")))["TONES"]
VERSION=1
HALF_X,HALF_Z=17.0,19.0

def _part(parts,name,center,size,tone,shape="Cube",rotation=(0,0,0),feature="piazza"):
    if tone not in TONES or shape not in ("Cube","Cylinder","Sphere","Cone") or min(size)<=0 or not all(map(math.isfinite,(*center,*size,*rotation))):
        raise ValueError("Invalid piazza part: "+name)
    parts.append({"name":"Maskyr_City_"+name,"center":[round(v,4) for v in center],"size":[round(v,4) for v in size],
        "tone":tone,"shape":shape,"rotation":list(rotation),"collision":False,"feature":feature})

def _fountain(parts):
    _part(parts,"FountainStep_0",[0,0,.06],[5.2,5.2,.12],"Limestone","Cylinder")
    _part(parts,"FountainBasin",[0,0,.45],[3.6,3.6,.9],"Sandstone","Cylinder")
    _part(parts,"FountainWater",[0,0,.88],[3.2,3.2,.04],"Water","Cylinder")
    _part(parts,"FountainPedestal",[0,0,1.25],[1.0,1.0,.8],"Limestone","Cylinder")
    _part(parts,"FountainColumn",[0,0,2.0],[.5,.5,1.5],"Sandstone","Cylinder")
    _part(parts,"FountainBowl",[0,0,2.85],[1.8,1.8,.3],"Limestone","Cone")
    _part(parts,"FountainFinial",[0,0,3.15],[.4,.4,.4],"RoofTile","Sphere")

def _floor(parts):
    _part(parts,"PiazzaSlab",[0,0,.012],[2*HALF_X-.2,2*HALF_Z-.2,.024],"Sandstone")
    for sign in (-1,1):
        _part(parts,f"PiazzaBorderX_{sign}",[sign*(HALF_X-.5),0,.03],[.8,2*HALF_Z-.2,.012],"Limestone")
        _part(parts,f"PiazzaBorderZ_{sign}",[0,sign*(HALF_Z-.5),.03],[2*HALF_X-.2,.8,.012],"Limestone")
        _part(parts,f"PiazzaInnerX_{sign}",[sign*(HALF_X-1.4),0,.034],[.18,2*HALF_Z-2.4,.012],"Mortar")
        _part(parts,f"PiazzaInnerZ_{sign}",[0,sign*(HALF_Z-1.4),.034],[2*HALF_X-2.4,.18,.012],"Mortar")
    for n,(diameter,tone) in enumerate(((14.0,"Limestone"),(11.4,"Sandstone"),(8.8,"Limestone"),(6.4,"Mortar"))):
        _part(parts,f"PiazzaRing_{n}",[0,0,.03+n*.004],[diameter,diameter,.012],tone,"Cylinder")
    # Short star rays make the central rings read from the gameplay camera.
    for n in range(8):
        angle=n*45
        _part(parts,f"PiazzaRay_{n}",[math.cos(math.radians(angle))*6.5,math.sin(math.radians(angle))*6.5,.046],[5.8,.2,.012],
            "Limestone",rotation=(0,angle,0))

def _arcade(parts,data):
    pillars=sorted((b["center"] for b in data["boxes"] if abs(b["size"][0]-.8)<.01 and abs(b["size"][1]-.8)<.01 and abs(b["size"][2]-4.5)<.01),
        key=lambda c:(c[1],c[0]))
    if len(pillars)!=16:raise ValueError("Expected sixteen arcade pillars")
    for n,(x,z,_) in enumerate(pillars):
        _part(parts,f"PillarBase_{n:02d}",[x,z,.15],[1.0,1.0,.3],"Limestone",feature="arcade")
        _part(parts,f"PillarShaft_{n:02d}",[x,z,2.3],[.62,.62,4.0],"Sandstone","Cylinder",feature="arcade")
        _part(parts,f"PillarCapital_{n:02d}",[x,z,4.35],[1.1,1.1,.3],"Limestone",feature="arcade")
    for row in (-17.5,17.5):
        xs=sorted(c[0] for c in pillars if abs(c[1]-row)<.01)
        for n,(a,b) in enumerate(zip(xs,xs[1:])):
            if b-a>6.5:continue
            _part(parts,f"Architrave_{int(row*10)}_{n}",[(a+b)/2,row,4.55],[b-a-.4,.8,.4],"Limestone",feature="arcade")

def _lamps(parts):
    for n,(x,y) in enumerate(((-15.4,-3.5),(-15.4,3.5),(15.4,-3.5),(15.4,3.5))):
        _part(parts,f"LampBase_{n}",[x,y,.1],[.5,.5,.2],"Iron","Cylinder",feature="lamp-post")
        _part(parts,f"LampPost_{n}",[x,y,1.9],[.12,.12,3.4],"Iron","Cylinder",feature="lamp-post")
        _part(parts,f"LampGlobe_{n}",[x,y,3.75],[.42,.42,.42],"PlasterCream","Sphere",feature="lamp-post")
        _part(parts,f"LampCap_{n}",[x,y,4.12],[.55,.55,.3],"RoofTile","Cone",feature="lamp-post")

def _stalls(parts,data):
    # Counters sit exactly on the climbable authoritative stall boxes; yaw follows the long side of the box.
    tones=("Terracotta","Ochre","Sage","Terracotta")
    found=sorted((p for p in data.get("props",[]) if p["kind"]=="stall"),key=lambda p:p["id"])
    if len(found)!=4:raise ValueError("Four market stalls required")
    for n,(prop,tone) in enumerate(zip(found,tones)):
        x,y,yaw=prop["x"],prop["z"],(90 if prop["size"][1]>prop["size"][0] else 0)
        c,s=math.cos(math.radians(yaw)),math.sin(math.radians(yaw))
        def at(dx,dy):return x+dx*c-dy*s,y+dx*s+dy*c
        px,py=at(0,0)
        _part(parts,f"StallTable_{n}",[px,py,.5],[2.6,1.6,1.0],"Timber",rotation=(0,yaw,0),feature="market-stall")
        for i,(dx,dy) in enumerate(((-1.25,-.6),(1.25,-.6),(-1.25,.6),(1.25,.6))):
            qx,qy=at(dx,dy)
            _part(parts,f"StallPost_{n}_{i}",[qx,qy,1.2],[.1,.1,2.4],"Timber","Cylinder",feature="market-stall")
        for i in range(5):
            qx,qy=at(-1.2+i*.6,0)
            _part(parts,f"StallAwning_{n}_{i}",[qx,qy,2.45],[.58,1.5,.06],tone if i%2==0 else "PlasterCream",rotation=(0,yaw,0),feature="market-stall")

def plan(data):
    if data.get("version")!=3 or data.get("map")!="hollow-district-v3":
        raise ValueError("Unexpected district layout")
    parts=[]
    _floor(parts);_fountain(parts);_arcade(parts,data);_lamps(parts);_stalls(parts,data)
    names=[p["name"] for p in parts]
    if len(names)!=len(set(names)):raise ValueError("Duplicate piazza part")
    if len(parts)>260:raise ValueError("Piazza dressing budget exceeded")
    return parts
