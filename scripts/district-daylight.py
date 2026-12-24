"""Windows as a Florentine house had them, and the daylight that enters through them.

Every window drawn on a facade of an inhabited floor is also a window from
inside: a pietra serena surround, an impannata (a wooden frame stretched with
oiled linen) and wooden shutters. Real openings keep their own frames.
"""
import math
import runpy
from pathlib import Path

HERE=Path(__file__).parent
spaces=runpy.run_path(str(HERE/"district-spaces.py"))["spaces"]
facades=runpy.run_path(str(HERE/"district-facades.py"))
# Glazed height of a facade window.
HEIGHT=1.58
# A wall of many windows is lit by a few sources carrying their share of light.
LIT_PER_WALL=2

def _opening(space,kind,u,axis,sign,bottom,top,width):
    """sign points from the wall into the room, along the wall's normal axis."""
    plane=space["min"][axis] if sign>0 else space["max"][axis]
    return {"space":space["key"],"kind":kind,"u":u,"axis":axis,"sign":sign,"plane":plane,
            "bottom":bottom,"top":top,"width":width}

def _wall(space,normal):
    axis=0 if normal[0] else 1
    return axis,-int(math.copysign(1,normal[axis]))

def _find(rooms,block,height):
    return next((s for s in rooms if s["block"]==block and s["floor"]-.01<=height<s["ceiling"]),None)

def _hidden(data,space,axis,sign,plane,u,bottom,top):
    """A window needs a wall behind it and nothing solid standing in front."""
    tangent=1-axis
    support=False
    for box in data["boxes"]:
        c,s=box["center"],box["size"]
        lo=[c[i]-s[i]/2 for i in range(3)];hi=[c[i]+s[i]/2 for i in range(3)]
        face=hi[axis] if sign>0 else lo[axis]
        if (abs(face-plane)<.03 and lo[tangent]<=u-.66 and hi[tangent]>=u+.66
                and lo[2]<=bottom+.02 and hi[2]>=top-.02):
            support=True;continue
        a,b=sorted((plane+sign*.02,plane+sign*.6))
        # A table under a window is normal; a wardrobe or partition across it is not.
        if (min(hi[axis],b)-max(lo[axis],a)>.02 and min(hi[tangent],u+.66)-max(lo[tangent],u-.66)>.02
                and min(hi[2],top)-max(lo[2],bottom+.6)>.02):
            return True
    return not support

def openings(data):
    rooms=spaces(data);result=[]
    buildings=data["buildings"]
    for w in data.get("windows",[]):
        space=_find(rooms,w["block"],w["floor"]+.1)
        axis,sign=_wall(space,w["normal"])
        result.append(_opening(space,"window",w["x" if axis else "z"],axis,sign,
            w["floor"]+.8,w["floor"]+2.9,1.5))
    house=data["palazzo"]
    noble=next(i for i,b in enumerate(buildings) if b["kind"]=="palazzo")
    for p in house["panes"]:
        space=_find(rooms,noble,p["sill"])
        axis,sign=_wall(space,p["normal"])
        result.append(_opening(space,"pane",p["x" if axis else "z"],axis,sign,
            p["sill"],p["sill"]+p["height"],p["width"]))
    for r in data["rooms"]:
        space=_find(rooms,r["block"],.1)
        axis,sign=_wall(space,r["normal"])
        result.append(_opening(space,"door",r["door"][1-axis],axis,sign,0,2.4,2.2))
    for index,b in enumerate(buildings):
        if b["kind"] not in ("house","palazzo"):continue
        space=_find(rooms,index,.1)
        u=house["door"][0] if b["kind"]=="palazzo" else (b["min"][0]+b["max"][0])/2
        result.append(_opening(space,"door",u,1,1,0,2.4,2.2))
    for p in facades["plan"](data)["parts"]:
        if p["feature"]!="window":continue
        index=p["building"];bottom=p["rect"][2];u=(p["rect"][0]+p["rect"][1])/2
        space=_find(rooms,index,bottom)
        if not space or bottom+HEIGHT>space["ceiling"]-.2:continue
        normal=facades["NORMAL"][facades["SIDES"].index(p["side"])]
        axis,sign=_wall(space,normal)
        tangent=1-axis
        outside=buildings[index]["min" if sign>0 else "max"][axis]
        opening=_opening(space,"impannata",u,axis,sign,bottom,bottom+HEIGHT,1.02)
        if abs(outside-opening["plane"])>.9:continue
        if not space["min"][tangent]+.75<=u<=space["max"][tangent]-.75:continue
        if _hidden(data,space,axis,sign,opening["plane"],u,bottom,bottom+HEIGHT):continue
        result.append(opening)
    return result

