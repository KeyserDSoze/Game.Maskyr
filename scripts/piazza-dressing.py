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
    # Everything stays inside the 3.6 m authoritative basin footprint except the two flat steps the player walks over.
    _part(parts,"FountainStep_0",[0,0,.05],[5.6,5.6,.1],"Limestone","Cylinder")
    _part(parts,"FountainStep_1",[0,0,.1],[4.6,4.6,.2],"Sandstone","Cylinder")
    _part(parts,"FountainBasin",[0,0,.45],[3.6,3.6,.9],"Sandstone","Cylinder")
    _part(parts,"FountainCoping",[0,0,.95],[3.8,3.8,.1],"Limestone","Cylinder")
    _part(parts,"FountainWater",[0,0,.88],[3.3,3.3,.04],"Water","Cylinder")
    for n in range(8):
        a=math.radians(n*45+22.5)
        _part(parts,f"FountainSpout_{n}",[math.cos(a)*1.78,math.sin(a)*1.78,.7],[.16,.16,.16],"Iron","Sphere")
    _part(parts,"FountainPedestal",[0,0,1.2],[1.3,1.3,.6],"Limestone","Cylinder")
    _part(parts,"FountainLowerBowl",[0,0,1.62],[2.2,2.2,.24],"Limestone","Cylinder")
    _part(parts,"FountainLowerWater",[0,0,1.76],[1.9,1.9,.04],"Water","Cylinder")
    _part(parts,"FountainColumn",[0,0,2.2],[.55,.55,.9],"Sandstone","Cylinder")
    _part(parts,"FountainUpperBowl",[0,0,2.7],[1.4,1.4,.2],"Limestone","Cylinder")
    _part(parts,"FountainUpperWater",[0,0,2.81],[1.15,1.15,.04],"Water","Cylinder")
    # Robed figure holding an urn on a square plinth: simple solids, but a silhouette instead of a mushroom.
    _part(parts,"FountainPlinth",[0,0,2.95],[.5,.5,.3],"Limestone")
    _part(parts,"FountainStatueRobe",[0,0,3.65],[.5,.5,1.1],"Limestone","Cone")
    _part(parts,"FountainStatueTorso",[0,0,4.0],[.34,.28,.34],"Limestone")
    _part(parts,"FountainStatueHead",[0,0,4.3],[.24,.24,.24],"Limestone","Sphere")
    _part(parts,"FountainStatueUrn",[.2,0,3.95],[.22,.22,.28],"Terracotta","Cylinder")
    _part(parts,"FountainStatueArm",[.12,0,4.05],[.1,.1,.3],"Limestone","Cylinder")

def _planters(parts):
    for n,(x,z) in enumerate(((-13.5,16.5),(-4.5,16.5),(4.5,16.5),(13.5,16.5),(-13.5,-16.5),(-4.5,-16.5),(4.5,-16.5),(13.5,-16.5))):
        _part(parts,f"PlanterPot_{n}",[x,z,.3],[.8,.8,.6],"Terracotta","Cylinder",feature="planter")
        _part(parts,f"PlanterSoil_{n}",[x,z,.6],[.7,.7,.04],"Timber","Cylinder",feature="planter")
        _part(parts,f"PlanterFoliage_{n}",[x,z,.95],[.85,.85,.75],"Sage","Sphere",feature="planter")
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

def _wall_lanterns(parts,data):
    """Wall-mounted lanterns on the street faces of every block; flush with the wall, so they never obstruct a path."""
    side_of={"NegZ":("S",(0,-1)),"PosZ":("N",(0,1)),"NegX":("W",(-1,0)),"PosX":("E",(1,0))}
    count=0
    for index,b in enumerate(x for x in data["buildings"] if x["kind"]=="block"):
        side,(nx,nz)=side_of[b["street"]]
        (x0,z0),(x1,z1)=b["min"],b["max"]
        coord={"S":z0,"N":z1,"W":x0,"E":x1}[side]
        if abs(coord)>=49.5 and side in ("S","N") or abs(coord)>=59.5 and side in ("W","E"):continue
        lo,hi=(x0,x1) if side in ("S","N") else (z0,z1)
        steps=max(1,int((hi-lo)//7))
        for k in range(steps):
            along=lo+(k+.5)*(hi-lo)/steps
            wall=(along,coord) if side in ("S","N") else (coord,along)
            out=lambda d:(wall[0]+nx*d,wall[1]+nz*d)
            bracket=out(.2);globe=out(.42);cap=out(.42)
            _part(parts,f"WallBracket_{count}",[bracket[0],bracket[1],2.6],[.08,.08,.08] if nx==0 else [.08,.08,.08],"Iron","Cube",feature="wall-lantern")
            _part(parts,f"WallLantern_{count}",[globe[0],globe[1],2.55],[.26,.26,.34],"PlasterCream","Sphere",feature="wall-lantern")
            _part(parts,f"WallLanternCap_{count}",[cap[0],cap[1],2.8],[.34,.34,.14],"RoofTile","Cone",feature="wall-lantern")
            count+=1
    return count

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
    _floor(parts);_fountain(parts);_arcade(parts,data);_lamps(parts);_planters(parts);_wall_lanterns(parts,data);_stalls(parts,data)
    names=[p["name"] for p in parts]
    if len(names)!=len(set(names)):raise ValueError("Duplicate piazza part")
    if len(parts)>520:raise ValueError("Piazza dressing budget exceeded")
    return parts
