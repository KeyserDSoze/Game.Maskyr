"""Visual timber treads for the authoritative upper-storey stair paths."""

VERSION=1
STEPS=18

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    result=[]
    for floor in data["storeys"]:
        nx,nz=floor["normal"]
        start=floor["stairFrom"];end=floor["stairTo"]
        a=(start[0]+nx*.5,start[1]+nz*.5)
        b=(end[0]-nx*1.2,end[1]-nz*1.2)
        lower=floor["floor"]-3.6
        run=(abs(b[0]-a[0])+abs(b[1]-a[1]))/STEPS
        if run<.1:raise ValueError("Invalid stair run")
        for i in range(STEPS):
            x=a[0]+(b[0]-a[0])*(i+.5)/STEPS
            z=a[1]+(b[1]-a[1])*(i+.5)/STEPS
            top=lower+(floor["floor"]-lower)*(i+1)/STEPS
            for feature,center,size in (
                ("stair-tread",[x,z,top-.035],[run if nx else 1.28,1.28 if nx else run,.07]),
                ("stair-riser",[x-nx*run/2,z-nz*run/2,top-.14],
                    [.035 if nx else 1.28,1.28 if nx else .035,.19])):
                result.append({"name":f"Storey_{floor['surface']}_{i}_{feature}","surface":floor["surface"],
                    "feature":feature,"center":center,"size":size,"shape":"Cube",
                    "tone":"Timber","rotation":[0,0,0],"collision":False})
    return result
