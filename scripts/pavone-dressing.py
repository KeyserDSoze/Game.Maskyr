"""What the Piazza del Pavone looks like (#312, #317).

A pure plan read from the exported C# layout: every piece of furniture modelled, each house
with its own walls, windows and colours, rooms with floors, beams, wall hangings and light,
the streets paved and strung with flags, and the peacock fountain. The layout owns every
collision; nothing planned here touches play.
"""
import itertools
import math
import runpy
from pathlib import Path

HERE=Path(__file__).parent
shapes=runpy.run_path(str(HERE/"pavone-shapes.py"))
furniture=runpy.run_path(str(HERE/"pavone-furniture.py"))
props=runpy.run_path(str(HERE/"pavone-models.py"))
homes=runpy.run_path(str(HERE/"pavone-homes.py"))
Canvas,Frame,chance,pick=shapes["Canvas"],shapes["Frame"],shapes["chance"],shapes["pick"]
MODELS=furniture["MODELS"]

VERSION=1
MAP="piazza-del-pavone-v1"

# Tone: (surface family, linear colour). Families are the materials the editor builds.
TONES={
    "Walnut":("Wood",(.13,.068,.032)),"Oak":("Wood",(.30,.175,.08)),"PaleWood":("Wood",(.48,.33,.18)),"Board":("Wood",(.22,.125,.058)),
    "Iron":("Metal",(.045,.045,.05)),"Brass":("Metal",(.60,.41,.13)),"Gold":("Metal",(.78,.55,.14)),"Pewter":("Metal",(.34,.35,.37)),
    "Copper":("Metal",(.55,.23,.10)),"Linen":("Flat",(.72,.66,.53)),"Wool":("Flat",(.52,.47,.38)),"Sack":("Flat",(.40,.30,.16)),
    "Flour":("Flat",(.82,.79,.72)),"Hide":("Flat",(.36,.19,.08)),"Flax":("Flat",(.62,.52,.30)),"Wicker":("Wood",(.34,.215,.085)),"Onion":("Flat",(.55,.22,.07)),
    "Sausage":("Flat",(.24,.042,.024)),"Silver":("Metal",(.66,.66,.63)),
    "Velvet":("Flat",(.30,.012,.03)),"Crimson":("Flat",(.45,.035,.03)),"Indigo":("Flat",(.035,.065,.24)),"Saffron":("Flat",(.72,.40,.03)),
    "Verdigris":("Flat",(.055,.23,.18)),"Moss":("Flat",(.10,.18,.045)),"Leaf":("Flat",(.055,.21,.045)),"Olive":("Flat",(.17,.22,.11)),
    "Grass":("Flat",(.09,.16,.045)),"Gravel":("Flat",(.40,.34,.24)),"Blossom":("Flat",(.62,.09,.17)),"Terracotta":("Flat",(.46,.165,.07)),
    "Glaze":("Metal",(.10,.22,.42)),"Glass":("Mirror",(.045,.085,.075)),"Mirror":("Mirror",(.42,.47,.50)),"Bread":("Flat",(.55,.30,.09)),
    "Apple":("Flat",(.48,.05,.025)),"Ham":("Flat",(.36,.08,.06)),"Cheese":("Flat",(.78,.55,.15)),"Parchment":("Flat",(.70,.58,.34)),
    "Leather":("Flat",(.19,.075,.028)),"Straw":("Flat",(.66,.48,.13)),"Soot":("Flat",(.012,.010,.008)),
    "Marble":("Flat",(.76,.72,.64)),"PietraSerena":("Masonry",(.24,.27,.30)),"Travertine":("Masonry",(.68,.58,.42)),
    "Flagstone":("Masonry",(.36,.33,.28)),"Mortar":("Flat",(.24,.20,.16)),"Brick":("Masonry",(.46,.18,.08)),"Stair":("Masonry",(.55,.46,.33)),
    "Plaster":("Plaster",(.72,.64,.48)),"Ceiling":("Plaster",(.74,.69,.57)),"Cotto":("Cotto",(.62,.34,.18)),"Cobble":("Paving",(.50,.45,.37)),
    "RoofTrim":("Roofing",(.44,.14,.07)),"Water":("Water",(.02,.13,.16)),"Flame":("Flame",(1.,.46,.11)),"Daylight":("Daylight",(.95,.82,.60)),
    "Lantern":("Lantern",(1.,.60,.22)),"DyeIndigo":("Water",(.02,.03,.22)),"DyeCrimson":("Water",(.28,.01,.01)),
    "DyeSaffron":("Water",(.55,.25,.01)),"PeacockBlue":("Metal",(.012,.09,.52)),"PeacockGreen":("Metal",(.015,.34,.22)),
    "WallTrim":("Plaster",(.66,.55,.38)),"Bridge":("Plaster",(.62,.47,.28)),"Boundary":("Masonry",(.42,.35,.26)),
}
ROUGHNESS={"Metal":.38,"Mirror":.08,"Water":.08,"Flat":.86,"Plaster":.9,"Masonry":.92,"Paving":.94,"Roofing":.82,"Cotto":.86}
METALLIC={"Metal":.85,"Mirror":1.}

# Each house of the atlas has its own walls, colours, windows and street band.
HOUSES={
    "A":{"wall":("Masonry",(.50,.37,.23)),"roof":(.40,.11,.055),"accent":"Velvet","cloth":("Velvet","Crimson","Saffron"),
         "shutter":"Walnut","noble":True,"window":"bifora","street":"Flagstone","sign":"Velvet"},
    "B":{"wall":("Plaster",(.76,.68,.46)),"roof":(.50,.19,.09),"accent":"Indigo","cloth":("Indigo","Linen","Verdigris"),
         "shutter":"Verdigris","noble":True,"window":"garden","street":"Travertine","sign":"Verdigris"},
    "C":{"wall":("Plaster",(.70,.42,.14)),"roof":(.33,.10,.06),"accent":"Saffron","cloth":("Saffron","Crimson","Linen"),
         "shutter":"Walnut","noble":False,"window":"barred","street":"Flagstone","sign":"Gold"},
    "D":{"wall":("Plaster",(.64,.30,.23)),"roof":(.46,.15,.08),"accent":"Saffron","cloth":("Saffron","Linen","Moss"),
         "shutter":"Moss","noble":False,"window":"lantern","street":"Cotto","sign":"Saffron"},
    "E":{"wall":("Plaster",(.55,.19,.085)),"roof":(.30,.085,.05),"accent":"Crimson","cloth":("Crimson","Linen","Saffron"),
         "shutter":"Oak","noble":False,"window":"inn","street":"Cotto","sign":"Crimson"},
    "F":{"wall":("Plaster",(.42,.46,.47)),"roof":(.52,.22,.10),"accent":"Indigo","cloth":("Indigo","Crimson","Saffron","Verdigris"),
         "shutter":"Indigo","noble":False,"window":"dyer","street":"PietraSerena","sign":"Indigo"},
    "G":{"wall":("Plaster",(.36,.48,.30)),"roof":(.42,.13,.065),"accent":"Verdigris","cloth":("Verdigris","Linen","Moss"),
         "shutter":"Moss","noble":False,"window":"arched","street":"Travertine","sign":"Moss"},
    "H":{"wall":("Plaster",(.68,.56,.31)),"roof":(.36,.12,.07),"accent":"Indigo","cloth":("Indigo","Saffron","Crimson","Linen"),
         "shutter":"Indigo","noble":False,"window":"weaver","street":"Flagstone","sign":"Indigo"},
}
for letter,house in HOUSES.items():
    TONES["Wall"+letter]=house["wall"]
    TONES["Tile"+letter]=("Roofing",house["roof"])
for number,colour in enumerate(((.66,.50,.30),(.60,.34,.22),(.70,.62,.44),(.50,.42,.30))):
    TONES["Backdrop%d"%number]=("Plaster",colour)

NOBLE_ROOMS={"BanquetHall","GreatHall","AudienceHall","MusicRoom","Library","Study","GuildHall","Goldsmith","MoneyChanger"}
BOARD_ROOMS={"Bedroom","GuestRoom","ServantRoom","Wardrobe","DressingRoom","ReadingRoom","PrivateRoom","Parlour","LivingRoom",
             "DiningRoom","CommonRoom","Dormitory","Attic","Archive","EmbroideryRoom","Tailor","Loom","Bookshop","Barber",
             "Apothecary","FabricShop","Shop","Cobbler","BackShop","WaitingRoom","PorterLodge","TavernTables","Tavern"}
FLAG_ROOMS={"Kitchen","Pantry","Cellar","Storeroom","Stable","CarriageHouse","Washhouse","Bakery","DyeWorks","Warehouse",
            "ServiceRoom","Laboratory","WineRoom","DryingRoom","Cashbox","TavernCounter"}
OPEN_ROOMS={"Courtyard","Garden","Void"}
UNFURNISHED_WALLS=OPEN_ROOMS|{"Stair","Loggia","Balcony"}


ARCHED=("bifora","arched","garden")


def house_of(data,x,y):
    """The house a point belongs to, or the nearest one."""
    def gap(building):
        (x0,y0),(x1,y1)=building["min"],building["max"]
        return math.hypot(max(x0-x,0,x-x1),max(y0-y,0,y-y1))
    return min(data["piazza"]["buildings"],key=gap)["id"]


def role_of(data,index):
    role=data["piazza"]["roles"][index]
    kind,_,rest=role.partition(":")
    return kind,rest


def surfaces(data):
    """The material of every collision box, or None where a model takes its place."""
    result=[]
    backdrops=0
    for index in range(len(data["boxes"])):
        kind,rest=role_of(data,index)
        if kind in ("furniture","rail","column","canopy","peacock"):tone=None
        elif kind=="ground":tone="Cobble"
        elif kind=="wall":tone="Wall"+rest
        elif kind=="screen":tone="Board"
        elif kind=="floor":tone="Ceiling"
        elif kind=="roof":tone="Tile"+rest
        elif kind=="stairfill":tone="Stair"
        elif kind=="parapet":tone="Travertine"
        elif kind=="bridge":tone="Bridge"
        elif kind=="bridgeroof":tone="TileA"
        elif kind=="balcony":tone="Travertine"
        elif kind=="scaffold":tone="Oak"
        elif kind=="stallpost":tone="Walnut"
        elif kind=="loggetta":tone="TileC"
        # The quarter's edge is drawn as more of the city, so the wall itself is not.
        elif kind=="boundary":tone=None
        elif kind=="backdrop":tone="Backdrop%d"%(backdrops%4);backdrops+=1
        else:raise ValueError("Unknown box role: "+kind)
        result.append(tone)
    return result


