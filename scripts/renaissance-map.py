"""Deterministic CC0 Renaissance presentation over the canonical district collision."""
import math

VERSION=1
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

def plan(data):
    if data.get("version")!=2 or data.get("map")!="hollow-district-v2-study" or len(data.get("boxes",[]))!=33:
        raise ValueError("Unexpected district layout")
    parts=[]
    for center in (-10,10):
        prefix="West" if center<0 else "East"
        # Three facade bays: plaster, a centered doorway and plaster. The slight
        # X scaling absorbs the canonical 2.8m side bays without moving collision.
        for floor in range(2):
            z=floor*3.12
            _part(parts,f"{prefix}_FrontL_{floor}","WallWindow", [center-2.6,-4.02,z],scale=(1.4,1,1))
            _part(parts,f"{prefix}_Door_{floor}","WallDoor",[center,-4.02,z])
            _part(parts,f"{prefix}_FrontR_{floor}","WallWindow",[center+2.6,-4.02,z],scale=(1.4,1,1))
            for bay,x in enumerate((center-3,center-1,center+1,center+3)):
                _part(parts,f"{prefix}_Back_{floor}_{bay}",
                    "WallWindow" if floor and bay in (1,2) else "WallPlaster",
                    [x,4.02,z],rotation=(0,180,0))
            for side,side_x,yaw in (("L",center-4.02,-90),("R",center+4.02,90)):
                for bay,y in enumerate((-3,-1,1,3)):
                    _part(parts,f"{prefix}_{side}_{floor}_{bay}",
                        "WallWindow" if floor and bay in (1,2) else "WallPlaster",
                        [side_x,y,z],rotation=(0,yaw,0))
            for ix,x in enumerate((center-3,center-1,center+1,center+3)):
                for iy,y in enumerate((-3,-1,1,3)):
                    _part(parts,f"{prefix}_Floor_{floor}_{ix}_{iy}","FloorRed" if floor else "FloorBrick",
                        [x,y,2.91+floor*3],category="interior")
        _part(parts,f"{prefix}_Roof","RoofHouse",[center,0,6.18],category="roof")
        _part(parts,f"{prefix}_DoorLeaf","Door",[center-.5,-4.22,.02])
        for side in (-1,1):
            _part(parts,f"{prefix}_Shutter{side}","Shutters",[center+side*2.55,-4.62,3.12],category="detail")
        _part(parts,f"{prefix}_Balcony","Balcony",[center,-5.05,3.78],category="detail")
        _part(parts,f"{prefix}_Chimney","Chimney",[center+2.6,1.4,6.12],category="roof")
        _part(parts,f"{prefix}_Vine","Vine",[center-2.9,-4.38,3.0],rotation=(0,0,0),category="detail")
        for z in (0.42,3.54):
            climb_x=center+4.8
            _part(parts,f"{prefix}_Climb_{str(z).replace('.','_')}","Support",
                [climb_x,.15,z],rotation=(0,90,0),category="climb")

    # Four connected facades turn the original perimeter collision into a city
    # block. Each module stays visual-only and faces the playable square.
    styles=(("South",range(-39,40,2),(None,-30.02,0),(0,0,0),"WallBrick"),
            ("North",range(-39,40,2),(None,30.02,0),(0,180,0),"WallBrick"),
            ("West",range(-29,30,2),(-40.02,None,0),(0,90,0),"WallPlaster"),
            ("East",range(-29,30,2),(40.02,None,0),(0,-90,0),"WallPlaster"))
    for edge,along,anchor,rotation,wall in styles:
        for floor in range(3):
            for index,offset in enumerate(along):
                x=anchor[0] if anchor[0] is not None else offset
                y=anchor[1] if anchor[1] is not None else offset
                asset=("WallBrickWindow" if wall=="WallBrick" else "WallWindow") if floor and index%4 in (1,2) else wall
                _part(parts,f"{edge}_{floor}_{index}",asset,[x,y,floor*3.12],rotation=rotation)
        step=5.2
        count=int(math.ceil((80 if edge in ("South","North") else 60)/step))
        for index in range(count):
            offset=-40+(index+.5)*step if edge in ("South","North") else -30+(index+.5)*step
            x=anchor[0] if anchor[0] is not None else offset
            y=anchor[1] if anchor[1] is not None else offset
            _part(parts,f"{edge}_Roof_{index}","RoofFacade",[x,y,9.42],
                rotation=rotation,scale=(.96,.96,1),category="roof")
    for index,(x,y) in enumerate(((-19,-17),(19,-17),(-19,17),(19,17))):
        _part(parts,f"Market_Crate_{index}","Crate",[x,y,.02],category="market")
    _part(parts,"Market_Wagon","Wagon",[18,-12,.02],rotation=(0,-25,0),category="market")
    for index,(x,y,yaw) in enumerate(((-5.7,-4,0),(5.7,-4,0),(-5.7,4,180),(5.7,4,180))):
        _part(parts,f"Climb_Stairs_{index}","Stairs",[x,y,.01],rotation=(0,yaw,0),category="climb")

    names=[p["name"] for p in parts]
    if len(names)!=len(set(names)):raise ValueError("Duplicate Renaissance actor name")
    if len(parts)>720:raise ValueError("Renaissance kit presentation budget exceeded")
    return parts
