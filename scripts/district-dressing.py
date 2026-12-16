"""Deterministic original district ornaments in canonical metres, not gameplay geometry."""
import math

VERSION=2
TONES={
    "Limestone":(.58,.46,.32),"Sandstone":(.36,.26,.17),"Timber":(.115,.065,.037),
    "Iron":(.045,.048,.045),"Ochre":(.49,.26,.065),"Terracotta":(.34,.115,.065),
    "Sage":(.12,.22,.16),"Paving":(.28,.26,.21),"Mortar":(.19,.17,.13)
}

def on_surface(part,box):
    """Every ornament is a thin flush surface overlay, never a new obstacle."""
    a=part["axis"];sign=part["sign"];c=part["center"];s=part["size"]
    b=box["center"];d=box["size"]
    if type(a) is not int or a not in (0,1,2) or type(sign) is not int or sign not in (-1,1) or s[a]>.06:return False
    face=b[a]+sign*d[a]/2
    if abs(c[a]-face)>s[a]/2+.015:return False
    return all(abs(c[i]-b[i])+s[i]/2<=d[i]/2+.00001 for i in range(3) if i!=a)

MARKET_ASSEMBLIES={"awning-stripe","awning-bracket","sign-panel","sign-frame","sign-emblem"}

def transformed_bounds(part):
    center,size,rotation=part.get("center"),part.get("size"),part.get("rotation",(0,0,0))
    if (not isinstance(center,list) or len(center)!=3 or not isinstance(size,list) or len(size)!=3 or
        not isinstance(rotation,(list,tuple)) or len(rotation)!=3 or
        not all(type(v) in (float,int) and math.isfinite(v) for v in center+size+list(rotation))):
        raise ValueError("Invalid visual bounds")
    pitch,yaw,roll=(math.radians(v) for v in rotation)
    cp,sp=math.cos(pitch),math.sin(pitch);cy,sy=math.cos(yaw),math.sin(yaw);cr,sr=math.cos(roll),math.sin(roll)
    matrix=((cy*cp,cy*sp*sr-sy*cr,cy*sp*cr+sy*sr),
            (sy*cp,sy*sp*sr+cy*cr,sy*sp*cr-cy*sr),
            (-sp,cp*sr,cp*cr))
    extent=[sum(abs(matrix[row][col])*size[col]/2 for col in range(3)) for row in range(3)]
    return ([center[i]-extent[i] for i in range(3)],[center[i]+extent[i] for i in range(3)])

def valid_part(part,box,data):
    if not isinstance(part,dict) or not isinstance(data,dict) or part.get("collision") is not False:
        return False
    boxes=data.get("boxes")
    if not isinstance(boxes,list) or not isinstance(box,dict):return False
    index=part.get("box")
    name=part.get("name")
    tone=part.get("tone")
    center,size=part.get("center"),part.get("size")
    if (type(index) is not int or not 0<=index<len(boxes) or boxes[index] is not box or
        not isinstance(tone,str) or tone not in TONES or not isinstance(name,str) or
        not isinstance(center,list) or len(center)!=3 or not isinstance(size,list) or len(size)!=3 or
        not all(type(v) in (float,int) and math.isfinite(v) for v in center+size) or min(size)<=0):
        return False
    if "assembly" not in part:
        return name.startswith("Maskyr_Dress_") and on_surface(part,box)
    assembly=part.get("assembly")
    if (not isinstance(assembly,str) or assembly not in MARKET_ASSEMBLIES or part.get("collision") is not False or
        not name.startswith("Maskyr_Market_")):
        return False
    center,size,rotation=part.get("center"),part.get("size"),part.get("rotation")
    if (not isinstance(center,list) or len(center)!=3 or not isinstance(size,list) or len(size)!=3 or
        not isinstance(rotation,(list,tuple)) or len(rotation)!=3 or
        not all(type(v) in (float,int) and math.isfinite(v) for v in center+size+list(rotation)) or
        min(size)<=0 or max(size)>3 or any(abs(v)>45 for v in rotation)):
        return False
    try:low,high=transformed_bounds(part)
    except (TypeError,ValueError):return False
    bounds=((-40.2,40.2),(-30.2,30.2),(-.5,22.0))
    if any(low[i]<bounds[i][0] or high[i]>bounds[i][1] for i in range(3)):
        return False
    if assembly.startswith("awning") and low[2]<2.05:
        return False
    return True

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
    def add_market(assembly,box_index,center,size,tone,label,rotation):
        p={"name":f"Maskyr_Market_{len(parts):03d}_{label}","box":box_index,
           "center":center,"size":size,"tone":tone,"collision":False,
           "assembly":assembly,"rotation":rotation}
        if not valid_part(p,boxes[box_index],data):
            raise ValueError("Invalid visual-only market detail: "+p["name"])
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
    # Two small market-front modules give the otherwise mirrored blocks a
    # legible street rhythm without adding gameplay collision or map extents.
    for first in (5,19):
        # The two lower front wall panels border the original doorway.
        facade_y=boxes[first+3]["center"][1]-boxes[first+3]["size"][1]/2
        building_x=(boxes[first+3]["center"][0]+boxes[first+4]["center"][0])/2
        for side,wall_index in enumerate((first+3,first+4)):
            window_x=boxes[wall_index]["center"][0]
            awning_width=1.35;stripe_width=awning_width/5
            for stripe in range(5):
                add_market("awning-stripe",wall_index,
                    [window_x-awning_width/2+(stripe+.5)*stripe_width,facade_y-.32,2.52],
                    [stripe_width*.96,.62,.075],
                    ("Terracotta","Ochre","Terracotta","Ochre","Terracotta")[stripe],
                    "AwningStripe",(0,0,10))
            for bracket in (-1,1):
                add_market("awning-bracket",wall_index,
                    [window_x+bracket*.59,facade_y-.15,2.28],
                    [.075,.43,.075],"Timber","AwningBracket",(0,0,34*bracket))
        # One framed guild sign sits over each existing doorway.
        sign_index=first+5
        sign_y=boxes[sign_index]["center"][1]-boxes[sign_index]["size"][1]/2-.025
        sign_z=5.08
        add_market("sign-panel",sign_index,[building_x,sign_y,sign_z],[1.45,.08,.52],
            "Sage" if first==5 else "Ochre","ShopSign",(0,0,0))
        for dz in (-.31,.31):
            add_market("sign-frame",sign_index,[building_x,sign_y-.035,sign_z+dz],
                [1.57,.045,.055],"Limestone","ShopSignFrame",(0,0,0))
        for dx in (-.76,.76):
            add_market("sign-frame",sign_index,[building_x+dx,sign_y-.035,sign_z],
                [.055,.045,.62],"Limestone","ShopSignFrame",(0,0,0))
        add_market("sign-emblem",sign_index,[building_x,sign_y-.07,sign_z],
            [.20,.055,.20],"Terracotta" if first==5 else "Sage","ShopSignEmblem",(0,45,0))
    if len(parts)>448:raise ValueError("Dressing budget exceeded")
    return parts
