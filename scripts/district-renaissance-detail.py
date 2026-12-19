"""Original classical stonework for the piazza's sixteen arcade columns."""
import math

VERSION=2

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    columns=sorted((b["center"] for b in data["boxes"]
        if all(abs(a-v)<.01 for a,v in zip(b["size"],(.8,.8,4.5)))),key=lambda p:(p[1],p[0]))
    if len(columns)!=16:raise ValueError("Expected sixteen arcade columns")
    parts=[]
    def add(name,center,size,tone,feature,shape="Cube",yaw=0,pitch=0):
        parts.append({"name":name,"center":center,"size":size,"tone":tone,"feature":feature,
            "shape":shape,"rotation":[pitch,yaw,0],"collision":False})
    for n,(x,z,_) in enumerate(columns):
        # Moulded bases and necking articulate the existing shaft silhouette.
        for j,(height,width,thick) in enumerate(((.32,.90,.08),(.44,.77,.10),(.56,.69,.07),
                                               (3.99,.70,.09),(4.10,.81,.10),(4.21,.91,.08))):
            add(f"Base_{n}_{j}",[x,z,height],[width,width,thick],"Limestone",
                "column-base" if height<1 else "column-capital","Cylinder")
        for j in range(12):
            angle=2*math.pi*j/12
            add(f"Flute_{n}_{j}",[x+.309*math.cos(angle),z+.309*math.sin(angle),2.27],
                [.025,.038,3.14],"Sandstone","column-flute",yaw=360*j/12)
        add(f"Abacus_{n}",[x,z,4.42],[1.16,1.16,.11],"Limestone","column-capital")
    for row in (-17.5,17.5):
        xs=sorted(c[0] for c in columns if abs(c[1]-row)<.01)
        for n,(a,b) in enumerate(zip(xs,xs[1:])):
            if b-a>6.5:continue
            # Narrow mouldings sit on the architrave faces, leaving the street open.
            for side in (-1,1):
                add(f"Frieze_{row}_{n}_{side}",[(a+b)/2,row+side*.405,4.55],
                    [b-a-.5,.05,.26],"Sandstone","frieze")
                count=max(1,int((b-a-.7)/.7))
                for j in range(count):
                    x=a+.35+(j+.5)*(b-a-.7)/count
                    add(f"Rosette_{row}_{n}_{side}_{j}",[x,row+side*.444,4.55],
                        [.14,.026,.14],"Limestone","frieze-rosette",pitch=45)
                    add(f"Boss_{row}_{n}_{side}_{j}",[x,row+side*.46,4.55],
                        [.06,.024,.06],"Sandstone","frieze-boss","Sphere")
    for floor in data.get("storeys",[]):
        x0,z0=floor["min"];x1,z1=floor["max"]
        ceiling=floor["ceiling"];sid=floor["surface"]
        def interior(name,center,size,tone,feature):
            add(f"Interior_{sid}_{name}",center,size,tone,feature)
            parts[-1]["surface"]=sid
        # A continuous moulding follows the wall just below the ceiling.
        for side in (-1,1):
            x=x0 if side<0 else x1
            z=z0 if side<0 else z1
            interior(f"EastWest_{side}",[x-side*.045,(z0+z1)/2,ceiling-.09],
                [.09,z1-z0,.16],"Limestone","wall-cornice")
            interior(f"NorthSouth_{side}",[(x0+x1)/2,z-side*.045,ceiling-.09],
                [x1-x0-.18,.09,.16],"Limestone","wall-cornice")
        # Exposed timber beams span the shorter dimension. Leave the next
        # flight's opening clear where another storey follows.
        along_x=x1-x0<=z1-z0
        lo,hi=(z0,z1) if along_x else (x0,x1)
        above=next((s for s in data["storeys"] if s["block"]==floor["block"] and
                    abs(s["floor"]-floor["floor"]-3.6)<.01),None)
        for n in range(1,int((hi-lo)/2.8)+1):
            u=lo+n*2.8
            if u>hi-.5:continue
            if above:
                nx,nz=above["normal"];a=above["stairFrom"];b=above["stairTo"]
                axis=1 if along_x else 0
                normal=nz if along_x else nx
                v=a[axis]+normal*.5;w=b[axis]-normal*.7
                pad=.8 if abs(normal)<.5 else .1
                if min(v,w)-pad-.15<=u<=max(v,w)+pad+.15:continue
            center=[(x0+x1)/2,u,ceiling-.12] if along_x else [u,(z0+z1)/2,ceiling-.12]
            size=[x1-x0,.18,.22] if along_x else [.18,z1-z0,.22]
            interior(f"Beam_{n}",center,size,"Timber","ceiling-beam")
    return parts
