"""Deterministic CC0 Renaissance presentation over the canonical district collision."""
import math

VERSION=2
ZONE="piazza-del-mercato"
ASSETS={
    "WallPlaster":"Wall_Plaster_Straight.fbx",
    "WallWindow":"Wall_Plaster_Window_Wide_Round.fbx",
    "WallDoor":"Wall_Plaster_Door_Round.fbx",
    "WallBrick":"Wall_UnevenBrick_Straight.fbx",
    "WallBrickWindow":"Wall_UnevenBrick_Window_Wide_Round.fbx",
    "FloorBrick":"Floor_Brick.fbx",
    "FloorRed":"Floor_RedBrick.fbx",
    "RoofHouse":"Roof_RoundTiles_8x8.fbx",
    "RoofFacade":"Roof_RoundTiles_4x4.fbx",
    "Door":"Door_1_Round.fbx",
    "Shutters":"WindowShutters_Wide_Round_Open.fbx",
    "Balcony":"Balcony_Simple_Straight.fbx",
    "Chimney":"Prop_Chimney.fbx",
    "Support":"Prop_Support.fbx",
    "Crate":"Prop_Crate.fbx",
    "Vine":"Prop_Vine1.fbx",
    "Wagon":"Prop_Wagon.fbx",
    "Stairs":"Stairs_Exterior_Straight.fbx",
    "Border":"Prop_ExteriorBorder_Straight1.fbx",
}
# Measured after the UE FBX import: modules are 2 m wide on local X, the finished face
# is the local +Y plane and the plaster slab extends 0.2 m toward local -Y.
STOREY=3.12
HOUSE_HALF=4.1

def _number(value):
    return type(value) in (float,int) and math.isfinite(value)

def asset_files():
    return tuple(ASSETS.values())

def _part(parts,name,asset,location,rotation=(0,0,0),scale=(1,1,1),category="architecture"):
    if (asset not in ASSETS or not isinstance(location,(list,tuple)) or len(location)!=3 or
        not isinstance(rotation,(list,tuple)) or len(rotation)!=3 or
        not isinstance(scale,(list,tuple)) or len(scale)!=3 or
        not all(_number(n) for n in (*location,*rotation,*scale)) or min(scale)<=0):
        raise ValueError("Invalid Renaissance kit placement")
    parts.append({"name":"Maskyr_Renaissance_"+name,"asset":asset,"location":[round(v,4) for v in location],
        "rotation":[float(v) for v in rotation],"scale":[float(v) for v in scale],
        "collision":False,"zone":ZONE,"category":category})

def facing(exterior):
    """Yaw that points a module's finished local +Y face along the world exterior vector."""
    return math.degrees(math.atan2(-exterior[0],exterior[1]))

def on_plane(anchor,exterior,along,z=0.0,depth=0.0):
    """World point on a facade plane; `along` follows the module's local X, `depth` moves outward."""
    yaw=math.radians(facing(exterior))
    return [anchor[0]+along*math.cos(yaw)+depth*exterior[0],
            anchor[1]+along*math.sin(yaw)+depth*exterior[1],z]

def _wall(parts,name,asset,anchor,exterior,along,floor,scale_x=1.0,category="architecture"):
    _part(parts,name,asset,on_plane(anchor,exterior,along,floor*STOREY),(0,facing(exterior),0),(scale_x,1,1),category)