def furniture_pieces(data,canvas,sizes=None):
    plan=data["piazza"]
    rooms=plan["rooms"]
    counts={}
    for number,item in enumerate(plan["furniture"]):
        kind=item["kind"]
        counts[kind]=counts.get(kind,0)+1
        if kind=="fountain":continue
        x,y=item["x"],item["z"]
        size_x,size_y,height=item["size"]
        fx,fy=item["face"]
        room=rooms[item["room"]] if item["room"]>=0 else None
        if not fx and not fy:
            # Free-standing pieces lie along their long side and look into the room.
            if size_x>=size_y:fx,fy=0,1 if room is None or (room["min"][1]+room["max"][1])/2>=y else -1
            else:fx,fy=1 if room is None or (room["min"][0]+room["max"][0])/2>=x else -1,0
        width,depth=(size_y,size_x) if fx else (size_x,size_y)
        letter=plan["buildings"][room["building"]]["id"] if room else house_of(data,x,y)
        frame=Frame(canvas,x,y,item["height"],(fx,fy),kind)
        seed=counts[kind]-1 if kind=="stall" else chance(kind,round(x,2),round(y,2),round(item["height"],2))
        start=len(canvas.parts)
        MODELS[kind](frame,width,depth,height,HOUSES[letter],seed)
        if sizes:props["substitute"](canvas,start,frame,kind,width,depth,height,seed,sizes)


def awnings(data,canvas):
    number=0
    for index,box in enumerate(data["boxes"]):
        if role_of(data,index)[0]!="canopy":continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        colour=("Crimson","Indigo","Saffron","Verdigris","Velvet","Terracotta")[number%6]
        number+=1
        strips=11
        for k in range(strips):
            tone=colour if k%2==0 else "Linen"
            u=x-w/2+(k+.5)*w/strips
            canvas.box((u,y,z+.04),(w/strips,d,h),tone,feature="awning")
            for side in (-1,1):
                canvas.box((u,y+side*d/2,z-.17),(w/strips-.05,.03,.26),tone,shadow=False,feature="awning")


def balustrades(data,canvas):
    for index,box in enumerate(data["boxes"]):
        kind=role_of(data,index)[0]
        if kind not in ("rail","column"):continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        foot=z-h/2
        if kind=="column":
            thick=min(w,d)*.82
            canvas.box((x,y,foot+.09),(w*1.2,d*1.2,.18),"PietraSerena",feature="column")
            canvas.add("Cylinder",(x,y,foot+h/2),(thick,thick,h-.36),"Travertine",feature="column")
            canvas.add("Cylinder",(x,y,foot+h-.3),(thick*1.25,thick*1.25,.12),"PietraSerena",feature="column")
            canvas.box((x,y,foot+h-.12),(w*1.3,d*1.3,.24),"PietraSerena",feature="column")
            continue
        along_x=w>=d
        length=w if along_x else d
        canvas.box((x,y,foot+h-.05),(w,.16,.1) if along_x else (.16,d,.1),"Walnut",feature="rail")
        canvas.box((x,y,foot+.05),(w,.1,.1) if along_x else (.1,d,.1),"Walnut",feature="rail")
        count=max(2,int(length/.27)+1)
        for k in range(count):
            t=-length/2+.05+k*(length-.1)/(count-1)
            thick=.09 if k in (0,count-1) else .055
            canvas.add("Cylinder",(x+t if along_x else x,y if along_x else y+t,foot+h/2),(thick,thick,h-.12),"Walnut",feature="rail")


def balconies(data,canvas):
    """An iron rail round every kitchen's balcony and two stone brackets under its slab. The rail
    is only drawn: a climber vaults it from the edge of the slab."""
    for door in data["piazza"]["doors"]:
        if door["kind"]!="balcony":continue
        nx,ny=door["normal"]
        # The door hangs in the middle of the wall; the slab starts at its face and reaches 1.4 m out.
        fx,fy,z=door["x"]+nx*.2,door["z"]+ny*.2,door["floor"]

        def at(t,out,up):
            return fx-ny*t+nx*out,fy+nx*t+ny*out,z+up

        def size(along,deep,high):
            return (deep,along,high) if nx else (along,deep,high)

        for a,b in (((-.96,1.36),(.96,1.36)),((-.96,.04),(-.96,1.36)),((.96,.04),(.96,1.36))):
            canvas.rod(at(*a,1.),at(*b,1.),.06,"Iron",feature="rail")
            count=max(2,int(math.hypot(b[0]-a[0],b[1]-a[1])/.24)+1)
            for k in range(count):
                t,out=a[0]+(b[0]-a[0])*k/(count-1),a[1]+(b[1]-a[1])*k/(count-1)
                canvas.add("Cylinder",at(t,out,.5),(.03,.03,1.),"Iron",feature="rail")
        for t in (-.7,.7):
            canvas.box(at(t,.45,-.29),size(.16,.9,.18),"PietraSerena",feature="rail")
            canvas.box(at(t,.22,-.47),size(.16,.44,.18),"PietraSerena",feature="rail")


class Side:
    """One outer face of a house: positions run along it, `out` is the distance in front of it."""

    def __init__(self,building,name):
        (x0,y0),(x1,y1)=building["min"],building["max"]
        self.name=name
        self.along_x=name in ("S","N")
        self.line={"S":y0,"N":y1,"W":x0,"E":x1}[name]
        self.outward=-1 if name in ("S","W") else 1
        self.start,self.end=(x0,x1) if self.along_x else (y0,y1)

    def point(self,t,z,out):
        across=self.line+self.outward*out
        return (t,across,z) if self.along_x else (across,t,z)

    def size(self,length,depth,height):
        return (length,depth,height) if self.along_x else (depth,length,height)

    def box(self,canvas,t,z,out,length,depth,height,tone,shadow=True,feature="facade"):
        canvas.box(self.point(t,z,out),self.size(length,depth,height),tone,shadow=shadow,feature=feature)

    def disc(self,canvas,t,z,out,diameter,depth,tone,feature="facade"):
        """A round face standing upright on the wall, for medallions."""
        canvas.add("Cylinder",self.point(t,z,out),(diameter,diameter,depth),tone,
                   (0,0,90) if self.along_x else (90,0,0),False,feature)

    def arch(self,canvas,t,spring,radius,thick,out,tone,feature="facade",fill=None):
        """A round arch above an opening: a stone archivolt and, if asked, a filled lunette."""
        points=[self.point(t+radius*math.cos(math.pi*k/9),spring+radius*math.sin(math.pi*k/9),out) for k in range(10)]
        for a,b in zip(points,points[1:]):canvas.rod(a,b,thick,tone,True,feature)
        if not fill:return
        step=radius/6
        for k in range(6):
            half=math.sqrt(radius*radius-((k+.5)*step)**2)
            self.box(canvas,t,spring+(k+.5)*step,out-.03,2*half,.03,step+.004,fill,False,feature)

    def openings(self,data,building,floor):
        found=[]
        for opening in data["piazza"]["openings"]:
            if opening["building"]!=building or opening["floor"]!=floor or opening["alongX"]!=self.along_x:continue
            across,t=(opening["z"],opening["x"]) if self.along_x else (opening["x"],opening["z"])
            if abs(across-self.line)<.35:found.append((t-opening["width"]/2,t+opening["width"]/2,opening))
        return found


def blocked(data,point):
    """Whether another house or a facade beyond the street stands at a point."""
    for index,box in enumerate(data["boxes"]):
        if role_of(data,index)[0] not in ("backdrop","bridge","boundary"):continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        if abs(point[0]-x)<w/2+.05 and abs(point[1]-y)<d/2+.05 and abs(point[2]-z)<h/2+.05:return True
    return False


def split(start,end,gaps,margin=0.):
    """What is left of a span once the gaps are cut out of it."""
    pieces=[];at=start
    for low,high in sorted((g[0]-margin,g[1]+margin) for g in gaps):
        if low>at:pieces.append((at,min(low,end)))
        at=max(at,high)
    if at<end:pieces.append((at,end))
    return [(a,b) for a,b in pieces if b-a>.05]


def home_spans(data,index,side,floor):
    """The stretches of a face that are the outer walls of the tenement's small rooms."""
    axis=0 if side.along_x else 1
    spans=[]
    for room in data["piazza"]["rooms"]:
        if room["building"]!=index or room["floor"]!=floor or room.get("trade","None")=="None":continue
        edge=room["min" if side.name in ("S","W") else "max"][1-axis]
        if abs(edge-side.line)<.5:spans.append((room["min"][axis],room["max"][axis]))
    return sorted(spans)


def window_positions(data,index,side,floor):
    usable=side.end-side.start-2.8
    count=max(1,int(usable/3.3)+1)
    gaps=side.openings(data,index,floor)
    places=[(side.start+side.end)/2 if count==1 else side.start+1.4+k*usable/(count-1) for k in range(count)]
    # Every small room of the tenement has its own window, clear of the walls between them.
    spans=home_spans(data,index,side,floor)
    if spans:places=sorted([t for t in places if all(t+1.15<a or t-1.15>b for a,b in spans)]+[(a+b)/2 for a,b in spans])
    for k,t in enumerate(places):
        if all(t+1.15<low or t-1.15>high for low,high,_ in gaps):yield k,t


def holds(data,canvas):
    """The sill and lintel courses a climber hangs from, exactly where the layout puts the hands."""
    for edge in data["hangEdges"]:
        if not edge.get("hold"):continue
        (ax,ay,z),(bx,by,_)=edge["a"],edge["b"]
        nx,ny=edge["outward"]
        x,y,length=(ax+bx)/2,(ay+by)/2,math.hypot(bx-ax,by-ay)+.1
        for out,proud,below,thick in ((.07,.14,.06,.12),(.045,.09,.15,.06)):
            canvas.box((x+nx*out,y+ny*out,z-below),(proud,length,thick) if nx else (length,proud,thick),
                       "PietraSerena",shadow=thick>.1,feature="hold")


def stair_slits(data,canvas,building,side,floor):
    """A stairwell's narrow light, plainly nothing to climb through."""
    heights=building["heights"]
    base=heights[floor]
    across={"S":2,"N":3,"W":0,"E":1}[side.name]
    for cell in building["stairs"]:
        bounds=building["cells"][cell]
        if abs(bounds[across]-side.line)>.05:continue
        low,high=(bounds[0],bounds[1]) if side.along_x else (bounds[2],bounds[3])
        t=(low+high)/2
        if blocked(data,side.point(t,base+2.1,.4)):continue
        side.box(canvas,t,base+2.1,.012,.3,.024,1.,"Glass",False,"window")
        for edge in (-1,1):side.box(canvas,t+edge*.2,base+2.1,.035,.1,.07,1.02,"PietraSerena",True,"window")
        side.box(canvas,t,base+1.55,.05,.5,.1,.1,"PietraSerena",True,"window")
        side.box(canvas,t,base+2.65,.045,.5,.09,.1,"PietraSerena",True,"window")


