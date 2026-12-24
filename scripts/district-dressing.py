"""Deterministic original district ornaments in canonical metres, not gameplay geometry."""
import math

VERSION=3
TONES={
    "Limestone":(.58,.46,.32),"Sandstone":(.36,.26,.17),"Timber":(.115,.065,.037),
    "Iron":(.045,.048,.045),"Ochre":(.49,.26,.065),"Terracotta":(.34,.115,.065),
    "Sage":(.12,.22,.16),"Paving":(.28,.26,.21),"Mortar":(.19,.17,.13),
    "PlasterCream":(.69,.57,.41),"PlasterOchre":(.58,.34,.15),
    "PlasterRose":(.55,.28,.21),"PlasterSage":(.32,.42,.31),
    "RoofTile":(.36,.12,.07),"Water":(.055,.16,.13),"LanternGlass":(.80,.48,.19),
    "PietraSerena":(.27,.29,.30),"Azzurrite":(.035,.085,.24),"Flame":(.9,.45,.1),"Cotto":(.95,.9,.86),
    "PiazzaWarm":(.80,.72,.60),"PiazzaPale":(.85,.77,.65),"PiazzaShade":(.76,.69,.59)
}

def on_surface(part,box):
    """Every ornament is a thin flush surface overlay, never a new obstacle."""
    a=part["axis"];sign=part["sign"];c=part["center"];s=part["size"]
    b=box["center"];d=box["size"]
    if type(a) is not int or a not in (0,1,2) or type(sign) is not int or sign not in (-1,1) or s[a]>.06:return False
    face=b[a]+sign*d[a]/2
    if abs(c[a]-face)>s[a]/2+.05:return False
    return all(abs(c[i]-b[i])+s[i]/2<=d[i]/2+.00001 for i in range(3) if i!=a)

MARKET_ASSEMBLIES={"awning-stripe","awning-bracket","sign-panel","sign-frame","sign-emblem"}
CITY_ASSEMBLIES={"fountain-basin","fountain-water","fountain-pedestal","fountain-column",
    "fountain-bowl","fountain-finial","lamp-base","lamp-post","lamp-globe","lamp-cap",
    "balcony-shelf","balcony-bracket","balcony-rail","window-frame"}
CITY_SHAPES={"Cube","Cylinder","Sphere","Cone"}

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
        allowed={"name","box","axis","sign","center","size","tone","collision","feature","zone","building"}
        return set(part).issubset(allowed) and name.startswith("Maskyr_Dress_") and on_surface(part,box)
    assembly=part.get("assembly")
    if not isinstance(assembly,str) or part.get("collision") is not False:
        return False
    if assembly in MARKET_ASSEMBLIES:
        if not name.startswith("Maskyr_Market_"):return False
        rotation=part.get("rotation")
        if (not isinstance(rotation,(list,tuple)) or len(rotation)!=3 or
            not all(type(v) in (float,int) and math.isfinite(v) for v in center+size+list(rotation)) or
            max(size)>3 or any(abs(v)>45 for v in rotation)):
            return False
        try:low,high=transformed_bounds(part)
        except (TypeError,ValueError):return False
        bounds=((-40.2,40.2),(-30.2,30.2),(-.5,22.0))
        if any(low[i]<bounds[i][0] or high[i]>bounds[i][1] for i in range(3)):
            return False
        return not assembly.startswith("awning") or low[2]>=2.05
    if assembly not in CITY_ASSEMBLIES or not name.startswith("Maskyr_City_"):
        return False
    shape=part.get("shape")
    if (part.get("feature")!=assembly or part.get("zone")!="piazza-del-mercato" or
        not isinstance(shape,str) or shape not in CITY_SHAPES or max(size)>5):
        return False
    rotation=part.get("rotation",(0,0,0))
    if not isinstance(rotation,(list,tuple)) or len(rotation)!=3:
        return False
    try:low,high=transformed_bounds(part)
    except (TypeError,ValueError):return False
    if any(abs(v)>45 for v in rotation):return False
    bounds=((-40.2,40.2),(-30.2,30.2),(-.5,18.0))
    return all(low[i]>=bounds[i][0] and high[i]<=bounds[i][1] for i in range(3))

