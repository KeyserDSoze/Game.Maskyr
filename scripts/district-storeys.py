"""Visual timber treads for the authoritative upper-storey stair paths."""
import math
from pathlib import Path
import runpy

VERSION=2
STEPS=18
flight=runpy.run_path(str(Path(__file__).with_name("district-stair-paths.py")))["flight"]

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    result=[]
    for floor in data["storeys"]:
        a,b=flight(data,floor["surface"])
        dx,dz=b[0]-a[0],b[1]-a[1]
        run=math.hypot(dx,dz)
        if run<3 or abs(dx*dz)>1e-5:raise ValueError("Invalid stair run")
        ux,uz=dx/run,dz/run
        lower=a[2];step=run/STEPS
        for i in range(STEPS):
            x=a[0]+dx*(i+.5)/STEPS
            z=a[1]+dz*(i+.5)/STEPS
            top=lower+(b[2]-lower)*(i+1)/STEPS
            for feature,center,size in (
                ("stair-tread",[x,z,top-.035],[step if ux else 1.28,1.28 if ux else step,.07]),
                ("stair-riser",[x-ux*step/2,z-uz*step/2,top-.14],
                    [.035 if ux else 1.28,1.28 if ux else .035,.19])):
                result.append({"name":f"Storey_{floor['surface']}_{i}_{feature}","surface":floor["surface"],
                    "feature":feature,"center":center,"size":size,"shape":"Cube",
                    "tone":"Timber","rotation":[0,0,0],"collision":False})
    return result
