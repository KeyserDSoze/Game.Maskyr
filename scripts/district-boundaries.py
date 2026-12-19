"""Collision-free architectural finish for the v3 perimeter and interior walls.

Coordinates follow the canonical layout: X/Z are horizontal and height is up.
The four collision walls and all walk surfaces remain owned by the domain.
"""
import math

SIDES=("W","E","S","N")
# Axis normal to the wall, outward sign, inner collision face.
EDGES={"W":(0,-1,59.8),"E":(0,1,59.8),"S":(1,-1,49.8),"N":(1,1,49.8)}

def _part(parts,name,center,size,tone,feature,side=None,**extra):
    if min(size)<=0 or not all(math.isfinite(v) for v in (*center,*size)):
        raise ValueError("Invalid architectural part")
    p={"name":"Maskyr_City_Architecture_"+name,"center":list(center),"size":list(size),
       "tone":tone,"shape":"Cube","rotation":[0,0,0],"feature":feature,"collision":False,**extra}
    if side is not None:p["side"]=side
    parts.append(p)

def _subtract(spans,lo,hi):
    result=[]
    for a,b in spans:
        if hi<=a or lo>=b:result.append((a,b));continue
        if lo>a:result.append((a,min(b,lo)))
        if hi<b:result.append((max(a,hi),b))
    return [(a,b) for a,b in result if b-a>.08]

def _exposed(data,side,lo,hi,z0,z1):
    """Exclude buildings touching the wall, including their roof structures."""
    axis,sign,plane=EDGES[side]
    spans=[(lo,hi)]
    for b in data["buildings"]:
        low,high=b["min"],b["max"]
        target=sign*plane
        if low[axis]-.45<=target<=high[axis]+.45 and b["height"]+4>z0:
            spans=_subtract(spans,low[1-axis]-.45,high[1-axis]+.45)
    return spans

def _wall_piece(parts,name,side,lo,hi,z0,z1,offset,depth,tone,feature):
    if hi-lo<.08 or z1-z0<.02:return
    axis,sign,plane=EDGES[side]
    center=[0,0,(z0+z1)/2];size=[0,0,z1-z0]
    center[axis]=sign*(plane-offset);center[1-axis]=(lo+hi)/2
    size[axis]=depth;size[1-axis]=hi-lo
    _part(parts,name,center,size,tone,feature,side)