def valid_plan(parts,data):
    """Reject duplicate labels, malformed pieces and any gameplay collision."""
    if not isinstance(parts,list) or not isinstance(data,dict) or not isinstance(data.get("boxes"),list):
        return False
    names=set()
    for part in parts:
        if not isinstance(part,dict):return False
        name=part.get("name")
        if not isinstance(name,str) or name in names:return False
        index=part.get("box")
        if type(index) is not int or not 0<=index<len(data["boxes"]):return False
        if not valid_part(part,data["boxes"][index],data):return False
        names.add(name)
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
    def add(i,axis,sign,u,v,w,h,tone,kind,layer=0,zone=None,building=None):
        b=boxes[i];c=b["center"][:];s=[0.,0.,0.]
        axes=[j for j in range(3) if j!=axis]
        c[axis]+=sign*(b["size"][axis]/2+.006+layer*.009)
        s[axis]=.012+layer*.004
        c[axes[0]]+=u;c[axes[1]]+=v;s[axes[0]]=w;s[axes[1]]=h
        p={"name":f"Maskyr_Dress_{len(parts):03d}_{kind}","box":i,"axis":axis,"sign":sign,
           "center":c,"size":s,"tone":tone,"collision":False,"feature":kind}
        if zone:p["zone"]=zone
        if building:p["building"]=building
        if not on_surface(p,b):raise ValueError("Off-surface decoration: "+p["name"])
        parts.append(p)
    def add_market(assembly,box_index,center,size,tone,label,rotation):
        p={"name":f"Maskyr_Market_{len(parts):03d}_{label}","box":box_index,
           "center":center,"size":size,"tone":tone,"collision":False,
           "assembly":assembly,"feature":assembly,"zone":"market-frontage","rotation":rotation}
        if not valid_part(p,boxes[box_index],data):
            raise ValueError("Invalid visual-only market detail: "+p["name"])
        parts.append(p)
    def add_city(assembly,center,size,tone,label,shape="Cube",rotation=(0,0,0),box_index=0,building=None):
        p={"name":f"Maskyr_City_{len(parts):03d}_{label}","box":box_index,
           "center":center,"size":size,"tone":tone,"collision":False,
           "assembly":assembly,"feature":assembly,"shape":shape,"rotation":rotation,
           "zone":"piazza-del-mercato"}
        if building:p["building"]=building
        if not valid_part(p,boxes[box_index],data):
            raise ValueError("Invalid visual-only city prop: "+p["name"])
        parts.append(p)
    def add_window_frame(box_index,axis,sign,u,z,width,height,building,label):
        b=boxes[box_index];tangent=1-axis
        face=b["center"][axis]+sign*b["size"][axis]/2
        center=[0.,0.,z];center[axis]=face+sign*.07;center[tangent]=u
        size=[0.,0.,height];size[axis]=.14;size[tangent]=width
        add_city("window-frame",center,size,"Limestone",label,box_index=box_index,building=building)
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
    # Piazza del Mercato: flush stone streets connect the existing storefronts
    # to the four edges without changing authoritative movement geometry.
    zone="piazza-del-mercato"
    for x in (-28,28):
        add(0,2,1,x,0,4.2,54,"Sandstone","StreetSurface",zone=zone)
        for offset in (-2.2,2.2):
            add(0,2,1,x+offset,0,.16,54,"Limestone","StreetCurb",2,zone)
    for y in (-24,24):
        add(0,2,1,0,y,72,4.2,"Sandstone","StreetSurface",1,zone)
        for offset in (-2.2,2.2):
            add(0,2,1,0,y+offset,72,.16,"Limestone","StreetCurb",2,zone)
    # Double stone borders identify the walkable square between the housing row
    # and the north road. A slight layer separation prevents coplanar overlap.
    for y in (5,21):add(0,2,1,0,y,24,.16,"Limestone","PiazzaBorder",zone=zone)
    for x in (-12,12):add(0,2,1,x,13,.16,16,"Limestone","PiazzaBorder",1,zone)
    for y in (6.2,19.8):add(0,2,1,0,y,21.6,.12,"Mortar","PiazzaBorder",1,zone)
    for x in (-10.8,10.8):add(0,2,1,x,13,.12,13.6,"Mortar","PiazzaBorder",2,zone)

    # Four distinct painted palazzi turn the perimeter collision wall into a
    # continuous city backdrop. Openings are visual only; canonical house doors
    # and their traversals stay the only accessible buildings in this study.
    facades=(
        {"name":"WestPalazzo","box":1,"axis":0,"sign":1,"along":-12,"width":14,"plaster":"PlasterOchre","door":-1.4,"balcony":False},
        {"name":"EastPalazzo","box":2,"axis":0,"sign":-1,"along":12,"width":14,"plaster":"PlasterRose","door":1.4,"balcony":False},
        {"name":"SouthPalazzo","box":3,"axis":1,"sign":1,"along":-20,"width":16,"plaster":"PlasterCream","door":1.4,"balcony":True},
        {"name":"NorthPalazzo","box":4,"axis":1,"sign":-1,"along":20,"width":16,"plaster":"PlasterSage","door":-1.4,"balcony":True}
    )
    for house in facades:
        i,axis,sign=house["box"],house["axis"],house["sign"]
        along,width,building=house["along"],house["width"],house["name"]
        add(i,axis,sign,along,-.8,width-.2,16,house["plaster"],"TownhouseFacade",zone=zone,building=building)
        for z in (4.7,9.8):
            add(i,axis,sign,along,z-9,width,.2,"Limestone","TownhouseFloorBand",1,zone,building)
        for edge in (-1,1):
            add(i,axis,sign,along+edge*(width/2-.16),-.8,.24,15.8,"Limestone","TownhousePilaster",1,zone,building)
        # Two upper floors, each with a stone reveal, timber shutters, sill and lintel.
        windows=[]
        for z in (6.6,11.7):
            for dx in (-width*.24,width*.24):
                u=along+dx;windows.append((u,z))
                add(i,axis,sign,u,z-9,1.15,1.7,"Iron","TownhouseWindow",2,zone,building)
                for shutter in (-1,1):
                    add(i,axis,sign,u+shutter*.72,z-9,.31,1.8,"Timber","TownhouseShutter",3,zone,building)
                add(i,axis,sign,u,z-9-.98,1.9,.16,"Limestone","TownhouseSill",4,zone,building)
        # Protruding stone reveals add real relief around the printed window panels.
        for u,z in windows:
            for edge in (-1,1):
                add_window_frame(i,axis,sign,u+edge*.98,z,.12,1.9,building,"WindowFrameJamb")
            add_window_frame(i,axis,sign,u,z+.99,2.1,.14,building,"WindowFrameLintel")
        door_u=along+house["door"]
        add(i,axis,sign,door_u,1.75-9,1.45,3.5,"Timber","TownhouseDoor",2,zone,building)
        for jamb in (-1,1):
            add(i,axis,sign,door_u+jamb*.83,1.78-9,.16,3.56,"Limestone","TownhouseDoorFrame",3,zone,building)
        add(i,axis,sign,door_u,3.62-9,1.85,.2,"Limestone","TownhouseDoorFrame",3,zone,building)
        add(i,axis,sign,along,16.1-9,width+.2,.55,"RoofTile","TownhouseRoof",1,zone,building)
        for tile in range(3):
            tile_width=(width-.8)/3
            tile_u=along-width/2+.4+tile_width*(tile+.5)
            add(i,axis,sign,tile_u,16.55-9,tile_width*.92,.28,"RoofTile","RoofTile",2,zone,building)
        if house["balcony"]:
            # One wrought-iron balcony on the lower upper-floor window.
            window_u,window_z=windows[0]
            b=boxes[i];face=b["center"][axis]+sign*b["size"][axis]/2
            depth=.55;shelf_z=window_z-1.05
            shelf_center=[0.,0.,shelf_z]
            shelf_center[axis]=face+sign*depth/2
            tangent=1-axis
            shelf_center[tangent]=window_u
            shelf_size=[.0,.0,.14];shelf_size[tangent]=2.2;shelf_size[axis]=depth
            add_city("balcony-shelf",shelf_center,shelf_size,"Limestone","BalconyShelf",box_index=i,building=building)
            bracket_size=[.0,.0,.42];bracket_size[axis]=.13;bracket_size[tangent]=.13
            for offset in (-.82,.82):
                bracket_center=shelf_center[:]
                bracket_center[tangent]+=offset
                bracket_center[axis]=face+sign*.22
                bracket_center[2]=shelf_z+.24
                add_city("balcony-bracket",bracket_center,bracket_size,"Timber","BalconyBracket",box_index=i,building=building)
            rail_center=shelf_center[:]
            rail_center[axis]+=sign*(depth/2-.04)
            rail_center[2]=shelf_z+.42
            rail_size=[.0,.0,.1];rail_size[tangent]=2.1;rail_size[axis]=.08
            add_city("balcony-rail",rail_center,rail_size,"Iron","BalconyRail",box_index=i,building=building)

    # A shallow sculptural fountain is placed in the north square, clear of the
    # four authored player spawns and the south-side civilian market circuit.
    fountain=(0,13)
    add_city("fountain-basin",[fountain[0],fountain[1],.10],[2.8,2.8,.18],"Limestone","FountainBasin","Cylinder")
    add_city("fountain-water",[fountain[0],fountain[1],.20],[2.42,2.42,.035],"Water","FountainWater","Cylinder")
    add_city("fountain-pedestal",[fountain[0],fountain[1],.40],[.78,.78,.38],"Sandstone","FountainPedestal","Cylinder")
    add_city("fountain-column",[fountain[0],fountain[1],1.02],[.40,.40,.92],"Limestone","FountainColumn","Cylinder")
    add_city("fountain-bowl",[fountain[0],fountain[1],1.58],[1.35,1.35,.20],"Limestone","FountainBowl","Cone")
    add_city("fountain-finial",[fountain[0],fountain[1],1.82],[.28,.28,.28],"RoofTile","FountainFinial","Sphere")
    # Four low-intensity-looking historic fixtures mark the square corners.
    for x in (-9.4,9.4):
        for y in (7.4,18.6):
            add_city("lamp-base",[x,y,.08],[.34,.34,.16],"Iron","LampBase","Cylinder")
            add_city("lamp-post",[x,y,1.62],[.12,.12,3.0],"Iron","LampPost","Cylinder")
            add_city("lamp-globe",[x,y,3.30],[.38,.38,.38],"PlasterCream","LampGlobe","Sphere")
            add_city("lamp-cap",[x,y,3.66],[.50,.50,.30],"RoofTile","LampCap","Cone")
    if len(parts)>640:raise ValueError("Dressing budget exceeded")
    if not valid_plan(parts,data):raise ValueError("Invalid visual-only district plan")
    return parts
