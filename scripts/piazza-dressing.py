"""Deterministic piazza dressing for layout v3: paving, fountain, arcades, lamps and market stalls.

Everything here is visual only; the authoritative boxes remain the collision contract.
"""
import math
import runpy
from pathlib import Path
stairs=runpy.run_path(str(Path(__file__).with_name("district-stair-paths.py")))

TONES=runpy.run_path(str(Path(__file__).with_name("district-dressing.py")))["TONES"]
facades=runpy.run_path(str(Path(__file__).with_name("district-facades.py")))
daylight_zones=runpy.run_path(str(Path(__file__).with_name("district-daylight.py")))["zones"]
VERSION=4
HALF_X,HALF_Z=17.0,19.0

def _part(parts,name,center,size,tone,shape="Cube",rotation=(0,0,0),feature="piazza"):
    if tone not in TONES or shape not in ("Cube","Cylinder","Sphere","Cone","FountainStone","FountainTrim","CanvasPrimary","CanvasSecondary","WindowFoliage","WindowFlowers") or min(size)<=0 or not all(map(math.isfinite,(*center,*size,*rotation))):
        raise ValueError("Invalid piazza part: "+name)
    parts.append({"name":"Maskyr_City_"+name,"center":[round(v,4) for v in center],"size":[round(v,4) for v in size],
        "tone":tone,"shape":shape,"rotation":list(rotation),"collision":False,"feature":feature})

def _fountain(parts):
    # The original metric meshes share an origin with the two water surfaces.
    # Their steps and reliefs are visual only and preserve the canonical footprint.
    _part(parts,"FountainStone",[0,0,0],[1,1,1],"Limestone","FountainStone",feature="fountain-stone")
    _part(parts,"FountainTrim",[0,0,0],[1,1,1],"Sandstone","FountainTrim",feature="fountain-trim")
    _part(parts,"FountainWater",[0,0,.80],[2.98,2.98,.04],"Water","Cylinder",feature="fountain-water")
    _part(parts,"FountainUpperWater",[0,0,2.38],[1.42,1.42,.035],"Water","Cylinder",feature="fountain-water")

PLANTER_SITES=((-13.5,16.5),(-4.5,16.5),(4.5,16.5),(13.5,16.5),
               (-13.5,-16.5),(-4.5,-16.5),(4.5,-16.5),(13.5,-16.5))

def _planters(parts):
    # Stone troughs beside the arcade use the same original leaf meshes as the windows.
    for n,(x,z) in enumerate(PLANTER_SITES):
        _part(parts,f"PlanterBase_{n}",[x,z,.12],[1.84,.76,.24],"Sandstone",feature="planter")
        for side in (-1,1):
            _part(parts,f"PlanterLong_{n}_{side}",[x,z+side*.33,.40],[1.84,.10,.38],"Limestone",feature="planter")
            _part(parts,f"PlanterEnd_{n}_{side}",[x+side*.87,z,.40],[.10,.56,.38],"Limestone",feature="planter")
        _part(parts,f"PlanterSoil_{n}",[x,z,.55],[1.64,.55,.06],"Timber",feature="plaza-soil")
        _part(parts,f"PlanterLeaves_{n}",[x,z,.59],[1,1,1],"Sage","WindowFoliage",feature="plaza-leaves")
        _part(parts,f"PlanterFlowers_{n}",[x,z,.59],[1,1,1],"PlasterRose","WindowFlowers",feature="plaza-flowers")

def planter_reliefs():
    # Batched separately from the main piazza meshes.
    parts=[]
    for n,(x,z) in enumerate(PLANTER_SITES):
        for side in (-1,1):
            _part(parts,f"PlanterPanel_{n}_{side}",[x,z+side*.391,.40],[1.50,.022,.20],
                  "Sandstone",feature="planter-relief")
            for edge in (-1,1):
                _part(parts,f"PlanterMoulding_{n}_{side}_{edge}",[x,z+side*.401,.40+edge*.095],
                      [1.54,.028,.025],"Limestone",feature="planter-relief")
            for j in (-1,0,1):
                _part(parts,f"PlanterDiamond_{n}_{side}_{j}",[x+j*.46,z+side*.414,.40],
                      [.10,.026,.10],"Limestone",rotation=(45,0,0),feature="planter-relief")
    return parts

def _drainage(parts):
    # Narrow iron gratings sit almost flush with the paving along the square.
    # Their short slots leave the central fountain and street entrances open.
    sites=[(x,z,False) for z in (-18.25,18.25) for x in (-12,-6,0,6,12)]
    sites += [(x,z,True) for x in (-16.25,16.25) for z in (-11,-5,5,11)]
    for n,(x,z,turn) in enumerate(sites):
        def piece(tag,du,dv,su,sv,h,depth,tone):
            center=[x+dv,z+du,h] if turn else [x+du,z+dv,h]
            size=[sv,su,depth] if turn else [su,sv,depth]
            _part(parts,f"Drain{n}_{tag}",center,size,tone,feature="piazza-drain")
        piece("Bed",0,0,1.30,.42,.045,.02,"Mortar")
        for side in (-1,1):
            piece(f"Edge{side}",0,side*.19,1.30,.045,.055,.02,"Iron")
        for bar in range(7):
            piece(f"Bar{bar}",-.60+bar*.20,0,.045,.36,.055,.02,"Iron")

def _cut_stone(parts):
    # Staggered cut stones lie above the slab and below the existing inlays.
    # The radial inlays and perimeter bands remain above this layer.
    width,depth=1.6,.82
    for row in range(44):
        z=-17.63+row*depth
        for col in range(21):
            x=-16.0+col*width+(width/2 if row%2 else 0)
            lo=max(-15.7,x-width/2);hi=min(15.7,x+width/2)
            if hi-lo<.25:continue
            cx=(lo+hi)/2;w=hi-lo-.024;d=depth-.024
            # Skip only stones fully concealed by the fountain base. The
            # radial inlays sit above this layer, so their circle stays smooth.
            if math.hypot(abs(cx)+w/2,abs(z)+d/2)<2.6:continue
            shade=(row*37+col*17+row*col*3)%17
            tone="PiazzaPale" if shade==0 else "PiazzaShade" if shade in (3,9) else "PiazzaWarm"
            _part(parts,f"CutStone_{row:02d}_{col:02d}",[cx,z,.0285],[w,d,.009],tone,feature="piazza-cut-stone")

