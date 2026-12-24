"""Florentine timber ceilings: joists on the main beams, closed by terracotta tiles.

The main beams of each room are drawn by its own planner. This adds the small
joists that rest on them and the tile field above, only under real slabs, so
stair openings stay open. A hole in this room's floor leaves its ceiling whole.
"""
import runpy
from pathlib import Path

HERE=Path(__file__).parent
spaces=runpy.run_path(str(HERE/"district-spaces.py"))["spaces"]
ceiling_faces=runpy.run_path(str(HERE/"district-upper-interiors.py"))["ceiling_faces"]
SPACING=.55
JOIST=(.09,.09)

def joist_axis(data,space):
    """Joists run across the main beams."""
    width,depth=(space["max"][i]-space["min"][i] for i in (0,1))
    if space["key"].startswith("shop-"):
        room=next(r for r in data["rooms"] if r["block"]==space["block"])
        return 0 if room["normal"][0] else 1
    if space["key"].startswith("palazzo-"):return 1
    return 0 if width>=depth else 1

def _minus(rect,hole):
    x0,x1,z0,z1=rect;a,b,c,d=hole
    a,b,c,d=max(a,x0),min(b,x1),max(c,z0),min(d,z1)
    if a>=b or c>=d:return [rect]
    return [r for r in ((x0,a,z0,z1),(b,x1,z0,z1),(a,b,z0,c),(a,b,d,z1)) if r[1]-r[0]>.05 and r[3]-r[2]>.05]

def panels(data,space):
    """Rectangles of real ceiling over a space, as (x0,x1,z0,z1)."""
    result=[]
    for _,lo,hi in ceiling_faces(space,data["boxes"]):
        pieces=[(lo[0],hi[0],lo[1],hi[1])]
        # Slabs that overlap an earlier one are tiled once.
        for hole in [list(r) for r in result]:
            pieces=[p for piece in pieces for p in _minus(piece,hole)]
        result.extend(pieces)
    return result

def plan(data):
    parts=[]
    for space in spaces(data):
        ceiling=space["ceiling"]
        def emit(feature,x0,x1,z0,z1,h,thick,tone):
            parts.append({"name":f"Ceiling_{len(parts)}","space":space["key"],"feature":feature,
                "center":[(x0+x1)/2,(z0+z1)/2,h],"size":[x1-x0,z1-z0,thick],"tone":tone,
                "shape":"Cube","rotation":[0,0,0],"collision":False})
        along=joist_axis(data,space);across=1-along
        fields=panels(data,space)
        for x0,x1,z0,z1 in fields:
            emit("ceiling-tiles",x0,x1,z0,z1,ceiling-.008,.016,"Terracotta")
        count=int((space["max"][across]-space["min"][across]-.2)/SPACING)
        for i in range(count+1):
            u=space["min"][across]+.1+i*(space["max"][across]-space["min"][across]-.2)/max(1,count)
            for rect in fields:
                lo,hi=rect[2*across],rect[2*across+1]
                if not lo+JOIST[0]/2<=u<=hi-JOIST[0]/2:continue
                a,b=rect[2*along],rect[2*along+1]
                span=(u-JOIST[0]/2,u+JOIST[0]/2)
                x0,x1,z0,z1=(a,b,*span) if along==0 else (*span,a,b)
                emit("joist",x0,x1,z0,z1,ceiling-.016-JOIST[1]/2,JOIST[1],"Timber")
        if space["key"].startswith("house-"):
            # The second residence has no main beams of its own.
            for i in range(1,int((space["max"][along]-space["min"][along])/2.4)+1):
                u=space["min"][along]+i*2.4
                for rect in fields:
                    a,b=rect[2*along],rect[2*along+1]
                    if not a+.1<=u<=b-.1:continue
                    lo,hi=rect[2*across],rect[2*across+1]
                    x0,x1,z0,z1=(u-.09,u+.09,lo,hi) if along==0 else (lo,hi,u-.09,u+.09)
                    emit("ceiling-beam",x0,x1,z0,z1,ceiling-.2,.2,"Timber")
    return parts