def facade_window(canvas,side,t,sill,height,house,seed,room_for_lamp):
    style=house["window"]
    width=1.0 if style!="garden" else 1.15
    mid=sill+height/2
    side.box(canvas,t,mid,.012,width,.024,height,"Glass",False,"window")
    for edge in (-1,1):
        side.box(canvas,t+edge*(width/2+.06),mid,.045,.12,.09,height+.02,"PietraSerena",True,"window")
    side.box(canvas,t,sill-.07,.09,width+.34,.18,.14,"PietraSerena",True,"window")
    side.box(canvas,t,sill+height+.07,.065,width+.3,.13,.14,"PietraSerena",True,"window")
    side.box(canvas,t,mid,.035,.05,.03,height,"Walnut",False,"window")
    side.box(canvas,t,sill+height*.66,.035,width,.03,.05,"Walnut",False,"window")
    if style in ARCHED:
        side.arch(canvas,t,sill+height+.14,width/2+.02,.11,.065,"PietraSerena","window","Glass")
    if style=="bifora":
        canvas.add("Cylinder",side.point(t,mid,.085),(.09,.09,height),"Marble",feature="window")
    if style=="barred":
        for k in range(5):
            canvas.add("Cylinder",side.point(t-width/2+.1+k*(width-.2)/4,mid,.11),(.028,.028,height),"Iron",feature="window")
        for level in (.28,.72):side.box(canvas,t,sill+height*level,.11,width,.03,.035,"Iron",False,"window")
        return
    closed=chance(seed,"closed")%5==0
    for edge in (-1,1):
        at=t+edge*(width/4 if closed else width*.76+.13)
        side.box(canvas,at,mid,.075 if closed else .035,width/2-.02,.055,height-.04,house["shutter"],True,"shutter")
        for level in (.22,.5,.78):
            side.box(canvas,at,sill+height*level,.108 if closed else .068,width/2-.1,.012,.05,"Walnut",False,"shutter")
    # Nothing may reach far out from the face: a climber hangs right in front of it.
    extra=chance(seed,"extra")%6
    if style=="garden" or extra==0:
        side.box(canvas,t,sill-.34,.11,width+.1,.18,.16,"Terracotta",True,"flowers")
        for k in range(7):
            at=t-width/2+.07+k*width/6.4
            canvas.add("Sphere",side.point(at,sill-.23+(k%2)*.04,.12),(.16,.16,.14),"Leaf",feature="flowers")
            canvas.add("Sphere",side.point(at+.05,sill-.19+(k%3)*.02,.17),(.06,.06,.06),
                       pick(("Blossom","Saffron","Linen","Crimson"),seed,k),feature="flowers")
    elif style in ("dyer","weaver") or extra==1:
        tone=pick(house["cloth"],seed,"cloth")
        side.box(canvas,t,sill-.02,.2,width*.7,.1,.06,tone,False,"cloth")
        side.box(canvas,t+.05,sill-.55,.19,width*.66,.025,1.05,tone,True,"cloth")
    elif extra==2:
        canvas.rod(side.point(t-.7,sill-.14,.19),side.point(t+.7,sill-.14,.19),.02,"Iron",feature="laundry")
        for k in range(3):
            side.box(canvas,t-.45+k*.45,sill-.44-(k%2)*.08,.19,.34,.02,.55+(k%2)*.16,
                     pick(("Linen","Wool",house["accent"]),seed,k),True,"laundry")
    if style=="lantern" and room_for_lamp:
        at=t+width*1.3
        side.box(canvas,at,sill+.6,.12,.2,.16,.3,"Lantern",False,"lantern")
        side.box(canvas,at,sill+.79,.12,.26,.2,.07,"Iron",True,"lantern")
        side.box(canvas,at,sill+.6,.04,.05,.1,.05,"Iron",False,"lantern")


def inner_window(canvas,side,t,sill,height):
    """The same window from inside: a stone frame, daylight and the timber cross."""
    mid=sill+height/2
    side.box(canvas,t,mid,-.418,.96,.036,height-.05,"Daylight",False,"daylight")
    for edge in (-1,1):side.box(canvas,t+edge*.55,mid,-.45,.14,.1,height+.06,"PietraSerena",True,"daylight")
    side.box(canvas,t,sill+height+.07,-.45,1.24,.1,.14,"PietraSerena",True,"daylight")
    side.box(canvas,t,sill-.07,-.5,1.3,.2,.12,"PietraSerena",True,"daylight")
    side.box(canvas,t,mid,-.445,.05,.02,height,"Walnut",False,"daylight")
    side.box(canvas,t,sill+height*.62,-.445,.96,.02,.05,"Walnut",False,"daylight")
    for edge in (-1,1):side.box(canvas,t+edge*.82,mid,-.44,.3,.05,height,"Oak",False,"daylight")


def room_at(data,building,floor,x,y):
    for room in data["piazza"]["rooms"]:
        if room["building"]==building and room["floor"]==floor and \
           room["min"][0]-.05<=x<=room["max"][0]+.05 and room["min"][1]-.05<=y<=room["max"][1]+.05:return room
    return None


def facades(data,canvas):
    """Walls seen from the street: windows, cornices, eaves, corners, signs and lamps.

    Returns where the windows are seen from inside, so hangings leave them clear.
    """
    inside={}
    for index,building in enumerate(data["piazza"]["buildings"]):
        letter=building["id"]
        house=HOUSES[letter]
        heights=building["heights"]
        top=heights[-1]
        for name in ("S","N","W","E"):
            side=Side(building,name)
            length=side.end-side.start
            middle=(side.start+side.end)/2
            for floor in range(len(heights)-1):
                base,ceiling=heights[floor],heights[floor+1]-.2
                if floor==0:
                    # Downstairs the whole window stays below the courses a climber holds.
                    sill=base+1.2
                    height=min(1.1,ceiling-sill-(.7 if house["window"] in ARCHED else .5))
                    if height<.7:continue
                    places=list(window_positions(data,index,side,floor))
                    for k,t in places:
                        if blocked(data,side.point(t,sill+height/2,.4)):continue
                        lamp=all(t+1.6<low or t+1.0>high for low,high,_ in side.openings(data,index,floor))
                        facade_window(canvas,side,t,sill,height,house,chance(letter,name,floor,k),lamp)
                        x,y,_=side.point(t,0,-.9)
                        room=room_at(data,index,floor,x,y)
                        if room and room["use"]!="Void":
                            inner_window(canvas,side,t,sill,height)
                            inside.setdefault((index,floor,name,round(side.line,1)),[]).append((t-.98,t+.98))
                else:
                    # Upstairs every window is a real one, framed with the other openings; the game
                    # hangs its leaf. Only the stairwells have painted slits.
                    sill=base+.8
                    real=sorted((low+high)/2 for low,high,o in side.openings(data,index,floor) if o["kind"]=="window")
                    places=list(enumerate(real))
                    for k,t in places:
                        inside.setdefault((index,floor,name,round(side.line,1)),[]).append((t-.98,t+.98))
                        if house["window"]=="lantern" and chance(letter,name,floor,k)%3==0:
                            side.box(canvas,t+1.2,sill+.9,.12,.2,.16,.3,"Lantern",False,"lantern")
                            side.box(canvas,t+1.2,sill+1.09,.12,.26,.2,.07,"Iron",True,"lantern")
                            side.box(canvas,t+1.2,sill+.9,.04,.05,.1,.05,"Iron",False,"lantern")
                    stair_slits(data,canvas,building,side,floor)
                if floor==1 and letter in ("A","B","F"):
                    gaps=side.openings(data,index,floor)+side.openings(data,index,floor+1)
                    for (_,first),(_,second) in zip(places,places[1:]):
                        t=(first+second)/2
                        if second-first<3.05 or any(low-.6<t<high+.6 for low,high,_ in gaps) or \
                           blocked(data,side.point(t,base+1.5,.4)):continue
                        side.box(canvas,t,base+1.55,.165,.62,.035,2.5,house["accent"],True,"banner")
                        side.box(canvas,t,base+1.55,.188,.34,.012,2.1,"Gold",False,"banner")
                        side.box(canvas,t,base+1.55,.198,.22,.012,1.95,house["accent"],False,"banner")
                        canvas.rod(side.point(t-.45,base+2.85,.19),side.point(t+.45,base+2.85,.19),.05,"Brass",feature="banner")
            for level in heights[1:]:
                side.box(canvas,middle,level-.13,.065,length+.26,.13,.17,"Travertine",True,"cornice")
                side.box(canvas,middle,level-.25,.035,length+.14,.07,.07,"PietraSerena",False,"cornice")
            count=int(length/.6)
            for k in range(count):
                t=side.start+.3+k*(length-.6)/max(1,count-1)
                side.box(canvas,t,top-.34,.11,.11,.22,.16,"Walnut",True,"eaves")
            side.box(canvas,middle,top-.19,.115,length+.7,.23,.1,"RoofTrim",True,"eaves")
            if letter=="A":
                gaps=side.openings(data,index,0)
                for k in range(1,7):
                    z=k*.52
                    for a,b in split(side.start,side.end,gaps,.2):
                        side.box(canvas,(a+b)/2,z,.008,b-a,.016,.035,"Mortar",False,"rustication")
            if letter in ("A","C","G","B"):
                for k in range(int(top/.52)):
                    long=.66 if k%2==0 else .42
                    for end,step in ((side.start,1),(side.end,-1)):
                        side.box(canvas,end+step*long/2,k*.52+.26,.035,long,.07,.47,
                                 "PietraSerena" if letter in ("B","G") else "Travertine",True,"quoin")
            for low,high,opening in side.openings(data,index,0):
                if opening["kind"]!="entrance":continue
                t,wide=(low+high)/2,high-low
                # The leaves themselves swing with the match: the game draws them.
                # Under a balcony the portal takes a flat lintel: an arch would rise through its floor.
                if any(o["kind"]=="balcony" and a<high+.5 and b>low-.5 for a,b,o in side.openings(data,index,1)):
                    side.box(canvas,t,opening["top"]+.12,.075,wide+.5,.15,.24,"PietraSerena")
                else:
                    side.arch(canvas,t,opening["top"]+.1,wide/2+.14,.17,.075,"PietraSerena",fill=house["accent"])
                    side.disc(canvas,t,opening["top"]+.45,.065,.34,.014,"Gold")
                doors=side.openings(data,index,0)
                def free(*places):
                    return next((at for at in places if side.start+.4<at<side.end-.4 and
                                 all(at+.35<a or at-.35>b for a,b,_ in doors)),None)
                lamp=free(t+wide+.55,t-wide-.55)
                if lamp is not None:
                    side.box(canvas,lamp,2.3,.13,.24,.18,.36,"Lantern",False,"lantern")
                    side.box(canvas,lamp,2.53,.12,.3,.22,.08,"Iron",True,"lantern")
                    side.box(canvas,lamp,2.33,.03,.06,.06,.06,"Iron",False,"lantern")
                    canvas.light(side.point(lamp,2.3,.55),(255,156,60),900,850,"street")
                sign=free(t-wide-.6,t+wide+1.3)
                if sign is None or sign==lamp:continue
                # A painted board flat on the wall, under an iron rail.
                canvas.rod(side.point(sign-.42,2.62,.06),side.point(sign+.42,2.62,.06),.04,"Iron",feature="sign")
                side.box(canvas,sign,2.26,.035,.66,.05,.62,house["sign"],True,"sign")
                side.box(canvas,sign,2.26,.065,.46,.014,.42,"Parchment",False,"sign")
                side.box(canvas,sign,2.26,.076,.24,.012,.22,house["accent"],False,"sign")
    return inside


