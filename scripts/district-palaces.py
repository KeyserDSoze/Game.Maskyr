"""Stone stairs, carved portals and painted halls for the second piazza residence.

All dimensions follow the authored house geometry and its central stair links.
These finishes are visual only. The district owns the openings and collision.
"""
import math

VERSION=1

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    parts=[]
    # The palazzo has its own planner; it still counts for the stair link numbering.
    houses=[(i,b) for i,b in enumerate(data["buildings"]) if b["kind"] in ("house","palazzo")]
    for number,(index,b) in enumerate(houses,1):
        if b["kind"]=="palazzo":continue
        cx=(b["min"][0]+b["max"][0])/2
        cz=(b["min"][1]+b["max"][1])/2
        front=b["min"][1]
        accent="PlasterRose" if number%2 else "Sage"
        cloth="Terracotta" if number%2 else "PlasterOchre"
        def emit(tag,feature,x,z,h,sx,sz,sh,tone,shape="Cube",rotation=(0,0,0)):
            if min(sx,sz,sh)<=0:raise ValueError("Invalid palace part")
            rectangles=[(x-sx/2,x+sx/2,h-sh/2,h+sh/2)]
            if feature in ("palace-portrait","palace-library"):
                for w in data.get("windows",[]):
                    if w["block"]!=index or w["normal"]!=[0,1] or abs(z-w["z"])>sz/2+.5:continue
                    hole=(w["x"]-.75,w["x"]+.75,w["floor"]+.8,w["floor"]+2.9)
                    cut=[]
                    for a,b,c,d in rectangles:
                        l,r,lo,hi=max(a,hole[0]),min(b,hole[1]),max(c,hole[2]),min(d,hole[3])
                        if l>=r or lo>=hi:cut.append((a,b,c,d));continue
                        if shape!="Cube":continue
                        cut.extend(((a,l,c,d),(r,b,c,d),(l,r,c,lo),(l,r,hi,d)))
                    rectangles=[r for r in cut if r[1]-r[0]>.001 and r[3]-r[2]>.001]
            for i,(a,b,c,d) in enumerate(rectangles):
                parts.append({"name":f"Palace_{number}_{tag}"+(f"_{i}" if len(rectangles)>1 else ""),
                    "palace":number,"feature":feature,"center":[(a+b)/2,z,(c+d)/2],
                    "size":[b-a,sz,d-c],"tone":tone,"shape":shape,
                    "rotation":list(rotation),"collision":False})

        # A stone portal frames the existing 2.4 m opening without narrowing it.
        for side in (-1,1):
            x=cx+side*1.53
            emit(f"base{side}","palace-portal",x,front-.22,.19,.54,.42,.38,"Sandstone")
            emit(f"jamb{side}","palace-portal",x,front-.22,1.43,.34,.34,2.1,
                "Limestone","Cube" if number%2 else "Cylinder")
            if number%2==0:
                # Engaged columns distinguish the second residence from the
                # square rusticated entrance opposite it.
                for flute in (-1,1):
                    emit(f"flute{side}_{flute}","palace-portal",x+flute*.08,front-.38,
                        1.43,.035,.035,1.72,"Sandstone","Cylinder")
            for z in (.58,2.25):
                emit(f"ring{side}_{z}","palace-portal",x,front-.25,z,.42,.4,.12,"Sandstone")
            emit(f"capital{side}","palace-portal",x,front-.25,2.56,.54,.46,.22,"Limestone")
        emit("lintel","palace-portal",cx,front-.25,2.79,3.55,.45,.26,"Limestone")
        emit("cornice","palace-portal",cx,front-.29,2.98,3.85,.52,.14,"Sandstone")
        if number%2:
            for side in (-1,1):
                emit(f"rake{side}","palace-portal",cx+side*.84,front-.28,3.23,
                    1.78,.44,.12,"Limestone",rotation=(-side*18,0,0))
        else:
            # Individual voussoirs form a low segmental arch.
            for j in range(11):
                t=math.pi*(j+.5)/11
                x=1.65*math.cos(t);h=2.76+.66*math.sin(t)
                pitch=math.degrees(math.atan2(-.66*math.cos(t),1.65*math.sin(t)))
                emit(f"arch{j}","palace-portal",cx+x,front-.34,h,.36,.46,.17,
                    "Limestone" if j%2 else "Sandstone",rotation=(pitch,0,0))
        emit("shield","palace-crest",cx,front-.48,3.20,.34,.13,.42,accent,"Sphere")
        emit("boss","palace-crest",cx,front-.57,3.23,.14,.08,.18,"Ochre","Sphere")

        ground,upper=number*10+1,number*10+2
        up=next(l for l in data["links"] if l["from"]==ground and l["to"]==upper)
        if len(up["path"])!=3:raise ValueError("Palace stair requires three anchors")
        a,end=up["path"][:2]
        if abs(a[0]-end[0])>.001 or end[1]-a[1]<3.7:
            raise ValueError("Palace stair must rise along the central hall")
        run=(end[1]-a[1])/18
        rise=(end[2]-a[2])/18
        for i in range(18):
            z=a[1]+(i+.5)*run
            top=a[2]+(i+1)*rise
            emit(f"tread{i}","palace-tread",cx,z,top-.045,2.34,run,.09,"Limestone")
            emit(f"runner{i}","palace-runner",cx,z,top+.006,1.08,run-.012,.012,cloth)
            for side in (-1,1):
                emit(f"stripe{side}_{i}","palace-runner",cx+side*.47,z,top+.014,
                    .035,run-.018,.008,"Ochre")
            emit(f"riser{i}","palace-riser",cx,a[1]+i*run,top-rise/2,
                2.34,.045,rise,"Sandstone")
        for side in (-1,1):
            posts=[]
            for i in (0,4,8,12,17):
                z=a[1]+(i+.5)*run;top=a[2]+(i+1)*rise
                x=cx+side*1.12
                emit(f"post{side}_{i}","palace-baluster",x,z,top+.43,.075,.075,.86,"Limestone","Cylinder")
                emit(f"cap{side}_{i}","palace-baluster",x,z,top+.83,.12,.12,.12,"Sandstone","Sphere")
                posts.append((x,z,top))
            for i,(p,q) in enumerate(zip(posts,posts[1:])):
                dz=q[1]-p[1];dh=q[2]-p[2]
                emit(f"rail{side}_{i}","palace-handrail",p[0],(p[1]+q[1])/2,(p[2]+q[2])/2+.9,
                    math.hypot(dz,dh),.11,.10,"Sandstone",
                    rotation=(math.degrees(math.atan2(dh,dz)),90,0))

        # Clad both sides of the physical vestibule screen.
        for side in (-1,1):
            z=cz-2.45+side*.135
            emit(f"screenFrame{side}","palace-screen",cx,z,1.38,1.20,.035,1.72,"Limestone")
            emit(f"screenField{side}","palace-screen",cx,z+side*.025,1.38,1.04,.025,1.53,accent)
            emit(f"screenCrest{side}","palace-crest",cx,z+side*.05,1.40,.38,.04,.48,"Ochre","Sphere")
            # Carved plinth, pilasters and cornice break up the flat screen.
            face=z+side*.045
            emit(f"screenPlinth{side}","palace-screen",cx,face,.24,1.28,.07,.27,"Sandstone")
            emit(f"screenCrown{side}","palace-screen",cx,face,2.38,1.30,.09,.13,"Limestone")
            for edge in (-1,1):
                emit(f"screenPilaster{side}_{edge}","palace-screen",cx+edge*.55,face,1.35,
                    .09,.07,1.85,"Sandstone")
                for h in (.48,2.19):
                    emit(f"screenCap{side}_{edge}_{h}","palace-screen",cx+edge*.55,face,h,
                        .16,.09,.10,"Limestone")
            for h in (.72,2.05):
                emit(f"screenBand{side}_{h}","palace-screen",cx,face,h,.92,.035,.045,"Ochre")
            for edge in (-1,1):
                emit(f"screenRosette{side}_{edge}","palace-screen",cx+edge*.33,face+side*.025,
                    1.4,.13,.04,.20,"Limestone","Sphere")

        # Inlaid stone floors stop at the upper stairwell rather than spanning it.
        def subtract(rect,hole):
            x0,x1,z0,z1=rect;u,v,w,t=hole
            u,v,w,t=max(x0,u),min(x1,v),max(z0,w),min(z1,t)
            if u>=v or w>=t:return [rect]
            return [r for r in ((x0,u,z0,z1),(v,x1,z0,z1),(u,v,z0,w),(u,v,t,z1))
                    if r[1]-r[0]>.06 and r[3]-r[2]>.06]
        for floor in (0,3):
            for row in range(8):
                for col in range(8):
                    x0=cx-3.68+col*.92+.012;z0=cz-3.68+row*.92+.012
                    rect=(x0,x0+.896,z0,z0+.896)
                    hole=(cx-1.2,cx+1.2,a[1],cz+2.7)
                    tiles=subtract(rect,hole) if floor else [rect]
                    for j,(u,v,w,t) in enumerate(tiles):
                        tag=f"tile{floor}_{row}_{col}_{j}"
                        tone="PlasterCream" if (row+col)%2 else "Limestone"
                        emit(tag,"palace-inlay",(u+v)/2,(w+t)/2,floor+.008,
                            v-u,t-w,.012,tone)
                        if v-u>.5 and t-w>.5 and (row+col)%2==0:
                            emit(tag+"boss","palace-inlay",(u+v)/2,(w+t)/2,floor+.015,
                                .15,.15,.006,"Sandstone",rotation=(0,45,0))

        # The rear walls identify the two noble rooms from the stair landing.
        # All pieces sit against the wall, clear of the walking surface.
        wall=cz+3.86
        if number==1:
            def portrait(tag,x,h,w):
                emit(tag+"frame","palace-portrait",x,wall-.025,h,w,.09,1.72,"Sandstone")
                emit(tag+"field","palace-portrait",x,wall-.085,h,w-.15,.035,1.55,"Sage")
                emit(tag+"halo","palace-portrait",x,wall-.12,h+.34,.47,.035,.47,"Ochre","Sphere")
                emit(tag+"head","palace-portrait",x,wall-.15,h+.33,.27,.045,.36,"PlasterCream","Sphere")
                emit(tag+"robe","palace-portrait",x,wall-.14,h-.18,w*.56,.045,.65,"Terracotta","Sphere")
                emit(tag+"label","palace-portrait",x,wall-.09,h-.72,w*.48,.045,.07,"Ochre")
            portrait("ancestor",cx,4.72,1.75)
            for side in (-1,1):
                portrait(f"ancestor{side}",cx+side*2.15,4.72,1.35)
        else:
            emit("libraryBack","palace-library",cx,wall-.015,4.65,5.9,.07,2.38,"Timber")
            for row in range(3):
                h=3.55+row*.72
                emit(f"shelf{row}","palace-library",cx,wall-.12,h,5.8,.22,.09,"Timber")
                for book in range(19):
                    x=cx-2.7+book*.29
                    height=.44+((book*7+row*3)%5)*.035
                    tone=("Terracotta","Sage","PlasterOchre","PlasterRose")[(book//3+row)%4]
                    emit(f"book{row}_{book}","palace-library",x,wall-.14,h+.045+height/2,
                        .22,.16,height,tone)
            for side in (-1,1):
                emit(f"libraryPost{side}","palace-library",cx+side*2.91,wall-.12,4.65,
                    .12,.22,2.4,"Sandstone")

        # Painted fields and mouldings on the solid side walls of both halls.
        for side in (-1,1):
            x=cx+side*3.86
            for floor in (0,3):
                for j,offset in enumerate((-2.5,-.85,.85,2.5)):
                    z=cz+offset
                    key=f"wall{side}_{floor}_{j}"
                    emit(key+"frame","palace-fresco",x,z,floor+1.55,.06,1.44,1.88,"Limestone")
                    emit(key+"field","palace-fresco",x-side*.04,z,floor+1.55,.035,1.26,1.66,
                        accent if j%2 else cloth)
                    emit(key+"medallion","palace-fresco",x-side*.065,z,floor+1.55,.04,.44,.58,
                        "Ochre","Sphere")
                for h in (.48,2.63):
                    emit(f"mould{side}_{floor}_{h}","palace-moulding",x,cz,floor+h,.10,7.5,.09,"Sandstone")
    return parts

