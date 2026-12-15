"""Deterministic original district ornaments in canonical metres, not gameplay geometry."""
import math

VERSION=1
TONES={
    "Limestone":(.58,.46,.32),"Sandstone":(.36,.26,.17),"Timber":(.115,.065,.037),
    "Iron":(.045,.048,.045),"Ochre":(.49,.26,.065),"Terracotta":(.34,.115,.065),
    "Sage":(.12,.22,.16),"Paving":(.28,.26,.21),"Mortar":(.19,.17,.13)
}

def on_surface(part,box):
    """Every ornament is a thin flush surface overlay, never a new obstacle."""
    a=part["axis"];sign=part["sign"];c=part["center"];s=part["size"]
    b=box["center"];d=box["size"]
    if a not in (0,1,2) or sign not in (-1,1) or s[a]>.06:return False
    face=b[a]+sign*d[a]/2
    if abs(c[a]-face)>s[a]/2+.015:return False
    return all(abs(c[i]-b[i])+s[i]/2<=d[i]/2+.00001 for i in range(3) if i!=a)

def plan(data):
    if data.get("version")!=2 or data.get("map")!="hollow-district-v2-study" or len(data.get("boxes",[]))!=33:
        raise ValueError("Unexpected district layout")
    boxes=data["boxes"]
    for b in boxes:
        for k in ("center","size"):
            v=b.get(k)
            if not isinstance(v,list) or len(v)!=3 or not all(type(n) in (float,int) and math.isfinite(n) and abs(n)<=100 for n in v):
                raise ValueError("Invalid box")
        if min(b["size"])<=0:raise ValueError("Invalid size")
    parts=[]
    def add(i,axis,sign,u,v,w,h,tone,kind,layer=0):
        b=boxes[i];c=b["center"][:];s=[0.,0.,0.]
        axes=[j for j in range(3) if j!=axis]
        c[axis]+=sign*(b["size"][axis]/2+.006+layer*.009)
        s[axis]=.012+layer*.004
        c[axes[0]]+=u;c[axes[1]]+=v;s[axes[0]]=w;s[axes[1]]=h
        p={"name":f"Maskyr_Dress_{len(parts):03d}_{kind}","box":i,"axis":axis,"sign":sign,
           "center":c,"size":s,"tone":tone,"collision":False}
        if not on_surface(p,b):raise ValueError("Off-surface decoration: "+p["name"])
        parts.append(p)
    # Paving inlays are millimetre-thin and clear of the two building footprints.
    for y in (-20,-15,-10,10,15,20):
        for x in (-30,-20,0,20,30):
            add(0,2,1,x,y,4.0,.07,"Mortar","PavingJoint")
            add(0,2,1,x,y+.7,3.8,.08,"Limestone","PavingTrim")
    # Two buildings, each six vertical wall boxes followed by eight floor/roof decks.
    for first in (5,19):
        for i in range(first,first+6):
            b=boxes[i];axis=0 if b["size"][0]<b["size"][1] else 1
            sign=(-1 if i==first else 1) if axis==0 else (1 if i==first+2 else -1)
            u=1-axis;width=b["size"][u];height=b["size"][2]
            for f,tone in ((-.43,"Sandstone"),(-.02,"Limestone"),(.43,"Limestone")):
                add(i,axis,sign,0,f*height,width*.96,.12,tone,"Cornice")
            for edge in (-1,1):
                add(i,axis,sign,edge*(width/2-.09),0,.14,height*.97,"Limestone","Quoin")
            # Shutters/inset panels on solid wall sections only; never imply open passage.
            count=max(1,int(width/2.1))
            for n in range(count):
                x=(n+.5)*width/count-width/2
                panel=min(.75,width/count*.65)
                for z in (-height*.23,height*.23) if height>4 else (0.,):
                    add(i,axis,sign,x,z,panel,1.05,"Timber","Shutter")
                    add(i,axis,sign,x,z+.42,panel*.86,.06,"Iron","ShutterBrace",1)
                    add(i,axis,sign,x,z-.42,panel*.86,.06,"Iron","ShutterBrace",1)
                    add(i,axis,sign,x,z,panel*.09,.94,"Sandstone","ShutterSeam",1)
                    add(i,axis,sign,x,z-.59,panel*1.12,.09,"Limestone","Sill")
            if width>5:
                add(i,axis,sign,width*.34,height*.15,.38,1.3,"Ochre" if first==5 else "Sage","HouseBanner")
                add(i,axis,sign,width*.34,height*.15+.48,.32,.08,"Terracotta","BannerBand",1)
        for i in range(first+10,first+14):
            b=boxes[i];w,d=b["size"][:2]
            for offset in (-.32,0,.32):
                add(i,2,1,0,d*offset,w*.95,.055,"Mortar","RoofJoint")
    if len(parts)>400:raise ValueError("Dressing budget exceeded")
    return parts