def zones(data):
    """Wall areas taken by openings, so decoration and furniture stay clear."""
    result={}
    for o in openings(data):
        half={"impannata":1.3,"window":1.05,"pane":o["width"]/2+.35,"door":o["width"]/2+.2}[o["kind"]]
        result.setdefault(o["space"],[]).append((o["axis"],o["sign"],o["plane"],
            o["u"]-half,o["u"]+half,o["bottom"]-.2,o["top"]+.25))
    return result

def plan(data):
    """Inner surrounds, linen frames, shutters and window seats; none deeper than a body's reach."""
    rooms={s["key"]:s for s in spaces(data)}
    parts=[]
    for number,o in enumerate(openings(data)):
        if o["kind"]!="impannata":continue
        space=rooms[o["space"]];axis=o["axis"];tangent=1-axis
        low,high=o["bottom"],o["top"];height=high-low
        def emit(tag,feature,u,h,width,tall,offset,depth,tone):
            center=[0.,0.,h];size=[0.,0.,tall]
            center[axis]=o["plane"]+o["sign"]*(offset+depth/2);size[axis]=depth
            center[tangent]=o["u"]+u;size[tangent]=width
            parts.append({"name":f"Window_{number}_{tag}","space":o["space"],"feature":feature,
                "axis":axis,"sign":o["sign"],"plane":o["plane"],"center":center,"size":size,
                "tone":tone,"shape":"Cube","rotation":[0,0,0],"collision":False})
        middle=(low+high)/2
        emit("linen","impannata",0,middle,1.02,height-.08,.004,.012,"WindowDaylight")
        for side in (-1,1):
            emit(f"stile{side}","impannata-frame",side*.53,middle,.06,height,.008,.03,"Timber")
            emit(f"jamb{side}","window-surround",side*.64,middle,.15,height+.08,0,.09,"PietraSerena")
        emit("mullion","impannata-frame",0,middle,.045,height,.014,.022,"Timber")
        for i,h in enumerate((low+.025,low+height/3,low+height*2/3,high-.025)):
            emit(f"rail{i}","impannata-frame",0,h,1.06,.05 if i in (0,3) else .025,.014,.02,"Timber")
        emit("lintel","window-surround",0,high+.1,1.46,.14,0,.12,"PietraSerena")
        emit("cornice","window-surround",0,high+.19,1.56,.05,0,.16,"PietraSerena")
        emit("sill","window-surround",0,low-.06,1.52,.1,0,.18,"PietraSerena")
        if low-space["floor"]>=.6:
            seat=space["floor"]+.44
            emit("seat","window-seat",0,seat,1.28,.09,0,.3,"PietraSerena")
            for side in (-1,1):
                emit(f"seatFoot{side}","window-seat",side*.54,space["floor"]+.2,.12,.39,0,.26,"PietraSerena")
        for side in (-1,1):
            edge=o["u"]+side*1.28
            if not space["min"][tangent]+.02<edge<space["max"][tangent]-.02:continue
            emit(f"shutter{side}","shutter",side*1.0,middle,.52,height-.04,.004,.045,"ShutterBrown")
            for i,h in enumerate((low+.24,high-.24)):
                emit(f"hinge{side}_{i}","shutter-iron",side*.96,h,.44,.035,.05,.012,"Iron")
    return parts

def lit(data):
    """The openings that carry a light source, with the share of daylight each one holds."""
    every=openings(data);walls={}
    result=[]
    for o in every:
        if o["kind"]=="impannata":walls.setdefault((o["space"],o["axis"],o["sign"]),[]).append(o)
        else:result.append((o,1.))
    for group in walls.values():
        group.sort(key=lambda o:o["u"])
        count=min(LIT_PER_WALL,len(group))
        share=min(1.8,len(group)/count)
        for i in range(count):result.append((group[int((i+.5)*len(group)/count)],share))
    return result

# Floor area one opening lights fully; small rooms with many windows share it.
AREA_PER_OPENING=45

def lights(data):
    result=[]
    for o,share in lit(data):
        axis=o["axis"];door=o["kind"]=="door"
        position=[0.,0.,(o["bottom"]+o["top"])/2+(.3 if door else .05)]
        position[axis]=o["plane"]+o["sign"]*(.45 if door else .22);position[1-axis]=o["u"]
        inward=[0,0];inward[axis]=o["sign"]
        result.append({"space":o["space"],"position":position,"weight":share,
            "feature":{"door":"door-light","pane":"pane-light"}.get(o["kind"],"window-light"),
            "yaw":math.degrees(math.atan2(inward[1],inward[0])),"pitch":-16. if door else -20.})
    for space in spaces(data):
        group=[l for l in result if l["space"]==space["key"]]
        area=(space["max"][0]-space["min"][0])*(space["max"][1]-space["min"][1])
        size=max(.3,min(1.,area/(AREA_PER_OPENING*max(1,len(group)))))
        for light in group:light["weight"]=round(light["weight"]*size,3)
    return result
