"""Original, collision-free Renaissance finishes on canonical upper-storey surfaces.

Coordinates are metres in the district X/Z plane with height in component 2.
Every part is attached to a verified wall face or ceiling underside.
"""
import math
import runpy
from pathlib import Path

VERSION=1
FRESCO=("PlasterOchre","PlasterRose","PlasterSage")
MAX_PARTS=10000

def wall_faces(floor,boxes):
    """Yield the inward face of each full-height boundary wall segment."""
    for axis,sign,boundary in ((0,1,floor["min"][0]),(0,-1,floor["max"][0]),
                               (1,1,floor["min"][1]),(1,-1,floor["max"][1])):
        tangent=1-axis
        for index,box in enumerate(boxes):
            c,s=box["center"],box["size"]
            if s[axis]>.65 or abs(c[axis]+sign*s[axis]/2-boundary)>.03:continue
            if c[2]-s[2]/2>floor["floor"]+.12 or c[2]+s[2]/2<floor["ceiling"]-.12:continue
            lo=max(floor["min"][tangent],c[tangent]-s[tangent]/2)
            hi=min(floor["max"][tangent],c[tangent]+s[tangent]/2)
            if hi-lo>1.8:yield axis,sign,index,boundary,lo,hi

def ceiling_faces(floor,boxes):
    for index,box in enumerate(boxes):
        c,s=box["center"],box["size"]
        if abs(c[2]-s[2]/2-floor["ceiling"])>.03:continue
        lo=[max(floor["min"][i],c[i]-s[i]/2) for i in (0,1)]
        hi=[min(floor["max"][i],c[i]+s[i]/2) for i in (0,1)]
        if min(hi[i]-lo[i] for i in (0,1))>1.0:yield index,lo,hi

def beam_positions(floor):
    """Positions of the existing transverse ceiling beams."""
    lo,hi=floor["min"],floor["max"]
    axis=0 if hi[0]-lo[0]>=hi[1]-lo[1] else 1
    return axis,[lo[axis]+i*2.8 for i in range(1,int((hi[axis]-lo[axis])/2.8)+1)]

