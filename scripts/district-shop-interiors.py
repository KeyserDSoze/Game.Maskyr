"""Render period-inspired trade equipment on the authoritative ground-floor fixtures."""
from pathlib import Path
import math
import runpy

part=runpy.run_path(str(Path(__file__).with_name("piazza-dressing.py")))["_part"]

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    parts=[]
    for i,f in enumerate(data["shopFixtures"]):
        x,z,mid=f["center"];height=f["size"][2];floor=mid-height/2
        yaw=f["yaw"];a=math.radians(yaw);c,s=math.cos(a),math.sin(a)
        width,depth=(f["size"][0],f["size"][1]) if yaw%180==0 else (f["size"][1],f["size"][0])
        def piece(tag,u,v,bottom,w,d,h,tone,shape="Cube"):
            part(parts,f"ShopFixture{i}_{tag}",[x+u*c-v*s,z+u*s+v*c,floor+bottom+h/2],
                 [w,d,h],tone,shape,rotation=(0,yaw,0),feature="shop-interior")
        def table(w,d,h):
            piece("Top",0,0,h-.08,w,d,.08,"Timber")
            for j,(u,v) in enumerate(((-1,-1),(-1,1),(1,-1),(1,1))):
                piece(f"Trestle{j}",u*(w/2-.12),v*(d/2-.1),0,.1,.1,h-.08,"Timber")
            piece("Stretcher",0,0,.2,w-.2,.09,.1,"Timber")
        def jar(tag,u,v,b,w,h,tone):
            piece(tag+"Foot",u,v,b,w*.75,w*.75,h*.12,tone,"Cylinder")
            piece(tag+"Body",u,v,b+h*.12,w,w,h*.66,tone,"Cylinder")
            piece(tag+"Label",u,v-w*.49,b+h*.32,w*.48,.012,h*.23,"PlasterCream")
            piece(tag+"Rim",u,v,b+h*.78,w*.76,w*.76,h*.12,"PlasterCream","Cylinder")
            piece(tag+"Lid",u,v,b+h*.90,w*.85,w*.85,h*.10,tone,"Cylinder")
        kind=f["kind"]
        if kind=="communal_table":
            table(width,depth,height)
            piece("Runner",0,0,height,width*.65,depth*.34,.014,"Terracotta")
            for j,u in enumerate((-.8,0,.8)):
                jar(f"Mug{j}",u,.22,height,.17,.22,"Ochre")
            if (f["block"]//4)%2==0:
                piece("BreadBoard",-.35,-.24,height,.58,.29,.035,"Timber")
                piece("Loaf",-.35,-.24,height+.035,.43,.22,.14,"Ochre","Sphere")
            else:
                jar("WineCarafe",-.30,-.20,height,.23,.39,"Terracotta")
        elif kind=="bench":
            piece("Seat",0,0,height-.07,width,depth,.07,"Timber")
            for j,u in enumerate((-width/2+.18,width/2-.18)):
                piece(f"Leg{j}",u,0,0,.13,depth*.8,height-.07,"Timber")
        elif kind=="tavern_barrel":
            piece("Staves",0,0,0,width*.91,depth*.91,height,"Timber","Cylinder")
            for j,b in enumerate((.15,.66)):
                piece(f"Hoop{j}",0,0,b,width*.96,depth*.96,.055,"Iron","Cylinder")
            piece("Lid",0,0,height-.05,width*.83,depth*.83,.05,"Timber","Cylinder")
        elif kind in ("serving_shelf","apothecary_cabinet","cloth_rack","drying_rack","herb_rack"):
            piece("Back",0,depth/2-.04,0,width,.08,height,"Timber")
            for j,u in enumerate((-width/2+.05,width/2-.05)):
                piece(f"Post{j}",u,0,0,.1,depth,height,"Timber")
            levels=(.12,.65,1.18,1.71,2.24) if kind=="apothecary_cabinet" else (.12,.8,1.48)
            for j,b in enumerate(levels):
                if b+.06>height:continue
                piece(f"Shelf{j}",0,0,b,width,depth,.06,"Timber")
                count=max(1,int((width-.25)/.43))
                for k in range(count):
                    u=-width/2+.25+(width-.5)*(k+.5)/count
                    if kind=="apothecary_cabinet":
                        if b+.42<height:jar(f"Jar{j}_{k}",u,-.03,b+.06,.26,.34,("PlasterCream","Sage","Terracotta")[k%3])
                    elif kind=="cloth_rack":
                        if b+.35<height:
                            piece(f"Bolt{j}_{k}",u,0,b+.06,.32,depth*.75,.25,("Terracotta","Sage","Ochre")[k%3])
                    elif kind=="drying_rack":
                        if b+.35<height:
                            piece(f"Bowl{j}_{k}",u,0,b+.06,.3,.3,.18,("Terracotta","Ochre")[k%2],"Cylinder")
                    elif kind=="herb_rack":
                        if b+.3<height:piece(f"Herbs{j}_{k}",u,0,b+.06,.16,.2,.24,"Sage","Sphere")
                    elif b+.32<height:jar(f"Vessel{j}_{k}",u,0,b+.06,.24,.25,"Terracotta")
        elif kind in ("preparation_table","cutting_table"):
            table(width,depth,height)
            if kind=="preparation_table":
                if (f["block"]//4)%2==0:
                    piece("Mortar",-.55,0,height,.32,.32,.21,"Limestone","Cylinder")
                    piece("Pestle",-.55,0,height+.17,.09,.09,.18,"Timber","Cylinder")
                    piece("HerbBundle",0,-.25,height,.42,.18,.12,"Sage","Sphere")
                else:
                    piece("AlembicBase",-.55,0,height,.32,.32,.09,"Iron","Cylinder")
                    piece("Alembic",-.55,0,height+.09,.30,.30,.33,"Ochre","Sphere")
                    piece("AlembicNeck",-.55,0,height+.38,.12,.12,.17,"Ochre","Cylinder")
                jar("MedicineJar",.5,0,height,.22,.33,"Sage")
            else:
                piece("Cloth",-.15,0,height,width*.55,depth*.8,.02,"Terracotta")
                piece("Roll",-.65,0,height+.02,.2,depth*.8,.18,"Sage")
                if (f["block"]//4)%2==0:
                    for j,u in enumerate((.1,.38)):
                        piece(f"ThreadSpools{j}",u,-.15,height+.02,.16,.16,.20,"Ochre","Cylinder")
                else:
                    piece("Shears",.22,-.13,height+.025,.35,.045,.025,"Iron")
                    piece("ShearsBlade",.22,-.13,height+.052,.29,.045,.025,"Iron")
        elif kind=="loom":
            for j,u in enumerate((-width/2+.08,width/2-.08)):
                for k,v in enumerate((-depth/2+.08,depth/2-.08)):
                    piece(f"Frame{j}_{k}",u,v,0,.13,.13,height,"Timber")
            for j,b in enumerate((.3,1.1,height-.15)):
                for k,v in enumerate((-depth/2+.08,depth/2-.08)):
                    piece(f"Beam{j}_{k}",0,v,b,width,.12,.12,"Timber")
            for j in range(13):
                u=-width*.43+j*width*.86/12
                piece(f"Warp{j}",u,0,1.21,.025,depth*.8,.025,"PlasterCream")
            piece("WovenCloth",0,-depth*.28,1.22,width*.8,depth*.38,.045,
                  ("Terracotta","Sage")[(f["block"]//4)%2])
        elif kind=="pottery_wheel":
            piece("Base",0,0,0,width*.9,depth*.9,.16,"Timber")
            piece("Spindle",0,0,.16,.2,.2,.52,"Timber","Cylinder")
            piece("Wheel",0,0,.68,width*.8,depth*.8,.1,"Timber","Cylinder")
            if (f["block"]//4)%2==0:
                piece("ClayBowl",0,0,.78,.45,.45,.18,"Terracotta","Cylinder")
                piece("BowlLip",0,0,.94,.48,.48,.05,"Ochre","Cylinder")
            else:
                jar("ClayJar",0,0,.78,.28,.27,"Terracotta")
        elif kind=="kiln":
            piece("Body",0,0,0,width,depth,1.45,"Limestone")
            piece("KilnMouth",0,-depth/2-.012,.35,width*.53,.025,.75,"Mortar")
            piece("Lintel",0,-depth/2,1.1,width*.7,.12,.16,"Sandstone")
            piece("Hood",0,0,1.45,width*.82,depth*.82,.7,"Limestone")
            piece("Flue",0,0,2.15,width*.35,depth*.4,.45,"Sandstone")
        else:
            raise ValueError("Unknown shop fixture: "+kind)
    # Painted trade emblems sit on the inner entrance wall, beside the door.
    # Their position follows the room orientation and leaves the stair lane free.
    for r in data["rooms"]:
        nx,nz=r["normal"];tx,tz=-nz,nx
        yaw=90 if nx==1 else 270 if nx==-1 else 180 if nz==1 else 0
        side=-1 if r["doorU"]>=0 else 1
        def emblem(tag,u,v,h,w,d,sh,tone,shape="Cube"):
            u+=side*2.7
            x=r["door"][0]+tx*u-nx*v
            z=r["door"][1]+tz*u-nz*v
            part(parts,f"TradeEmblem{r['block']}_{tag}",[x,z,h],[w,d,sh],tone,shape,
                 rotation=(0,yaw,0),feature="trade-emblem")
        emblem("Frame",0,.56,2.1,1.14,.08,1.02,"Timber")
        emblem("Paint",0,.615,2.1,.98,.035,.86,("Terracotta","Sage","Ochre","Terracotta")[r["kind"]])
        if r["kind"]==0:
            emblem("Tankard",0,.65,2.10,.36,.04,.48,"PlasterCream")
            emblem("TankardHandle",.25,.65,2.13,.14,.04,.24,"PlasterCream")
        elif r["kind"]==1:
            emblem("Mortar",0,.65,1.98,.49,.04,.21,"PlasterCream")
            emblem("MortarPestle",.10,.65,2.25,.09,.04,.32,"PlasterCream")
        elif r["kind"]==2:
            emblem("Spindle",0,.65,2.10,.09,.04,.62,"PlasterCream")
            emblem("SpindleThread",0,.65,2.10,.40,.04,.27,"Terracotta")
        else:
            emblem("Vase",0,.65,2.02,.37,.04,.40,"PlasterCream")
            emblem("VaseNeck",0,.65,2.29,.19,.04,.18,"PlasterCream")
    return parts