def doorways(data,canvas):
    """Stone or timber surrounds on every door, arch and leap window."""
    plan=data["piazza"]
    for opening in plan["openings"]:
        building=plan["buildings"][opening["building"]]
        (x0,y0),(x1,y1)=building["min"],building["max"]
        along_x=opening["alongX"]
        x,y=opening["x"],opening["z"]
        line=y if along_x else x
        outer=min(abs(line-(y0 if along_x else x0)),abs(line-(y1 if along_x else x1)))<.35
        thick=.4 if outer else .16 if opening["kind"]=="inner" else .3
        base,top,width=opening["height"],opening["top"],opening["width"]
        bottom=opening["bottom"]
        heights=building["heights"]
        storey=heights[min(opening["floor"]+1,len(heights)-1)]-heights[opening["floor"]]-.2
        tone="PietraSerena" if outer else "Walnut"
        t=x if along_x else y
        for face in (-1,1):
            across=line+face*(thick/2+.02)
            def block(at,z,length,height,depth=.05,colour=tone,shift=0.):
                c=across+face*shift
                canvas.box((at,c,z) if along_x else (c,at,z),(length,depth,height) if along_x else (depth,length,height),
                           colour,feature="doorway")
            for edge in (-1,1):block(t+edge*(width/2+.065),base+(bottom+top)/2,.13,top-bottom)
            if top+.14<=storey:block(t,base+top+.07,width+.26,.14,.07)
            if bottom>0:block(t,base+bottom-.06,width+.34,.12,.18)


def floors(data,canvas):
    """Every room's own floor, laid only where a floor really is."""
    plan=data["piazza"]
    slabs={}
    for index,box in enumerate(data["boxes"]):
        kind,letter=role_of(data,index)
        if kind!="floor":continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        slabs.setdefault((letter,round(z+h/2,1)),[]).append((x-w/2,x+w/2,y-d/2,y+d/2))
    for number,room in enumerate(plan["rooms"]):
        use=room["use"]
        if use=="Void":continue
        building=plan["buildings"][room["building"]]
        (x0,y0),(x1,y1)=room["min"],room["max"]
        top=room["height"]
        if room["floor"]==0:pieces=[(x0,x1,y0,y1)]
        else:
            pieces=[]
            for a,b,c,d in slabs.get((building["id"],round(top,1)),()):
                piece=(max(a,x0),min(b,x1),max(c,y0),min(d,y1))
                if piece[1]-piece[0]>.05 and piece[3]-piece[2]>.05:pieces.append(piece)
        for piece in pieces:floor_pattern(canvas,use,piece,(x0,x1,y0,y1),top,number)


def stairs(data,canvas):
    """The steps of every flight, from its foot to exactly the floor it reaches. Bodies follow the
    straight slope of the layout, which passes through the middle of each tread."""
    floors_and_roofs=[box for index,box in enumerate(data["boxes"]) if role_of(data,index)[0] in ("floor","roof")]
    for flight in data["piazza"]["flights"]:
        (bx,by,low),(rx,ry,high),_=flight["bottom"],flight["rim"],flight["landing"]
        half=flight["halfWidth"]
        run=math.hypot(rx-bx,ry-by)
        ux,uy=(rx-bx)/run,(ry-by)/run
        rise=high-low
        count=max(2,math.ceil(rise/.2))
        tread=run/count

        def at(s,side=0.):
            return bx+ux*s-uy*side,by+uy*s+ux*side

        def step(start,end,top,feature):
            x,y=at((start+end)/2)
            size=(end-start,half*2+.04) if abs(ux)>abs(uy) else (half*2+.04,end-start)
            canvas.box((x,y,top-.11),(*size,.22),"PietraSerena",feature=feature)

        for i in range(1,count+1):
            step((i-.5)*tread,min(run,(i+.5)*tread),low+rise*i/count,"stair-tread")
        # The floor above starts a little past the top step: a last stone bridges to it.
        reach=run
        while reach<run+1.5:
            x,y=at(reach+.01)
            if any(abs(b["center"][2]+b["size"][2]/2-high)<.05 and abs(x-b["center"][0])<=b["size"][0]/2
                   and abs(y-b["center"][1])<=b["size"][1]/2 for b in floors_and_roofs):break
            reach+=.05
        if reach>run:step(run,reach,high,"stair-landing")
        # The vault under the steps, closing them from below all the way up. It starts where it
        # clears the underside of the floor the flight stands on.
        foot=.12*run/rise
        canvas.box((*at((foot+run)/2),low+rise*(foot+run)/2/run-.22),
                   (math.hypot(run-foot,rise*(run-foot)/run),half*2,.16),"PietraSerena",
                   (math.degrees(math.atan2(rise,run)),math.degrees(math.atan2(uy,ux)),0),feature="stair-frame")
        # A handrail on the side away from the wall.
        ox,oy=flight["outward"]
        side=(half-.05)*(1 if uy*ox-ux*oy>0 else -1)
        posts=max(2,int(run/1.2)+1)
        for k in range(posts):
            s=.2+k*(run-.4)/(posts-1)
            foot=low+rise*s/run
            canvas.rod((*at(s,side),foot-.2),(*at(s,side),foot+.95),.07,"Walnut",feature="stair-frame")
        canvas.rod((*at(.2,side),low+rise*.2/run+.95),(*at(run-.2,side),high-rise*.2/run+.95),.09,"Walnut",feature="stair-frame")


def tiles(canvas,piece,room,top,wide,deep,tones,offset=False):
    a,b,c,d=piece
    x0,x1,y0,y1=room
    for j in range(int((y1-y0)/deep)+1):
        low=max(c,y0+j*deep);high=min(d,y0+(j+1)*deep)
        if high-low<.03:continue
        shift=wide/2 if offset and j%2 else 0
        for i in range(-1,int((x1-x0)/wide)+1):
            left=max(a,x0+i*wide+shift);right=min(b,x0+(i+1)*wide+shift)
            if right-left<.03:continue
            canvas.slab(left+.006,right-.006,low+.006,high-.006,top,.012,tones[(i+j)%len(tones)],"floor")


def floor_pattern(canvas,use,piece,room,height,number):
    a,b,c,d=piece
    top=height+.012
    if use in NOBLE_ROOMS:
        tiles(canvas,piece,room,top,1.15,1.15,("Marble","PietraSerena"))
    elif use in BOARD_ROOMS:
        long_x=room[1]-room[0]>=room[3]-room[2]
        boards=("Oak","Board","Oak","PaleWood")
        start,end=(c,d) if long_x else (a,b)
        origin=room[2] if long_x else room[0]
        k=int((start-origin)/.34)
        while origin+k*.34<end:
            low=max(start,origin+k*.34);high=min(end,origin+(k+1)*.34)
            if high-low>.03:
                tone=boards[(k+number)%4]
                if long_x:canvas.slab(a,b,low+.004,high-.004,top,.012,tone,"floor")
                else:canvas.slab(low+.004,high-.004,c,d,top,.012,tone,"floor")
            k+=1
    elif use in FLAG_ROOMS:
        tiles(canvas,piece,room,top,1.5,1.0,("Flagstone","Flagstone","Stair"),True)
    elif use=="Garden":
        canvas.slab(a,b,c,d,top,.012,"Grass","floor")
        cx,cy=(a+b)/2,(c+d)/2
        canvas.slab(cx-.7,cx+.7,c,d,top+.006,.008,"Gravel","floor")
        canvas.slab(a,b,cy-.7,cy+.7,top+.006,.008,"Gravel","floor")
        for k in range(70):
            x=a+.4+(chance("g",k)%1000)/1000*(b-a-.8);y=c+.4+(chance("h",k)%1000)/1000*(d-c-.8)
            if abs(x-cx)<1 or abs(y-cy)<1:continue
            canvas.add("Sphere",(x,y,height+.07),(.42,.42,.16),"Leaf" if k%3 else "Moss",feature="garden")
            canvas.add("Sphere",(x+.1,y,height+.16),(.09,.09,.08),pick(("Blossom","Saffron","Linen"),k),shadow=False,feature="garden")
    else:
        canvas.slab(a,b,c,d,top,.012,"Cotto","floor")


def roofs_and_beams(data,canvas):
    for index,box in enumerate(data["boxes"]):
        if role_of(data,index)[0]!="roof":continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        canvas.box((x,y,z-h/2-.012),(w,d,.022),"Ceiling",shadow=False,feature="ceiling")
    for room in data["piazza"]["rooms"]:
        if room["use"] in OPEN_ROOMS or room["use"] in ("Stair","Loggia","Balcony"):continue
        (x0,y0),(x1,y1)=room["min"],room["max"]
        along_x=x1-x0<=y1-y0
        span=(y1-y0) if along_x else (x1-x0)
        count=max(1,int(span/1.5))
        z=room["ceiling"]-.08
        for k in range(count):
            at=(k+.5)*span/count
            if along_x:canvas.box(((x0+x1)/2,y0+at,z),(x1-x0,.16,.12),"Walnut",shadow=False,feature="beam")
            else:canvas.box((x0+at,(y0+y1)/2,z),(.16,y1-y0,.12),"Walnut",shadow=False,feature="beam")


class Wall:
    """One side of a room, seen from inside: `out` is the distance into the room."""

    def __init__(self,room,name):
        (x0,y0),(x1,y1)=room["min"],room["max"]
        self.name=name
        self.along_x=name in ("S","N")
        self.line={"S":y0,"N":y1,"W":x0,"E":x1}[name]
        self.inward=1 if name in ("S","W") else -1
        self.start,self.end=(x0,x1) if self.along_x else (y0,y1)

    def point(self,t,z,out):
        across=self.line+self.inward*out
        return (t,across,z) if self.along_x else (across,t,z)

    def box(self,canvas,t,z,out,length,depth,height,tone,shadow=True):
        canvas.box(self.point(t,z,out),(length,depth,height) if self.along_x else (depth,length,height),
                   tone,shadow=shadow,feature="hanging")


def free_spans(data,number,wall,windows):
    """The stretches of a room's side with no door, window or tall piece against them."""
    plan=data["piazza"]
    room=plan["rooms"][number]
    gaps=[]
    for opening in plan["openings"]:
        if opening["building"]!=room["building"] or opening["floor"]!=room["floor"] or opening["alongX"]!=wall.along_x:continue
        across,t=(opening["z"],opening["x"]) if wall.along_x else (opening["x"],opening["z"])
        if abs(across-wall.line)<.45:gaps.append((t-opening["width"]/2,t+opening["width"]/2))
    for item in plan["furniture"]:
        if item["room"]!=number or item["size"][2]<1.35:continue
        half_x,half_y=item["size"][0]/2,item["size"][1]/2
        across,t,deep,wide=(item["z"],item["x"],half_y,half_x) if wall.along_x else (item["x"],item["z"],half_x,half_y)
        if abs(across-wall.line)<deep+.35:gaps.append((t-wide,t+wide))
    building=plan["buildings"][room["building"]]
    (x0,y0),(x1,y1)=building["min"],building["max"]
    edge={"S":y0,"N":y1,"W":x0,"E":x1}[wall.name]
    if abs(edge-wall.line)<.5:
        gaps+=windows.get((room["building"],room["floor"],wall.name,round(edge,1)),[])
    return split(wall.start+.25,wall.end-.25,gaps,.2)