def lanterns(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    result=[]
    for f in data["storeys"]:
        slabs=list(ceiling_faces(f,data["boxes"]))
        if not slabs:continue
        support,lo,hi=max(slabs,key=lambda s:(s[2][0]-s[1][0])*(s[2][1]-s[1][1]))
        axis,beams=beam_positions(f)
        if min(hi[i]-lo[i] for i in (0,1))<2:continue
        for j,t in enumerate((.25,.75)):
            u=lo[axis]+t*(hi[axis]-lo[axis])
            options=[u+delta for delta in (0,.5,-.5,1.,-1.)]
            u=next((v for v in options if lo[axis]+.6<v<hi[axis]-.6
                    and all(abs(v-b)>.4 for b in beams)),None)
            if u is None:continue
            point=[(lo[i]+hi[i])/2 for i in (0,1)]
            point[axis]=u
            result.append({"surface":f["surface"],"support":support,"index":j,
                "center":[*point,f["ceiling"]]})
    return result

def fixtures(data):
    result=[]
    for lamp in lanterns(data):
        x,z,ce=lamp["center"]
        for tag,dz,size,tone,shape in (
            ("mount",-.035,[.30,.30,.07],"Iron","Cylinder"),
            ("stem",-.16,[.035,.035,.23],"Iron","Cylinder"),
            ("cap",-.29,[.32,.32,.08],"Sandstone","Cylinder"),
            ("glass",-.43,[.24,.24,.25],"LanternGlass","Sphere"),
            ("base",-.57,[.25,.25,.06],"Iron","Cylinder")):
            result.append({"name":f"UpperLamp_{lamp['surface']}_{lamp['index']}_{tag}",
                "center":[x,z,ce+dz],"size":size,"tone":tone,"shape":shape,
                "rotation":[0,0,0],"collision":False,"feature":"upper-lamp"})
    return runpy.run_path(str(Path(__file__).with_name("renaissance-lanterns.py")))["dress"](result)

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    parts=[]
    def emit(f,support,axis,sign,center,size,tone,feature,rotation=None,extent=None):
        p={"name":f"Upper_{f['surface']}_{support}_{len(parts)}","surface":f["surface"],
           "support":support,"axis":axis,"sign":sign,"center":center,"size":size,
           "tone":tone,"feature":feature,"shape":"Cube","rotation":rotation or [0,0,0],"collision":False}
        if extent:p["extent"]=extent
        parts.append(p)
        if len(parts)>MAX_PARTS:raise ValueError("Upper interior budget exceeded")

    for f in data["storeys"]:
        fl,ce=f["floor"],f["ceiling"]
        for axis,sign,support,plane,lo,hi in wall_faces(f,data["boxes"]):
            tangent=1-axis
            def wall(a,b,z0,z1,offset,depth,tone,feature,angle=0):
                center=[0.,0.,(z0+z1)/2];size=[0.,0.,z1-z0]
                center[axis]=plane+sign*(offset+depth/2)
                center[tangent]=(a+b)/2
                size[axis]=depth;size[tangent]=b-a
                rotation=[0,0,angle] if axis==0 else [-angle,0,0]
                extent=None
                if angle:
                    extent=list(size)
                    c,s=abs(math.cos(math.radians(angle))),abs(math.sin(math.radians(angle)))
                    extent[tangent]=(b-a)*c+(z1-z0)*s
                    extent[2]=(b-a)*s+(z1-z0)*c
                emit(f,support,axis,sign,center,size,tone,feature,rotation if angle else None,extent)
            # Leave room at corners for the adjoining wall's moulding.
            lo+=.18;hi-=.18
            if hi-lo<1.6:continue
            wall(lo,hi,fl+.04,fl+.18,.002,.055,"Timber","skirting")
            wall(lo,hi,fl+.93,fl+1.04,.002,.065,"Timber","dado")
            wall(lo,hi,ce-.34,ce-.20,.002,.065,"Limestone","cornice")
            count=max(1,int((hi-lo)/2.8))
            pitch=(hi-lo)/count
            for i in range(count):
                a=lo+i*pitch+.10;b=lo+(i+1)*pitch-.10;mid=(a+b)/2
                # Wainscot and fine timber rails below the painted field.
                wall(a,b,fl+.21,fl+.90,.002,.012,"Timber","dado-panel")
                wall(a+.06,b-.06,fl+.27,fl+.83,.015,.008,"PlasterOchre","dado-inset")
                z0,z1=fl+1.30,ce-.54
                if z1-z0<.8:continue
                wall(a,b,z0,z1,.002,.015,"Limestone","frame")
                wall(a+.055,b-.055,z0+.055,z1-.055,.018,.009,
                     FRESCO[(f["block"]+i+axis+(sign<0))%len(FRESCO)],"fresco")
                if (f["block"]+i)%3==0 and b-a>1.8 and z1-z0>1.1:
                    # A painted three-bay arcade, built from shallow geometric
                    # strokes. The openings show the field beneath the paint.
                    r=min(.24,(b-a-.35)/6.5)
                    spring=z0+(z1-z0)*.53
                    wall(mid-3*r-.06,mid+3*r+.06,z0+.16,z0+.21,.029,.009,"Sandstone","fresco-arcade")
                    for j in range(4):
                        u=mid+(2*j-3)*r
                        wall(u-.025,u+.025,z0+.22,spring,.029,.009,"Limestone","fresco-arcade")
                    for bay in (-2,0,2):
                        u=mid+bay*r
                        for j in range(5):
                            theta=(j+.5)*math.pi/5
                            x=u+r*math.cos(theta);z=spring+r*math.sin(theta)
                            length=2*r*math.sin(math.pi/10)*.87
                            wall(x-length/2,x+length/2,z-.018,z+.018,.029,.009,
                                 "Limestone","fresco-arcade",math.degrees(theta)+90)
                    continue
                # A shallow lozenge and paired rules suggest painted geometric ornament.
                z=(z0+z1)/2;d=min(.25,(z1-z0)/3,(b-a)/3)
                wall(mid-d/2,mid+d/2,z-d/2,z+d/2,.029,.009,"Sandstone","inlay",45)
                for side in (-1,1):
                    u=mid+side*(d+.15)
                    wall(u-.07,u+.07,z-.018,z+.018,.029,.009,"Limestone","inlay")
        for support,lo,hi in ceiling_faces(f,data["boxes"]):
            # Longitudinal ribs connect the existing transverse beams.
            # Each segment stays on a supported slab and stops at beam edges.
            lo=[v+.12 for v in lo];hi=[v-.12 for v in hi]
            if min(hi[i]-lo[i] for i in (0,1))<.8:continue
            axis,beams=beam_positions(f)
            cross=1-axis
            def rib(a,b,c,d):
                center=[0.,0.,f["ceiling"]-.045]
                size=[0.,0.,.09]
                center[axis]=(a+b)/2;size[axis]=b-a
                center[cross]=(c+d)/2;size[cross]=d-c
                emit(f,support,2,-1,center,size,"Timber","ceiling-rib")
            edges=[lo[axis]]+[b for b in beams if lo[axis]<b<hi[axis]]+[hi[axis]]
            count=max(1,round((hi[cross]-lo[cross])/3.2))
            for a,b in zip(edges,edges[1:]):
                a+=.12;b-=.12
                if b-a<.25:continue
                for i in range(1,count):
                    u=lo[cross]+(hi[cross]-lo[cross])*i/count
                    rib(a,b,u-.065,u+.065)
    return parts
