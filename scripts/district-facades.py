"""Original, deterministic architectural dressing over the canonical district walls.

All dimensions are metres in the layout's X/Z ground plane and Y-up world.
These surfaces have no collision. Decorative glazing stays on solid walls;
interactive windows leave openings in both the wall and its dressing.
"""
import math

VERSION=8
PALETTES=("PlasterCream","PlasterOchre","PlasterRose","PlasterSage","PlasterCream")
SIDES=("S","N","W","E")
STREET=("NegZ","PosZ","NegX","PosX")
NORMAL=((0,-1),(0,1),(-1,0),(1,0))

def pediment_height(offset,half_span,pitch):
    """Height of the lower of two roof planes, adapted from silveray's
    Town-Medieval-Generator roof.rs (MIT). See third_party notices.
    """
    if half_span<=0 or pitch<0 or abs(offset)>half_span:return 0.
    return min(pitch*(half_span-offset),pitch*(half_span+offset))

def faces(building):
    (x0,z0),(x1,z1)=building["min"],building["max"]
    return (("S",x0,x1,z0),("N",x0,x1,z1),("W",z0,z1,x0),("E",z0,z1,x1))

def visible(side,coord):
    return not any(abs(coord-v)<.05 for v in ((-49.8,49.8) if side in ("S","N") else (-59.8,59.8)))

def intersects(a,b):
    return min(a[1],b[1])-max(a[0],b[0])>1e-5 and min(a[3],b[3])-max(a[2],b[2])>1e-5

def route_segments(data):
    segments=[]
    for link in data["links"]:
        points=[link["entry"],*link["path"],link["exit"]]
        segments.extend(zip(points,points[1:]))
    for key in ("handholds","ledges"):
        for p in data[key]:
            point=[p["x"],p["z"],p["height"]]
            segments.append((point,point))
    return segments

def clear_of_routes(point,segments,radius=2.0):
    for a,b in segments:
        delta=[b[i]-a[i] for i in range(3)]
        length=sum(v*v for v in delta)
        t=max(0.,min(1.,sum((point[i]-a[i])*delta[i] for i in range(3))/length)) if length>1e-8 else 0.
        if sum((point[i]-a[i]-t*delta[i])**2 for i in range(3))<radius*radius:return False
    return True

def route_clear(point,data):
    return clear_of_routes(point,route_segments(data))

def face_grips(data):
    """Match each authoritative grip to its architectural wall plane."""
    result={}
    for hold in data["handholds"]:
        nx,nz=hold["normal"];x,z=hold["x"],hold["z"];candidates=[]
        for index,building in enumerate(data["buildings"]):
            for si,(side,lo,hi,plane) in enumerate(faces(building)):
                if NORMAL[si]!=(nx,nz):continue
                u=x if si<2 else z
                distance=abs((z if si<2 else x)-plane)
                if lo-.3<=u<=hi+.3:candidates.append((distance,index,side,plane,u))
        if not candidates:raise ValueError("Grip has no facade")
        distance,index,side,plane,u=min(candidates)
        if distance>.25 or not visible(side,plane):raise ValueError("Grip is outside the visible facade")
        result.setdefault((index,side),[]).append((u,hold["height"]))
    return result