def hanging(canvas,wall,t,base,kind,house,seed,room_width):
    accent=house["accent"]
    if kind=="tapestry":
        wide=min(1.7,room_width)
        wall.box(canvas,t,base+2.15,.028,wide,.03,1.9,accent)
        wall.box(canvas,t,base+2.15,.048,wide-.24,.012,1.64,"Gold",False)
        wall.box(canvas,t,base+2.15,.058,wide-.36,.012,1.52,pick(("Velvet","Indigo","Verdigris","Crimson"),seed),False)
        for k in range(3):
            wall.box(canvas,t+(k-1)*wide*.22,base+2.15+(.3 if k==1 else -.2),.068,.18,.012,.34,
                     pick(("Saffron","Linen","Moss","Gold"),seed,k),False)
        canvas.rod(wall.point(t-wide/2-.12,base+3.14,.08),wall.point(t+wide/2+.12,base+3.14,.08),.04,"Brass",feature="hanging")
    elif kind=="painting":
        wide=min(.95,room_width)
        wall.box(canvas,t,base+2.0,.035,wide,.05,.76,"Gold")
        wall.box(canvas,t,base+2.14,.064,wide-.14,.008,.34,"Indigo",False)
        wall.box(canvas,t,base+1.82,.064,wide-.14,.008,.28,"Moss",False)
        wall.box(canvas,t-.1,base+1.98,.07,.18,.008,.3,pick(("Crimson","Saffron","Linen","Terracotta"),seed),False)
        canvas.add("Sphere",wall.point(t-.1,base+2.18,.07),(.11,.11,.12),"Parchment",feature="hanging")
    elif kind=="shelf":
        wide=min(1.3,room_width)
        wall.box(canvas,t,base+1.75,.13,wide,.24,.05,"Oak")
        for edge in (-1,1):wall.box(canvas,t+edge*(wide/2-.1),base+1.65,.08,.05,.14,.16,"Walnut",False)
        for k in range(int(wide/.28)):
            at=t-wide/2+.18+k*.28
            tone=pick(("Terracotta","Pewter","Glaze","Glass","Copper"),seed,k)
            canvas.add("Sphere",wall.point(at,base+1.88,.13),(.18,.18,.2),tone,feature="hanging")
            canvas.add("Cylinder",wall.point(at,base+2.0,.13),(.08,.08,.08),tone,feature="hanging")
    elif kind=="pans":
        wide=min(1.4,room_width)
        canvas.rod(wall.point(t-wide/2,base+2.1,.1),wall.point(t+wide/2,base+2.1,.1),.035,"Iron",feature="hanging")
        for k in range(int(wide/.34)):
            at=t-wide/2+.2+k*.34
            if (seed+k)%3==0:
                canvas.rod(wall.point(at,base+2.1,.1),wall.point(at,base+1.82,.1),.012,"Straw",feature="hanging")
                for b in range(3):
                    canvas.add("Sphere",wall.point(at,base+1.78-b*.11,.12),(.13,.13,.12),"Linen",feature="hanging")
            else:
                wall.box(canvas,at,base+1.93,.08,.04,.04,.3,"Iron",False)
                canvas.add("Cylinder",wall.point(at,base+1.66,.1),(.3,.3,.07),"Copper",
                           (0,0,90) if wall.along_x else (90,0,0),True,"hanging")
    elif kind=="tools":
        wide=min(1.4,room_width)
        wall.box(canvas,t,base+2.0,.04,wide,.06,.1,"Walnut")
        for k in range(int(wide/.3)):
            at=t-wide/2+.18+k*.3
            wall.box(canvas,at,base+1.55,.09,.05,.05,.9,"PaleWood")
            wall.box(canvas,at,base+1.08 if k%2 else base+1.14,.09,.2 if k%2 else .1,.05,.1 if k%2 else .24,"Iron")
    elif kind=="rope":
        # Turns of rope over a peg, not quite on top of one another.
        for k,across in enumerate((.56,.52,.47)):
            turn=[wall.point(t+(k-1)*.015+math.cos(math.pi*i/6)*across/2,base+1.8-k*.015+math.sin(math.pi*i/6)*across/2,
                             .05+k*.022) for i in range(12)]
            for a,b in zip(turn,turn[1:]+turn[:1]):canvas.rod(a,b,.034,"Sack",False,"hanging")
        wall.box(canvas,t,base+2.12,.08,.08,.14,.08,"Iron",False)
        canvas.add("Sphere",wall.point(t+.7,base+1.5,.2),(.42,.42,.36),"Sack",feature="hanging")
    else:
        wall.box(canvas,t,base+1.9,.07,.1,.14,.06,"Brass")
        canvas.add("Cylinder",wall.point(t,base+2.02,.15),(.045,.045,.2),"Linen",feature="hanging")
        canvas.add("Cone",wall.point(t,base+2.17,.15),(.05,.05,.11),"Flame",shadow=False,feature="hanging")


def wall_kinds(use):
    if use=="Landing":return ("rope","shelf","sconce","tools","rope")
    if use in NOBLE_ROOMS:return ("tapestry","sconce","painting","tapestry","painting")
    if use in ("Kitchen","Pantry","Tavern","TavernCounter","TavernTables","Bakery"):return ("pans","shelf","pans","sconce")
    if use in ("Stable","CarriageHouse","Warehouse","Storeroom","Cellar","DyeWorks","WineRoom","Washhouse","Attic"):
        return ("tools","rope","shelf","rope")
    return ("painting","shelf","sconce","painting","shelf")


def walls(data,canvas,windows):
    plan=data["piazza"]
    counters={}
    for number,room in enumerate(plan["rooms"]):
        use=room["use"]
        if use in UNFURNISHED_WALLS:continue
        if room.get("trade","None")!="None":
            counter=counters.setdefault((room["trade"],use),itertools.count())
            for name in ("W","E","N","S"):
                wall=Wall(room,name)
                homes["walls"](canvas,wall,room,free_spans(data,number,wall,windows),counter)
            continue
        house=HOUSES[plan["buildings"][room["building"]]["id"]]
        base=room["height"]
        noble=use in NOBLE_ROOMS or (house["noble"] and use in BOARD_ROOMS)
        kinds=wall_kinds(use)
        k=chance(number)%len(kinds)
        for name in ("S","N","W","E"):
            wall=Wall(room,name)
            for a,b in free_spans(data,number,wall,windows):
                if noble:
                    wall.box(canvas,(a+b)/2,base+.52,.018,b-a,.024,1.02,"Walnut",False)
                    wall.box(canvas,(a+b)/2,base+1.06,.035,b-a,.05,.07,"Oak",False)
                length=b-a
                if length<.55:continue
                slots=max(1,int(length/2.3))
                for s in range(slots):
                    t=a+(s+.5)*length/slots
                    kind=kinds[k%len(kinds)] if length/slots>=1.15 else "sconce"
                    hanging(canvas,wall,t,base,kind,house,chance(number,name,s),length/slots-.25)
                    k+=1


def furnishings_of_rooms(data,canvas):
    """Rugs, chandeliers and the light of every room."""
    plan=data["piazza"]
    for number,room in enumerate(plan["rooms"]):
        use=room["use"]
        if use in OPEN_ROOMS:continue
        house=HOUSES[plan["buildings"][room["building"]]["id"]]
        (x0,y0),(x1,y1)=room["min"],room["max"]
        cx,cy,base=(x0+x1)/2,(y0+y1)/2,room["height"]
        wide,deep=x1-x0,y1-y0
        if use in NOBLE_ROOMS or use in ("Bedroom","GuestRoom","LivingRoom","Parlour","DiningRoom","PrivateRoom","ReadingRoom"):
            w,d=wide*.52,deep*.52
            for inset,level,tone in ((0,.018,house["accent"]),(.18,.022,"Gold"),(.3,.026,pick(("Velvet","Indigo","Verdigris","Crimson"),number)),
                                     (min(w,d)*.28,.03,house["accent"])):
                canvas.slab(cx-w/2+inset,cx+w/2-inset,cy-d/2+inset,cy+d/2-inset,base+level,.008,tone,"rug")
        ceiling=room["ceiling"]
        if use in ("GreatHall","BanquetHall","AudienceHall","Tavern","TavernTables","GuildHall","MusicRoom"):
            z=ceiling-.95
            canvas.rod((cx,cy,ceiling),(cx,cy,z+.3),.03,"Iron",feature="chandelier")
            for k in range(8):
                angle=2*math.pi*k/8
                px,py=cx+.62*math.cos(angle),cy+.62*math.sin(angle)
                nx,ny=cx+.62*math.cos(angle+math.pi/4),cy+.62*math.sin(angle+math.pi/4)
                canvas.rod((px,py,z),(nx,ny,z),.05,"Iron",feature="chandelier")
                canvas.rod((px,py,z),(cx,cy,z+.3),.015,"Iron",feature="chandelier")
                canvas.add("Cylinder",(px,py,z+.1),(.05,.05,.16),"Linen",feature="chandelier")
                canvas.add("Cone",(px,py,z+.22),(.045,.045,.09),"Flame",shadow=False,feature="chandelier")
        if use in ("Loggia","Balcony"):continue
        colour=(255,158,72) if use in FLAG_ROOMS else (255,196,128) if use in NOBLE_ROOMS else (255,178,104)
        canvas.light((cx,cy,ceiling-.8),colour,max(380,min(1500,wide*deep*14)),
                     max(550,min(1100,max(wide,deep)*80+250)),"room")


def inside_a_house(data,x,y,margin):
    return any(b["min"][0]-margin<x<b["max"][0]+margin and b["min"][1]-margin<y<b["max"][1]+margin
               for b in data["piazza"]["buildings"])


def paving(data,canvas):
    fx,fy=data["piazza"]["fountain"]
    for radius,tone,width in ((4.7,"Travertine",.5),(7.9,"PietraSerena",.4),(11.3,"Travertine",.55)):
        count=int(radius*7)
        for k in range(count):
            angle=360*k/count
            x,y=fx+radius*math.cos(math.radians(angle)),fy+radius*math.sin(math.radians(angle))
            canvas.box((x,y,.006),(width,2*math.pi*radius/count+.03,.012),tone,(0,angle,0),False,"paving")
    for k in range(16):
        angle=22.5*k
        start,end=4.95,11.0 if k%2==0 else 7.7
        mid=(start+end)/2
        canvas.box((fx+mid*math.cos(math.radians(angle)),fy+mid*math.sin(math.radians(angle)),.007),
                   (end-start,.34 if k%2==0 else .18,.012),"Travertine" if k%2==0 else "Flagstone",(0,angle,0),False,"paving")
    for building in data["piazza"]["buildings"]:
        tone=HOUSES[building["id"]]["street"]
        (x0,y0),(x1,y1)=building["min"],building["max"]
        for a,b,c,d in ((x0-1.3,x1+1.3,y0-1.3,y0),(x0-1.3,x1+1.3,y1,y1+1.3),(x0-1.3,x0,y0,y1),(x1,x1+1.3,y0,y1)):
            canvas.slab(a,b,c,d,.01,.012,tone,"paving")
        for a,b,c,d in ((x0-1.5,x1+1.5,y0-1.5,y0-1.3),(x0-1.5,x1+1.5,y1+1.3,y1+1.5),
                        (x0-1.5,x0-1.3,y0-1.3,y1+1.3),(x1+1.3,x1+1.5,y0-1.3,y1+1.3)):
            canvas.slab(a,b,c,d,.02,.022,"Travertine","paving")