def _floor(parts):
    _part(parts,"PiazzaSlab",[0,0,.012],[2*HALF_X-.2,2*HALF_Z-.2,.024],"Sandstone")
    _cut_stone(parts)
    for sign in (-1,1):
        _part(parts,f"PiazzaBorderX_{sign}",[sign*(HALF_X-.5),0,.03],[.8,2*HALF_Z-.2,.012],"Limestone")
        _part(parts,f"PiazzaBorderZ_{sign}",[0,sign*(HALF_Z-.5),.03],[2*HALF_X-.2,.8,.012],"Limestone")
        _part(parts,f"PiazzaInnerX_{sign}",[sign*(HALF_X-1.4),0,.034],[.18,2*HALF_Z-2.4,.012],"Mortar")
        _part(parts,f"PiazzaInnerZ_{sign}",[0,sign*(HALF_Z-1.4),.034],[2*HALF_X-2.4,.18,.012],"Mortar")
    # Cut stone inlays sit on the paving, with joints between each segment.
    for ring,(radius,count,width) in enumerate(((3.45,24,.24),(6.8,48,.30))):
        length=2*(radius-width/2)*math.tan(math.pi/count)-.035
        for n in range(count):
            angle=360*n/count;a=math.radians(angle)
            tone="Limestone" if (n+ring)%4 else "Sandstone"
            _part(parts,f"PiazzaInlay_{ring}_{n:02d}",[radius*math.cos(a),radius*math.sin(a),.034],
                [length,width,.016],tone,rotation=(0,angle+90,0),feature="piazza-inlay")
    for n in range(8):
        angle=45*n;a=math.radians(angle)
        for k,(radius,width) in enumerate(((4.18,.27),(4.83,.20),(5.48,.13))):
            _part(parts,f"PiazzaCompass_{n}_{k}",[radius*math.cos(a),radius*math.sin(a),.034],
                [.55,width,.016],"Limestone",rotation=(0,angle,0),feature="piazza-inlay")


def _arcade(parts,data):
    pillars=sorted((b["center"] for b in data["boxes"] if abs(b["size"][0]-.8)<.01 and abs(b["size"][1]-.8)<.01 and abs(b["size"][2]-4.5)<.01),
        key=lambda c:(c[1],c[0]))
    if len(pillars)!=14:raise ValueError("Expected fourteen arcade pillars")
    for n,(x,z,_) in enumerate(pillars):
        _part(parts,f"PillarBase_{n:02d}",[x,z,.15],[1.0,1.0,.3],"Limestone",feature="arcade")
        _part(parts,f"PillarShaft_{n:02d}",[x,z,2.3],[.62,.62,4.0],"Sandstone","Cylinder",feature="arcade")
        _part(parts,f"PillarCapital_{n:02d}",[x,z,4.35],[1.1,1.1,.3],"Limestone",feature="arcade")
    for row in (-17.5,17.5):
        xs=sorted(c[0] for c in pillars if abs(c[1]-row)<.01)
        for n,(a,b) in enumerate(zip(xs,xs[1:])):
            if b-a>6.5:continue
            _part(parts,f"Architrave_{int(row*10)}_{n}",[(a+b)/2,row,4.55],[b-a-.4,.8,.4],"Limestone",feature="arcade")

STREET_SIDE={"NegZ":("S",(0,-1)),"PosZ":("N",(0,1)),"NegX":("W",(-1,0)),"PosX":("E",(1,0))}
TABERNACLES=8
# Masonry courses a tabernacle may be fixed over.
PLAIN={"plaster","course","corner-stone","plinth","pilaster","rustication","sgraffito"}
# Shrines sit at head height, or above the shop front where the ground floor is full.
TABERNACLE_BASES=(2.3,4.0,4.4)

def tabernacle_sites(data):
    """Free wall around head height, nearest the piazza first: no window, sign, grip or route."""
    plan=facades["plan"](data);routes=facades["route_segments"](data);sites=[]
    for index,b in enumerate(data["buildings"]):
        if b["kind"]!="block":continue
        side,(nx,nz)=STREET_SIDE[b["street"]]
        (x0,z0),(x1,z1)=b["min"],b["max"]
        coord={"S":z0,"N":z1,"W":x0,"E":x1}[side]
        along_x=side in ("S","N")
        if not facades["visible"](side,coord):continue
        lo,hi=(x0,x1) if along_x else (z0,z1)
        taken=[p["rect"] for p in plan["parts"] if p["building"]==index and p["side"]==side
               and p["feature"] not in PLAIN]
        taken+=[o["rect"] for o in plan["openings"] if o["building"]==index and o["side"]==side]
        middle=(lo+hi)/2
        for base,offset in ((h,i*.35) for h in TABERNACLE_BASES for i in sorted(range(-60,61),key=abs)):
            u=middle+offset
            area=(u-.6,u+.6,base,base+1.55)
            if area[0]<lo+1 or area[1]>hi-1:continue
            if any(facades["intersects"](area,rect) for rect in taken):continue
            point=[u,coord+nz*.4] if along_x else [coord+nx*.4,u]
            if not facades["clear_of_routes"]([*point,base+.7],routes,1.1):continue
            wall=(u,coord) if along_x else (coord,u)
            sites.append({"wall":wall,"normal":(nx,nz),"base":base,"distance":math.hypot(*wall)})
            break
    return sorted(sites,key=lambda s:s["distance"])[:TABERNACLES]

def _tabernacles(parts,data):
    """Street shrines with their lamp: the night lights of a Florentine street."""
    for n,site in enumerate(tabernacle_sites(data)):
        (wx,wz),(nx,nz)=site["wall"],site["normal"];lift=site["base"]-2.3
        def part(tag,along,out,height,width,depth,tall,tone,shape="Cube",feature="tabernacle"):
            center=[wx-nz*along+nx*(out+depth/2),wz+nx*along+nz*(out+depth/2),height+lift]
            size=[abs(nz)*width+abs(nx)*depth,abs(nx)*width+abs(nz)*depth,tall]
            _part(parts,f"Tabernacle{n}_{tag}",center,size,tone,shape,feature=feature)
        # The aedicule projects further than any facade course, so nothing buries the painting.
        part("Back",0,0,3.15,.92,.18,1.2,"PietraSerena")
        part("Paint",0,.18,3.17,.66,.02,.86,"Azzurrite")
        part("Halo",0,.2,3.36,.27,.02,.27,"Ochre","Sphere")
        part("Face",0,.22,3.34,.15,.04,.18,"PlasterCream","Sphere")
        part("Mantle",0,.2,3.03,.38,.08,.44,"Azzurrite","Cone")
        part("Robe",0,.26,3.04,.2,.03,.3,"Terracotta","Cone")
        for side in (-1,1):
            part(f"Column{side}",side*.41,.17,3.12,.1,.11,1.08,"PietraSerena","Cylinder")
        part("Entablature",0,0,3.73,1.06,.35,.13,"PietraSerena")
        part("Cornice",0,0,3.84,1.16,.4,.07,"PietraSerena")
        part("Shelf",0,0,2.52,1.04,.41,.09,"PietraSerena")
        part("Corbel",0,0,2.41,.34,.31,.14,"PietraSerena")
        part("Cup",0,.3,2.6,.11,.11,.08,"Iron","Cylinder")
        part("Flame",0,.33,2.69,.05,.05,.11,"Flame","Cone","street-light")

