"""The noble house on the piazza: facade, pitched roof, terrace, stairs and furnished rooms.

Everything follows the authored palazzo geometry. These parts are visual only;
walls, openings, furniture collision and access belong to the district rules.
"""
import math
from pathlib import Path
import runpy

lanterns=runpy.run_path(str(Path(__file__).with_name("renaissance-lanterns.py")))["dress"]
VERSION=1
WALL=.2

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    house=data.get("palazzo")
    if not house:raise ValueError("Palazzo layout required")
    index=next(i for i,b in enumerate(data["buildings"]) if b["kind"]=="palazzo")
    (x0,z0),(x1,z1)=house["min"],house["max"]
    upper,roof=house["upper"],house["roof"]
    cx=(x0+x1)/2
    door_x,door_half,door_height=house["door"]
    windows=[w for w in data.get("windows",[]) if w["block"]==index]
    lower,shaft=house["lowerStairwell"],house["upperStairwell"]
    parts=[]

    def add(tag,feature,center,size,tone,shape="Cube",rotation=(0,0,0)):
        if min(size)<=1e-4:return
        parts.append({"name":f"Palazzo_{tag}_{len(parts)}","feature":feature,
            "center":[round(v,4) for v in center],"size":[round(v,4) for v in size],
            "tone":tone,"shape":shape,"rotation":[round(v,3) for v in rotation],"collision":False})

    def box(tag,feature,ax,bx,az,bz,lo,hi,tone,shape="Cube"):
        add(tag,feature,[(ax+bx)/2,(az+bz)/2,(lo+hi)/2],[bx-ax,bz-az,hi-lo],tone,shape)

    def cut(rect,holes):
        result=[rect]
        for a,b,c,d in holes:
            pieces=[]
            for l,r,lo,hi in result:
                if min(r,b)-max(l,a)<=1e-5 or min(hi,d)-max(lo,c)<=1e-5:
                    pieces.append((l,r,lo,hi));continue
                m,n=max(l,a),min(r,b)
                pieces.extend(((l,m,lo,hi),(n,r,lo,hi),(m,n,lo,max(lo,c)),(m,n,min(hi,d),hi)))
            result=[p for p in pieces if p[1]-p[0]>.01 and p[3]-p[2]>.01]
        return result

    # The four outer faces: tangent range, wall plane, outward direction and openings.
    faces={}
    for name,normal,plane,lo,hi,along_x in (("front",(0,-1),z0,x0,x1,True),("back",(0,1),z1,x0,x1,True),
            ("west",(-1,0),x0,z0,z1,False),("east",(1,0),x1,z0,z1,False)):
        openings=[(w["x" if along_x else "z"]-.75,w["x" if along_x else "z"]+.75,w["floor"]+.8,w["floor"]+2.9)
            for w in windows if tuple(w["normal"])==normal]
        openings+=[(p["x" if along_x else "z"]-p["width"]/2,p["x" if along_x else "z"]+p["width"]/2,
            p["sill"],p["sill"]+p["height"]) for p in house["panes"] if tuple(p["normal"])==normal]
        if name=="front":openings.append((door_x-door_half,door_x+door_half,0,door_height))
        faces[name]=(plane,normal[1] if along_x else normal[0],lo,hi,along_x,openings)

    def skin(face,tag,feature,a,b,lo,hi,depth,thick,tone,holes=True,shape="Cube",inward=False):
        """A slab on a face. Depth is measured from the wall surface toward open air."""
        plane,sign,_,_,along_x,openings=faces[face]
        if inward:plane-=sign*WALL;sign=-sign
        at=plane+sign*(depth+thick/2)
        for n,(l,r,bottom,top) in enumerate(cut((a,b,lo,hi),openings if holes else [])):
            center=[(l+r)/2,at,(bottom+top)/2] if along_x else [at,(l+r)/2,(bottom+top)/2]
            size=[r-l,thick,top-bottom] if along_x else [thick,r-l,top-bottom]
            add(f"{face}_{tag}_{n}",feature,center,size,tone,shape)

    # Rusticated ground storey, painted noble floor, stone courses and corners.
    for face,(plane,sign,lo,hi,along_x,_) in faces.items():
        skin(face,"plinth","rustication",lo-.1,hi+.1,0,.45,0,.14,"Sandstone")
        if face=="back":
            skin(face,"render","plaster",lo,hi,.45,upper-.15,0,.03,"PlasterCream")
        else:
            course=0;bottom=.45
            while bottom<upper-.3:
                top=min(bottom+.42,upper-.15)
                width=1.15 if course%2 else .85
                u=lo-(width/2 if course%2 else 0)
                block=0
                while u<hi:
                    skin(face,f"ashlar{course}_{block}","rustication",max(lo,u)+.02,min(hi,u+width)-.02,
                        bottom+.02,top-.02,0,.09 if (course+block)%3 else .12,
                        "Sandstone" if (course+block)%4 else "Limestone")
                    u+=width;block+=1
                skin(face,f"joint{course}","rustication",lo,hi,bottom,top,0,.03,"Mortar")
                bottom=top;course+=1
        skin(face,"stringcourse","course",lo-.18,hi+.18,upper-.15,upper,0,.2,"Limestone")
        skin(face,"sillcourse","course",lo-.08,hi+.08,upper+.68,upper+.8,0,.1,"Sandstone")
        skin(face,"noble","plaster",lo,hi,upper,roof-.42,0,.035,"PlasterOchre")
        skin(face,"frieze","cornice",lo-.1,hi+.1,roof-.42,roof-.24,0,.14,"Sandstone")
        skin(face,"cornice","cornice",lo-.28,hi+.28,roof-.24,roof-.08,0,.32,"Limestone")
        for edge,direction in ((lo,1),(hi,-1)):
            level=upper+.02;n=0
            while level+.4<roof-.42:
                width=.62 if n%2 else .42
                a,b=sorted((edge+direction*.01,edge+direction*width))
                skin(face,f"quoin{n}_{direction}","corner-stone",a,b,level,level+.37,0,.08,"Limestone")
                level+=.43;n+=1

    # Deep timber eaves along the two long fronts, parted where climbers come over.
    climbs=[l["path"][0][0] for l in data["links"] if l["to"]==13 and l["kind"]=="climb" and l["path"][0][1]>z1]
    for face in ("front","back"):
        u=x0+.2;n=0
        while u<x1-.1:
            if face=="front" or all(abs(u-c)>.6 for c in climbs):
                skin(face,f"rafter{n}","eaves",u-.06,u+.06,roof-.08,roof+.06,0,.55,"Timber",holes=False)
            u+=.6;n+=1

    # Stone window surrounds with a pediment and open shutters.
    for w in windows:
        face=next(k for k,v in faces.items() if tuple(w["normal"])==((0,v[1]) if v[4] else (v[1],0)))
        along_x=faces[face][4]
        u=w["x" if along_x else "z"];floor=w["floor"];key=f"window{w['id']}"
        for side in (-1,1):
            skin(face,f"{key}_jamb{side}","window-frame",u+side*.82-.07,u+side*.82+.07,floor+.8,floor+2.9,.035,.12,"Limestone",holes=False)
            a,b=sorted((u+side*.93,u+side*1.36))
            if a>faces[face][2]+.05 and b<faces[face][3]-.05:
                skin(face,f"{key}_shutter{side}","shutter",a,b,floor+.84,floor+2.86,.04,.06,"ShutterGreen",holes=False)
                for h in (1.15,1.85,2.55):
                    skin(face,f"{key}_batten{side}_{h}","shutter",a+.03,b-.03,floor+h,floor+h+.07,.1,.03,"ShutterBrown",holes=False)
        skin(face,f"{key}_sill","window-frame",u-.98,u+.98,floor+.66,floor+.8,.035,.22,"Limestone",holes=False)
        skin(face,f"{key}_lintel","window-frame",u-.92,u+.92,floor+2.9,floor+3.06,.035,.18,"Sandstone",holes=False)
        plane,sign=faces[face][0],faces[face][1]
        for side in (-1,1):
            tangent=u+side*.44;depth=plane+sign*.14
            center=[tangent,depth,floor+3.2] if along_x else [depth,tangent,floor+3.2]
            size=[.98,.18,.09] if along_x else [.18,.98,.09]
            rotation=(-side*14,0,0) if along_x else (0,0,side*14)
            add(f"{face}_{key}_rake{side}","pediment",center,size,"Limestone",rotation=rotation)
            skin(face,f"{key}_casing{side}","window-frame",u+side*.82-.07,u+side*.82+.07,floor+.8,floor+2.9,.035,.06,"Timber",holes=False,inward=True)
        skin(face,f"{key}_board","window-frame",u-.92,u+.92,floor+.7,floor+.8,.035,.16,"Timber",holes=False,inward=True)
        skin(face,f"{key}_head","window-frame",u-.92,u+.92,floor+2.9,floor+3.0,.035,.09,"Timber",holes=False,inward=True)

    # Barred ground-floor windows: iron and stone outside, lit leaded glass and timber inside.
    for n,p in enumerate(house["panes"]):
        face=next(k for k,v in faces.items() if tuple(p["normal"])==((0,v[1]) if v[4] else (v[1],0)))
        u=p["x" if faces[face][4] else "z"];half=p["width"]/2;low=p["sill"];high=low+p["height"];key=f"ground{n}"
        skin(face,key+"_glass","grille",u-half,u+half,low,high,-.08,.02,"WindowGlass",holes=False)
        skin(face,key+"_daylight","daylight",u-half,u+half,low,high,-.12,.02,"WindowDaylight",holes=False)
        for bar in (-.3,-.1,.1,.3):
            skin(face,f"{key}_bar{bar}","grille",u+bar-.018,u+bar+.018,low-.05,high+.05,.05,.035,"Iron",holes=False)
        for h in (low+.35,high-.35):
            skin(face,f"{key}_rail{h:.2f}","grille",u-half,u+half,h,h+.035,.08,.03,"Iron",holes=False)
        for side in (-1,1):
            jamb=u+side*(half+.08)
            skin(face,f"{key}_jamb{side}","grille",jamb-.08,jamb+.08,low-.1,high+.1,.09,.12,"Limestone",holes=False)
            corbel=u+side*(half-.05)
            skin(face,f"{key}_corbel{side}","grille",corbel-.08,corbel+.08,low-.6,low-.2,.09,.16,"Limestone",holes=False)
            skin(face,f"{key}_casing{side}","window-frame",jamb-.07,jamb+.07,low,high,.035,.07,"Timber",holes=False,inward=True)
        skin(face,key+"_sill","grille",u-half-.18,u+half+.18,low-.22,low-.08,.09,.24,"Limestone",holes=False)
        skin(face,key+"_head","grille",u-half-.18,u+half+.18,high+.08,high+.24,.09,.2,"Limestone",holes=False)
        skin(face,key+"_board","window-frame",u-half-.15,u+half+.15,low-.1,low,.035,.2,"Limestone",holes=False,inward=True)
        skin(face,key+"_lintel","window-frame",u-half-.15,u+half+.15,high,high+.12,.035,.09,"Timber",holes=False,inward=True)
        # The lead cross stands just in front of the lit glass.
        skin(face,key+"_mullion","window-frame",u-.02,u+.02,low,high,-.14,.015,"Timber",holes=False)
        skin(face,key+"_transom","window-frame",u-half,u+half,low+.72,low+.76,-.14,.015,"Timber",holes=False)

    # Carved portal, family arms and two door lanterns.
    for side in (-1,1):
        x=door_x+side*(door_half+.24)
        skin("front",f"portalBase{side}","portal",x-.3,x+.3,0,.55,.06,.3,"Sandstone",holes=False)
        add(f"portalColumn{side}","portal",[x,z0-.24,1.75],[.3,.3,2.4],"Limestone","Cylinder")
        skin("front",f"portalCap{side}","portal",x-.29,x+.29,2.93,3.12,.06,.36,"Limestone",holes=False)
        lantern=door_x+side*(door_half+.85)
        skin("front",f"doorArm{side}","portal",lantern-.03,lantern+.03,2.62,2.68,.1,.34,"Iron",holes=False)
        add(f"doorLantern{side}","wall-lantern",[lantern,z0-.42,2.42],[.24,.24,.34],"LanternGlass","Sphere")
        add(f"doorLanternCap{side}","portal",[lantern,z0-.42,2.66],[.32,.32,.14],"Iron","Cone")
    for j in range(11):
        t=math.pi*(j+.5)/11
        x=door_x+(door_half+.22)*math.cos(t);h=door_height+.02+.24*math.sin(t)
        pitch=math.degrees(math.atan2(-.24*math.cos(t),(door_half+.22)*math.sin(t)))
        add(f"arch{j}","portal",[x,z0-.22,h],[.44,.3,.2],"Limestone" if j%2 else "Sandstone",rotation=(pitch,0,0))
    add("armsShield","crest",[door_x,z0-.4,door_height+.06],[.52,.14,.46],"Terracotta","Sphere")
    add("armsBoss","crest",[door_x,z0-.49,door_height+.08],[.18,.08,.2],"Ochre","Sphere")
    # The leaves are 2.4 m tall: a barred timber panel closes the rest of the opening.
    box("transom","transom",door_x-door_half,door_x+door_half,z0+.06,z0+.14,2.42,door_height,"Timber")
    box("transomRail","transom",door_x-door_half,door_x+door_half,z0+.02,z0+.18,2.42,2.5,"Sandstone")
    for n in range(9):
        x=door_x-door_half+.24+n*(door_half*2-.48)/8
        box(f"transomBar{n}","transom",x-.018,x+.018,z0+.02,z0+.06,2.5,door_height,"Iron")
    box("threshold","portal",door_x-door_half,door_x+door_half,z0-.16,z0+WALL+.04,0,.03,"Sandstone")

    # Pitched tiled roof over the front of the house, open terrace behind it.
    # The rear eave stops early enough for a head climbing the roof stair.
    eave_front,ridge_z,eave_back=z0-.45,z0+2.2,z0+4.4
    rise=1.6
    for side,a,b,direction in (("front",eave_front,ridge_z,-1),("back",ridge_z,eave_back,1)):
        middle=(a+b)/2;roll=direction*math.degrees(math.atan2(rise,b-a));slope=math.hypot(rise,b-a)
        add(f"roof_{side}","pitched-roof",[cx,middle,roof+rise/2],[x1-x0+.6,slope,.12],"RoofTile",rotation=(0,0,roll))
        x=x0-.2;n=0
        while x<=x1+.2:
            add(f"tileRib_{side}{n}","roof-tile",[x,middle,roof+rise/2+.09],[.13,slope,.09],"Terracotta",rotation=(0,0,roll))
            x+=.42;n+=1
    add("ridge","pitched-roof",[cx,ridge_z,roof+rise+.08],[x1-x0+.7,.3,.2],"Terracotta")
    for n in range(int(rise/.2)):
        low=roof+n*.2
        part=(n+1)*.2/rise
        for x in (x0+WALL/2,x1-WALL/2):
            a,b=eave_front+(ridge_z-eave_front)*part,eave_back-(eave_back-ridge_z)*part
            if b-a>.05:box(f"gable{n}","gable",x-WALL/2,x+WALL/2,a,b,low,low+.2,"PlasterOchre")

    def floor_grid(tag,feature,height,step_x,step_z,tones,holes,bounds):
        ax,bx,az,bz=bounds;row=0;z=az
        while z<bz-.01:
            x=ax-(step_x/2 if step_x>1.5 and row%2 else 0);col=0
            while x<bx-.01:
                rect=(max(ax,x)+.008,min(bx,x+step_x)-.008,z+.008,min(bz,z+step_z)-.008)
                for n,(a,b,c,d) in enumerate(cut(rect,holes)):
                    box(f"{tag}{row}_{col}_{n}",feature,a,b,c,d,height,height+.012,tones[(row+col)%len(tones)])
                x+=step_x;col+=1
            z+=step_z;row+=1

    inner=(x0+WALL,x1-WALL,z0+WALL,z1-WALL)
    floor_grid("cotto","floor",.002,.62,.62,("Terracotta","PiazzaWarm"),[],inner)
    floor_grid("plank","floor",upper+.002,2.4,.26,("FloorOak","FloorOakLight","FloorOakDark"),[tuple(lower)],inner)
    floor_grid("terrace","terrace",roof+.002,.7,.7,("PiazzaWarm","PiazzaShade"),[tuple(shaft)],
        (x0+WALL,x1-WALL,eave_back,z1-WALL))

    # Plastered rooms, painted by use, with a dado and a moulding.
    ceilings={0:upper-WALL,upper:roof-WALL}
    for floor,tone,dado in ((0,"PlasterCream","Sandstone"),(upper,"PlasterRose","Timber")):
        top=ceilings[floor]
        for face,(plane,sign,lo,hi,along_x,_) in faces.items():
            a,b=lo+WALL,hi-WALL
            skin(face,f"inner{floor}","inner-wall",a,b,floor,top,0,.02,tone,inward=True)
            skin(face,f"dado{floor}","inner-wall",a,b,floor,floor+.75,.02,.015,dado,inward=True)
            skin(face,f"moulding{floor}","inner-wall",a,b,top-.16,top,.02,.05,"Limestone",inward=True)
    for n,p in enumerate(house["partitions"]):
        (x,z,h),(sx,sz,sh)=p["center"],p["size"];floor=h-sh/2
        tone="PlasterCream" if floor<1 else "PlasterSage" if x<cx else "PlasterOchre"
        for side in (-1,1):
            face=x+side*(sx/2+.01)
            box(f"partition{n}_{side}","inner-wall",face-.01,face+.01,z-sz/2,z+sz/2,floor,floor+sh,tone)
            box(f"partitionDado{n}_{side}","inner-wall",face+side*.01-.008,face+side*.01+.008,z-sz/2,z+sz/2,floor,floor+.75,"Timber")
    # Timber door cases where a partition leaves a doorway.
    walls={}
    for p in house["partitions"]:
        (x,z,h),(sx,sz,sh)=p["center"],p["size"]
        walls.setdefault((round(x,2),round(h-sh/2,2)),[]).append((z-sz/2,z+sz/2))
    for n,((x,floor),spans) in enumerate(sorted(walls.items())):
        spans.sort()
        for (_,end),(start,_) in zip(spans,spans[1:]):
            for z in (end+.04,start-.04):
                box(f"doorJamb{n}","door-case",x-.15,x+.15,z-.04,z+.04,floor,floor+2.45,"Timber")
            box(f"doorLintel{n}","door-case",x-.16,x+.16,end,start,floor+2.45,floor+2.62,"Timber")
            box(f"doorCrown{n}","door-case",x-.19,x+.19,end-.08,start+.08,floor+2.62,floor+2.7,"Ochre")

    # Beamed ceilings, leaving the stair wells open.
    for floor,hole in ((0,lower),(upper,shaft)):
        h=ceilings[floor];z=z0+.8;n=0
        while z<z1-.4:
            for k,(a,b,c,d) in enumerate(cut((x0+WALL,x1-WALL,z-.08,z+.08),[tuple(hole)])):
                box(f"beam{floor}_{n}_{k}","ceiling",a,b,c,d,h-.14,h,"Timber")
            z+=1.15;n+=1

    # Tapestries and portraits on solid walls, clear of openings.
    def hanging(tag,axis_x,plane,sign,u,h,width,height,tone,figure):
        def panel(name,w,hh,offset,depth,colour,shape="Cube",du=0,dh=0):
            at=plane+sign*(offset+depth/2)
            center=[at,u+du,h+dh] if axis_x else [u+du,at,h+dh]
            size=[depth,w,hh] if axis_x else [w,depth,hh]
            add(f"{tag}_{name}","hanging",center,size,colour,shape)
        panel("frame",width,height,.02,.04,"Ochre")
        panel("field",width-.12,height-.12,.06,.012,tone)
        if figure:
            panel("robe",width*.55,height*.45,.072,.02,"Terracotta" if tone!="Terracotta" else "Sage","Sphere",dh=-height*.18)
            panel("head",width*.24,height*.24,.072,.03,"PlasterCream","Sphere",dh=height*.14)
        else:
            for k in (-1,1):
                panel(f"band{k}",width-.22,.07,.072,.01,"Limestone",dh=k*height*.33)
            panel("medallion",width*.34,height*.34,.072,.015,"Limestone","Sphere")
    west,east=x0+WALL+.02,x1-WALL-.02
    hanging("ancestorOne",False,z1-WALL-.02,-1,x0+7.4,upper+2.1,.9,1.3,"Sage",True)
    hanging("hallArms",True,x0+3.2+.12,1,22.4,upper+2.0,1.0,1.5,"Sage",False)
    hanging("hallTapestry",True,x0+8.8-.12,-1,24.05,upper+2.0,.5,1.7,"Terracotta",False)
    # The roof stair hides the study's west wall, so these face it from elsewhere.
    hanging("studyPortrait",True,x0+3.2-.12,-1,22.4,upper+2.0,1.1,1.5,"Sage",True)
    hanging("studyMap",False,z1-WALL-.02,-1,x0+1.7,upper+2.0,1.3,1.1,"PlasterCream",False)
    hanging("chamberPortrait",True,east,-1,23.6,upper+2.35,1.1,1.5,"PlasterRose",True)
    hanging("chamberHanging",True,x0+8.8+.12,1,24.05,upper+2.0,.5,1.7,"Sage",False)
    hanging("guardBanner",True,east,-1,25.0,2.0,.8,1.7,"Terracotta",False)
    hanging("storeHanging",True,west,1,23.6,2.0,.9,1.4,"Sage",False)
    hanging("entranceArms",True,x0+8.8-.12,-1,20.7,2.1,1.1,1.5,"Terracotta",False)

    # The grand stone stair and the narrow timber one above it.
    def flight(tag,origin,destination,stone,wall_side=0):
        link=next(l for l in data["links"] if l["from"]==origin and l["to"]==destination and l["kind"]=="climb")
        a,b=link["path"][0],link["path"][1]
        axis=0 if abs(b[0]-a[0])>abs(b[1]-a[1]) else 1
        length=b[axis]-a[axis];sign=1 if length>0 else -1;length=abs(length);height=b[2]-a[2]
        steps=18;run=length/steps;step=height/steps;width=2.3;other=a[1-axis]
        def place(along,across,h,sl,sw,sh,tone,feature,shape="Cube",rotation=(0,0,0),name="part"):
            u=a[axis]+sign*along;v=other+across
            center=[u,v,h] if axis==0 else [v,u,h]
            size=[sl,sw,sh] if axis==0 else [sw,sl,sh]
            add(f"{tag}_{name}",feature,center,size,tone,shape,rotation)
        for i in range(steps):
            top=a[2]+(i+1)*step
            place((i+.5)*run,0,top-.035,run+.03,width,.07,"Limestone" if stone else "Timber",f"{tag}-tread",name=f"tread{i}")
            place(i*run,0,top-step/2,.045,width,step,"Sandstone" if stone else "Timber",f"{tag}-riser",name=f"riser{i}")
            if stone:place((i+.5)*run,0,top+.006,run-.012,1.0,.012,"Terracotta",f"{tag}-runner",name=f"runner{i}")
        pitch=math.degrees(math.atan2(height,length))
        tilt=(sign*pitch,0,0) if axis==0 else (0,0,-sign*pitch)
        slant=math.hypot(length,height)
        for side in (-1,1):
            across=side*(width/2-.05)
            if side==wall_side:
                # Only a handrail on the wall, starting clear of the window beside the foot.
                start=.3;middle=(start+length)/2
                place(middle,across,a[2]+height*middle/length+.92,slant*(length-start)/length,.08,.07,"Timber",
                    f"{tag}-handrail",rotation=tilt,name=f"handrail{side}")
                continue
            place(length/2,side*(width/2+.02),a[2]+height/2-.1,slant,.09,.26,"Sandstone" if stone else "Timber",
                f"{tag}-stringer",rotation=tilt,name=f"stringer{side}")
            for i in range(0,steps,2 if stone else 3):
                top=a[2]+(i+1)*step
                if stone:
                    place((i+.5)*run,across,top+.42,.11,.11,.84,"Limestone",f"{tag}-baluster","Cylinder",name=f"baluster{side}_{i}")
                    place((i+.5)*run,across,top+.36,.17,.17,.24,"Limestone",f"{tag}-baluster","Sphere",name=f"belly{side}_{i}")
                else:
                    place((i+.5)*run,across,top+.45,.05,.05,.9,"Iron",f"{tag}-baluster","Cylinder",name=f"baluster{side}_{i}")
            place(length/2,across,a[2]+height/2+.92,slant,.13 if stone else .08,.11 if stone else .07,
                "Sandstone" if stone else "Timber",f"{tag}-handrail",rotation=tilt,name=f"handrail{side}")
            place(.04,across,a[2]+.55,.26,.26,1.1,"Limestone" if stone else "Timber",f"{tag}-newel",name=f"newel{side}")
            place(.04,across,a[2]+1.22,.26,.26,.26,"Ochre",f"{tag}-newel","Sphere",name=f"finial{side}")
    flight("grand",11,12,True)
    flight("narrow",12,13,False,wall_side=-1)

    # Furniture: every piece stays inside its own solid footprint.
    for n,f in enumerate(house["furniture"]):
        (x,z,h),(sx,sz,sh)=f["center"],f["size"];kind=f["kind"];base=h-sh/2
        turned=sz>sx
        long,short=max(sx,sz),min(sx,sz)
        def piece(tag,along,across,lo,sl,sw,hh,tone,shape="Cube"):
            dx,dz=(across,along) if turned else (along,across)
            wx,wz=(sw,sl) if turned else (sl,sw)
            add(f"furniture{n}_{kind}_{tag}","furniture",[x+dx,z+dz,base+lo+hh/2],[wx,wz,hh],tone,shape)
        def legs(height,thick,tone):
            for i,a in enumerate((-1,1)):
                for j,b in enumerate((-1,1)):
                    piece(f"leg{i}{j}",a*(long/2-thick),b*(short/2-thick),0,thick,thick,height,tone)
        # The wall side of a piece standing against a side wall or partition.
        wall=-1 if x>cx else 1
        if kind in ("kitchen_table","desk"):
            legs(sh-.07,.1,"Timber")
            piece("top",0,0,sh-.07,long,short,.07,"Timber")
            piece("jug",-long*.28,0,sh,.18,.18,.26,"Terracotta","Sphere")
            if kind=="desk":
                piece("ledger",long*.12,0,sh,.46,.34,.05,"PlasterCream")
                piece("ink",long*.34,.1,sh,.09,.09,.12,"Iron","Cylinder")
                piece("candle",-long*.05,-.2,sh,.05,.05,.24,"PlasterCream","Cylinder")
            else:
                for i in range(3):piece(f"loaf{i}",i*.3-.12,(i%2)*.16-.08,sh,.24,.16,.13,"Ochre","Sphere")
                piece("board",long*.3,0,sh,.34,.26,.03,"Sandstone")
        elif kind=="banquet_table":
            legs(sh-.09,.14,"Timber")
            piece("top",0,0,sh-.09,long,short,.07,"Timber")
            piece("cloth",0,0,sh-.02,long*.86,short*.62,.02,"Terracotta")
            for i in range(5):
                u=(i-2)*long*.17
                for side in (-1,1):
                    piece(f"plate{i}{side}",u,side*short*.3,sh,.28,.28,.02,"PlasterCream","Cylinder")
                    piece(f"cup{i}{side}",u+.2,side*short*.2,sh,.09,.09,.16,"Ochre","Cylinder")
            for i,u in enumerate((-long*.25,long*.25)):
                piece(f"stem{i}",u,0,sh,.07,.07,.42,"Ochre","Cylinder")
                for k in (-1,0,1):
                    piece(f"wax{i}{k}",u+k*.13,0,sh+.4,.04,.04,.16,"PlasterCream","Cylinder")
                    piece(f"flame{i}{k}",u+k*.13,0,sh+.56,.05,.05,.08,"LanternGlass","Sphere")
            piece("fruit",0,0,sh,.42,.34,.14,"Sage","Sphere")
        elif kind in ("hearth","fireplace"):
            tall=kind=="fireplace"
            piece("back",0,0,0,long,short,sh*.62 if not tall else sh*.55,"Sandstone")
            piece("mouth",0,wall*(short/2-.04),.08,long*.6,.06,sh*.36,"WindowRecess")
            piece("mantel",0,0,sh*.55 if tall else sh*.62,long,short,.14,"Limestone")
            piece("hood",0,0,sh*.55+.14 if tall else sh*.62+.14,long*.78,short*.85,sh-(sh*.55+.14 if tall else sh*.62+.14),
                "Limestone" if tall else "PlasterCream")
            for i in range(4):
                piece(f"ember{i}",(i-1.5)*long*.11,wall*(short/2-.09),.1,.14,.12,.12+.05*(i%2),"LanternGlass","Sphere")
            piece("pot" if not tall else "crest",0,wall*(short/2-.09),sh*.28 if not tall else sh*.75,.3,.14,.3,
                "Iron" if not tall else "Ochre","Sphere")
        elif kind=="shelves":
            for i,a in enumerate((-1,1)):piece(f"side{i}",a*(long/2-.04),0,0,.08,short,sh,"Timber")
            for i in range(4):
                level=.12+i*(sh-.2)/3
                piece(f"board{i}",0,0,level,long,short,.06,"Timber")
                if i<3:
                    for k in range(4):
                        piece(f"jar{i}{k}",(k-1.5)*long*.2,0,level+.06,.22,.22,.28+.06*((i+k)%2),
                            ("Terracotta","PlasterCream","Sage","Ochre")[(i+k)%4],"Sphere" if (i+k)%3 else "Cylinder")
        elif kind=="barrel":
            piece("body",0,0,0,long,short,sh,"Timber","Cylinder")
            for i,level in enumerate((.1,sh/2,sh-.16)):piece(f"hoop{i}",0,0,level,long,short,.05,"Iron","Cylinder")
        elif kind=="sacks":
            for i,(a,b,level) in enumerate(((-.22,0,0),(.2,-.05,0),(0,.06,.26))):
                piece(f"sack{i}",a*long,b*short,level,long*.52,short*.82,sh*.62,
                    "PlasterCream" if i%2 else "Sandstone","Sphere")
        elif kind=="stone_bench":
            for i,a in enumerate((-1,1)):piece(f"foot{i}",a*(long/2-.16),0,0,.2,short,sh-.1,"Sandstone")
            piece("seat",0,0,sh-.1,long,short,.1,"Limestone")
        elif kind=="statue":
            piece("plinth",0,0,0,long,short,.18,"Sandstone")
            piece("pedestal",0,0,.18,long*.66,short*.66,.72,"Limestone")
            piece("cap",0,0,.9,long*.86,short*.86,.12,"Sandstone")
            piece("robe",0,0,1.02,.4,.34,.78,"Limestone","Cone")
            piece("torso",0,0,1.45,.32,.24,.42,"Limestone","Sphere")
            piece("head",0,0,1.86,.22,.22,.28,"Limestone","Sphere")
        elif kind=="weapon_rack":
            for i,level in enumerate((.25,1.15)):piece(f"rail{i}",0,0,level,long,short*.5,.09,"Timber")
            for i,a in enumerate((-1,1)):piece(f"post{i}",a*(long/2-.05),0,0,.09,short*.5,sh-.3,"Timber")
            for i in range(5):
                piece(f"spear{i}",(i-2)*long*.17,0,0,.04,.04,sh-.12,"Timber","Cylinder")
                piece(f"point{i}",(i-2)*long*.17,0,sh-.14,.09,.09,.14,"Iron","Cone")
            piece("shield",0,wall*(short/2-.05),.55,.5,.08,.56,"Terracotta","Sphere")
        elif kind in ("chest","cassone"):
            body="Timber" if kind=="chest" else "Terracotta"
            piece("body",0,0,.06,long,short,sh-.14,body)
            piece("lid",0,0,sh-.08,long,short,.08,"Timber")
            for i,a in enumerate((-.3,.3)):piece(f"band{i}",a*long,0,.05,.07,short,sh-.04,"Iron" if kind=="chest" else "Ochre")
            piece("lock",0,wall*(short/2-.02),sh*.45,.14,.04,.16,"Ochre","Sphere")
            for i,a in enumerate((-1,1)):
                piece(f"paw{i}",a*(long/2-.09),0,0,.16,short*.8,.07,"Ochre")
        elif kind=="wardrobe":
            piece("carcass",0,0,0,long,short,sh-.12,"Timber")
            piece("cornice",0,0,sh-.12,long,short,.12,"Sandstone")
            for i,a in enumerate((-1,1)):
                for k,level in enumerate((.18,1.05)):
                    piece(f"panel{i}{k}",a*long*.23,wall*(short/2-.012),level,long*.36,.024,.72,"ShutterBrown")
                piece(f"knob{i}",a*.08,wall*(short/2-.03),.96,.07,.06,.07,"Ochre","Sphere")
        elif kind=="canopy_bed":
            piece("frame",0,0,.12,long,short,.34,"Timber")
            piece("mattress",0,0,.46,long-.14,short-.14,.22,"PlasterCream")
            piece("cover",-long*.12,0,.68,long*.66,short-.1,.08,"Terracotta")
            for i,a in enumerate((-1,1)):
                piece(f"pillow{i}",long*.34,a*short*.22,.68,.36,short*.36,.16,"PlasterCream","Sphere")
            for i,a in enumerate((-1,1)):
                for j,b in enumerate((-1,1)):
                    piece(f"post{i}{j}",a*(long/2-.06),b*(short/2-.06),0,.1,.1,2.25,"Timber","Cylinder")
            piece("canopy",0,0,2.25,long,short,.1,"Terracotta")
            piece("valance",0,0,2.12,long-.04,short-.04,.13,"Ochre")
            piece("headboard",long/2-.06,0,.46,.08,short-.2,1.0,"Timber")
        else:
            raise ValueError("Unknown palazzo furniture: "+kind)

    # Rugs lie flat and clear of the flights.
    for tag,x,z,sx,sz,h,tone in (("hallRug",door_x,21.3,1.8,2.6,0,"Terracotta"),
            ("greatRug",-8.9,22.0,3.2,2.4,upper,"Sage"),("chamberRug",-4.6,21.9,2.2,1.7,upper,"Terracotta"),
            ("studyRug",-13.1,20.2,2.2,1.4,upper,"PlasterOchre")):
        box(tag,"rug",x-sx/2,x+sx/2,z-sz/2,z+sz/2,h+.015,h+.022,tone)
        box(tag+"Field","rug",x-sx/2+.18,x+sx/2-.18,z-sz/2+.18,z+sz/2-.18,h+.022,h+.027,"Ochre")
        box(tag+"Heart","rug",x-sx/2+.3,x+sx/2-.3,z-sz/2+.3,z+sz/2-.3,h+.027,h+.031,tone)

    # Lamps hang from the ceilings above head height.
    for tag,x,z,floor in (("hall",door_x,21.4,0),("kitchen",-13.0,22.2,0),("guard",-4.8,21.6,0),
            ("store",-12.9,25.3,0),("great",-8.9,22.0,upper),("stair",-8.9,25.7,upper),
            ("chamber",-4.8,22.0,upper),("study",-13.1,20.4,upper)):
        top=ceilings[floor]
        add(f"{tag}Chain","lamp",[x,z,top-.2],[.03,.03,.4],"Iron","Cylinder")
        add(f"{tag}Ring","lamp",[x,z,top-.42],[.62,.62,.05],"Iron","Cylinder")
        add(f"{tag}Light","interior-light",[x,z,top-.55],[.3,.3,.3],"LanternGlass","Sphere")

    # Balconies: stone brackets and a balustrade open where the climbing route arrives.
    for b in house["balconies"]:
        nx,nz=b["normal"];(ax,az),(bx,bz)=b["min"],b["max"];floor=b["floor"]
        along_x=bool(nz)
        lo,hi=(ax,bx) if along_x else (az,bz)
        plane=(z0 if nz<0 else z1) if along_x else (x0 if nx<0 else x1)
        sign=nz if along_x else nx
        edge=plane+sign*(1.14)
        surface=next(w["balcony"] for w in windows if w["id"]==b["window"])
        gaps=[l["entry"][0 if along_x else 1] for l in data["links"]
              if l["from"]==1 and l["to"]==surface and l["kind"]=="climb"]
        def rail(tag,u,v,h,su,sv,sh,tone,shape="Cube"):
            center=[u,v,h] if along_x else [v,u,h]
            size=[su,sv,sh] if along_x else [sv,su,sh]
            add(f"balcony{b['window']}_{tag}","balcony",center,size,tone,shape)
        for i,u in enumerate((lo+.14,hi-.14)):
            for k,(out,height) in enumerate(((.28,.62),(.7,.34),(1.0,.16))):
                rail(f"bracket{i}{k}",u,plane+sign*out/2,floor-.22-height/2,.16,out,height,"Sandstone")
        count=max(3,int((hi-lo)/.3))
        for i in range(count+1):
            u=lo+.07+(hi-lo-.14)*i/count
            if any(abs(u-g)<.5 for g in gaps):continue
            rail(f"front{i}",u,edge,floor+.42,.09,.09,.84,"Limestone","Cylinder")
            rail(f"cap{i}",u,edge,floor+.9,(hi-lo)/count+.02,.15,.12,"Sandstone")
        for i,u in enumerate((lo+.07,hi-.07)):
            for k,out in enumerate((.22,.5,.78)):
                rail(f"side{i}{k}",u,plane+sign*out,floor+.42,.09,.09,.84,"Limestone","Cylinder")
            rail(f"sideRail{i}",u,plane+sign*.6,floor+.9,.14,1.16,.12,"Sandstone")

    # Terrace parapet, open at the climbing routes, and a vine-covered pergola.
    openings={"back":[l["path"][0][0] for l in data["links"] if l["from"]==13 and l["kind"]=="drop" and l["to"]!=12],
              "east":[l["path"][0][1] for l in data["links"] if l["from"]==13 and l["kind"]=="drop" and l["exit"][0]>x1]}
    for face,a,b in (("back",x0,x1),("east",eave_back,z1),("west",eave_back,z1)):
        u=a;n=0
        while u<b-.05:
            end=min(b,u+.5)
            if not any(abs((u+end)/2-g)<.8 for g in openings.get(face,[])):
                skin(face,f"parapet{n}","parapet",u,end,roof,roof+.62,-WALL,WALL,"PlasterOchre",holes=False)
                skin(face,f"coping{n}","parapet",u,end,roof+.62,roof+.74,-WALL-.04,WALL+.08,"Limestone",holes=False)
            u=end;n+=1
    posts=[b for i,b in enumerate(data["boxes"]) if i in set(house["hiddenBoxes"])
           and abs(b["size"][0]-.16)<.001 and abs(b["size"][1]-.16)<.001]
    for n,p in enumerate(posts):
        x,z,h=p["center"];height=p["size"][2]
        add(f"pergolaPost{n}","pergola",[x,z,h],[.16,.16,height],"Timber","Cylinder")
        box(f"pot{n}","pergola",x-.26,x+.26,z-.26,z+.26,roof,roof+.3,"Terracotta","Cylinder")
    if posts:
        ax,bx=min(p["center"][0] for p in posts),max(p["center"][0] for p in posts)
        az,bz=min(p["center"][1] for p in posts),max(p["center"][1] for p in posts)
        top=max(p["center"][2]+p["size"][2]/2 for p in posts)
        for n,z in enumerate((az,bz)):box(f"pergolaBeam{n}","pergola",ax-.3,bx+.3,z-.07,z+.07,top,top+.12,"Timber")
        x=ax;n=0
        while x<=bx+.01:
            box(f"pergolaRafter{n}","pergola",x-.05,x+.05,az-.3,bz+.3,top+.12,top+.2,"Timber")
            add(f"vine{n}","pergola",[x+.2,az+.5+(n%3)*.7,top+.22],[.7,.9,.16],"Sage","Sphere")
            x+=.73;n+=1
    return [q for p in parts for q in (lanterns([p]) if p["feature"] in ("interior-light","wall-lantern") else [p])]