def street_frames(data,canvas):
    """Stone lines that divide the open ground into fields, as a Florentine square is laid."""
    x0,x1,y0,y1=data["bounds"][:4]
    taken=[(b["min"][0]-1.6,b["min"][1]-1.6,b["max"][0]+1.6,b["max"][1]+1.6) for b in data["piazza"]["buildings"]]
    for index,box in enumerate(data["boxes"]):
        if role_of(data,index)[0]!="backdrop":continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        taken.append((x-w/2,y-d/2,x+w/2,y+d/2))
    fx,fy=data["piazza"]["fountain"]
    taken.append((fx-11.6,fy-11.6,fx+11.6,fy+11.6))
    for axis,low,high,start,end in ((0,x0,x1,y0,y1),(1,y0,y1,x0,x1)):
        at=low+4
        while at<high-2:
            cuts=[(r[1-axis],r[3-axis]) for r in taken if r[axis]<at+.15 and r[axis+2]>at-.15]
            for a,b in split(start+.3,end-.3,cuts):
                if axis==0:canvas.slab(at-.17,at+.17,a,b,.008+axis*.001,.012,"Travertine","paving")
                else:canvas.slab(a,b,at-.17,at+.17,.009,.012,"Travertine","paving")
            at+=8


def beside_windows(data,axis,faces,across,low,high):
    """`across`, moved along where a line made fast there would cross a window or a balcony; None where it cannot."""
    other=1-axis
    taken=[(o["x" if other==0 else "z"],o["width"]/2+(.6 if o["kind"]=="balcony" else .3)) for o in data["piazza"]["openings"]
           if o["kind"] in ("window","balcony") and o["alongX"]==(axis==1) and
           any(abs(o["x" if axis==0 else "z"]-face)<.35 for face in faces)]
    return next((at for at in (across+shift for shift in (0.,1.3,-1.3,2.2,-2.2))
                 if low+.3<at<high-.3 and all(abs(at-t)>half for t,half in taken)),None)


def crosses(rect,a,b):
    """Whether the flat segment a-b passes over a rectangle."""
    (x0,y0,x1,y1)=rect
    for k in range(1,24):
        x=a[0]+(b[0]-a[0])*k/24;y=a[1]+(b[1]-a[1])*k/24
        if x0<x<x1 and y0<y<y1:return True
    return False


def festoons(data,canvas):
    """Strings of little flags between houses that face each other."""
    houses=[(b["min"][0],b["min"][1],b["max"][0],b["max"][1]) for b in data["piazza"]["buildings"]]
    strings=[]
    for i,first in enumerate(houses):
        for j,second in enumerate(houses):
            if i==j:continue
            for axis in (0,1):
                other=1-axis
                gap=second[axis]-first[axis+2]
                low,high=max(first[other],second[other]),min(first[other+2],second[other+2])
                if not 4<=gap<=62 or high-low<5:continue
                for share in (.3,.72):
                    across=beside_windows(data,axis,(first[axis+2],second[axis]),low+(high-low)*share,low,high)
                    if across is None:continue
                    a=[0,0];b=[0,0]
                    a[axis],b[axis]=first[axis+2],second[axis]
                    a[other]=b[other]=across
                    if any(crosses(h,a,b) for k,h in enumerate(houses) if k not in (i,j)):continue
                    strings.append((a,b,axis,6.3+(len(strings)%3)*.35))
    for number,(a,b,axis,height) in enumerate(strings):
        length=math.dist(a,b)
        steps=max(6,int(length/.75))
        sag=min(.9,length*.022)
        def at(k):
            t=k/steps
            return (a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t,height-4*sag*t*(1-t))
        for k in range(steps):
            start,end=at(k),at(k+1)
            canvas.rod(start,end,.022,"Straw",False,"festoon")
            mid=((start[0]+end[0])/2,(start[1]+end[1])/2,(start[2]+end[2])/2-.17)
            tone=("Crimson","Saffron","Indigo","Verdigris","Linen","Velvet")[(k+number)%6]
            canvas.box(mid,(.21,.012,.21) if axis==0 else (.012,.21,.21),tone,
                       (45,0,0) if axis==0 else (0,0,45),False,"festoon")


def fountain(data,canvas):
    fx,fy=data["piazza"]["fountain"]
    def at(x,y,z):return (fx+x,fy+y,z)
    # The basin fills the square the layout reserves: water, a moulded rim and four corner vases.
    canvas.box(at(0,0,.05),(6,6,.1),"PietraSerena",feature="fountain")
    canvas.box(at(0,0,.45),(5.3,5.3,.72),"PietraSerena",feature="fountain")
    canvas.box(at(0,0,.815),(5.3,5.3,.012),"Water",shadow=False,feature="fountain")
    for side in (-1,1):
        canvas.box(at(0,side*2.78,.46),(5.95,.34,.78),"Travertine",feature="fountain")
        canvas.box(at(side*2.78,0,.46),(.34,5.25,.78),"Travertine",feature="fountain")
        canvas.box(at(0,side*2.78,.89),(6.05,.46,.1),"Marble",feature="fountain")
        canvas.box(at(side*2.78,0,.89),(.46,5.15,.1),"Marble",feature="fountain")
        for k in range(-3,4):
            canvas.box(at(k*.78,side*2.97,.45),(.5,.05,.42),"Marble",shadow=False,feature="fountain")
            canvas.box(at(side*2.97,k*.78,.45),(.05,.5,.42),"Marble",shadow=False,feature="fountain")
    for sx in (-1,1):
        for sy in (-1,1):
            canvas.add("Cylinder",at(sx*2.75,sy*2.75,1.06),(.3,.3,.24),"Marble",feature="fountain")
            canvas.add("Sphere",at(sx*2.75,sy*2.75,1.34),(.46,.46,.38),"Travertine",feature="fountain")
            canvas.add("Sphere",at(sx*2.75,sy*2.75,1.56),(.18,.18,.22),"Gold",feature="fountain")
    for diameter,height,z,tone in ((1.5,.3,.97,"Travertine"),(.62,.9,1.5,"Marble"),(.95,.14,1.98,"Travertine"),
                                   (.46,.26,2.16,"Marble"),(1.55,.1,2.3,"Marble"),(1.72,.07,2.37,"Travertine")):
        canvas.add("Cylinder",at(0,0,z),(diameter,diameter,height),tone,feature="fountain")
    canvas.add("Cylinder",at(0,0,2.41),(1.45,1.45,.012),"Water",shadow=False,feature="fountain")
    canvas.add("Cylinder",at(0,0,2.52),(.62,.62,.24),"Gold",feature="fountain")
    peacock(canvas,fx,fy,2.64)
    canvas.light(at(0,-2.4,2.0),(255,178,96),1400,1000,"fountain")
    canvas.light(at(0,2.4,2.0),(120,190,255),700,800,"fountain")


def peacock(canvas,x,y,z):
    """The bird of the square, facing south with its train spread wide behind."""
    def at(u,v,w):return (x+u,y+v,z+w)
    for u in (-.16,.16):
        canvas.rod(at(u,-.03,0),at(u,0,.34),.07,"Gold",feature="peacock")
    canvas.add("Sphere",at(0,.04,.55),(.62,.92,.56),"PeacockBlue",feature="peacock")
    canvas.add("Sphere",at(0,-.24,.68),(.46,.5,.5),"PeacockBlue",feature="peacock")
    canvas.rod(at(0,-.3,.75),at(0,-.46,1.22),.2,"PeacockBlue",feature="peacock")
    canvas.rod(at(0,-.46,1.22),at(0,-.5,1.5),.14,"PeacockBlue",feature="peacock")
    canvas.add("Sphere",at(0,-.53,1.58),(.23,.3,.22),"PeacockBlue",feature="peacock")
    canvas.rod(at(0,-.63,1.58),at(0,-.84,1.52),.06,"Gold",feature="peacock")
    for u in (-.1,.1):canvas.add("Sphere",at(u,-.62,1.63),(.05,.05,.05),"Gold",feature="peacock")
    for u in (-.14,0,.14):
        canvas.rod(at(0,-.5,1.68),at(u,-.48,1.94),.018,"Gold",feature="peacock")
        canvas.add("Sphere",at(u,-.48,1.96),(.08,.08,.08),"PeacockGreen",feature="peacock")
    for u in (-.3,.3):canvas.add("Sphere",at(u,.08,.58),(.16,.8,.4),"PeacockGreen",feature="peacock")
    # The train: two ranks of feathers fanned in the upright plane behind the bird.
    hub=(0,.34,.55)
    for rank,count,reach,depth,tone in ((0,21,2.3,.44,"PeacockGreen"),(1,16,1.55,.37,"PeacockBlue")):
        for k in range(count):
            angle=math.radians(-18+216*k/(count-1))
            du,dw=math.cos(angle),math.sin(angle)
            tip=at(du*reach,depth,hub[2]+dw*reach)
            canvas.rod(at(*hub),tip,.035,tone,feature="peacock")
            blade=at(du*reach*.68,depth-.02,hub[2]+dw*reach*.68)
            canvas.add("Sphere",blade,(.2,.05,reach*.46),tone,(math.degrees(angle)-90,0,0),True,"peacock")
            for size,shift,colour in ((.34,0,"PeacockGreen"),(.23,-.03,"Gold"),(.13,-.05,"PeacockBlue")):
                canvas.add("Cylinder",(tip[0],tip[1]+shift,tip[2]),(size,size,.03),colour,(0,0,90),True,"peacock")


def backdrop(data,canvas):
    """The houses across the streets: windows, shop doors and tiled eaves."""
    number=0
    for index,box in enumerate(data["boxes"]):
        if role_of(data,index)[0]!="backdrop":continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        number+=1
        rect={"min":[x-w/2,y-d/2],"max":[x+w/2,y+d/2]}
        sides=[Side(rect,n) for n in ("S","N","W","E")]
        side=min(sides,key=lambda s:math.hypot(*s.point((s.start+s.end)/2,0,0)[:2]))
        length=side.end-side.start
        count=max(1,int((length-2)/3.1))
        level=0
        while level*3.4+3.2<=h:
            for k in range(count):
                t=side.start+(k+.5)*length/count
                seed=chance(number,level,k)
                if level==0 and seed%3==0:
                    side.box(canvas,t,1.35,.05,1.5,.1,2.7,"Walnut",True,"backdrop")
                    side.arch(canvas,t,2.7,.82,.16,.09,"PietraSerena","backdrop","Walnut")
                    side.box(canvas,t,3.68,.45,1.9,.9,.08,("Crimson","Indigo","Saffron","Verdigris")[seed%4],True,"backdrop")
                    continue
                sill=level*3.4+1.3
                side.box(canvas,t,sill+.65,.02,.9,.04,1.3,"Glass",False,"backdrop")
                side.box(canvas,t,sill-.06,.1,1.2,.2,.12,"PietraSerena",True,"backdrop")
                side.box(canvas,t,sill+1.36,.07,1.16,.14,.12,"PietraSerena",True,"backdrop")
                for edge in (-1,1):
                    side.box(canvas,t+edge*.75,sill+.65,.035,.44,.05,1.28,pick(("Walnut","Verdigris","Moss","Oak"),number),True,"backdrop")
            level+=1
        canvas.box((x,y,h+.16),(w+.6,d+.6,.3),"RoofTrim",feature="backdrop")