def _torch_holders(parts,data):
    """Wrought-iron torch holders and tethering rings, unlit by day; flush with the wall."""
    shrines=[s["wall"] for s in tabernacle_sites(data)]
    count=0
    for b in (x for x in data["buildings"] if x["kind"]=="block"):
        side,(nx,nz)=STREET_SIDE[b["street"]]
        (x0,z0),(x1,z1)=b["min"],b["max"]
        coord={"S":z0,"N":z1,"W":x0,"E":x1}[side]
        if abs(coord)>=49.5 and side in ("S","N") or abs(coord)>=59.5 and side in ("W","E"):continue
        lo,hi=(x0,x1) if side in ("S","N") else (z0,z1)
        steps=max(1,int((hi-lo)//7))
        for k in range(steps):
            along=lo+(k+.5)*(hi-lo)/steps
            wall=(along,coord) if side in ("S","N") else (coord,along)
            if any(math.dist(wall,shrine)<1.5 for shrine in shrines):continue
            out=lambda d:(wall[0]+nx*d,wall[1]+nz*d)
            _part(parts,f"TorchPlate_{count}",[*out(.07),2.45],
                  [.14,.14,.3],"Iron",feature="torch-holder")
            _part(parts,f"TorchArm_{count}",[*out(.11),2.5],
                  [.18,.04,.04] if nx else [.04,.18,.04],"Iron",feature="torch-holder")
            _part(parts,f"TorchSocket_{count}",[*out(.21),2.58],[.09,.09,.3],"Iron","Cylinder",feature="torch-holder")
            _part(parts,f"TorchStaff_{count}",[*out(.21),2.83],[.05,.05,.24],"Timber","Cylinder",feature="torch-holder")
            _part(parts,f"TorchRing_{count}",[*out(.07),1.35],[.14,.14,.03],"Iron","Cylinder",feature="torch-holder")
            count+=1
    return count

def _stalls(parts,data):
    # Counters follow their authoritative footprints. Goods sit on the counter,
    # leaving the keepers' positions and the street clear.
    tones=("Terracotta","Ochre","Sage","Terracotta")
    found=sorted((p for p in data.get("props",[]) if p["kind"]=="stall"),key=lambda p:p["id"])
    if len(found)!=4:raise ValueError("Four market stalls required")
    for n,(prop,tone) in enumerate(zip(found,tones)):
        x,y,yaw=prop["x"],prop["z"],(90 if prop["size"][1]>prop["size"][0] else 0)
        c,s=math.cos(math.radians(yaw)),math.sin(math.radians(yaw))
        def at(dx,dy):return x+dx*c-dy*s,y+dx*s+dy*c
        def piece(tag,dx,dy,z,size,color,shape="Cube",feature="market-stall"):
            qx,qy=at(dx,dy)
            _part(parts,f"Stall{tag}_{n}",[qx,qy,z],size,color,shape,(0,yaw,0),feature)
        piece("Table",0,0,.5,[2.6,1.6,1.0],"Timber")
        for i,(dx,dy) in enumerate(((-1.25,-.6),(1.25,-.6),(-1.25,.6),(1.25,.6))):
            piece(f"Post{i}",dx,dy,1.2,[.1,.1,2.4],"Timber","Cylinder")
        piece("Ridge",0,0,2.57,[2.8,.07,.07],"Timber",feature="stall-frame")
        for side in (-1,1):
            piece(f"Rail{side}",0,side*.6,2.37,[2.7,.07,.07],"Timber",feature="stall-frame")
        piece("CanvasPrimary",0,0,0,[1,1,1],tone,"CanvasPrimary","stall-canvas")
        piece("CanvasSecondary",0,0,0,[1,1,1],"PlasterCream","CanvasSecondary","stall-canvas")
        for i in range(3):
            dx=(i-1)*.72
            piece(f"Tray{i}",dx,0,1.05,[.62,.92,.1],"Sandstone",feature="stall-goods")
            if n in (0,3):
                # Six fruits form the bed and a seventh rests between them.
                # The fourth stall uses woven baskets, the first shallow trays.
                if n==3:
                    piece(f"Basket{i}",dx,0,1.22,[.48,.65,.3],"Timber","Cylinder","market-basket")
                base=1.46 if n==3 else 1.19
                tone=("Ochre","Terracotta","Sage")[i]
                for row in range(3):
                    for col in range(2):
                        fx=dx+(col-.5)*.23
                        fy=(row-1)*(.20 if n==3 else .25)
                        piece(f"Fruit{n}_{i}_{row*2+col}",fx,fy,base,[.20,.20,.20],tone,"Sphere","market-fruit")
                piece(f"Fruit{n}_{i}_6",dx,0,base+.14,[.18,.18,.18],tone,"Sphere","market-fruit")
            elif n==1:
                piece(f"Jar{i}",dx,0,1.32,[.38,.38,.48],"Terracotta","Cylinder","stall-goods")
            else:
                piece(f"Cloth{i}",dx,0,1.2,[.54,.72,.2],("Sage","PlasterCream","Ochre")[i],feature="stall-goods")

def _speaker_platform(parts,data):
    # Reuse the climbable crate's support surface for a small timber platform.
    prop=next(p for p in data["props"] if p["id"]==4 and p["kind"]=="crate")
    x,z=prop["x"],prop["z"]
    def P(name,dx,dz,h,size,tone,feature):
        _part(parts,"Speaker"+name,[x+dx,z+dz,h],size,tone,feature=feature)
    P("Base",0,0,.12,[2.14,2.14,.24],"Timber","speaker-platform")
    for side in (-1,1):
        P(f"FaceX{side}",side*1.01,0,.59,[.1,2.12,.7],"Timber","speaker-platform")
        P(f"FaceZ{side}",0,side*1.01,.59,[1.92,.1,.7],"Timber","speaker-platform")
    for i in range(6):
        P(f"Deck{i}",- .9+i*.36,0,1.005,[.35,2.14,.11],"Timber","speaker-platform")
    # The lectern occupies the front edge, leaving room for the speaker behind it.
    P("LecternFoot",0,.89,1.12,[.62,.35,.12],"Timber","speaker-lectern")
    P("LecternPost",0,.89,1.55,[.16,.16,.76],"Timber","speaker-lectern")
    P("LecternTop",0,.89,1.96,[.66,.35,.12],"Sandstone","speaker-lectern")
    P("Book",0,.89,2.04,[.42,.27,.05],"Terracotta","speaker-lectern")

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
    if r["kind"]==0:
        S("Rug",-1.3,1.3,2.6,5.4,.04,.06,"Terracotta")
        for edge in (-1,1):
            S(f"RugBorder{edge}",edge*1.17-.035,edge*1.17+.035,2.7,5.3,.061,.07,"Ochre")
    kind=r["kind"]
    # Painted plaster friezes vary by trade and by building.
    ink=("Terracotta","Sage","Ochre","Terracotta")[kind]
    S("FriezeBase",-h2+.12,h2-.12,8.42,8.48,2.72,3.02,"PlasterCream")
    S("FriezeLine",-h2+.12,h2-.12,8.40,8.42,2.72,2.76,ink)
    count=max(3,int(w/.9))
    for j in range(count):
        u=-h2+.3+(w-.6)*(j+.5)/count
        size=.12 if (j+r["block"]//4)%2 else .2
        S(f"FriezeMotif{j}",u-size/2,u+size/2,8.38,8.40,2.81,2.81+size,ink)
    # Outside: an awning and a signboard over the doorway.
    tone=("Terracotta","Sage","Ochre","Terracotta")[kind]
    _slab(parts,f"{p}_Awning",door,n,-1.5,1.5,-1.1,0,2.55,2.62,tone,feature="room-front")
    _slab(parts,f"{p}_AwningEdge",door,n,-1.5,1.5,-1.12,-1.02,2.38,2.62,tone,feature="room-front")
    _slab(parts,f"{p}_Sign",door,n,-.9,.9,-.1,0,2.75,3.3,"Timber",feature="room-front")
    # Trade signs use the same symbols as the equipment inside.
    symbols=(
        ((-.29,.29,2.92,3.06),(-.12,.12,3.06,3.19)),
        ((-.19,.19,2.9,3.09),(-.26,.26,3.09,3.14),(-.11,.11,3.14,3.2)),
        ((-.32,.32,2.93,2.99),(-.32,.32,3.1,3.16),(-.24,.24,2.99,3.1)),
        ((-.22,.22,2.92,3.08),(-.13,.13,3.08,3.17),(-.28,.28,2.89,2.93)))
    for i,(u0,u1,z0,z1) in enumerate(symbols[kind]):
        _slab(parts,f"{p}_SignEmblem{i}",door,n,u0,u1,-.16,-.11,z0,z1,
              ("Ochre","PlasterCream","Sage","Terracotta")[kind],feature="room-front")

def _rooms(parts,data):
    for k,r in enumerate(data.get("rooms",[])):_room(parts,r,k)

def _ledges(parts,data):
    for k,l in enumerate(data.get("ledges",[])):
        n=l["normal"];t=_tangent(n);tangent_is_x=abs(n[1])>.5
        size=[3.0,1.6] if tangent_is_x else [1.6,3.0]
        h=l["height"];x,z=l["x"],l["z"]
        _part(parts,f"LedgeFloor_{k:03d}",[x,z,h-.11],[size[0],size[1],.22],"Timber",feature="ledge")
        for side in (-1,1):
            bx=x+t[0]*side*1.2;bz=z+t[1]*side*1.2
            _part(parts,f"LedgeBracket_{k:03d}_{side}",[bx,bz,h-.55],
                  [.14 if tangent_is_x else 1.2,1.2 if tangent_is_x else .14,.6],"Timber",feature="ledge")
            # Short stone balustrades frame each balcony. The middle stays
            # open for the authored climb and the landing.
            for j,along in enumerate((1.03,1.32)):
                px=x+t[0]*side*along+n[0]*.63
                pz=z+t[1]*side*along+n[1]*.63
                _part(parts,f"Baluster_{k:03d}_{side}_{j}",[px,pz,h+.42],[.12,.12,.84],
                      "Sandstone","Cylinder",feature="balcony-baluster")
            px=x+t[0]*side*1.19+n[0]*.63
            pz=z+t[1]*side*1.19+n[1]*.63
            rail=[.48,.20,.12] if tangent_is_x else [.20,.48,.12]
            _part(parts,f"BalconyCap_{k:03d}_{side}",[px,pz,h+.88],rail,"Limestone",feature="balcony-cap")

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

def _house_interiors(parts,data):
    # The palazzo has its own planner; numbering keeps the second residence as it was.
    for k,b in enumerate(x for x in data["buildings"] if x["kind"] in ("house","palazzo")):
        if b["kind"]=="palazzo":continue
        cx=(b["min"][0]+b["max"][0])/2;dz=(b["min"][1]+b["max"][1])/2;p=f"House{k}"
        rear_window=any(w["block"]==k for w in data.get("windows",[]))
        def box(name,x,z,sx,sz,z0,z1,tone,shape="Cube",feature="house-interior"):
            if k%2:x=-x
            if rear_window and name.startswith(("Bed","Canopy","Headcloth","Wardrobe","Chest")):z=-z
            _part(parts,f"{p}_{name}",[cx+x,dz+z,(z0+z1)/2],[sx,sz,z1-z0],tone,shape,feature=feature)
        # The two residences share a plan but have different textile and metal finishes.
        cloth="Sage" if k%2 else "Terracotta"
        box("Rug",2.4,-2.4,2.2,1.6,.02,.04,cloth)
        box("Console",-2.4,2.4,1.6,.9,.78,.86,"Timber")
        for i,(x,z) in enumerate(((-3.0,1.9),(-1.8,1.9),(-3.0,2.9),(-1.8,2.9))):
            box(f"Stool{i}",x,z,.4,.4,0,.45,"Timber","Cylinder")
            box(f"Cushion{i}",x,z,.39,.39,.45,.53,cloth,"Cylinder")
        for i,(x,z) in enumerate(((2.8,2.9),(3.0,2.0),(-3.0,-2.8))):
            box(f"UrnBase{i}",x,z,.8,.8,0,.12,"Sandstone","Cylinder")
            box(f"UrnBody{i}",x,z,.74,.74,.12,.76,"Terracotta","Sphere")
            box(f"UrnRim{i}",x,z,.49,.49,.72,.95,"Ochre","Cylinder")
        box("Hearth",3.2,-2.9,1.2,.7,0,1.1,"Limestone")
        box("HearthOpening",3.2,-3.26,.72,.035,.15,.82,"Mortar")
        box("HearthMantel",3.2,-2.9,1.24,.74,1.02,1.14,"Sandstone")
        box("Runner",-2.4,2.4,1.35,.3,.86,.88,cloth)
        box("Book",-2.35,2.4,.42,.42,.89,.98,"Timber")
        box("Pages",-2.35,2.4,.35,.37,.98,1.02,"PlasterCream")
        box("Inkstand",-2.85,2.4,.22,.22,.88,1.08,"Iron","Cylinder")
        # A curtained bed and carved storage furnish the upper hall.
        box("Bed",-2.5,2.6,1.1,2.0,3.04,3.5,"Timber")
        box("BedSheet",-2.5,2.6,1.0,1.9,3.5,3.58,cloth)
        for i,(x,z) in enumerate(((-2.98,1.68),(-2.02,1.68),(-2.98,3.52),(-2.02,3.52))):
            box(f"BedPost{i}",x,z,.06,.06,3.5,5.55,"Timber","Cylinder")
            box(f"BedFinial{i}",x,z,.15,.15,5.48,5.63,"Ochre","Sphere")
        box("Canopy",-2.5,2.6,1.12,2.0,5.53,5.64,cloth)
        box("Headcloth",-2.5,3.53,1.0,.07,3.7,5.52,cloth)
        if k%2:
            box("Wardrobe",2.7,2.8,1.2,.7,3.04,5.08,"Timber")
            box("WardrobeCornice",2.7,2.8,1.2,.7,5.08,5.15,"Sandstone")
            for j,x in enumerate((2.42,2.98)):
                box(f"WardrobeDoor{j}",x,2.43,.5,.035,3.2,4.98,"Timber")
                box(f"WardrobeHandle{j}",x,2.40,.07,.045,4.02,4.14,"Ochre")
        else:
            box("Chest",2.7,2.8,1.2,.7,3.04,3.55,"Timber")
            box("ChestBand",2.7,2.8,1.21,.71,3.41,3.48,"Ochre")
        box("UpperRug",2.2,-2.4,2.2,1.6,3.02,3.04,cloth)

def _rect_minus(rect,hole):
    """Axis-aligned rectangle (x0,x1,z0,z1) minus a hole, as up to four rectangles."""
    x0,x1,z0,z1=rect;h0,h1,g0,g1=hole
    h0,h1,g0,g1=max(h0,x0),min(h1,x1),max(g0,z0),min(g1,z1)
    if h0>=h1 or g0>=g1:return [rect]
    out=[(x0,h0,z0,z1),(h1,x1,z0,z1),(h0,h1,z0,g0),(h0,h1,g1,z1)]
    return [r for r in out if r[1]-r[0]>.02 and r[3]-r[2]>.02]

def _overlap(a,b,margin=0.0):
    return a[0]-margin<b[1] and a[1]+margin>b[0] and a[2]-margin<b[3] and a[3]+margin>b[2]

def _wall_run(parts,name,alongx,fixed,lo,hi,cuts,z0,z1,thickness,tone,feature="loft",lintel=True):
    """Wall dressing along one side of a loft, opened where a passage leaves the building."""
    segments=[];cursor=lo
    for c in sorted(cuts):segments.append((cursor,c-1.2));cursor=c+1.2
    segments.append((cursor,hi))
    for i,(a,b) in enumerate(segments):
        if b-a<.05:continue
        mid=(a+b)/2;length=b-a
        _part(parts,f"{name}_{i}",[mid,fixed,(z0+z1)/2] if alongx else [fixed,mid,(z0+z1)/2],
            [length,thickness,z1-z0] if alongx else [thickness,length,z1-z0],tone,feature=feature)
    if lintel:
        for i,c in enumerate(sorted(cuts)):
            _part(parts,f"{name}_Lintel{i}",[c,fixed,(z0+z1)/2+1.3] if alongx else [fixed,c,(z0+z1)/2+1.3],
                [2.4,thickness,max(.2,(z1-z0)-2.6)] if alongx else [thickness,2.4,max(.2,(z1-z0)-2.6)],tone,feature=feature)

def _loft_cuts(data,l):
    """Door centres per side of a loft: west, east, south, north."""
    cuts={"W":[],"E":[],"S":[],"N":[]}
    for p in data.get("passages",[]):
        across=(p["min"][1]+p["max"][1])/2 if p["alongX"] else (p["min"][0]+p["max"][0])/2
        if p["from"]==l["surface"]:cuts["E" if p["alongX"] else "N"].append(across)
        if p["to"]==l["surface"]:cuts["W" if p["alongX"] else "S"].append(across)
    return cuts

def _furniture(parts,name,kind,cx,cz,yaw,floor):
    """One furniture group centred at (cx,cz); yaw 0 lays its long side along X."""
    c,s=math.cos(math.radians(yaw)),math.sin(math.radians(yaw))
    def at(dx,dz):return cx+dx*c-dz*s,cz+dx*s+dz*c
    def box(tag,dx,dz,z,sx,sz,sh,tone,shape="Cube"):
        x,y=at(dx,dz);_part(parts,f"{name}_{tag}",[x,y,floor+z+sh/2],[sx,sz,sh],tone,shape,rotation=(0,yaw,0),feature="loft")
    if kind=="bed":
        box("Frame",0,0,.1,2.0,1.0,.35,"Timber");box("Mattress",0,0,.45,1.9,.92,.16,"PlasterCream")
        box("Pillow",-.75,0,.61,.4,.6,.1,"Ochre");box("Blanket",.25,0,.61,1.1,.94,.06,"Terracotta");box("Head",-1.02,0,0,.08,1.0,1.0,"Timber")
    elif kind=="wardrobe":
        box("Body",0,0,0,1.2,.6,2.1,"Timber");box("Door",0,.31,.2,.05,.02,1.6,"Iron");box("Cornice",0,0,2.1,1.3,.7,.08,"Sandstone")
    elif kind=="table":
        box("Top",0,0,.74,1.6,.9,.06,"Timber")
        for i,(dx,dz) in enumerate(((-.7,-.35),(.7,-.35),(-.7,.35),(.7,.35))):box(f"Leg{i}",dx,dz,0,.07,.07,.74,"Timber")
        box("StoolA",-.4,.78,0,.36,.36,.45,"Timber","Cylinder");box("StoolB",.4,-.78,0,.36,.36,.45,"Timber","Cylinder")
        box("Jug",.2,0,.8,.18,.18,.26,"Terracotta","Cylinder")
    elif kind=="table_long":
        box("Top",0,0,.76,3.2,.9,.07,"Timber");box("BenchA",0,.75,.4,3.0,.3,.06,"Timber");box("BenchB",0,-.75,.4,3.0,.3,.06,"Timber")
        for i,dx in enumerate((-1.4,0,1.4)):box(f"Trestle{i}",dx,0,0,.1,.7,.76,"Timber")
        for i,dx in enumerate((-1,0,1)):box(f"Mug{i}",dx,.1,.83,.14,.14,.16,"Terracotta","Cylinder")
    elif kind=="chest":
        box("Box",0,0,0,1.0,.5,.55,"Timber");box("Lid",0,0,.55,1.04,.54,.08,"Iron");box("Rug",0,.9,0,1.3,.9,.02,"Ochre")
    elif kind=="barrel":
        box("BarrelA",-.4,0,0,.75,.75,.95,"Timber","Cylinder");box("BandA",-.4,0,.5,.78,.78,.05,"Iron","Cylinder")
        box("BarrelB",.45,.1,0,.7,.7,.9,"Timber","Cylinder");box("Crate",0,.75,0,.6,.6,.6,"Timber")
    elif kind=="kitchen":
        box("Counter",0,0,0,2.2,.7,.9,"Timber");box("Top",0,0,.9,2.3,.76,.06,"Sandstone");box("Hearth",1.4,0,0,.9,.8,1.0,"Limestone")
        # A raised cooking hearth burns under its plaster hood.
        for i,(dx,dz) in enumerate(((-.18,.05),(.02,-.1),(.17,.08))):
            box(f"Ember{i}",1.4+dx,dz,1.0,.11,.11,.14,"Flame","Cone")
        box("Hood",1.4,0,2.0,.96,.86,.12,"Limestone");box("Flue",1.4,0,2.12,.6,.55,.55,"PlasterCream")
        box("Pot",.2,0,.96,.34,.34,.3,"Iron","Cylinder");box("Shelf",-.2,-.3,1.6,1.8,.2,.05,"Timber")
    else:
        raise ValueError("Unknown furniture: "+kind)

LOFT_SETS=(("table_long","barrel","table_long","barrel","chest"),
           ("bed","wardrobe","bed","chest","wardrobe","bed"),
           ("kitchen","table","bed","wardrobe","table","chest"))
FURNITURE_FOOTPRINT={"bed":(2.2,1.2),"wardrobe":(1.4,.8),"table":(1.8,2.0),"table_long":(3.4,2.4),"chest":(1.3,1.7),"barrel":(1.6,1.4),"kitchen":(2.4,1.0)}

def _lofts(parts,data):
    boxes=data["boxes"];windows=daylight_zones(data)
    for k,l in enumerate(data.get("lofts",[])):
        x0,z0=l["min"];x1,z1=l["max"];fl=l["floor"];ce=l["ceiling"];n=l["normal"];t=(-n[1],n[0])
        cuts=_loft_cuts(data,l)
        # Plaster walls and a timber wainscot; district-ceilings.py closes the joists above the beams.
        for side,alongx,fixed,lo,hi in (("W",False,x0+.03,z0,z1),("E",False,x1-.03,z0,z1),("S",True,z0+.03,x0,x1),("N",True,z1-.03,x0,x1)):
            _wall_run(parts,f"Loft{k:02d}_Wall{side}",alongx,fixed,lo,hi,cuts[side],fl,ce,.05,"PlasterCream")
            _wall_run(parts,f"Loft{k:02d}_Panel{side}",alongx,fixed+(.03 if side in "WS" else -.03),lo,hi,cuts[side],fl,fl+1.0,.04,"Timber",lintel=False)
        along_x=(x1-x0)>=(z1-z0)
        span=(z1-z0) if along_x else (x1-x0);length=(x1-x0) if along_x else (z1-z0)
        for i in range(int(length//3.0)):
            pos=(x0 if along_x else z0)+1.5+i*3.0
            above=next((s for s in data["storeys"] if s["block"]==l["block"] and abs(s["floor"]-fl-3.6)<.01),None)
            if above:
                link=next(v for v in data["links"] if v["to"]==above["surface"] and v["kind"]=="climb")
                a,b=link["path"][1:3];axis=0 if along_x else 1
                if min(a[axis],b[axis])-.9<=pos<=max(a[axis],b[axis])+.9:continue
            _part(parts,f"Loft{k:02d}_Beam{i}",[pos,(z0+z1)/2,ce-.17] if along_x else [(x0+x1)/2,pos,ce-.17],
                [.25,span,.25] if along_x else [span,.25,.25],"Timber",feature="loft")
        # Floor planks with the stair well left open.
        sx0,sz0=l["stairFrom"];sx1,sz1=l["stairTo"]
        well=stairs["loft_well"](l)
        for i,r in enumerate(_rect_minus((x0,x1,z0,z1),well)):
            _part(parts,f"Loft{k:02d}_Floor{i}",[(r[0]+r[1])/2,(r[2]+r[3])/2,fl+.015],[r[1]-r[0],r[3]-r[2],.03],"Timber",feature="loft")
        # Rails along the open sides of the well.
        for side,sign in (("A",1),("B",-1)):
            off=1.30*sign
            p0=(sx0+t[0]*off+n[0]*.9,sz0+t[1]*off+n[1]*.9)
            p1=(sx1+t[0]*off-n[0]*.8,sz1+t[1]*off-n[1]*.8)
            mid=((p0[0]+p1[0])/2,(p0[1]+p1[1])/2);ln=math.hypot(p1[0]-p0[0],p1[1]-p0[1])
            _part(parts,f"Loft{k:02d}_Rail{side}",[mid[0],mid[1],fl+.95],[.06 if abs(n[0])<.5 else ln,.06 if abs(n[1])<.5 else ln,.06],"Timber",feature="loft")
            for i in range(int(ln//1.0)+1):
                f=i/max(1,int(ln//1.0))
                _part(parts,f"Loft{k:02d}_Post{side}{i}",[p0[0]+(p1[0]-p0[0])*f,p0[1]+(p1[1]-p0[1])*f,fl+.48],[.08,.08,.96],"Timber","Cylinder",feature="loft")
        # Partitions are real collision walls; draw them plastered with end posts.
        partitions=[]
        for bx in boxes:
            c=bx["center"];s=bx["size"]
            if abs(s[2]-(ce-fl))<.01 and min(s[0],s[1])<=.21 and abs(c[2]-(fl+ce)/2)<.01 and x0-.1<=c[0]<=x1+.1 and z0-.1<=c[1]<=z1+.1:
                partitions.append((c[0]-s[0]/2,c[0]+s[0]/2,c[1]-s[1]/2,c[1]+s[1]/2))
                _part(parts,f"Loft{k:02d}_Partition{len(partitions)}",c,s,"PlasterCream",feature="loft")
                for e,(px,pz) in enumerate(((c[0]-(s[0]/2 if s[0]>s[1] else 0),c[1]-(s[1]/2 if s[1]>=s[0] else 0)),(c[0]+(s[0]/2 if s[0]>s[1] else 0),c[1]+(s[1]/2 if s[1]>=s[0] else 0)))):
                    _part(parts,f"Loft{k:02d}_PartitionPost{len(partitions)}_{e}",[px,pz,(fl+ce)/2],[.2,.2,ce-fl],"Timber",feature="loft")
        # Furniture along the walls, clear of partitions, doorways, the stair well and each other.
        blocked=[(r[0]-.6,r[1]+.6,r[2]-.6,r[3]+.6) for r in partitions]+[(well[0]-.9,well[1]+.9,well[2]-.9,well[3]+.9)]
        for link in data["links"]:
            if l["surface"] not in (link["from"],link["to"]):continue
            if link["kind"] not in ("climb","drop","door"):continue
            points=[link["entry"],*link["path"]]
            for p,q in zip(points,points[1:]):
                if min(p[2],q[2])-.1<=fl<=max(p[2],q[2])+.1:
                    blocked.append((min(p[0],q[0])-1,max(p[0],q[0])+1,
                                    min(p[1],q[1])-1,max(p[1],q[1])+1))
        for side,cs in cuts.items():
            for c in cs:
                blocked.append((x0,x0+2.6,c-1.9,c+1.9) if side=="W" else (x1-2.6,x1,c-1.9,c+1.9) if side=="E" else
                    (c-1.9,c+1.9,z0,z0+2.6) if side=="S" else (c-1.9,c+1.9,z1-2.6,z1))
        glazed=[]
        for axis,sign,plane,a,b,_,_ in windows.get(f"loft-{l['surface']}",()):
            c,d=sorted((plane,plane+sign*1.0))
            glazed.append((c,d,a,b) if axis==0 else (a,b,c,d))
        placed=[];kinds=LOFT_SETS[l["kind"]];count=0;target=9
        step=max(3.4,2*(length+span)/target)
        walls=((x0,x1,z0,1,0),(x0,x1,z1,-1,0),(z0,z1,x0,1,90),(z0,z1,x1,-1,90))
        for lo,hi,wall,sign,yaw in walls:
            pos=lo+2.0
            while pos<hi-2.0 and count<target:
                kind=kinds[count%len(kinds)]
                fw,fd=FURNITURE_FOOTPRINT[kind];off=wall+sign*(fd/2+.15)
                cx,cz=(pos,off) if yaw==0 else (off,pos)
                hx,hz=(fw/2,fd/2) if yaw==0 else (fd/2,fw/2)
                rect=(cx-hx,cx+hx,cz-hz,cz+hz)
                if kind=="wardrobe" and any(_overlap(rect,o) for o in glazed):
                    pos+=step;count+=1;continue
                if rect[0]>=x0+.05 and rect[1]<=x1-.05 and rect[2]>=z0+.05 and rect[3]<=z1-.05 and not any(_overlap(rect,o) for o in blocked+placed):
                    _furniture(parts,f"Loft{k:02d}_F{count}",kind,cx,cz,yaw,fl)
                    placed.append(rect);count+=1
                pos+=step

def _passages(parts,data):
    """Timber-floored, plastered and tiled galleries over the street, with window openings along both sides."""
    for k,p in enumerate(data.get("passages",[])):
        fl=p["height"];x0,z0=p["min"];x1,z1=p["max"]
        ax=p["alongX"];length=(x1-x0) if ax else (z1-z0);cx=(x0+x1)/2;cz=(z0+z1)/2
        def part(tag,dl,da,z,sl,sa,sh,tone,shape="Cube"):
            _part(parts,f"Passage{k}_{tag}",[cx+dl,cz+da,z] if ax else [cx+da,cz+dl,z],[sl,sa,sh] if ax else [sa,sl,sh],tone,shape,feature="passage")
        part("Under",0,0,fl-.15,length+.4,2.9,.3,"Timber");part("Planks",0,0,fl+.015,length+1.0,2.6,.03,"Timber")
        for i in range(int(length//1.0)):
            off=-length/2+.5+i
            part(f"Joist{i}",off,0,fl-.36,.18,3.0,.2,"Timber")
            part(f"Corbel{i}",off,1.5,fl-.5,.16,.5,.3,"Timber")
            part(f"CorbelB{i}",off,-1.5,fl-.5,.16,.5,.3,"Timber")
        windows=max(1,int(length//2.4));gap=length/windows
        for side,sign in (("A",1),("B",-1)):
            a=sign*1.3
            part(f"Low{side}",0,a,fl+.55,length,.2,1.1,"PlasterCream");part(f"High{side}",0,a,fl+2.45,length,.2,.7,"PlasterCream")
            part(f"Sill{side}",0,a,fl+1.12,length,.3,.06,"Limestone")
            for w in range(windows+1):part(f"Pier{side}{w}",-length/2+w*gap,a,fl+1.6,.28 if 0<w<windows else .5,.26,1.0,"Timber")
            part(f"Beam{side}",0,a,fl+2.82,length+.2,.28,.14,"Timber")
        part("RoofSlab",0,0,fl+3.0,length+1.2,3.6,.32,"RoofTile");part("RoofRidge",0,0,fl+3.3,length+.8,1.8,.24,"RoofTile")
        part("Fascia",0,1.75,fl+2.9,length+1.2,.12,.22,"Timber");part("FasciaB",0,-1.75,fl+2.9,length+1.2,.12,.22,"Timber")

def _towers(parts,data):
    """Cornice bands, battlements and flags that finish each tower; the kit supplies walls and cone or pitched roofs."""
    for n,t in enumerate(data.get("towers",[])):
        sx,sz=t["size"];top=t["baseHeight"]+t["height"];x,z=t["x"],t["z"]
        _part(parts,f"Tower{n}_CorniceX",[x,z,top-.05],[sx+.5,sz+.5,.2],"Limestone",feature="tower")
        _part(parts,f"Tower{n}_Plinth",[x,z,t["baseHeight"]+.15],[sx+.4,sz+.4,.3],"Sandstone",feature="tower")
        if t["style"]==2:
            for side,(ux,uz) in enumerate(((1,0),(-1,0),(0,1),(0,-1))):
                length=sz if ux else sx
                for i in range(int(length//.9)):
                    off=-length/2+.45+i*.9
                    px=x+ux*(sx/2+.1)+(0 if ux else off);pz=z+uz*(sz/2+.1)+(off if ux else 0)
                    _part(parts,f"Tower{n}_Merlon{side}_{i}",[px,pz,top+.3],[.5,.5,.6],"Limestone",feature="tower")
            _part(parts,f"Tower{n}_Pole",[x,z,top+1.8],[.08,.08,3.6],"Timber","Cylinder",feature="tower")
            _part(parts,f"Tower{n}_Flag",[x+.55,z,top+3.1],[1.0,.03,.6],"Terracotta",feature="tower")

ROOF_STYLES=("garden","laundry","canopy","bunting","pergola","plain")

def _roofs(parts,data):
    """Different furnishing for every roof, placed clear of chimneys, towers and edges; all collision-free and either flat or above head height."""
    blocks=[(i,b) for i,b in enumerate(data["buildings"]) if b["kind"]=="block"]
    solids=[(c["center"][0]-c["size"][0]/2,c["center"][0]+c["size"][0]/2,c["center"][1]-c["size"][1]/2,c["center"][1]+c["size"][1]/2)
        for c in data["boxes"] if c["center"][2]-c["size"][2]/2>=5 and c["size"][2]<=6 and abs(c["size"][0]-1)<.01 and abs(c["size"][1]-1)<.01 or
        c["center"][2]-c["size"][2]/2>=6.5 and c["size"][2]<=5.5 and c["size"][0]<=5.1 and c["size"][1]<=5.1]
    for ordinal,(index,b) in enumerate(blocks):
        style=ROOF_STYLES[(ordinal*5+1)%len(ROOF_STYLES)]
        if style=="plain":continue
        h=b["height"];(x0,z0),(x1,z1)=b["min"],b["max"]
        spots=[(fx,.08+.04*j) for j in range(22) for fx in (.5,.3,.7,.2,.8,.4,.6)]
        for fx,fz in spots:
            cx=x0+(x1-x0)*fx;cz=z0+(z1-z0)*fz
            zone=(cx-3.4,cx+3.4,cz-2.6,cz+2.6)
            if zone[0]<x0+2.5 or zone[1]>x1-2.5 or zone[2]<z0+2.5 or zone[3]>z1-2.5:continue
            if any(_overlap(zone,s,1.0) for s in solids):continue
            break
        else:continue
        def P(tag,dx,dz,z,sx,sz,sh,tone,shape="Cube",rot=(0,0,0)):
            _part(parts,f"Roof{ordinal:02d}_{tag}",[cx+dx,cz+dz,h+z+sh/2],[sx,sz,sh],tone,shape,rotation=rot,feature="roof-garden")
        if style=="garden":
            for i,dz in enumerate((-1.6,0,1.6)):
                P(f"Bed{i}",0,dz,0,3.6,.8,.4,"Terracotta");P(f"Soil{i}",0,dz,.4,3.4,.7,.04,"Timber")
                for j,dx in enumerate((-1.2,0,1.2)):P(f"Bush{i}{j}",dx,dz,.44,.8,.8,.7,"Sage","Sphere")
            P("PostA",-3.0,0,0,.14,.14,2.4,"Timber","Cylinder");P("PostB",3.0,0,0,.14,.14,2.4,"Timber","Cylinder");P("Arch",0,0,2.4,6.2,.16,.14,"Timber")
        elif style=="laundry":
            for line,dz in enumerate((-1.0,1.0)):
                P(f"PostA{line}",-3.0,dz,0,.12,.12,2.5,"Timber","Cylinder");P(f"PostB{line}",3.0,dz,0,.12,.12,2.5,"Timber","Cylinder")
                P(f"Line{line}",0,dz,2.4,6.0,.02,.02,"Iron")
                for i,tone in enumerate(("PlasterCream","Terracotta","Ochre","Sage","PlasterCream","Terracotta")):
                    P(f"Cloth{line}_{i}",-2.4+i*.95,dz,1.5,.7,.03,.9,tone)
        elif style=="canopy":
            for i,(dx,dz) in enumerate(((-2.8,-2.0),(2.8,-2.0),(-2.8,2.0),(2.8,2.0))):P(f"Post{i}",dx,dz,0,.12,.12,2.6,"Timber","Cylinder")
            for i in range(6):P(f"Stripe{i}",-2.5+i*1.0,0,2.6,.98,4.8,.05,("Terracotta","PlasterCream")[i%2])
            P("Table",0,0,0,1.8,.9,.78,"Timber");P("StoolA",-.6,1.0,0,.4,.4,.45,"Timber","Cylinder");P("StoolB",.6,-1.0,0,.4,.4,.45,"Timber","Cylinder")
            P("Rug",0,0,0,3.4,2.6,.02,"Ochre")
        elif style=="bunting":
            for end,dx in enumerate((-3.2,3.2)):P(f"Pole{end}",dx,0,0,.1,.1,3.6,"Timber","Cylinder")
            P("Cord",0,0,3.3,6.4,.02,.02,"Iron")
            for i in range(9):
                f=(i+.5)/9;sag=.5*math.sin(math.pi*f)
                P(f"Flag{i}",-3.2+f*6.4,0,3.1-sag,.3,.03,.34,("Terracotta","Ochre","Sage","PlasterCream")[i%4])
            P("Banner",3.2,.5,3.0,.04,1.0,.9,"Terracotta")
        else:  # pergola
            for i,(dx,dz) in enumerate(((-3.0,-2.2),(3.0,-2.2),(-3.0,2.2),(3.0,2.2),(0,-2.2),(0,2.2))):P(f"Post{i}",dx,dz,0,.16,.16,2.6,"Timber","Cylinder")
            for i in range(7):P(f"Rafter{i}",-3.0+i,0,2.6,.14,4.8,.12,"Timber")
            for i in range(3):P(f"Leaves{i}",-2.0+i*2.0,0,2.72,1.4,3.0,.1,"Sage")
            P("Bench",0,1.8,0,2.6,.5,.45,"Timber")

def hidden_canonical_box(box,data,kit_active):
    """Hide only collision meshes with an explicit visual replacement."""
    center,size=box["center"],box["size"]
    for index in data.get("houseFurnitureBoxes",[])+data.get("palazzo",{}).get("hiddenBoxes",[]):
        item=data["boxes"][index]
        if center==item["center"] and size==item["size"]:return True
    # Storey furniture has a detailed replacement with the same collision box.
    for item in data.get("storeyFurniture",[])+data.get("shopFixtures",[]):
        if all(abs(a-b)<.001 for a,b in zip(center,item["center"])) and all(abs(a-b)<.001 for a,b in zip(size,item["size"])):
            return True
    dims=tuple(round(v,3) for v in size)
    if dims==(.8,.8,4.5) or kit_active and dims==(1,1,3):return True
    for prop in data.get("props",[]):
        if abs(center[0]-prop["x"])>=.01 or abs(center[1]-prop["z"])>=.01:continue
        replaced=prop["kind"] in ("fountain","stall") or prop["id"]==4 or kit_active
        if replaced and abs(center[2]-prop["height"]/2)<.01:return True
        # The fountain has a second box for its central column. The sculpture
        # replaces its appearance while the canonical box continues to collide.
        if (prop["kind"]=="fountain" and dims==(.6,.6,3) and
            abs(center[2]-(prop["height"]+size[2]/2))<.01):return True
    return False

def plan(data):
    if data.get("version")!=3 or data.get("map")!="hollow-district-v3":
        raise ValueError("Unexpected district layout")
    parts=[]
    _floor(parts);_fountain(parts);_speaker_platform(parts,data);_arcade(parts,data);_tabernacles(parts,data);_planters(parts);_drainage(parts);_torch_holders(parts,data);_stalls(parts,data);_rooms(parts,data);_ledges(parts,data);_bridges(parts,data);_house_interiors(parts,data)
    _lofts(parts,data);_passages(parts,data);_towers(parts,data);_roofs(parts,data)
    # Cut the interior wall finish around the same windows as the facade.
    for w in data.get("windows",[]):
        nx,nz=w["normal"];axis=0 if nz else 1;normal=1-axis
        origin=[w["x"],w["z"]];clipped=[]
        for p in parts:
            name=p["name"]
            if not (name.startswith("Maskyr_City_Loft") and ("_Wall" in name or "_Panel" in name)):
                clipped.append(p);continue
            c,s=p["center"],p["size"]
            if abs(c[normal]-origin[normal])>s[normal]/2+.7:
                clipped.append(p);continue
            a,b=c[axis]-s[axis]/2,c[axis]+s[axis]/2
            lo,hi=c[2]-s[2]/2,c[2]+s[2]/2
            l,r=max(a,origin[axis]-.75),min(b,origin[axis]+.75)
            v,t=max(lo,w["floor"]+.8),min(hi,w["floor"]+2.9)
            if l>=r or v>=t:clipped.append(p);continue
            for i,(u0,u1,h0,h1) in enumerate(((a,l,lo,hi),(r,b,lo,hi),(l,r,lo,v),(l,r,t,hi))):
                if u1-u0<.001 or h1-h0<.001:continue
                q=dict(p,center=list(c),size=list(s),name=f"{name}_Window{w['id']}_{i}")
                q["center"][axis]=(u0+u1)/2;q["size"][axis]=u1-u0
                q["center"][2]=(h0+h1)/2;q["size"][2]=h1-h0
                clipped.append(q)
        parts=clipped
    names=[p["name"] for p in parts]
    if len(names)!=len(set(names)):raise ValueError("Duplicate piazza part")
    if len(parts)>12000:raise ValueError("Piazza dressing budget exceeded")
    return parts

