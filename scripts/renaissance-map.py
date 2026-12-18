"""Deterministic CC0 Renaissance presentation over the authoritative piazza district (layout v3)."""
import math

VERSION=3
ZONE="piazza-del-mercato"
ASSETS={
    "WallPlaster":"Wall_Plaster_Straight.fbx",
    "WallWindow":"Wall_Plaster_Window_Wide_Round.fbx",
    "WallDoor":"Wall_Plaster_Door_Round.fbx",
    "WallBrick":"Wall_UnevenBrick_Straight.fbx",
    "WallBrickWindow":"Wall_UnevenBrick_Window_Wide_Round.fbx",
    "FloorBrick":"Floor_Brick.fbx",
    "FloorRed":"Floor_RedBrick.fbx",
    "Door":"Door_1_Round.fbx",
    "Shutters":"WindowShutters_Wide_Round_Open.fbx",
    "Balcony":"Balcony_Simple_Straight.fbx",
    "Chimney":"Prop_Chimney.fbx",
    "Support":"Prop_Support.fbx",
    "Crate":"Prop_Crate.fbx",
    "Vine":"Prop_Vine1.fbx",
    "Wagon":"Prop_Wagon.fbx",
    "Stairs":"Stairs_Exterior_Straight.fbx",
    "WallWindowFlat":"Wall_Plaster_Window_Wide_Flat.fbx",
    "WallWindowThin":"Wall_Plaster_Window_Thin_Round.fbx",
    "WallGrid":"Wall_Plaster_WoodGrid.fbx",
    "WallBrickWindowFlat":"Wall_UnevenBrick_Window_Wide_Flat.fbx",
    "WallBrickWindowThin":"Wall_UnevenBrick_Window_Thin_Round.fbx",
    "ShuttersClosed":"WindowShutters_Wide_Round_Closed.fbx",
    "ShuttersFlat":"WindowShutters_Wide_Flat_Open.fbx",
    "BalconyCross":"Balcony_Cross_Straight.fbx",
    "StairSimple":"Stair_Interior_Simple.fbx",
    "StairSolid":"Stair_Interior_Solid.fbx",
    "StairRails":"Stair_Interior_Rails.fbx",
    "TowerRoof":"Roof_Tower_RoundTiles.fbx",
    "PitchedRoof":"Roof_RoundTiles_4x4.fbx",
    "Border":"Prop_ExteriorBorder_Straight1.fbx",
}
# Measured after the UE FBX import: modules are 2 m wide on local X, the finished face
# is the local +Y plane and the plaster slab extends 0.2 m toward local -Y.
STOREY=3.12
HOUSE_HALF=4.1
PERIMETER=(-59.8,59.8,-49.8,49.8)
BUDGET=4800
# Quaternius plaster is a warm marble; per-building tints keep the city from reading as one stained colour.
PALETTES=("Cream","Ochre","Rose","Sage","Stone")
ROOF_TINTS=(0,1,2,3,4)
CHIMNEY=(1,1,3)

def palette_for(index):
    return PALETTES[(index*3+1)%len(PALETTES)]