def plan(data):
    if data.get("version")!=3 or data.get("map")!="hollow-district-v3":
        raise ValueError("District v3 required")
    parts=[];face_list=[];openings=[]
    routes=route_segments(data)
    grips=face_grips(data)
    rooms={r["block"]:r for r in data["rooms"]}
    for index,b in enumerate(data["buildings"]):
        if b["kind"]=="palazzo":continue
        height=b["height"]
        for side,lo,hi,plane in faces(b):
            if not visible(side,plane):continue
            si=SIDES.index(side);nx,nz=NORMAL[si];along_x=si<2
            face_list.append({"building":index,"side":side,"range":[lo,hi],"height":height})
            holes=[]
            wall_grips=grips.get((index,side),[])
            window_areas=[]
            if index in rooms and b["street"]==STREET[si]:
                r=rooms[index];u=r["door"][0 if along_x else 1]
                holes.append([u-1.2,u+1.2,0,r["height"]])
            elif b["kind"]=="house" and side=="S":
                u=(lo+hi)/2
                holes.append([u-1.2,u+1.2,0,2.5])
            # Bridges enter the loft through the side wall at either end.
            for passage in data["passages"]:
                if passage["alongX"]==along_x:continue
                axis=1 if along_x else 0
                tangent=1-axis
                if min(abs(plane-passage["min"][axis]),abs(plane-passage["max"][axis]))>.02:continue
                a=max(lo,passage["min"][tangent]);c=min(hi,passage["max"][tangent])
                if c-a>.1:holes.append([a,c,passage["height"],min(height,passage["height"]+3.2)])
            for hole in holes:
                openings.append({"building":index,"side":side,"rect":hole})
            door_holes=list(holes)
            for window in data.get("windows",[]):
                if window["block"]!=index or tuple(window["normal"])!=(nx,nz):continue
                u=window["x" if along_x else "z"];bottom=window["floor"]
                holes.append([u-.75,u+.75,bottom+.8,bottom+2.9])
            serial=0
            def add(rect,depth,thickness,tone,feature,shape="Cube"):
                nonlocal serial
                u0,u1,z0,z1=rect
                if u1-u0<1e-5 or z1-z0<1e-5:return
                if any(intersects(rect,hole) for hole in holes):
                    raise ValueError("Facade covers opening")
                u=(u0+u1)/2;z=(z0+z1)/2
                xy=(u,plane+nz*depth) if along_x else (plane+nx*depth,u)
                size=(u1-u0,thickness,z1-z0) if along_x else (thickness,u1-u0,z1-z0)
                parts.append({"name":f"Maskyr_Facade_{index:02d}_{side}_{serial:04d}","building":index,
                    "side":side,"rect":list(rect),"center":[*xy,z],"size":list(size),"rotation":[0,0,0],
                    "shape":shape,"tone":tone,"feature":feature,"collision":False})
                serial+=1
            def metric(rect,depth,tone,feature,shape):
                nonlocal serial
                u0,u1,z0,z1=rect
                if any(intersects(rect,hole) for hole in holes):
                    raise ValueError("Metric facade covers opening")
                u=(u0+u1)/2
                xy=(u,plane+nz*depth) if along_x else (plane+nx*depth,u)
                parts.append({"name":f"Maskyr_Facade_{index:02d}_{side}_{serial:04d}","building":index,
                    "side":side,"rect":list(rect),"center":[*xy,z0],"size":[1,1,1],
                    "rotation":[0,0 if along_x else 90,0],"shape":shape,"tone":tone,
                    "feature":feature,"collision":False})
                serial+=1
            plaster=PALETTES[(index*3+index//4)%len(PALETTES)]
            def subtract(rect,hole):
                if not intersects(rect,hole):return [rect]
                a,c,z,t=rect
                x,y,v,w=max(a,hole[0]),min(c,hole[1]),max(z,hole[2]),min(t,hole[3])
                return [[a,x,z,t],[y,c,z,t],[x,y,z,v],[x,y,w,t]]
            def uncovered(rect):
                result=[rect]
                for hole in holes:
                    result=[piece for r in result for piece in subtract(r,hole)
                        if piece[1]-piece[0]>1e-5 and piece[3]-piece[2]>1e-5]
                return result
            # Split surfaces around entrances and bridge passages.
            for rect in uncovered([lo,hi,0,height]):
                add(rect,.025,.04,plaster,"plaster")
            def trim(rect,depth,thick,tone,feature):
                for piece in uncovered(rect):add(piece,depth,thick,tone,feature)
            trim([lo,hi,.08,.42],.075,.10,"Sandstone","plinth")
            # Alternating dressed corner stones articulate the plaster mass.
            course=0
            while .48+course*.44<height-.65:
                bottom=.48+course*.44
                width=.76 if course%2 else .53
                tone="Limestone" if course%3 else "Sandstone"
                for a,c in ((lo+.015,lo+.015+width),(hi-.015-width,hi-.015)):
                    trim([a,c,bottom,bottom+.38],.09,.12,tone,"corner-stone")
                course+=1
            floors=2 if height<8.5 else 3 if height<12.5 else 4
            levels=[0,3.6] if floors==2 else [0,3.6,7.0] if floors==3 else [0,3.6,7.0,10.4]
            if b["kind"]=="house":levels=[0,3]
            levels=[z for z in levels if z+2.55<height or b["kind"]=="house"]
            for z in levels[1:]:
                trim([lo,hi,z-.15,z+.04],.085,.12,"Limestone","course")
            trim([lo,hi,height-.30,height-.09],.13,.22,"Limestone","cornice")
            trim([lo,hi,height-.09,height],.17,.30,"Sandstone","cornice")
            for a,c,bottom,top in door_holes:
                trim([a-.22,a,bottom+.04,top],.13,.22,"Limestone","door-frame")
                trim([c,c+.22,bottom+.04,top],.13,.22,"Limestone","door-frame")
                trim([a-.26,c+.26,top,top+.22],.14,.24,"Limestone","door-frame")
            # Compose a timber shop surround around the actual street entrance.
            # Reserve the whole surround before laying out adjacent windows.
            shop_reservations=[]
            if index in rooms and b["street"]==STREET[si]:
                r=rooms[index];u=r["door"][0 if along_x else 1]
                surround=[u-1.74,u+1.74,.42,4.08]
                grip_areas=[[gu-.5,gu+.5,gh-.22,gh+.10] for gu,gh in wall_grips]
                if (surround[0]>lo+.85 and surround[1]<hi-.85 and surround[3]<height-.35
                    and not any(intersects(surround,g) for g in grip_areas)
                    and not any(intersects(surround,hole) for hole in holes
                        if abs(hole[0]-(u-1.2))>.001 or hole[2]>0)):
                    shop_reservations.append(surround)
                    timber="ShutterBrown" if index%2 else "ShutterGreen"
                    for sign in (-1,1):
                        a,c=sorted((u+sign*1.28,u+sign*1.55))
                        add([a,c,.44,3.46],.22,.25,timber,"shop-pilaster")
                        a,c=sorted((u+sign*1.27,u+sign*1.57))
                        add([a,c,3.05,3.43],.32,.23,"Sandstone","shop-corbel")
                    add([u-1.60,u+1.60,3.49,3.90],.22,.25,timber,"shop-fascia")
                    add([u-1.74,u+1.74,3.92,4.08],.27,.33,"Limestone","shop-cornice")
                    panel="ShutterGreen" if timber=="ShutterBrown" else "ShutterBrown"
                    for sign in (-1,1):
                        a,c=sorted((u+sign*.25,u+sign*1.43))
                        add([a,c,3.55,3.84],.36,.06,panel,"shop-panel")
                        add([a+.15,c-.15,3.675,3.71],.405,.035,"Sandstone","shop-inlay")
                    add([u-.13,u+.13,3.53,3.86],.38,.10,"Sandstone","shop-medallion","Sphere")
                    # Carved trade signs sit on the fascia, clear of the doorway.
                    # Each trade has its own colour and silhouette.
                    kind=r["kind"]
                    sign_tone=("Terracotta","Sage","Ochre","PlasterRose")[kind]
                    for sign in (-1,1):
                        m=u+sign*.85
                        add([m-.48,m+.48,3.56,3.82],.415,.055,sign_tone,"trade-profile")
                        if kind==0:  # Tavern vessels
                            add([m-.13,m+.10,3.59,3.77],.455,.045,"Limestone","trade-profile")
                            add([m+.10,m+.20,3.63,3.72],.455,.045,"Limestone","trade-profile")
                        elif kind==1:  # Apothecary leaves
                            for d in (-.11,.11):
                                add([m+d-.06,m+d+.06,3.61,3.78],.455,.045,"Limestone","trade-profile","Sphere")
                            add([m-.025,m+.025,3.59,3.75],.455,.045,"Limestone","trade-profile")
                        elif kind==2:  # Textile bobbins
                            add([m-.045,m+.045,3.59,3.79],.455,.045,"Limestone","trade-profile")
                            for z in (3.59,3.75):
                                add([m-.18,m+.18,z,z+.045],.455,.045,"Limestone","trade-profile")
                        else:  # Pottery vessels
                            add([m-.16,m+.16,3.61,3.75],.455,.045,"Limestone","trade-profile","Sphere")
                            add([m-.08,m+.08,3.74,3.79],.455,.045,"Limestone","trade-profile")
                    # Shallow, framed displays flank the real entrance. Their
                    # contents follow the trade and remain clear of climb grips.
                    for sign in (-1,1):
                        m=u+sign*2.22
                        display=[m-.40,m+.40,.58,3.25]
                        if (display[0]<lo+.25 or display[1]>hi-.25 or
                            any(intersects(display,g) for g in holes+grip_areas)):
                            continue
                        shop_reservations.append(display)
                        add(display,.13,.16,"Timber","shop-display-frame")
                        add([m-.32,m+.32,.70,3.12],.225,.06,
                            ("ShutterBrown","Sage","Terracotta","Ochre")[kind],"shop-display")
                        if kind==0:
                            for z in (1.0,1.8,2.6):
                                add([m-.29,m+.29,z,z+.09],.28,.08,"Sandstone","shop-display")
                        elif kind==1:
                            for z in (1.1,1.85,2.6):
                                for d in (-.16,.16):
                                    add([m+d-.095,m+d+.095,z,z+.34],.29,.10,"PlasterCream","shop-display","Sphere")
                        elif kind==2:
                            for d in (-.20,0,.20):
                                add([m+d-.065,m+d+.065,.79,3.02],.29,.10,
                                    "PlasterRose" if d else "Ochre","shop-display")
                        else:
                            for z in (1.02,1.78,2.54):
                                add([m-.22,m+.22,z,z+.36],.29,.10,"Terracotta","shop-display","Sphere")
            count=max(1,int((hi-lo)/3.3))
            step=(hi-lo)/count
            for floor,z in enumerate(levels):
                for bay in range(count):
                    u=lo+(bay+.5)*step
                    bottom=z+(.95 if floor==0 else .50 if b["kind"]=="house" else .78)
                    top=bottom+1.58
                    # Keep frames and shutters clear of entrances and adjacent corners.
                    shutters=floor>0 and (bay+index+floor)%3!=0 and step>2.65
                    extent=1.13 if shutters else .77
                    pediment=(floor>0 and (index+si+floor)%3!=1 and top+.82<height-.35)
                    if pediment:extent=max(extent,.84)
                    area=[u-extent,u+extent,bottom-.18,top+(.82 if pediment else .30)]
                    if area[0]<lo+.85 or area[1]>hi-.85 or area[3]>height-.35 or any(intersects(area,hole) for hole in holes+shop_reservations):continue
                    # Keep glazing and shutters away from the stone edges used for traversal.
                    if any(intersects(area,[gu-.5,gu+.5,gh-.22,gh+.10]) for gu,gh in wall_grips):continue
                    window_areas.append(area)
                    arch=floor>0 and (index+si)%3==0
                    if arch:
                        # Curved voussoirs and a matching semicircular pane start at the spring.
                        spring=top-.25
                        add([u-.62,u+.62,bottom,spring],.065,.045,"WindowRecess","window")
                        add([u-.56,u+.56,bottom+.10,spring],.095,.035,"WindowGlass","glass")
                        metric([u-.60,u+.60,spring,spring+.25],.095,"WindowGlass","glass","ArchGlass")
                        metric([u-.78,u+.78,spring,spring+.46],.15,"Limestone","arch","ArchStone")
                        for sign in (-1,1):
                            a,c=sorted((u+sign*.60,u+sign*.74))
                            add([a,c,bottom-.05,spring],.15,.18,"Limestone","window-frame")
                        add([u-.12,u+.12,top-.10,top+.21],.23,.16,"Sandstone","keystone")
                    else:
                        add([u-.62,u+.62,bottom,top],.065,.045,"WindowRecess","window")
                        add([u-.51,u+.51,bottom+.10,top-.10],.095,.035,"WindowGlass","glass")
                        for a,c in ((u-.74,u-.60),(u+.60,u+.74)):
                            add([a,c,bottom-.05,top+.03],.15,.18,"Limestone","window-frame")
                        add([u-.77,u+.77,top-.01,top+.13],.15,.19,"Limestone","lintel")
                        add([u-.55,u+.55,top+.13,top+.23],.13,.16,"Sandstone","lintel")
                    if pediment:
                        # Two pitched stone cornices form a classical window pediment.
                        # Bounds include the rotated thickness for opening and route tests.
                        half,pitch,base=.78,.48,top+.32
                        for a,c in ((-half,0.),(0.,half)):
                            za,zc=base+pediment_height(a,half,pitch),base+pediment_height(c,half,pitch)
                            angle=math.atan2(zc-za,c-a)
                            length=math.hypot(c-a,zc-za)
                            du=(length*abs(math.cos(angle))+.085*abs(math.sin(angle)))/2
                            dz=(length*abs(math.sin(angle))+.085*abs(math.cos(angle)))/2
                            mid_u=u+(a+c)/2;mid_z=(za+zc)/2
                            add([mid_u-du,mid_u+du,mid_z-dz,mid_z+dz],.20,.22,"Limestone","pediment-rake")
                            piece=parts[-1]
                            piece["size"]=[length,.22,.085] if along_x else [.22,length,.085]
                            degrees=math.degrees(angle)
                            piece["rotation"]=[degrees,0,0] if along_x else [0,0,-degrees]
                        add([u-.085,u+.085,base-.035,base+.14],.24,.25,"Sandstone","pediment-crest")
                    add([u-.81,u+.81,bottom-.16,bottom+.01],.19,.25,"Limestone","sill")
                    add([u-.025,u+.025,bottom+.09,top-.09],.125,.04,"ShutterBrown","mullion")
                    add([u-.51,u+.51,bottom+.75,bottom+.80],.125,.04,"ShutterBrown","mullion")
                    if floor==0 and (index+si+bay)%2==0:
                        for dx in (-.32,0,.32):
                            add([u+dx-.018,u+dx+.018,bottom+.09,top-.10],.21,.045,"Iron","grille")
                        add([u-.51,u+.51,bottom+.74,bottom+.78],.23,.045,"Iron","grille")
                    # Street-facing upper windows occasionally carry planted stone boxes.
                    # Keep the entire arrangement away from traversal corridors.
                    xy=(u,plane+nz*.5) if along_x else (plane+nx*.5,u)
                    box_center=[*xy,bottom-.30]
                    box_rect=[u-.86,u+.86,bottom-.72,bottom+.12]
                    if (floor>0 and b["street"]==STREET[si] and (index+bay+floor)%3==0
                        and not any(intersects(box_rect,hole) for hole in holes)
                        and clear_of_routes(box_center,routes,2.8)):
                        add([u-.79,u+.79,bottom-.50,bottom-.27],.43,.48,"Sandstone","window-box")
                        add([u-.86,u+.86,bottom-.31,bottom-.23],.43,.56,"Limestone","window-box")
                        add([u-.76,u+.76,bottom-.24,bottom-.21],.43,.42,"ShutterBrown","window-soil")
                        for dx in (-.55,.55):
                            add([u+dx-.06,u+dx+.06,bottom-.72,bottom-.48],.26,.28,"Limestone","window-bracket")
                        metric([u-.86,u+.86,bottom-.21,bottom+.31],.43,"Sage","window-foliage","WindowFoliage")
                        if (index+bay)%2==0:
                            metric([u-.86,u+.86,bottom-.21,bottom+.31],.43,"PlasterRose","window-flower","WindowFlowers")
                    if shutters:
                        tone="ShutterGreen" if index%2 else "ShutterBrown"
                        for a,c in ((u-1.13,u-.79),(u+.79,u+1.13)):
                            add([a,c,bottom+.02,top-.02],.15,.10,tone,"shutter")
                            for h in (.28,.80,1.30):
                                add([a+.025,c-.025,bottom+h,bottom+h+.045],.215,.045,"Sandstone" if index%5==0 else tone,"shutter-rail")
            # Different masonry traditions give the blocks a readable silhouette.
            # Keep all ornament behind the existing window and grip envelopes.
            if b["kind"]!="house" and b["street"]==STREET[si]:
                obstacles=holes+shop_reservations+window_areas+[
                    [gu-.55,gu+.55,gh-.25,gh+.14] for gu,gh in wall_grips]
                def profile(rect,depth,thick,tone,feature):
                    pieces=[rect]
                    for obstacle in obstacles:
                        pieces=[p for r in pieces for p in subtract(r,obstacle)
                            if p[1]-p[0]>.06 and p[3]-p[2]>.06]
                    for p in pieces:add(p,depth,thick,tone,feature)
                style=(index+index//4)%4
                if style==0:
                    # Deep-jointed ground-storey stonework.
                    for row in range(7):
                        z=.48+row*.43
                        u=lo+.82
                        while u<hi-.82:
                            end=min(hi-.82,u+(1.35 if row%2 else 1.8))
                            profile([u+.025,end-.025,z,z+.37],.085,.10,"Sandstone","rustication")
                            u=end
                elif style==1:
                    # Shallow classical pilasters between the window bays.
                    for bay in range(1,count):
                        u=lo+bay*step
                        for z in levels[1:]:
                            profile([u-.13,u+.13,z+.17,min(height-.36,z+2.85)],.105,.13,"Limestone","pilaster")
                            profile([u-.22,u+.22,z+2.70,min(height-.36,z+2.91)],.15,.18,"Sandstone","pilaster-cap")
                elif style==2:
                    # Painted sgraffito panels in the spandrels.
                    for z in levels[1:]:
                        for bay in range(count):
                            u=lo+(bay+.5)*step
                            profile([u-.76,u+.76,z+.12,z+.47],.075,.07,"PlasterRose","sgraffito")
                            profile([u-.12,u+.12,z+.17,z+.42],.12,.06,"Sandstone","sgraffito-inlay")
                else:
                    # Glazed terracotta medallions between the upper windows.
                    for bay in range(1,count):
                        u=lo+bay*step
                        for z in levels[1:]:
                            if z+1.9<height-.4:
                                profile([u-.25,u+.25,z+1.35,z+1.85],.13,.14,"Terracotta","terracotta-medallion")
                                profile([u-.11,u+.11,z+1.49,z+1.71],.20,.10,"Limestone","medallion-inlay")
            # Continuous dressed-stone courses form the grip edges. Break the
            # courses around openings and window surrounds on the same facade.
            for height in sorted({round(h,3) for _,h in wall_grips}):
                pieces=[[lo+.015,hi-.015,height-.20,height]]
                for obstacle in holes+window_areas+shop_reservations:
                    pieces=[piece for rect in pieces for piece in subtract(rect,obstacle)
                        if piece[1]-piece[0]>1e-5 and piece[3]-piece[2]>1e-5]
                for piece in pieces:
                    if any(abs(h-height)<.002 and piece[0]-.01<=u<=piece[1]+.01 for u,h in wall_grips):
                        add(piece,.15,.30,"Limestone","grip-course")
    courses={}
    for part in parts:
        if part["feature"]=="grip-course":
            courses.setdefault((part["building"],part["side"]),[]).append(part["rect"])
    for wall,anchors in grips.items():
        for u,height in anchors:
            if not any(a-.01<=u<=b+.01 and abs(top-height)<.002
                       for a,b,_,top in courses.get(wall,[])):
                raise ValueError("Uncovered facade grip")
    if len(parts)>20000 or len({p["name"] for p in parts})!=len(parts):
        raise ValueError("Facade budget or name collision")
    return {"faces":face_list,"openings":openings,"parts":parts,"gripCount":sum(map(len,grips.values()))}