def _house(parts,prefix,cx):
    sides=(("Front",(0,-1)),("Back",(0,1)),("West",(-1,0)),("East",(1,0)))
    for side,exterior in sides:
        anchor=(cx+exterior[0]*HOUSE_HALF,exterior[1]*HOUSE_HALF)
        for floor in range(2):
            if side=="Front":
                # The canonical door gap is 2.4 m wide; two stretched flank modules close the remaining 2.9 m.
                _wall(parts,f"{prefix}_{side}_{floor}_L","WallWindow",anchor,exterior,-2.65,floor,1.45)
                _wall(parts,f"{prefix}_{side}_{floor}_C","WallDoor" if floor==0 else "WallWindow",anchor,exterior,0,floor)
                _wall(parts,f"{prefix}_{side}_{floor}_R","WallWindow",anchor,exterior,2.65,floor,1.45)
                for bay,along in enumerate((-2.65,2.65)+((0,) if floor else ())):
                    _part(parts,f"{prefix}_Shutters_{floor}_{bay}","Shutters",on_plane(anchor,exterior,along,floor*STOREY),
                        (0,facing(exterior),0),category="detail")
            else:
                for bay,along in enumerate((-3,-1,1,3)):
                    window=floor==1 and bay in (1,2) or floor==0 and bay==1
                    _wall(parts,f"{prefix}_{side}_{floor}_{bay}","WallWindow" if window else "WallPlaster",anchor,exterior,along,floor)
                    if window and side in ("Back","West"):
                        _part(parts,f"{prefix}_{side}_Shutters_{floor}_{bay}","Shutters",on_plane(anchor,exterior,along,floor*STOREY),
                            (0,facing(exterior),0),category="detail")
    front=(cx,-HOUSE_HALF)
    _part(parts,f"{prefix}_DoorLeaf","Door",on_plane(front,(0,-1),-0.5,0.02),(0,facing((0,-1)),0))
    _part(parts,f"{prefix}_FrontBalcony","Balcony",on_plane(front,(0,-1),0,STOREY,0.04),(0,facing((0,-1)),0),category="detail")
    # Interior decks keep the canonical hatch opening visible instead of paving over a gameplay link.
    for floor in range(2):
        for ix,x in enumerate((cx-3,cx-1,cx+1,cx+3)):
            for iy,y in enumerate((-3,-1,1,3)):
                if abs(x-cx)<1.1 and abs(y)<1.1:continue
                _part(parts,f"{prefix}_Floor_{floor}_{ix}_{iy}","FloorRed" if floor else "FloorBrick",[x,y,2.91+floor*3],category="interior")
    _part(parts,f"{prefix}_Roof","RoofHouse",[cx,0,2*STOREY+.3],category="roof")
    _part(parts,f"{prefix}_Chimney","Chimney",[cx+2.4,1.6,2*STOREY+1.2],category="roof")
    # The authored climb link runs beside the +X wall: show beams, a ledge and vegetation along it.
    climb=(cx+HOUSE_HALF,0)
    for z in (0.42,3.54):
        _part(parts,f"{prefix}_Climb_{str(z).replace('.','_')}","Support",on_plane(climb,(1,0),0,z,.25),
            (0,facing((1,0)),0),category="climb")
    _part(parts,f"{prefix}_ClimbLedge","Balcony",on_plane(climb,(1,0),0,3.0,.04),(0,facing((1,0)),0),category="climb")
    _part(parts,f"{prefix}_ClimbVine","Vine",on_plane(climb,(1,0),-.9,3.2,.06),(0,facing((1,0)),0),category="climb")

def _street_front(parts,edge,exterior,anchor_fn,count,lengths):
    for floor in range(3):
        for index in range(count):
            along=-lengths/2+1+2*index
            brick=(index//4)%2==1
            shop=floor==0 and index%5==2 and not brick
            window=floor>0 and index%2==1
            asset="WallDoor" if shop else ("WallBrickWindow" if brick else "WallWindow") if window else ("WallBrick" if brick else "WallPlaster")
            anchor=anchor_fn(along)
            _wall(parts,f"{edge}_{floor}_{index}",asset,anchor,exterior,0,floor)
            if window and index%4!=1:
                _part(parts,f"{edge}_Shutters_{floor}_{index}","Shutters",on_plane(anchor,exterior,0,floor*STOREY),
                    (0,facing(exterior),0),category="detail")
            if floor==1 and index%6==3:
                _part(parts,f"{edge}_Balcony_{index}","Balcony",on_plane(anchor,exterior,0,STOREY,.04),
                    (0,facing(exterior),0),category="detail")
    step=5.2;pieces=int(math.ceil(lengths/step))
    for index in range(pieces):
        along=-lengths/2+(index+.5)*step
        anchor=anchor_fn(along)
        _part(parts,f"{edge}_Roof_{index}","RoofFacade",on_plane(anchor,exterior,0,3*STOREY+.45,-2.35),
            (0,facing(exterior),0),(.96,.96,1),"roof")

def plan(data):
    if data.get("version")!=2 or data.get("map")!="hollow-district-v2-study" or len(data.get("boxes",[]))!=33:
        raise ValueError("Unexpected district layout")
    parts=[]
    _house(parts,"West",-10)
    _house(parts,"East",10)
    # Connected frontages close the district boundary toward the piazza. Collision stays the original boxes.
    _street_front(parts,"South",(0,1),lambda a:(a,-29.8),40,80)
    _street_front(parts,"North",(0,-1),lambda a:(-a,29.8),40,80)
    _street_front(parts,"West",(1,0),lambda a:(-39.8,-a),30,60)
    _street_front(parts,"East",(-1,0),lambda a:(39.8,a),30,60)
    for index,(x,y) in enumerate(((-19,-17),(19,-17),(-19,17),(19,17))):
        _part(parts,f"Market_Crate_{index}","Crate",[x,y,.02],category="market")
    _part(parts,"Market_Wagon","Wagon",[18,-12,.02],rotation=(0,-25,0),category="market")
    names=[p["name"] for p in parts]
    if len(names)!=len(set(names)):raise ValueError("Duplicate Renaissance actor name")
    if len(parts)>720:raise ValueError("Renaissance kit presentation budget exceeded")
    return parts