def laundry(data,canvas):
    """Washing strung across the narrow lanes between a house and the facade opposite."""
    houses=data["piazza"]["buildings"]
    fronts=[]
    for index,box in enumerate(data["boxes"]):
        if role_of(data,index)[0]!="backdrop":continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        fronts.append((x-w/2,y-d/2,x+w/2,y+d/2))
    number=0
    for building in houses:
        house=(building["min"][0],building["min"][1],building["max"][0],building["max"][1])
        for front in fronts:
            for axis in (0,1):
                other=1-axis
                low,high=max(house[other],front[other]),min(house[other+2],front[other+2])
                for near,far in ((house[axis+2],front[axis]),(house[axis],front[axis+2])):
                    gap=abs(far-near)
                    if not 3<=gap<=12 or high-low<4 or (far-near)*(1 if near==house[axis+2] else -1)<=0:continue
                    across=low+(high-low)*(.3+.4*(number%2))
                    across=beside_windows(data,axis,(near,far),across,low,high)
                    if across is None:continue
                    a=[0,0];b=[0,0]
                    a[axis],b[axis]=near,far
                    a[other]=b[other]=across
                    number+=1
                    canvas.rod((a[0],a[1],5.6),(b[0],b[1],5.6),.02,"Straw",False,"laundry")
                    # None close to the house, where a climber hangs.
                    for k in range(2,int(gap/.8)):
                        t=k*.8/gap
                        px,py=a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t
                        drop=.55+(chance(number,k)%4)*.16
                        canvas.box((px,py,5.58-drop/2),(.55,.02,drop) if axis==0 else (.02,.55,drop),
                                   pick(("Linen","Linen","Wool","Indigo","Crimson","Saffron"),number,k),feature="laundry")


def climbing_aids(data,canvas):
    """The stones a climber holds and the hoists, so both can be seen from the street."""
    for hold in data["handholds"]:
        nx,ny=hold["normal"]
        x,y,z=hold["x"]+nx*.07,hold["z"]+ny*.07,hold["height"]
        # A putlog: the beam end Florentine builders left in a wall, on its stone corbel.
        canvas.box((x,y,z),(.16,.18,.14) if nx else (.18,.16,.14),"Walnut",feature="handhold")
        canvas.box((x-nx*.02,y-ny*.02,z-.11),(.12,.3,.08) if nx else (.3,.12,.08),"Travertine",feature="handhold")
    for hoist in data["pulleys"]:
        x,y,height=hoist["x"],hoist["z"],hoist["height"]
        ox,oy=hoist["outward"]
        beam=height+1.5
        canvas.rod((x-ox*1.1,y-oy*1.1,beam),(x+ox*.25,y+oy*.25,beam),.2,"Walnut",feature="hoist")
        canvas.rod((x-ox*1.0,y-oy*1.0,height),(x-ox*1.0,y-oy*1.0,beam),.18,"Walnut",feature="hoist")
        canvas.rod((x-ox*1.0,y-oy*1.0,beam-.8),(x-ox*.2,y-oy*.2,beam),.1,"Walnut",feature="hoist")
        canvas.add("Cylinder",(x,y,beam-.22),(.42,.42,.12),"Iron",(0,0,90) if oy else (90,0,0),True,"hoist")
        canvas.rod((x,y,.25),(x,y,beam-.22),.05,"Straw",feature="hoist")
        canvas.box((x,y,.22),(.6,.6,.44),"Oak",feature="hoist")


