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

# --- Explorable layer: rooms, ledges, handholds, bridges, cornices ---------------------------------------------------

PERIMETER=(-59.8,59.8,-49.8,49.8)

def _tangent(n):
    """Tangent used by the authoritative layout: u runs along (-nz,nx) of the outward normal."""
    return (-n[1],n[0])

def _aabb(door,n,u0,u1,v0,v1):
    t=_tangent(n)
    pts=[(door[0]+t[0]*u-n[0]*v,door[1]+t[1]*u-n[1]*v) for u in (u0,u1) for v in (v0,v1)]
    xs=[p[0] for p in pts];ys=[p[1] for p in pts]
    return min(xs),max(xs),min(ys),max(ys)

def _slab(parts,name,door,n,u0,u1,v0,v1,z0,z1,tone,shape="Cube",feature="room"):
    """Box described in a face frame (u along the face, v inward from the face plane)."""
    x0,x1,y0,y1=_aabb(door,n,u0,u1,v0,v1)
    _part(parts,name,[(x0+x1)/2,(y0+y1)/2,(z0+z1)/2],[x1-x0,y1-y0,z1-z0],tone,shape,feature=feature)

def _room(parts,r,k):
    door=(r["door"][0],r["door"][1]);n=tuple(r["normal"]);w=r["width"];h2=w/2;H=r["height"];p=f"Room{k:02d}"
    S=lambda name,*a,**kw:_slab(parts,f"{p}_{name}",door,n,*a,**kw)
    # Finished interior: plank floor, plastered walls with a timber wainscot, beamed ceiling, rug, counter and shelves.
    S("Floor",-h2,h2,.5,8.5,0,.04,"Timber")
    S("WallL",-h2-.1,-h2,.4,8.6,0,H,"PlasterCream");S("WallR",h2,h2+.1,.4,8.6,0,H,"PlasterCream")
    S("WallB",-h2,h2,8.5,8.6,0,H,"PlasterCream")
    S("WallFL",-h2,-1.2,.5,.56,0,H,"PlasterCream");S("WallFR",1.2,h2,.5,.56,0,H,"PlasterCream")
    S("PanelL",-h2,-h2+.04,.5,8.5,0,1.0,"Timber");S("PanelR",h2-.04,h2,.5,8.5,0,1.0,"Timber");S("PanelB",-h2,h2,8.46,8.5,0,1.0,"Timber")
    for i,v in enumerate((2.0,4.2,6.4)):S(f"Beam{i}",-h2,h2,v-.14,v+.14,H-.28,H-.02,"Timber")
    S("Rug",-1.3,1.3,2.6,5.4,.04,.06,"Terracotta")
    S("Counter",-w*.3,w*.3,6.8,7.6,0,1.15,"Timber");S("CounterTop",-w*.3-.1,w*.3+.1,6.7,7.7,1.15,1.2,"Sandstone")
    for side,(a,b) in (("L",(-h2,-h2+.5)),("R",(h2-.5,h2))):
        S(f"Shelf{side}Post0",a,b,1.5,1.58,0,2.2,"Timber");S(f"Shelf{side}Post1",a,b,5.92,6.0,0,2.2,"Timber")
        for i,z in enumerate((.12,.72,1.32,1.92)):
            S(f"Shelf{side}Board{i}",a,b,1.5,6.0,z,z+.05,"Timber")
            for j,(v,tone) in enumerate(((2.0,"Terracotta"),(3.2,"Sage"),(4.4,"Ochre"),(5.4,"Terracotta"))):
                S(f"Shelf{side}Item{i}_{j}",a+.12,b-.12,v,v+.4,z+.05,z+.3,tone)
    # A hanging lantern with a real light.
    mid=_aabb(door,n,0,0,4.2,4.2)
    _part(parts,f"{p}_LanternChain",[mid[0],mid[2],H-.35],[.03,.03,.7],"Iron","Cylinder",feature="room")
    _part(parts,f"{p}_Lantern",[mid[0],mid[2],H-.8],[.36,.36,.36],"PlasterCream","Sphere",feature="interior-light")
    kind=r["kind"]
    if kind==0:    # tavern: long table, benches, barrels
        S("Table",-1.8,1.8,3.5,4.4,.78,.86,"Timber")
        for i,(u,v) in enumerate(((-1.6,3.6),(1.6,3.6),(-1.6,4.3),(1.6,4.3))):S(f"TableLeg{i}",u-.05,u+.05,v-.05,v+.05,0,.78,"Timber")
        S("BenchA",-1.7,1.7,2.9,3.3,.42,.48,"Timber");S("BenchB",-1.7,1.7,4.6,5.0,.42,.48,"Timber")
        for i,(u,v) in enumerate(((-h2+1.0,8.0),(-h2+1.0,7.0),(h2-1.0,8.0))):
            S(f"Barrel{i}",u-.4,u+.4,v-.4,v+.4,0,.95,"Timber","Cylinder");S(f"BarrelBand{i}",u-.42,u+.42,v-.42,v+.42,.55,.6,"Iron","Cylinder")
    elif kind==1:  # grocer: crates, sacks, baskets
        for i,(u,v,z) in enumerate(((-h2+1.1,1.1,0),(-h2+1.1,1.1,.8),(h2-1.1,1.1,0),(h2-2.1,1.1,0))):
            S(f"Crate{i}",u-.4,u+.4,v-.4,v+.4,z,z+.8,"Timber")
        for i,(u,v) in enumerate(((-h2+1.0,8.0),(-h2+1.9,8.1),(h2-1.0,8.0),(h2-1.9,7.9))):
            S(f"Sack{i}",u-.35,u+.35,v-.3,v+.3,0,.7,"PlasterCream","Sphere")
    elif kind==2:  # workshop: anvil, forge, workbench
        S("AnvilBase",-1.9,-1.1,3.8,4.2,0,.5,"Timber","Cylinder");S("Anvil",-2.1,-.9,3.7,4.3,.5,.75,"Iron")
        S("Forge",h2-1.7,h2-.1,7.7,8.5,0,.9,"Limestone");S("ForgeHood",h2-1.5,h2-.3,7.9,8.5,.9,2.4,"Limestone")
        S("ForgeGlow",h2-1.3,h2-.5,7.75,7.85,.4,.7,"Terracotta")
        S("Bench",-h2+.6,-h2+2.4,7.4,8.3,0,.9,"Timber")
    else:          # warehouse: crate stacks and barrels
        for i,(u,v,z) in enumerate(((-h2+1.1,1.1,0),(-h2+1.1,2.0,0),(-h2+1.1,1.5,.8),(h2-1.1,1.1,0),(h2-2.0,1.1,0),(h2-1.5,1.2,.8))):
            S(f"Crate{i}",u-.4,u+.4,v-.4,v+.4,z,z+.8,"Timber")
        for i,(u,v) in enumerate(((-h2+1.0,8.0),(h2-1.0,8.0),(h2-1.0,7.0))):
            S(f"Barrel{i}",u-.4,u+.4,v-.4,v+.4,0,.95,"Timber","Cylinder")
    # Outside: an awning and a signboard over the doorway.
    tone=("Terracotta","Sage","Ochre","Terracotta")[kind]
    _slab(parts,f"{p}_Awning",door,n,-1.5,1.5,-1.1,0,2.55,2.62,tone,feature="room-front")
    _slab(parts,f"{p}_AwningEdge",door,n,-1.5,1.5,-1.12,-1.02,2.38,2.62,tone,feature="room-front")
    _slab(parts,f"{p}_Sign",door,n,-.9,.9,-.1,0,2.75,3.3,"Timber",feature="room-front")
    _slab(parts,f"{p}_SignEmblem",door,n,-.45,.45,-.14,-.1,2.9,3.15,("Ochre","Sage","Iron","Terracotta")[kind],feature="room-front")