def roof_tint_for(index):
    return ROOF_TINTS[(index*2+index//3)%len(ROOF_TINTS)]

def _number(value):
    return type(value) in (float,int) and math.isfinite(value)

def asset_files():
    return tuple(ASSETS.values())

def _part(parts,name,asset,location,rotation=(0,0,0),scale=(1,1,1),category="architecture",palette=None):
    if (asset not in ASSETS or not isinstance(location,(list,tuple)) or len(location)!=3 or
        not isinstance(rotation,(list,tuple)) or len(rotation)!=3 or
        not isinstance(scale,(list,tuple)) or len(scale)!=3 or
        not all(_number(n) for n in (*location,*rotation,*scale)) or min(scale)<=0 or
        (palette is not None and palette not in PALETTES)):
        raise ValueError("Invalid Renaissance kit placement")
    part={"name":"Maskyr_Renaissance_"+name,"asset":asset,"location":[round(v,4) for v in location],
        "rotation":[float(v) for v in rotation],"scale":[float(v) for v in scale],
        "collision":False,"zone":ZONE,"category":category}
    if palette:part["palette"]=palette
    parts.append(part)

def facing(exterior):
    """Yaw that points a module's finished local +Y face along the world exterior vector."""
    return math.degrees(math.atan2(-exterior[0],exterior[1]))

def on_plane(anchor,exterior,along,z=0.0,depth=0.0):
    """World point on a facade plane; `along` follows the module's local X, `depth` moves outward."""
    yaw=math.radians(facing(exterior))
    return [anchor[0]+along*math.cos(yaw)+depth*exterior[0],
            anchor[1]+along*math.sin(yaw)+depth*exterior[1],z]

def _wall(parts,name,asset,anchor,exterior,along,floor,scale_x=1.0,scale_z=1.0,category="architecture",palette=None):
    _part(parts,name,asset,on_plane(anchor,exterior,along,floor*STOREY*scale_z),(0,facing(exterior),0),(scale_x,1,scale_z),category,palette)

def _house(parts,prefix,cx,dz):
    palette="Ochre" if prefix=="West" else "Rose"
    sides=(("Front",(0,-1)),("Back",(0,1)),("West",(-1,0)),("East",(1,0)))
    for side,exterior in sides:
        anchor=(cx+exterior[0]*HOUSE_HALF,dz+exterior[1]*HOUSE_HALF)
        for floor in range(2):
            if side=="Front":
                # The canonical door gap is 2.4 m wide; two stretched flank modules close the remaining 2.9 m.
                _wall(parts,f"{prefix}_{side}_{floor}_L","WallWindow",anchor,exterior,-2.65,floor,1.45,palette=palette)
                _wall(parts,f"{prefix}_{side}_{floor}_C","WallDoor" if floor==0 else "WallWindow",anchor,exterior,0,floor,palette=palette)
                _wall(parts,f"{prefix}_{side}_{floor}_R","WallWindow",anchor,exterior,2.65,floor,1.45,palette=palette)
                for bay,along in enumerate((-2.65,2.65)+((0,) if floor else ())):
                    _part(parts,f"{prefix}_Shutters_{floor}_{bay}","Shutters",on_plane(anchor,exterior,along,floor*STOREY),
                        (0,facing(exterior),0),category="detail")
            else:
                for bay,along in enumerate((-3,-1,1,3)):
                    window=floor==1 and bay in (1,2) or floor==0 and bay==1
                    _wall(parts,f"{prefix}_{side}_{floor}_{bay}","WallWindow" if window else "WallPlaster",anchor,exterior,along,floor,palette=palette)
                    if window and side in ("Back","West"):
                        _part(parts,f"{prefix}_{side}_Shutters_{floor}_{bay}","Shutters",on_plane(anchor,exterior,along,floor*STOREY),
                            (0,facing(exterior),0),category="detail")
    front=(cx,dz-HOUSE_HALF)
    _part(parts,f"{prefix}_FrontBalcony","Balcony",on_plane(front,(0,-1),0,STOREY,0.04),(0,facing((0,-1)),0),category="detail")
    # Interior decks keep the canonical hatch opening visible instead of paving over a gameplay link.
    for floor in range(2):
        for ix,x in enumerate((cx-3,cx-1,cx+1,cx+3)):
            for iy,y in enumerate((-3,-1,1,3)):
                if abs(x-cx)<1.1 and abs(y)<1.1:continue
                _part(parts,f"{prefix}_Floor_{floor}_{ix}_{iy}","FloorRed" if floor else "FloorBrick",[x,dz+y,2.91+floor*3],category="interior")
    # The chimney stacks are authoritative obstacles exported with the layout; see plan().
    # The authored climb link runs beside the +X wall: show beams, a ledge and vegetation along it.
    climb=(cx+HOUSE_HALF,dz)
    for z in (0.42,3.54):
        _part(parts,f"{prefix}_Climb_{str(z).replace('.','_')}","Support",on_plane(climb,(1,0),0,z,.25),
            (0,facing((1,0)),0),category="climb")
    _part(parts,f"{prefix}_ClimbLedge","Balcony",on_plane(climb,(1,0),0,3.0,.04),(0,facing((1,0)),0),category="climb")
    _part(parts,f"{prefix}_ClimbVine","Vine",on_plane(climb,(1,0),-.9,3.2,.06),(0,facing((1,0)),0),category="climb")

def _sides(b):
    (x0,z0),(x1,z1)=b["min"],b["max"]
    return (("S",(0,-1),x0,x1,z0),("N",(0,1),x0,x1,z1),("W",(-1,0),z0,z1,x0),("E",(1,0),z0,z1,x1))

def visible(side,coord):
    """A side is worth dressing unless it sits on the map perimeter wall."""
    axis_min,axis_max=(PERIMETER[2],PERIMETER[3]) if side in ("S","N") else (PERIMETER[0],PERIMETER[1])
    return not (abs(coord-axis_min)<.05 or abs(coord-axis_max)<.05)

STYLES=("plaster","timber","brick","mixed","gabled")

def style_for(index):
    """Facade family of a block; neighbouring blocks always differ."""
    return STYLES[(index*2+index//5)%5]

def _facade(style,index,floor,floors,k):
    """Wall module and matching shutter module for one bay; the shutter is None when the bay has no window."""
    ground=floor==0
    if style=="plaster":
        window=k%2==1 if not ground else k%3==1
        if ground and index%2==0:return ("WallBrickWindow" if window else "WallBrick"),None
        if window:return "WallWindow",("Shutters" if k%4!=1 and not ground else None)
        return ("WallGrid" if floor==floors-1 and index%2==0 else "WallPlaster"),None
    if style=="timber":
        window=k%3==1
        if ground:return ("WallBrickWindowThin" if window else "WallBrick"),None
        return ("WallWindowFlat" if window else "WallGrid"),("ShuttersFlat" if window else None)
    if style=="brick":
        window=k%2==1
        if window:return ("WallBrickWindowThin" if k%4==3 and floor>0 else "WallBrickWindow"),("ShuttersClosed" if floor>0 else None)
        return "WallBrick",None
    if style=="mixed":
        if ground:return ("WallBrickWindowFlat" if k%3==1 else "WallBrick"),None
        window=k%2==1 if floor==1 else k%3!=0
        if window:return ("WallWindowThin" if floor==1 else "WallWindowFlat"),("ShuttersClosed" if floor%2 else "ShuttersFlat")
        return "WallPlaster",None
    # gabled: plaster with flat windows, half-timbered top floor
    window=k%2==0 if not ground else k%3==1
    if floor==floors-1 and not ground:return ("WallWindowFlat" if window else "WallGrid"),("ShuttersFlat" if window else None)
    if window:return "WallWindowFlat" if not ground else "WallWindow",("ShuttersFlat" if not ground else None)
    return "WallPlaster",None

def _block(parts,index,b,room=None):
    h=b["height"];floors=max(2,round(h/STOREY));scale_z=h/(floors*STOREY)
    style=style_for(index)
    vine_block=index%4==2
    balcony="BalconyCross" if index%2==1 else "Balcony"
    palette=palette_for(index)
    for side,exterior,lo,hi,coord in _sides(b):
        if not visible(side,coord):continue
        count=max(1,int(round((hi-lo)/2)));step=(hi-lo)/count;scale_x=step/2
        facing_street=("NegZ","PosZ","NegX","PosX")[("S","N","W","E").index(side)]==b["street"]
        # Local X of a module runs along +X for S/N faces and along +Z for W/E faces.
        for k in range(count):
            mid=lo+(k+.5)*step
            anchor=(mid,coord) if side in ("S","N") else (coord,mid)
            for floor in range(floors):
                # The doorway of the block's room: the module whose middle is the door.
                door_axis=0 if side in ("S","N") else 1
                shop=floor==0 and facing_street and room is not None and abs(mid-room["door"][door_axis])<step/2
                asset,shutter=_facade(style,index,floor,floors,k)
                if shop:asset,shutter="WallDoor",None
                _part(parts,f"B{index:02d}_{side}_{floor}_{k}",asset,
                    [anchor[0],anchor[1],floor*STOREY*scale_z],(0,facing(exterior),0),(scale_x,1,scale_z),"architecture",palette)
                if shutter:
                    _part(parts,f"B{index:02d}_{side}_{floor}_{k}_S",shutter,
                        on_plane(anchor,exterior,0,floor*STOREY*scale_z),(0,facing(exterior),0),(scale_x,1,scale_z),"detail")
            if facing_street and vine_block and k%4==0:
                _part(parts,f"B{index:02d}_{side}_{k}_Vine","Vine",on_plane(anchor,exterior,.4,.2,.06),(0,facing(exterior),0),category="detail")
            if facing_street and k%6==3:
                _part(parts,f"B{index:02d}_{side}_{k}_Balcony",balcony,on_plane(anchor,exterior,0,STOREY*scale_z,.04),
                    (0,facing(exterior),0),(scale_x,1,scale_z),"detail")
            # Low parapet along the walkable roof edge.
            _part(parts,f"B{index:02d}_{side}_{k}_Parapet","Border",on_plane(anchor,exterior,0,h,-.3),
                (0,facing(exterior)+180,0),(scale_x,1,1),"roof")

ROOF_KINDS=(None,"Limestone",None,"Sandstone",None,"Timber")

def roof_caps(data):
    """Thin terraces over every walkable roof: terracotta tile, pale stone, sandstone or a timber deck."""
    caps=[]
    for index,b in enumerate(data["buildings"]):
        (x0,z0),(x1,z1)=b["min"],b["max"]
        caps.append({"name":f"Maskyr_Renaissance_RoofCap_{index:02d}","kind":b["kind"],"tint":roof_tint_for(index),
            "tone":ROOF_KINDS[(index*5+index//4)%len(ROOF_KINDS)] if b["kind"]=="block" else None,
            "center":[(x0+x1)/2,(z0+z1)/2,b["height"]+.03],"size":[x1-x0-.1,z1-z0-.1,.06]})
    return caps

def chimneys(data):
    """Kit chimney meshes standing on the authoritative stack boxes, base on the roof surface."""
    stacks=[b for b in data["boxes"] if tuple(round(v,3) for v in b["size"])==CHIMNEY]
    return [{"name":f"Maskyr_Renaissance_Chimney_{n:02d}","location":[b["center"][0],b["center"][1],b["center"][2]-1.5]}
        for n,b in enumerate(sorted(stacks,key=lambda b:(b["center"][0],b["center"][1])))]

WAGON_CENTER_OFFSET=1.14  # the kit wagon's visual origin is 1.14 m off its body centre along local Y

def _props(parts,data):
    """Kit crates and the wagon stand exactly on the climbable authoritative prop boxes."""
    props=data.get("props") or []
    crates=[p for p in props if p["kind"]=="crate"]
    wagons=[p for p in props if p["kind"]=="wagon"]
    if len(crates)!=4 or len(wagons)!=1:raise ValueError("Four crates and one wagon required")
    for index,p in enumerate(sorted(crates,key=lambda p:p["id"])):
        if p["id"]==4:continue  # The public speaking platform dresses this surface.
        for sub,(ox,oy) in enumerate(((-.54,-.54),(.54,-.54),(-.54,.54),(.54,.54))):
            _part(parts,f"Market_Crate_{index}_{sub}","Crate",[p["x"]+ox,p["z"]+oy,.02],category="market")
    w=wagons[0]
    _part(parts,"Market_Wagon","Wagon",[w["x"]-WAGON_CENTER_OFFSET,w["z"],.02],rotation=(0,90,0),category="market")

def _ledge_rails(parts,data):
    """Balcony railings on the front and both sides of every authoritative ledge."""
    for k,l in enumerate(data.get("ledges",[])):
        n=tuple(l["normal"]);t=(-n[1],n[0]);wall=(l["x"]-n[0]*.3,l["z"]-n[1]*.3)
        _part(parts,f"Ledge_{k:03d}_Rail","Balcony",on_plane(wall,n,0,l["height"],.04),(0,facing(n),0),(1.5,1,1),"detail")
        for s,sign in enumerate((-1,1)):
            ext=(t[0]*sign,t[1]*sign)
            anchor=(wall[0]+n[0]*.3+t[0]*sign*.5,wall[1]+n[1]*.3+t[1]*sign*.5)
            _part(parts,f"Ledge_{k:03d}_Side{s}","Balcony",on_plane(anchor,ext,0,l["height"],.04),(0,facing(ext),0),(.8,1,1),"detail")

def _stairs(parts,data):
    """Interior stairs from the ground room to every upper floor, standing on the authoritative stair path."""
    kinds=("StairRails","StairSimple","StairSolid")
    for k,loft in enumerate(data.get("lofts",[])):
        n=loft["normal"];x0,z0=loft["stairFrom"];x1,z1=loft["stairTo"]
        length=math.hypot(x1-x0,z1-z0);rise=loft["floor"]
        _part(parts,f"Loft{k:02d}_Stairs",kinds[loft["kind"]%3],[x0,z0,0],(0,facing((-n[0],-n[1])),0),
            (.78,length/4.55,rise/3.02),"interior")

TOWER_SIDES=(("S",(0,-1)),("N",(0,1)),("W",(-1,0)),("E",(1,0)))

def _towers(parts,data):
    """Plastered turrets over the roof boxes, capped by a kit cone or pitched roof (style 2 is a battlemented top drawn elsewhere)."""
    blocks=[i for i,b in enumerate(data["buildings"]) if b["kind"]=="block"]
    for n,t in enumerate(data.get("towers",[])):
        sx,sz=t["size"];base=t["baseHeight"];height=t["height"];ordinal=blocks.index(t["block"])
        floors=max(1,round(height/STOREY));scale_z=height/(floors*STOREY);palette=palette_for(ordinal+2)
        for side,exterior in TOWER_SIDES:
            along_x=side in ("S","N")
            length=sx if along_x else sz;count=max(1,round(length/2));step=length/count
            for k in range(count):
                mid=-length/2+(k+.5)*step
                coord=(t["x"]+mid,t["z"]+exterior[1]*sz/2) if along_x else (t["x"]+exterior[0]*sx/2,t["z"]+mid)
                for floor in range(floors):
                    window=k==count//2 and (floor==floors-1 or floors==1)
                    asset="WallWindowThin" if window else "WallGrid" if (n+floor)%2 else "WallPlaster"
                    _part(parts,f"Tower{n}_{side}_{floor}_{k}",asset,[coord[0],coord[1],base+floor*STOREY*scale_z],
                        (0,facing(exterior),0),(step/2,1,scale_z),"architecture",palette)
        top=base+height;span=max(sx,sz)
        if t["style"]==0:
            s=(span+.5)/5.66
            _part(parts,f"Tower{n}_Roof","TowerRoof",[t["x"],t["z"],top+.55*s],scale=(s,s,s),category="roof",palette=None)
        elif t["style"]==1:
            s=(span+.9)/5.5
            _part(parts,f"Tower{n}_Roof","PitchedRoof",[t["x"],t["z"],top+.5*s],(0,45,0),(s*.8,s*.8,s),category="roof")

def plan(data):
    if data.get("version")!=3 or data.get("map")!="hollow-district-v3" or not data.get("buildings"):
        raise ValueError("Unexpected district layout")
    parts=[]
    houses=sorted((b for b in data["buildings"] if b["kind"]=="house"),key=lambda b:b["min"][0])
    if len(houses)!=2:raise ValueError("Two enterable houses required")
    for prefix,house in zip(("West","East"),houses):
        cx=(house["min"][0]+house["max"][0])/2;dz=(house["min"][1]+house["max"][1])/2
        _house(parts,prefix,cx,dz)
    rooms={r["block"]:r for r in data.get("rooms",[])}
    for index,b in enumerate(b for b in data["buildings"] if b["kind"]=="block"):
        _block(parts,index,b,rooms.get(data["buildings"].index(b)))
    _ledge_rails(parts,data)
    _stairs(parts,data)
    _towers(parts,data)
    for stack in chimneys(data):
        _part(parts,stack["name"].removeprefix("Maskyr_Renaissance_"),"Chimney",stack["location"],category="roof")
    _props(parts,data)
    names=[p["name"] for p in parts]
    if len(names)!=len(set(names)):raise ValueError("Duplicate Renaissance actor name")
    if len(parts)>BUDGET:raise ValueError("Renaissance kit presentation budget exceeded")
    return parts
