"""Dress the authoritative furniture footprints on the upper storeys."""
from pathlib import Path
import runpy

furniture=runpy.run_path(str(Path(__file__).with_name("piazza-dressing.py")))["_furniture"]

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    parts=[]
    for i,item in enumerate(data["storeyFurniture"]):
        x,z,h=item["center"]
        floor=h-item["size"][2]/2
        furniture(parts,f"StoreyFurniture_{item['surface']}_{i}",item["kind"],x,z,item["yaw"],floor)
    return parts