def _rooms(parts,data):
    for k,r in enumerate(data.get("rooms",[])):_room(parts,r,k)

def _ledges(parts,data):
    for k,l in enumerate(data.get("ledges",[])):
        n=l["normal"];tangent_is_x=abs(n[1])>.5
        size=[3.0,1.6] if tangent_is_x else [1.6,3.0]
        h=l["height"]
        _part(parts,f"LedgeFloor_{k:03d}",[l["x"],l["z"],h-.11],[size[0],size[1],.22],"Timber",feature="ledge")
        for s,sign in enumerate((-1,1)):
            t=_tangent(n)
            bx=l["x"]+t[0]*sign*1.2;bz=l["z"]+t[1]*sign*1.2
            _part(parts,f"LedgeBracket_{k:03d}_{s}",[bx,bz,h-.55],[.14 if tangent_is_x else 1.2,1.2 if tangent_is_x else .14,.6],"Timber",feature="ledge")

def _handholds(parts,data):
    for k,hold in enumerate(data.get("handholds",[])):
        n=hold["normal"];tangent_is_x=abs(n[1])>.5
        _part(parts,f"Handhold_{k:03d}",[hold["x"],hold["z"],hold["height"]],[.42,.24,.2] if tangent_is_x else [.24,.42,.2],"Limestone",feature="handhold")

