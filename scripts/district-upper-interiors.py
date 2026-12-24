"""Original, collision-free timber wainscot and stone cornice on upper-storey walls.

Coordinates are metres in the district X/Z plane with height in component 2.
Every part is attached to a verified wall face.
"""

VERSION=2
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

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    parts=[]
    def emit(f,support,axis,sign,center,size,tone,feature):
        parts.append({"name":f"Upper_{f['surface']}_{support}_{len(parts)}","surface":f["surface"],
           "support":support,"axis":axis,"sign":sign,"center":center,"size":size,
           "tone":tone,"feature":feature,"shape":"Cube","rotation":[0,0,0],"collision":False})
        if len(parts)>MAX_PARTS:raise ValueError("Upper interior budget exceeded")

    for f in data["storeys"]:
        fl,ce=f["floor"],f["ceiling"]
        for axis,sign,support,plane,lo,hi in wall_faces(f,data["boxes"]):
            tangent=1-axis
            def wall(a,b,z0,z1,offset,depth,tone,feature):
                center=[0.,0.,(z0+z1)/2];size=[0.,0.,z1-z0]
                center[axis]=plane+sign*(offset+depth/2)
                center[tangent]=(a+b)/2
                size[axis]=depth;size[tangent]=b-a
                emit(f,support,axis,sign,center,size,tone,feature)
            # Leave room at corners for the adjoining wall's moulding.
            lo+=.18;hi-=.18
            if hi-lo<1.6:continue
            wall(lo,hi,fl+.04,fl+.18,.002,.055,"Timber","skirting")
            wall(lo,hi,fl+.93,fl+1.04,.002,.065,"Timber","dado")
            wall(lo,hi,ce-.34,ce-.20,.002,.065,"Limestone","cornice")
            count=max(1,int((hi-lo)/2.8))
            pitch=(hi-lo)/count
            for i in range(count):
                a=lo+i*pitch+.10;b=lo+(i+1)*pitch-.10
                # Wainscot panels below the painted hanging.
                wall(a,b,fl+.21,fl+.90,.002,.012,"Timber","dado-panel")
                wall(a+.06,b-.06,fl+.27,fl+.83,.015,.008,"PlasterOchre","dado-inset")
    return parts