def roofs(data,canvas):
    """Each roof cell as the atlas names it: tiles, ridges, terraces, altane, pergolas and awnings."""
    slabs={}
    for index,box in enumerate(data["boxes"]):
        kind,letter=role_of(data,index)
        if kind!="roof":continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        slabs.setdefault(letter,[]).append((x-w/2,x+w/2,y-d/2,y+d/2,z+h/2))
    for building in data["piazza"]["buildings"]:
        letter=building["id"]
        house=HOUSES[letter]
        for cell,(use,rect) in enumerate(zip(building["roof"],building["cells"])):
            pieces=[]
            for a,b,c,d,top in slabs.get(letter,()):
                piece=(max(a,rect[0]),min(b,rect[1]),max(c,rect[2]),min(d,rect[3]))
                if piece[1]-piece[0]>.3 and piece[3]-piece[2]>.3:pieces.append((*piece,top))
            if not pieces:continue
            x0,x1,y0,y1=rect
            cx,cy=(x0+x1)/2,(y0+y1)/2
            top=pieces[0][4]
            along_x=(cell+ord(letter))%2==0
            if use in ("Tiles","Pitch","Ridge","Dormer","Hatch"):
                for a,b,c,d,level in pieces:
                    span=(d-c) if along_x else (b-a)
                    for k in range(int(span/.55)):
                        at=(c if along_x else a)+.3+k*.55
                        ends=((a+.1,at,level),(b-.1,at,level)) if along_x else ((at,c+.1,level),(at,d-.1,level))
                        canvas.rod(*ends,.13,"Tile"+letter,False,"roof-tiles")
                if use in ("Pitch","Ridge"):
                    ends=((x0+.2,cy,top+.1),(x1-.2,cy,top+.1)) if along_x else ((cx,y0+.2,top+.1),(cx,y1-.2,top+.1))
                    canvas.rod(*ends,.34,"RoofTrim",True,"roof-ridge")
                continue
            if use=="Terrace":
                for a,b,c,d,level in pieces:canvas.slab(a+.15,b-.15,c+.15,d-.15,level+.012,.012,"Cotto","roof-deck")
                for k in range(4):
                    x,y=(x0+.6,x1-.6)[k%2],(y0+.6,y1-.6)[k//2]
                    canvas.add("Cylinder",(x,y,top+.22),(.42,.42,.44),"Terracotta",feature="roof-pot")
                    canvas.add("Sphere",(x,y,top+.62),(.6,.6,.55),"Leaf" if k%2 else "Olive",feature="roof-pot")
                continue
            for a,b,c,d,level in pieces:
                k=0
                while c+k*.3<d-.05:
                    canvas.slab(a+.1,b-.1,c+k*.3+.01,min(d,c+k*.3+.3)-.01,level+.012,.012,
                                ("Oak","PaleWood","Board")[(k+cell)%3],"roof-deck")
                    k+=1
            if use in ("Altana","Pergola","Canopy","DryingRack","Gallery"):
                height=2.45
                xs,ys=(x0+.45,x1-.45),(y0+.45,y1-.45)
                for x in xs:
                    for y in ys:canvas.add("Cylinder",(x,y,top+height/2),(.13,.13,height),"Walnut",feature="roof-frame")
                for y in ys:canvas.box((cx,y,top+height),(x1-x0-.7,.12,.14),"Walnut",feature="roof-frame")
                for x in xs:canvas.box((x,cy,top+height+.1),(.12,y1-y0-.7,.12),"Walnut",feature="roof-frame")
                if use=="Canopy":
                    strips=max(4,int((x1-x0)/.8))
                    wide=(x1-x0-.8)/strips
                    for k in range(strips):
                        canvas.box((x0+.4+(k+.5)*wide,cy,top+height+.2),(wide,y1-y0-.8,.04),
                                   house["cloth"][0] if k%2==0 else "Linen",feature="roof-canopy")
                elif use=="DryingRack":
                    for k,y in enumerate((cy-(y1-y0)*.25,cy,cy+(y1-y0)*.25)):
                        canvas.rod((x0+.45,y,top+height),(x1-.45,y,top+height),.02,"Straw",False,"roof-washing")
                        at=x0+1.0
                        number=0
                        while at<x1-1.2:
                            drop=.7+(chance(letter,cell,k,number)%4)*.2
                            canvas.box((at+.35,y,top+height-drop/2),(.7,.02,drop),
                                       pick(house["cloth"]+("Linen",),letter,cell,k,number),feature="roof-washing")
                            at+=.95;number+=1
                else:
                    count=int((x1-x0)/.6)
                    for k in range(count):
                        x=x0+.5+k*(x1-x0-1)/max(1,count-1)
                        canvas.box((x,cy,top+height+.2),(.07,y1-y0-.5,.07),"PaleWood",shadow=False,feature="roof-frame")
                    if use in ("Altana","Pergola"):
                        for k in range(int((x1-x0)*(y1-y0)/1.6)):
                            x=x0+.4+(chance(letter,cell,k,"x")%1000)/1000*(x1-x0-.8)
                            y=y0+.4+(chance(letter,cell,k,"y")%1000)/1000*(y1-y0-.8)
                            canvas.add("Sphere",(x,y,top+height+.3),(.75,.7,.28),pick(("Leaf","Moss","Olive"),k,cell),
                                       feature="roof-vine")
                            if k%6==0:
                                canvas.add("Sphere",(x+.1,y,top+height+.08),(.14,.14,.2),"Velvet",shadow=False,feature="roof-vine")


def roof_links(data,canvas):
    """The planks between roofs: laid boards, braces back to the walls and a rope at hand height."""
    for index,box in enumerate(data["boxes"]):
        if role_of(data,index)[0]!="scaffold":continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        top=z+h/2
        along_x=w>=d
        length,width=(w,d) if along_x else (d,w)
        def at(t,across,level):return (x+t,y+across,level) if along_x else (x+across,y+t,level)
        for k in range(int(length/.45)):
            t=-length/2+.22+k*.45
            canvas.box(at(t,0,top+.008),(.4,width-.06,.014) if along_x else (width-.06,.4,.014),
                       ("Oak","PaleWood","Board")[k%3],shadow=False,feature="roof-link")
        for across in (-width/2+.08,width/2-.08):
            canvas.rod(at(-length/2,across,top-.2),at(length/2,across,top-.2),.14,"Walnut",feature="roof-link")
            for end in (-1,1):
                canvas.rod(at(end*length/2,across,top-1.5),at(end*(length/2-min(1.4,length*.4)),across,top-.24),.12,"Walnut",feature="roof-link")


def ivy(data,canvas):
    """Creepers on some walls, so no two fronts read the same."""
    for index,building in enumerate(data["piazza"]["buildings"]):
        letter=building["id"]
        for name in ("S","N","W","E"):
            side=Side(building,name)
            if chance(letter,name,"ivy")%5>1:continue
            foot=side.start+2+(chance(letter,name)%1000)/1000*(side.end-side.start-4)
            doors=side.openings(data,index,0)
            # Nothing grows across a window or a balcony.
            holes=[]
            for floor in range(1,len(building["heights"])-1):
                base=building["heights"][floor]
                for low,high,o in side.openings(data,index,floor):
                    if o["kind"] not in ("window","balcony"):continue
                    wider=.7 if o["kind"]=="balcony" else .25
                    holes.append((low-wider,high+wider,base+o["bottom"]-.25,base+o["top"]+.25))
            foot=next((at for at in (foot+shift for shift in (0.,1.4,-1.4,2.4,-2.4))
                       if side.start+2<at<side.end-2 and not any(a<at+.1<b for a,b,_,_ in holes)
                       and not any(low-1.2<at<high+1.2 for low,high,_ in doors) and not blocked(data,side.point(at,1,.4))),None)
            if foot is None:continue
            reach=building["heights"][-1]*(.55+(chance(name,letter)%40)/100)
            canvas.rod(side.point(foot,0,.05),side.point(foot+.2,reach*.6,.05),.09,"Walnut",feature="ivy")
            for k in range(int(reach*26)):
                z=(chance(letter,name,k,"z")%1000)/1000*reach
                spread=.35+1.5*(z/reach)
                t=foot+((chance(letter,name,k,"t")%1000)/500-1)*spread
                if not side.start+.2<t<side.end-.2 or any(a<t<b and c<z+.2<d for a,b,c,d in holes):continue
                side.box(canvas,t,z+.2,.045+(k%3)*.012,.3,.05,.24,("Leaf","Moss","Leaf","Olive")[k%4],False,"ivy")


def cityscape(data,canvas):
    """Beyond the quarter's edge: more houses, two towers and the great dome. Nothing there can be reached."""
    x0,x1,y0,y1=data["bounds"][:4]
    edge={"min":[x0+.2,y0+.2],"max":[x1-.2,y1-.2]}
    for name in ("S","N","W","E"):
        side=Side(edge,name)
        t=side.start;number=0
        while t<side.end-.5:
            width=min(side.end-t,6+chance(name,number,"w")%6)
            height=9+chance(name,number,"h")%9
            tone="Backdrop%d"%(chance(name,number,"c")%4)
            middle=t+width/2
            side.box(canvas,middle,height/2,.05,width-.06,.3,height,tone,True,"city")
            side.box(canvas,middle,height+.18,-.05,width+.2,.8,.36,"RoofTrim",True,"city")
            side.box(canvas,middle,3.3,-.21,width-.06,.12,.16,"PietraSerena",False,"city")
            for level in range(int((height-1.5)//3.2)):
                for k in range(max(1,int(width/2.6))):
                    at=t+(k+.5)*width/max(1,int(width/2.6))
                    z=1.9+level*3.2
                    side.box(canvas,at,z,-.11,.9,.04,1.35,"Glass",False,"city")
                    side.box(canvas,at,z+.78,-.16,1.15,.14,.12,"PietraSerena",False,"city")
                    for leaf in (-1,1):
                        if chance(name,number,level,k)%3:
                            side.box(canvas,at+leaf*.72,z,-.13,.4,.05,1.32,pick(("Walnut","Verdigris","Moss","Oak"),name,number),False,"city")
            t+=width;number+=1
    # Two family towers over the roofs, and the dome beyond them.
    for x,y,height,tone in ((x0+4,y1-4,34,"Travertine"),(x1-4,y0+4,28,"Stair")):
        canvas.box((x,y,height/2),(5.5,5.5,height),tone,feature="tower")
        canvas.box((x,y,height+.4),(6.4,6.4,.8),"PietraSerena",feature="tower")
        for dx in (-2.6,0,2.6):
            for dy in (-2.6,0,2.6):
                if dx or dy:canvas.box((x+dx,y+dy,height+1.4),(1.1,1.1,1.2),tone,feature="tower")
        for level in range(3):
            z=height-4-level*7
            for dx,dy,w,d in ((0,-2.76,1.1,.08),(0,2.76,1.1,.08),(-2.76,0,.08,1.1),(2.76,0,.08,1.1)):
                canvas.box((x+dx,y+dy,z),(w,d,2.4),"Soot",feature="tower")
    cx,cy=22,y1+96
    canvas.add("Cylinder",(cx,cy,16),(40,40,32),"Plaster",feature="dome")
    canvas.add("Cylinder",(cx,cy,32.6),(43,43,1.6),"PietraSerena",feature="dome")
    canvas.add("Sphere",(cx,cy,33),(38,38,50),"RoofTrim",feature="dome")
    for k in range(8):
        angle=math.radians(45*k+22.5)
        points=[(cx+19.3*math.cos(t)*math.cos(angle),cy+19.3*math.cos(t)*math.sin(angle),33+25.3*math.sin(t))
                for t in (math.radians(8*n) for n in range(11))]
        for a,b in zip(points,points[1:]):canvas.rod(a,b,1.1,"Marble",feature="dome")
    canvas.add("Cylinder",(cx,cy,60),(7,7,6),"Marble",feature="dome")
    canvas.add("Cone",(cx,cy,66),(6,6,6),"Marble",feature="dome")
    canvas.add("Sphere",(cx,cy,69.6),(2,2,2),"Gold",feature="dome")


# How far apart the wall torches burn, and how near a start one of them has to be.
TORCH_EVERY,TORCH_BY_START=11.,7.


def street_faces(data):
    """Every wall that may look onto a street: the eight houses and the facades closing the quarter."""
    faces=[]
    for building in data["piazza"]["buildings"]:
        faces+=[(Side(building,name),True) for name in ("S","N","W","E")]
    for index,box in enumerate(data["boxes"]):
        if role_of(data,index)[0]!="backdrop":continue
        (x,y,_),(w,d,_)=box["center"],box["size"]
        rect={"min":[x-w/2,y-d/2],"max":[x+w/2,y+d/2]}
        faces+=[(Side(rect,name),False) for name in ("S","N","W","E")]
    return faces


def torches(data,canvas):
    """Torches on the walls of every street and by every start, so no hour hides the way (#357)."""
    walls=[box for index,box in enumerate(data["boxes"]) if role_of(data,index)[0] in ("wall","column")]
    # What already stands out from the walls at a torch's height: windows, shutters, lamps, signs.
    taken={}
    for part in canvas.parts:
        x,y,z=part["center"]
        if 1.7<z<4.3 and part["feature"] not in ("rustication","quoin","ivy"):
            taken.setdefault((int(x//2),int(y//2)),[]).append(part)

    def clear(side,t):
        centre,size=side.point(t,2.9,.22),side.size(.5,.36,1.2)
        cx,cy=int(centre[0]//2),int(centre[1]//2)
        for i in (-2,-1,0,1,2):
            for j in (-2,-1,0,1,2):
                for part in taken.get((cx+i,cy+j),()):
                    # Whatever stands behind the wall, stairs included, is no obstacle.
                    if (part["center"][1 if side.along_x else 0]-side.line)*side.outward<0:continue
                    turned=any(part["rotation"])
                    half=[max(part["size"])/2]*3 if turned else [v/2 for v in part["size"]]
                    if all(abs(part["center"][k]-centre[k])<half[k]+size[k]/2 for k in range(3)):return False
        return True

    def stands(side,t,house):
        x,y,z=side.point(t,2.9,1.)
        if abs(x)>79. or abs(y)>63. or blocked(data,(x,y,z)):return False
        if any(all(abs(p[k]-b["center"][k])<b["size"][k]/2 for k in range(3))
               for b in walls for p in ((x,y,z),)):return False
        if house:
            inside=side.point(t,2.9,-.15)
            if not any(all(abs(inside[k]-b["center"][k])<b["size"][k]/2+.01 for k in range(3)) for b in walls):return False
        return clear(side,t)

    def lit(point,reach):
        return any(l["feature"] in ("street","torch","fountain") and math.dist(l["position"][:2],point[:2])<reach
                   for l in canvas.lights)

    def hang(side,t):
        side.box(canvas,t,2.5,.02,.1,.04,.34,"Iron",False,"torch")
        canvas.rod(side.point(t,2.5,.03),side.point(t,2.62,.22),.035,"Iron",False,"torch")
        canvas.rod(side.point(t,2.36,.17),side.point(t,2.86,.25),.055,"Walnut",False,"torch")
        canvas.add("Cylinder",side.point(t,2.63,.215),(.12,.12,.09),"Iron",shadow=False,feature="torch")
        canvas.add("Cylinder",side.point(t,2.9,.255),(.11,.11,.14),"Soot",shadow=False,feature="torch")
        canvas.add("Cone",side.point(t,3.12,.255),(.17,.17,.32),"Flame",shadow=False,feature="torch")
        canvas.light(side.point(t,3.1,.6),(255,142,52),1400,1100,"torch")

    faces=street_faces(data)
    # The starts come first: each gets the nearest free stretch of wall.
    for spawn in data["piazza"]["spawns"]:
        if lit(spawn,TORCH_BY_START):continue
        near=[]
        for number,(side,house) in enumerate(faces):
            along=spawn[0] if side.along_x else spawn[1]
            for step in range(-16,17):
                t=min(side.end-.5,max(side.start+.5,along))+step*.5
                if not side.start+.5<=t<=side.end-.5:continue
                x,y,_=side.point(t,0,.6)
                if math.dist((x,y),spawn)<9.5:near.append((math.dist((x,y),spawn),number,t))
        for _,number,t in sorted(near):
            side,house=faces[number]
            if stands(side,t,house):
                hang(side,t)
                break
    for side,house in faces:
        length=side.end-side.start
        count=max(1,int(length/TORCH_EVERY+.5))
        for k in range(count):
            wanted=side.start+(k+.5)*length/count
            for shift in (0,.6,-.6,1.2,-1.2,1.8,-1.8,2.4,-2.4,3.,-3.):
                t=wanted+shift
                if not side.start+.5<t<side.end-.5 or not stands(side,t,house):continue
                if not lit(side.point(t,3.,.6),5.):hang(side,t)
                break


def square_lanterns(data,canvas):
    """A lantern under every stall's awning and under the loggetta, so the square has its own light."""
    def lantern(x,y,z,lumens,radius):
        canvas.rod((x,y,z+.12),(x,y,z+.3),.02,"Iron",False,"torch")
        canvas.box((x,y,z+.11),(.24,.24,.05),"Iron",feature="torch")
        canvas.box((x,y,z-.04),(.17,.17,.24),"Lantern",shadow=False,feature="torch")
        canvas.light((x,y,z-.22),(255,160,66),lumens,radius,"square")

    for x,y in data["piazza"]["stalls"]:lantern(x,y,2.34,800,800)
    x,y=data["piazza"]["loggetta"]
    lantern(x,y,3.,1200,1000)


def plan(data,sizes=None):
    """`sizes` names the 3D models at hand and their metres; without them everything is primitive shapes."""
    if data.get("version")!=4 or data.get("map")!=MAP:raise ValueError("Piazza del Pavone layout required")
    canvas=Canvas()
    furniture_pieces(data,canvas,sizes)
    fountain(data,canvas)
    awnings(data,canvas)
    balustrades(data,canvas)
    balconies(data,canvas)
    windows=facades(data,canvas)
    doorways(data,canvas)
    floors(data,canvas)
    stairs(data,canvas)
    holds(data,canvas)
    roofs_and_beams(data,canvas)
    walls(data,canvas,windows)
    furnishings_of_rooms(data,canvas)
    homes["furnish"](data,canvas,Wall)
    paving(data,canvas)
    street_frames(data,canvas)
    festoons(data,canvas)
    backdrop(data,canvas)
    laundry(data,canvas)
    climbing_aids(data,canvas)
    roofs(data,canvas)
    roof_links(data,canvas)
    ivy(data,canvas)
    torches(data,canvas)
    square_lanterns(data,canvas)
    cityscape(data,canvas)
    tones={name:[family,list(colour),ROUGHNESS.get(family,.86),METALLIC.get(family,0.)] for name,(family,colour) in TONES.items()}
    return {"version":VERSION,"tones":tones,"boxes":surfaces(data),"parts":canvas.parts,"lights":canvas.lights,
            "models":canvas.models}