def _bridges(parts,data):
    for k,b in enumerate(data.get("bridges",[])):
        (x0,z0),(x1,z1)=b["min"],b["max"];h=b["height"];cx=(x0+x1)/2;cz=(z0+z1)/2;sx=x1-x0;sz=z1-z0
        _part(parts,f"BridgeDeck_{k}",[cx,cz,h-.15],[sx,sz,.3],"Timber",feature="bridge")
        _part(parts,f"BridgeBeamA_{k}",[cx,cz,h-.42],[sx if b["alongX"] else .18,.18 if b["alongX"] else sz,.24],"Timber",feature="bridge")
        length=sx if b["alongX"] else sz;posts=max(2,int(length//1.6)+1)
        for side,sign in enumerate((-1,1)):
            off=(sz/2-.1)*sign if b["alongX"] else (sx/2-.1)*sign
            rail=[cx,cz+off,h+.9] if b["alongX"] else [cx+off,cz,h+.9]
            _part(parts,f"BridgeRail_{k}_{side}",rail,[sx if b["alongX"] else .1,.1 if b["alongX"] else sz,.1],"Timber",feature="bridge")
            for i in range(posts):
                t=-length/2+.2+i*(length-.4)/(posts-1)
                pos=[cx+t,cz+off,h+.5] if b["alongX"] else [cx+off,cz+t,h+.5]
                _part(parts,f"BridgePost_{k}_{side}_{i}",pos,[.12,.12,1.0],"Timber","Cylinder",feature="bridge")

def _cornices(parts,data):
    """A stone cornice under every parapet and a plinth along the street faces; faces on the map border are skipped."""
    for index,b in enumerate(x for x in data["buildings"] if x["kind"]=="block"):
        (x0,z0),(x1,z1)=b["min"],b["max"];h=b["height"]
        for side,(nx,nz),lo,hi,coord in (("S",(0,-1),x0,x1,z0),("N",(0,1),x0,x1,z1),("W",(-1,0),z0,z1,x0),("E",(1,0),z0,z1,x1)):
            edge=(PERIMETER[2],PERIMETER[3]) if side in "SN" else (PERIMETER[0],PERIMETER[1])
            if min(abs(coord-edge[0]),abs(coord-edge[1]))<.05:continue
            length=hi-lo;mid=(lo+hi)/2
            if side in "SN":cx,cz,sx,sz=mid,coord+nz*.15,length,.5
            else:cx,cz,sx,sz=coord+nx*.15,mid,.5,length
            _part(parts,f"Cornice_{index:02d}_{side}",[cx,cz,h-.3],[sx,sz,.34],"Limestone",feature="cornice")
            if side in "SN":cz2,sz2=coord+nz*.06,.2
            else:cx,sx=coord+nx*.06,.2
            if side in "SN":_part(parts,f"Plinth_{index:02d}_{side}",[mid,cz2,.25],[length,sz2,.5],"Sandstone",feature="plinth")
            else:_part(parts,f"Plinth_{index:02d}_{side}",[cx,mid,.25],[sx,length,.5],"Sandstone",feature="plinth")

def _house_interiors(parts,data):
    for k,b in enumerate(x for x in data["buildings"] if x["kind"]=="house"):
        cx=(b["min"][0]+b["max"][0])/2;dz=(b["min"][1]+b["max"][1])/2;p=f"House{k}"
        def box(name,x,z,sx,sz,z0,z1,tone,shape="Cube",feature="house-interior"):
            _part(parts,f"{p}_{name}",[cx+x,dz+z,(z0+z1)/2],[sx,sz,z1-z0],tone,shape,feature=feature)
        # Ground floor
        box("Rug",2.4,-2.4,2.2,1.6,.02,.04,"Terracotta");box("Table",-2.4,2.4,1.6,.9,.78,.86,"Timber")
        for i,(x,z) in enumerate(((-3.0,1.9),(-1.8,1.9),(-3.0,2.9),(-1.8,2.9))):box(f"Stool{i}",x,z,.4,.4,0,.45,"Timber","Cylinder")
        for i,(x,z) in enumerate(((2.8,2.9),(3.0,2.0),(-3.0,-2.8))):box(f"Barrel{i}",x,z,.8,.8,0,.95,"Timber","Cylinder")
        box("Hearth",3.2,-2.9,1.2,.7,0,1.1,"Limestone")
        box("LanternChain",0,-2.6,.03,.03,2.4,3.0,"Iron","Cylinder");box("Lantern",0,-2.6,.34,.34,2.1,2.44,"PlasterCream","Sphere","interior-light")
        # Upper floor
        box("Bed",-2.5,2.6,1.1,2.0,3.04,3.5,"Timber");box("BedSheet",-2.5,2.6,1.0,1.9,3.5,3.58,"Sage");box("Chest",2.7,2.8,1.2,.7,3.04,3.55,"Timber")
        box("UpperRug",2.2,-2.4,2.2,1.6,3.02,3.04,"Ochre");box("UpperLantern",0,2.4,.3,.3,5.1,5.4,"PlasterCream","Sphere","interior-light")

def plan(data):
    if data.get("version")!=3 or data.get("map")!="hollow-district-v3":
        raise ValueError("Unexpected district layout")
    parts=[]
    _floor(parts);_fountain(parts);_arcade(parts,data);_lamps(parts);_planters(parts);_wall_lanterns(parts,data);_stalls(parts,data);_rooms(parts,data);_ledges(parts,data);_handholds(parts,data);_bridges(parts,data);_cornices(parts,data);_house_interiors(parts,data)
    names=[p["name"] for p in parts]
    if len(names)!=len(set(names)):raise ValueError("Duplicate piazza part")
    if len(parts)>2600:raise ValueError("Piazza dressing budget exceeded")
    return parts
