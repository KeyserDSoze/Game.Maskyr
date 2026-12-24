"""Walls painted as Florentine living rooms were: a hung cloth below, a frieze above.

The fictive hanging follows the painted rooms of Palazzo Davanzati: a rod with
its hooks, a patterned cloth sagging between them, a fringe, and a frieze of
heraldic roundels. Workshops stay plain limewash, and the noble house hangs its
own tapestries.
"""
import runpy
from pathlib import Path

HERE=Path(__file__).parent
S=runpy.run_path(str(HERE/"district-spaces.py"))
zones=runpy.run_path(str(HERE/"district-daylight.py"))["zones"]
wall_runs=runpy.run_path(str(HERE/"district-flames.py"))["wall_runs"]
VERSION=2
# Cloth ground, crease, motif and frieze colours; rooms take them in turn.
CLOTHS=(("Terracotta","PlasterRose","Ochre","Sage"),("Sage","PlasterSage","Ochre","Terracotta"),
        ("PlasterOchre","Ochre","Terracotta","Terracotta"),("Azzurrite","Sage","Ochre","PlasterOchre"))
# Paint stands just proud of the plaster skins the other planners draw.
OFFSET=.07
# Spacing of the hooks, of the repeated motif and of the frieze roundels.
HOOKS=.95
MOTIF=.9
ROUNDELS=1.5

def painted(space):
    return space["kind"] in ("hall","chamber","household")

def clear(intervals,a,b):
    result=[]
    for lo,hi in intervals:
        if min(hi,b)-max(lo,a)<=0:result.append((lo,hi));continue
        result.extend(((lo,a),(b,hi)))
    return [(lo,hi) for lo,hi in result if hi-lo>=.8]

def plan(data):
    parts=[];taken=zones(data)
    for number,space in enumerate(s for s in S["spaces"](data) if painted(s)):
        ground,crease,motif,band=CLOTHS[number%len(CLOTHS)]
        floor,ceiling=space["floor"],space["ceiling"]
        for axis,sign,plane,lo,hi in wall_runs(data,space):
            intervals=[(lo,hi)]
            for other_axis,other_sign,other_plane,a,b,z0,z1 in taken.get(space["key"],()):
                if other_axis==axis and other_sign==sign and abs(other_plane-plane)<.15:
                    intervals=clear(intervals,a,b)
            def piece(feature,u,z,width,tall,layer,tone,shape="Cube",turned=False):
                depth=.006
                center=[0.,0.,z];size=[0.,0.,tall]
                center[axis]=plane+sign*(OFFSET+layer*depth*.6+depth/2);size[axis]=depth
                center[1-axis]=u;size[1-axis]=width
                # A quarter turn about the wall's normal makes a square a diamond.
                rotation=[0,0,0] if not turned else [0,0,45] if axis==0 else [45,0,0]
                parts.append({"name":f"Hanging_{number}_{len(parts)}","room":space["key"],"axis":axis,
                    "sign":sign,"plane":plane,"feature":feature,"center":center,"size":size,
                    "tone":tone,"shape":shape,"rotation":rotation,"collision":False})
            for a,b in intervals:
                if a>=b:continue
                middle=(a+b)/2;width=b-a
                piece("cloth",middle,floor+1.64,width,1.06,0,ground)
                spans=max(1,round(width/HOOKS))
                for i in range(spans):
                    u=a+width*(i+.5)/spans
                    piece("sag",u,floor+2.17,width/spans*.82,.11,1,"PlasterCream","Sphere")
                    piece("fold",u,floor+1.6,.035,.98,1,crease)
                for i in range(spans+1):
                    u=min(b-.02,max(a+.02,a+width*i/spans))
                    piece("hook",u,floor+2.2,.035,.07,3,"Iron")
                repeats=max(1,int(width/MOTIF))
                for row,height in enumerate((1.44,1.84)):
                    for i in range(repeats-row):
                        u=a+width*(i+.5+row*.5)/repeats
                        piece("motif",u,floor+height,.14,.14,2,motif,turned=True)
                piece("rod",middle,floor+2.23,width,.03,2,"Timber")
                piece("border",middle,floor+1.17,width,.035,2,motif)
                piece("fringe",middle,floor+1.085,width,.045,2,"Ochre")
                if ceiling-floor>=2.9:
                    top=ceiling-.55
                    piece("frieze",middle,top,width,.26,0,band)
                    for edge in (-.15,.15):
                        piece("frieze-rule",middle,top+edge,width,.035,1,"PlasterCream")
                    count=max(1,int(width/ROUNDELS))
                    for i in range(count):
                        u=a+width*(i+.5)/count
                        piece("frieze-roundel",u,top,.2,.2,1,"PlasterCream","Sphere")
                        piece("frieze-arms",u,top,.11,.11,3,"Terracotta" if i%2 else "Azzurrite",turned=True)
    return parts