def _perimeter(parts,data):
    # Wall panels and pilasters stop where a building meets the wall.
    for side in SIDES:
        axis,sign,plane=EDGES[side]
        extent=49.5 if axis==0 else 59.5
        count=round(2*extent/6)
        step=2*extent/count
        for bay in range(count):
            lo=-extent+bay*step;hi=lo+step
            def band(tag,a,b,z0,z1,offset,depth,tone,feature):
                for j,(u,v) in enumerate(_exposed(data,side,a,b,z0,z1)):
                    _wall_piece(parts,f"{side}_{bay}_{tag}_{j}",side,u,v,z0,z1,offset,depth,tone,feature)
            plaster=("PlasterCream","PlasterOchre","PlasterCream","PlasterRose")[(bay//3+SIDES.index(side))%4]
            for floor,(z0,z1) in enumerate(((.65,4.35),(4.85,9.3),(9.8,14.4),(14.9,19.5))):
                band(f"Panel{floor}",lo+.25,hi-.25,z0,z1,.025,.05,plaster,"boundary-panel")
            band("Base",lo,hi,.06,.65,.13,.26,"Sandstone","boundary-base")
            for k,z in enumerate((4.35,9.3,14.4,19.5)):
                band(f"Cornice{k}",lo,hi,z,z+.28,.16,.32,"Limestone",
                     "boundary-coping" if k==3 else "boundary-cornice")
            # A broad pier gives the flat wall depth without suggesting a doorway.
            for k,(z0,z1) in enumerate(((.65,4.35),(4.63,9.3),(9.58,14.4),(14.68,19.5))):
                band(f"Pier{k}",lo,lo+.38,z0,z1,.14,.28,"Sandstone","boundary-pier")
            # Sealed stone panels are shallow and clearly distinct from open doors.
            mid=(lo+hi)/2
            band("Inset",mid-.60,mid+.60,1.3,3.55,.058,.06,"Sandstone","boundary-inset")
            for jamb in (-1,1):
                band(f"Jamb{jamb}",mid+jamb*.69-.09,mid+jamb*.69+.09,1.3,3.55,.12,.20,
                     "Limestone","boundary-inset")
            band("InsetSill",mid-.86,mid+.86,1.12,1.3,.12,.20,"Limestone","boundary-inset")
            # Use the same carved arch as the district windows, with stone infill.
            # The shallow recess stays visibly sealed.
            def arch(tag,z):
                if _exposed(data,side,mid-.8,mid+.8,z,z+.47)!=[(mid-.8,mid+.8)]:return
                for shape,tone,offset in (("ArchGlass","Sandstone",.12),("ArchStone","Limestone",.17)):
                    center=[0,0,z];center[axis]=sign*(plane-offset);center[1-axis]=mid
                    _part(parts,f"{side}_{bay}_{tag}_{shape}",center,[1,1,1],tone,"boundary-arch",side,
                          shape=shape,rotation=[0,90 if axis==0 else 0,0])
            arch("Ground",3.55)
            # Shallow carved panels continue up the wall between the string courses.
            for floor,z in enumerate((5.65,10.4,15.2)):
                if _exposed(data,side,mid-.9,mid+.9,z,z+2.42)!=[(mid-.9,mid+.9)]:continue
                band(f"PanelInset{floor}",mid-.60,mid+.60,z+.15,z+1.85,.058,.06,
                     "Sandstone","boundary-inset")
                for jamb in (-1,1):
                    band(f"PanelJamb{floor}_{jamb}",mid+jamb*.69-.09,mid+jamb*.69+.09,z+.15,z+1.85,
                         .12,.20,"Limestone","boundary-inset")
                band(f"PanelSill{floor}",mid-.86,mid+.86,z,z+.15,.12,.20,"Limestone","boundary-inset")
                arch(f"Upper{floor}",z+1.85)
            # Projecting capitals and a low stone battlement finish the skyline.
            for k,z in enumerate((4.12,9.07,14.17,19.27)):
                band(f"Capital{k}",lo,lo+.60,z,z+.23,.19,.38,"Limestone","boundary-capital")
            for k in range(2):
                start=lo+.25+k*step/2
                band(f"Merlon{k}",start,start+1.25,19.78,20.55,.02,.38,"Sandstone","boundary-merlon")
                band(f"MerlonCap{k}",start-.04,start+1.29,20.55,20.72,.02,.46,"Limestone","boundary-merlon")

def _skyline(parts):
    # The outer ground is lower than the playable slab and never supplies support.
    _part(parts,"OuterGround",[0,0,-.17],[166,146,.22],"Paving","distant-ground")
    for side in SIDES:
        axis,sign,plane=EDGES[side]
        extent=39 if axis==0 else 49
        count=5 if axis==0 else 6
        step=2*extent/count
        for i in range(count):
            u=-extent+(i+.5)*step
            width=step-1.0;depth=5.8+(i%3)*.6
            distance=plane+8.8+(i%2)*2.1
            height=(21.5,24.5,22.5,27.,23.)[(i+SIDES.index(side))%5]
            tone=("PlasterCream","PlasterRose","PlasterOchre","PlasterSage")[(i+SIDES.index(side))%4]
            def box(tag,along,dist,z,w,d,h,material,feature):
                center=[0,0,z];size=[0,0,h]
                center[axis]=sign*dist;center[1-axis]=along
                size[axis]=d;size[1-axis]=w
                _part(parts,f"{side}_Sky{i}_{tag}",center,size,material,feature,side)
            box("Body",u,distance,height/2,width,depth,height,tone,"distant-building")
            box("Eaves",u,distance,height-.15,width+.45,depth+.45,.30,"Limestone","distant-roof")
            # Stepped courses form a low terracotta roof silhouette.
            for tier in range(4):
                box(f"Tile{tier}",u,distance,height+.12+tier*.28,width+.35-tier*.12,
                    max(.5,depth+.4-tier*(depth/4)),.30,"RoofTile","distant-roof")
            box("Chimney",u+width*.28,distance,height+1.5,.65,.65,1.3,"Sandstone","distant-roof")
            # Only upper windows are normally visible above the city wall.
            front=distance-depth/2-.035
            for floor,z in enumerate((17.8,21.,24.2)):
                if z+1.15>height-.4:continue
                for j in range(3):
                    a=u+(j-1)*width*.28
                    box(f"Frame{floor}_{j}",a,front,z,1.42,.10,1.95,"Limestone","distant-window")
                    box(f"Glass{floor}_{j}",a,front-.065,z,1.10,.06,1.62,"WindowGlass","distant-window")

def _interior(parts,data):
    def trim(name,axis,fixed,a,b,z0,z1,opening=None):
        if b-a<.08:return
        center=[0,0,(z0+z1)/2];size=[0,0,z1-z0]
        center[axis]=fixed;center[1-axis]=(a+b)/2
        size[axis]=.055;size[1-axis]=b-a
        extra={"rect":[a,b,z0,z1]}
        if opening:extra["opening"]=opening
        _part(parts,name,center,size,"Timber" if "Rail" in name else "Limestone","interior-trim",**extra)
    # Room faces use the same door frame as the existing room dressing.
    for k,r in enumerate(data.get("rooms",[])):
        door=r["door"];nx,nz=r["normal"];tx,tz=-nz,nx;w=r["width"]/2;h=r["height"]
        def room_piece(tag,u0,u1,v0,v1,z0,z1):
            points=[(door[0]+tx*u-nx*v,door[1]+tz*u-nz*v) for u in (u0,u1) for v in (v0,v1)]
            xs=[p[0] for p in points];ys=[p[1] for p in points]
            _part(parts,f"Room{k}_{tag}",[(min(xs)+max(xs))/2,(min(ys)+max(ys))/2,(z0+z1)/2],
                  [max(xs)-min(xs),max(ys)-min(ys),z1-z0],
                  "Timber" if "Rail" in tag else "Limestone","interior-trim")
        for tag,z0,z1 in (("Base",.06,.22),("Rail",1.01,1.10),("Crown",h-.24,h-.10)):
            for side,u in (("L",-w+.04),("R",w-.04)):
                room_piece(tag+side,u-.03,u+.03,.58,8.42,z0,z1)
            room_piece(tag+"Back",-w+.04,w-.04,8.42,8.48,z0,z1)
            for s,(a,b) in enumerate(((-w+.04,-1.23),(1.23,w-.04))):
                if b>a:room_piece(tag+f"Front{s}",a,b,.56,.62,z0,z1)
    for k,l in enumerate(data.get("lofts",[])):
        x0,z0=l["min"];x1,z1=l["max"];floor=l["floor"];ceiling=l["ceiling"]
        for side,axis,fixed,a,b in (("W",0,x0+.06,z0,z1),("E",0,x1-.06,z0,z1),
                                     ("S",1,z0+.06,x0,x1),("N",1,z1-.06,x0,x1)):
            cuts=[]
            for p in data.get("passages",[]):
                if p["from"]!=l["surface"] and p["to"]!=l["surface"]:continue
                expected=("E" if p["from"]==l["surface"] else "W") if p["alongX"] else ("N" if p["from"]==l["surface"] else "S")
                if side!=expected:continue
                cross=1 if p["alongX"] else 0
                mid=(p["min"][cross]+p["max"][cross])/2
                cuts.append((mid-1.2,mid+1.2,floor,floor+2.6))
            for tag,low,high in (("Base",floor+.06,floor+.22),("Rail",floor+1.01,floor+1.10),
                                  ("Crown",ceiling-.24,ceiling-.10)):
                spans=[(a,b)]
                for u,v,cl,ch in cuts:
                    if low<ch and high>cl:spans=_subtract(spans,u,v)
                for j,(u,v) in enumerate(spans):
                    # Rect metadata is local to this wall and records any doorway.
                    _part(parts,f"Loft{k}_{side}_{tag}_{j}",
                          [fixed,(u+v)/2,(low+high)/2] if axis==0 else [(u+v)/2,fixed,(low+high)/2],
                          [.055,v-u,high-low] if axis==0 else [v-u,.055,high-low],
                          "Timber" if tag=="Rail" else "Limestone","interior-trim",
                          rect=[u,v,low,high],**({"openings":[list(c) for c in cuts]} if cuts else {}))

def _validate_walls(data):
    # Fail closed if the canonical collision perimeter changes.
    boxes=data.get("boxes",[])
    for side,(axis,sign,plane) in EDGES.items():
        expected=sign*(plane+.2)
        extent=100.4 if axis==0 else 120.4
        matches=[b for b in boxes if abs(b["center"][axis]-expected)<.01 and
                 abs(b["center"][1-axis])<.01 and abs(b["center"][2]-10)<.01 and
                 abs(b["size"][axis]-.4)<.01 and abs(b["size"][1-axis]-extent)<.01 and
                 abs(b["size"][2]-20)<.01]
        if len(matches)!=1:raise ValueError("Missing canonical perimeter wall "+side)

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    _validate_walls(data)
    parts=[]
    _perimeter(parts,data);_skyline(parts);_interior(parts,data)
    if len(parts)>3000 or len({p["name"] for p in parts})!=len(parts):
        raise ValueError("Architecture budget or name collision")
    return parts
