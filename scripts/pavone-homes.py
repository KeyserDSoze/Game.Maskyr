"""What fills the small homes of the Tintori tenement (#335).

Things on the walls, under the beams and underfoot that tell each household's trade, on top of
the furniture the layout places. Nothing here collides. What hangs from the beams stays above
a man's head and clear of the doorways.
"""
import math
import runpy
from pathlib import Path

shapes=runpy.run_path(str(Path(__file__).with_name("pavone-shapes.py")))
chance,pick=shapes["chance"],shapes["pick"]

DYES=("Indigo","Crimson","Saffron","Verdigris","Velvet","Linen","Wool")
CLOTHES=("Wool","Moss","Indigo","Crimson","Linen","Sack")
# Above this nothing is in anybody's way; the poles hang a little higher.
HEAD,POLE=2.28,2.88


class Hung:
    """Small things on one stretch of a wall: `t` runs along it, `z` up from the floor, `out` into the room."""

    def __init__(self,canvas,wall,t,base,wide,seed):
        self.canvas,self.wall,self.t,self.base,self.wide,self.seed=canvas,wall,t,base,wide,seed

    def at(self,u,z,out):
        return self.wall.point(self.t+u,self.base+z,out)

    def size(self,along,deep,high):
        return (along,deep,high) if self.wall.along_x else (deep,along,high)

    def box(self,u,z,out,along,deep,high,tone,shadow=True):
        self.canvas.box(self.at(u,z,out),self.size(along,deep,high),tone,shadow=shadow,feature="home")

    def ball(self,u,z,out,along,deep,high,tone):
        self.canvas.add("Sphere",self.at(u,z,out),self.size(along,deep,high),tone,feature="home")

    def disc(self,u,z,out,diameter,thick,tone,shadow=True):
        self.canvas.add("Cylinder",self.at(u,z,out),(diameter,diameter,thick),tone,
                        (0,0,90) if self.wall.along_x else (90,0,0),shadow,"home")

    def rod(self,a,b,thick,tone,shadow=True):
        self.canvas.rod(self.at(*a),self.at(*b),thick,tone,shadow,"home")

    def shelf(self,z,width,deep=.24):
        self.box(0,z,deep/2+.01,width,deep,.04,"Oak")
        for u in (-width/2+.08,width/2-.08):self.box(u,z-.09,.07,.05,.12,.14,"Walnut",False)

    def rail(self,z,width,tone="Walnut"):
        self.box(0,z,.035,width,.05,.07,tone,False)

    def places(self,step,most=8):
        """Evenly spread positions along the stretch, one every `step` metres or so."""
        count=max(1,min(most,int(self.wide/step)))
        return [(k,(k-(count-1)/2)*step) for k in range(count)]


def loaves(h):
    width=min(1.1,h.wide)
    for tier,level in enumerate((1.55,2.05)):
        h.shelf(level,width,.3)
        for i in range(int(width/.24)):
            h.ball(-width/2+.14+i*.24,level+.07,.17,.21,.17,.11,"Bread")
    h.ball(0,2.2,.17,.3,.22,.16,"Linen")


def sieves(h):
    for u,z,d in ((-.24,1.95,.44),(.2,1.62,.36),(.22,2.1,.3)):
        if abs(u)+d/2>h.wide/2+.05:continue
        h.disc(u,z,.05,d,.08,"PaleWood")
        h.disc(u,z,.094,d-.08,.008,"Wool",False)
        h.box(u,z+d/2+.03,.04,.03,.05,.09,"Iron",False)


def pots(h):
    width=min(1.15,h.wide)
    for level in (1.5,1.95):
        h.shelf(level,width)
        for k in range(int(width/.22)):
            u=-width/2+.14+k*.22
            tone=pick(("Terracotta","Pewter","Glaze","Glass","Copper","Terracotta"),h.seed,level,k)
            if (h.seed+k)%3==0:
                h.disc(u,level+.12,.06,.19,.02,tone)
            else:
                h.ball(u,level+.11,.13,.16,.16,.18,tone)
                h.canvas.add("Cylinder",h.at(u,level+.22,.13),(.07,.07,.07),tone,feature="home")


def madonna(h):
    # The household's image on its gold ground, its little lamp burning before it.
    h.box(0,1.97,.025,.46,.035,.6,"Walnut")
    h.box(0,1.97,.047,.38,.008,.52,"Gold",False)
    h.canvas.add("Cone",h.at(-.03,1.9,.052),h.size(.3,.012,.38),"Indigo",shadow=False,feature="home")
    h.box(-.03,1.82,.062,.08,.004,.18,"Crimson",False)
    h.ball(-.03,2.08,.056,.14,.014,.16,"Indigo")
    h.ball(-.025,2.07,.065,.075,.012,.1,"Parchment")
    # The Child in her arms.
    h.ball(.065,1.9,.068,.09,.012,.15,"Linen")
    h.ball(.07,2.0,.072,.065,.012,.07,"Parchment")
    h.shelf(1.56,.4,.16)
    h.canvas.add("Cylinder",h.at(0,1.63,.1),(.09,.09,.09),"Brass",feature="home")
    h.canvas.add("Cone",h.at(0,1.72,.1),(.035,.035,.08),"Flame",shadow=False,feature="home")
    for u in (-.13,.13):h.ball(u,1.62,.1,.07,.07,.07,"Blossom")


def garments(h):
    width=min(1.2,h.wide)
    h.rail(2.05,width)
    for k,u in h.places(.38,3):
        tone=pick(CLOTHES,h.seed,"garment",k)
        h.box(u,1.48,.085,.25,.05,.72,tone)
        h.box(u,1.88,.09,.21,.055,.16,tone)
        for side in (-1,1):h.rod((u+side*.09,1.92,.09),(u+side*.17,1.42+(k%2)*.1,.085),.075,tone)
        h.ball(u,2.07,.09,.08,.08,.08,"PaleWood")


def hanks(h):
    width=min(1.3,h.wide)
    h.rod((-width/2,2.15,.1),(width/2,2.15,.1),.035,"PaleWood")
    for k,u in h.places(.17):
        tone=pick(DYES,h.seed,"hank",k)
        h.ball(u,1.92,.11,.115,.09,.48,tone)
        h.ball(u,2.15,.1,.07,.1,.08,tone)
        h.box(u,1.92,.11,.118,.094,.03,"Leather",False)


def spindles(h):
    width=min(1.1,h.wide)
    h.rail(1.96,width)
    for k,u in h.places(.17,6):
        h.rod((u,1.93,.09),(u,1.55,.09),.012,"PaleWood",False)
        h.ball(u,1.72,.09,.09,.09,.15,pick(("Wool","Linen","Flax"),h.seed,k))
        h.disc(u,1.6,.09,.07,.02,"Terracotta",False)
    h.shelf(1.25,width,.2)
    for k,u in h.places(.2,5):h.ball(u,1.34,.12,.14,.14,.13,pick(DYES,h.seed,"ball",k))


def flax(h):
    width=min(1.2,h.wide)
    h.rod((-width/2,2.3,.09),(width/2,2.3,.09),.03,"Walnut")
    for k,u in h.places(.24,4):
        h.ball(u,1.94,.11,.17,.12,.6,"Flax" if (h.seed+k)%3 else "Straw")
        h.box(u,2.18,.11,.09,.09,.05,"Sack",False)


def bolts(h):
    width=min(1.1,h.wide)
    for level in (1.42,1.82,2.22):
        h.shelf(level,width,.3)
        for k,out in enumerate((.1,.22)):
            h.rod((-width/2+.08,level+.09,out),(width/2-.08,level+.09,out),.13,pick(DYES,h.seed,level,k))


def ladles(h):
    width=min(1.2,h.wide)
    h.rail(2.1,width)
    for k,u in h.places(.22,5):
        h.rod((u,2.08,.08),(u,1.46,.08),.035,"PaleWood")
        if k%2:h.disc(u,1.42,.08,.17,.04,"PaleWood")
        else:h.ball(u,1.4,.1,.15,.11,.13,"Copper")


def folds(h,u,top,out,wide,drop,tone):
    """A cloth over a pole, falling in three folds of uneven length."""
    for i,side in enumerate((-1,0,1)):
        length=drop-(i%2)*.04
        h.box(u+side*wide/3,top-length/2,out+(i%2)*.035,wide/3+.004,.022,length,tone)
    h.box(u,top+.01,out+.015,wide+.015,.085,.045,tone,False)


def dyed(h):
    width=min(1.3,h.wide)
    h.rod((-width/2,2.15,.11),(width/2,2.15,.11),.04,"Oak")
    for k,u in h.places(.3,4):
        tone=("Indigo","Crimson","Saffron","Verdigris")[(h.seed+k)%4]
        folds(h,u,2.15,.095,.26,1.0-(k%2)*.14,tone)


def ring(h,u,z,out,diameter,thick,tone,flat=False):
    """A turn of rope, standing against the wall or lying on the floor."""
    turn=[(math.cos(math.pi*i/6)*diameter/2,math.sin(math.pi*i/6)*diameter/2) for i in range(12)]
    points=[(u+a,z,out+b) if flat else (u+a,z+b,out) for a,b in turn]
    for a,b in zip(points,points[1:]+points[:1]):h.rod(a,b,thick,tone,False)


def ropes(h):
    for u,z,d in ((-.26,1.95,.46),(.22,1.6,.4),(.26,2.15,.3)):
        if abs(u)+d/2>h.wide/2+.05:continue
        for k in range(3):ring(h,u+(k-1)*.014,z-k*.014,.05+k*.022,d-k*.04,.032,"Sack")
        h.box(u,z+d/2+.02,.06,.05,.12,.07,"Iron",False)
        h.rod((u+d*.3,z-d*.33,.07),(u+d*.36,z-d*.33-.24,.07),.03,"Sack",False)


def baskets(h):
    for u,z,d in ((-.25,1.9,.42),(.23,1.6,.34),(.25,2.12,.28)):
        if abs(u)+d/2>h.wide/2+.05:continue
        # Hung by the rim: the weave shows as rings and ribs on the underside.
        h.disc(u,z,.07,d,.12,"Wicker")
        h.disc(u,z,.14,d*.74,.04,"Wicker")
        for i in range(8):
            a=math.pi*i/4
            h.rod((u,z,.165),(u+math.cos(a)*d*.47,z+math.sin(a)*d*.47,.13),.018,"Walnut",False)
        h.disc(u,z,.168,d*.2,.012,"Walnut",False)
        h.box(u,z+d/2+.02,.05,.03,.06,.07,"Iron",False)


def straps(h):
    h.rail(2.15,min(1.1,h.wide))
    for k,u in h.places(.18,6):
        drop=.5+(chance(h.seed,k)%3)*.14
        h.box(u,2.12-drop/2,.075,.055,.02,drop,"Leather")
        h.box(u,2.09-drop,.085,.085,.025,.07,"Iron",False)


def saws(h):
    width=min(1.1,h.wide)
    for level in (2.1,1.55):
        u=width/2-.06
        for side in (-u,u):h.rod((side,level-.16,.06),(side,level+.16,.06),.035,"Walnut")
        h.rod((-u,level,.06),(u,level,.06),.02,"PaleWood",False)
        h.box(0,level-.15,.06,2*u,.012,.055,"Pewter",False)
        h.rod((-u,level+.15,.065),(u,level+.15,.065),.008,"Straw",False)


def frames(h):
    for u,z,side in ((-.24,1.9,.46),(.24,1.65,.34)):
        if abs(u)+side/2>h.wide/2+.05:continue
        r=side/2
        corners=((u-r,z-r),(u+r,z-r),(u+r,z+r),(u-r,z+r))
        for a,b in zip(corners,corners[1:]+corners[:1]):h.rod((a[0],a[1],.05),(b[0],b[1],.05),.045,"PaleWood")
    h.rod((-.1,2.1,.05),(.3,2.1,.05),.035,"Oak")
    h.rod((-.1,2.1,.05),(-.1,2.45,.05),.035,"Oak")
    h.rod((-.1,2.45,.05),(.3,2.1,.05),.03,"Oak",False)


def washboards(h):
    for k,u in h.places(.34,3):
        h.box(u,1.62,.05,.24,.045,.62,"PaleWood")
        for i in range(7):h.box(u,1.42+i*.06,.079,.19,.012,.022,"Oak",False)
        h.box(u,1.98,.05,.04,.03,.12,"Iron",False)


def linens(h):
    width=min(1.3,h.wide)
    h.rod((-width/2,1.95,.14),(width/2,1.95,.14),.035,"Walnut")
    for k,u in h.places(.3,4):
        h.box(u,1.66+(k%3)*.03,.16,.26,.04,.6-(k%3)*.06,"Wool" if (h.seed+k)%4==0 else "Linen")
        h.box(u,1.93,.14,.27,.11,.05,"Linen",False)


def shoes(h):
    width=min(1.2,h.wide)
    for level in (1.45,1.9):
        h.shelf(level,width)
        for k,u in h.places(.24,5):
            tone=pick(("Leather","Soot","Crimson","Hide","Walnut"),h.seed,level,k)
            for side in (-.05,.05):
                h.ball(u+side,level+.07,.13,.085,.22,.08,tone)
                h.ball(u+side,level+.11,.08,.075,.1,.07,tone)


def leather(h):
    for k,u in h.places(.45,2):
        tone="Hide" if (h.seed+k)%2 else "Leather"
        h.box(u,1.75,.045,.36,.02,.72,tone)
        h.box(u,2.14,.045,.22,.02,.1,tone,False)
        h.box(u,1.34,.045,.2,.02,.12,tone,False)
        for side in (-.19,.19):
            for z in (1.45,2.05):h.box(u+side,z,.045,.07,.018,.07,tone,False)
        h.box(u,2.24,.04,.04,.04,.07,"Iron",False)


def cloaks(h):
    width=min(1.2,h.wide)
    h.rail(2.1,width)
    for k,u in h.places(.46,3):
        tone=pick(("Soot","Walnut","Indigo","Velvet","Moss"),h.seed,"cloak",k)
        h.canvas.add("Cone",h.at(u,1.48,.11),h.size(.44,.15,1.2),tone,feature="home")
        h.ball(u,1.99,.11,.2,.13,.22,tone)
        h.ball(u,1.9,.18,.045,.02,.045,"Brass")
        hat=pick(("Crimson","Soot","Moss","Indigo"),h.seed,"hat",k)
        h.canvas.add("Cylinder",h.at(u,2.32,.14),(.3,.3,.025),hat,feature="home")
        h.ball(u,2.36,.14,.17,.17,.11,hat)
        h.box(u,2.29,.05,.04,.1,.04,"Walnut",False)


def plunder(h):
    # Plate and candlesticks nobody in this house could have bought.
    width=min(1.15,h.wide)
    for level in (1.45,1.9):
        h.shelf(level,width)
        for k,u in h.places(.24,5):
            what=chance(h.seed,level,k)%3
            if what==0:
                h.disc(u,level+.14,.055,.23,.018,"Silver")
                h.disc(u,level+.14,.066,.12,.006,"Gold",False)
            elif what==1:
                h.canvas.add("Cylinder",h.at(u,level+.14,.12),(.03,.03,.24),"Silver" if k%2 else "Gold",feature="home")
                h.canvas.add("Cylinder",h.at(u,level+.03,.12),(.1,.1,.025),"Silver" if k%2 else "Gold",feature="home")
                h.canvas.add("Cylinder",h.at(u,level+.29,.12),(.03,.03,.08),"Linen",feature="home")
            else:
                h.canvas.add("Cone",h.at(u,level+.1,.13),(.12,.12,.16),"Gold",(180,0,0),feature="home")
                h.ball(u,level+.04,.13,.09,.09,.04,"Gold")


def masks(h):
    for k,u in h.places(.3,3):
        z=1.85+(k%2)*.18
        h.ball(u,z,.05,.17,.06,.22,pick(("Linen","Parchment","Soot"),h.seed,k))
        for side in (-.038,.038):h.ball(u+side,z+.025,.082,.035,.012,.024,"Soot")
        h.rod((u-.08,z+.08,.03),(u+.08,z+.08,.03),.012,"Leather",False)


def purses(h):
    width=min(1.1,h.wide)
    h.rail(1.95,width)
    for k,u in h.places(.18,6):
        drop=.14+(chance(h.seed,k)%3)*.07
        h.rod((u,1.93,.08),(u,1.93-drop,.09),.01,"Leather",False)
        h.ball(u,1.86-drop,.1,.13,.11,.14,pick(("Leather","Hide","Velvet","Sack"),h.seed,k))
        h.ball(u,1.94-drop,.1,.05,.05,.04,"Gold" if k%3==0 else "Leather")


def keys(h):
    h.box(0,1.85,.025,min(.7,h.wide),.04,.55,"Walnut")
    for k,u in h.places(.2,3):
        h.disc(u,2.0,.055,.11,.015,"Iron")
        h.disc(u,2.0,.058,.075,.018,"Walnut",False)
        for i,side in enumerate((-.03,0,.03)):
            h.rod((u,1.96,.065),(u+side,1.75-(i%2)*.06,.065),.012,"Iron",False)
            h.box(u+side+.012,1.76-(i%2)*.06,.065,.03,.01,.02,"Iron",False)


# A home's rooms in the order its tables below list them.
ROOMS=("Workroom","Dwelling","Chamber")
# What hangs on the walls of the trade's room, of the sala and of the camera of each household.
WALLS={
    "Baker":((loaves,sieves,loaves,sieves),(pots,ladles,pots,loaves),(madonna,garments,pots)),
    "Weaver":((hanks,bolts,spindles,hanks),(pots,ladles,hanks),(madonna,bolts,garments)),
    "Spinner":((flax,spindles,hanks,flax),(pots,ladles,flax),(madonna,garments,spindles)),
    "Dyer":((dyed,hanks,ladles,dyed),(pots,ladles,hanks),(madonna,garments,dyed)),
    "Porter":((ropes,baskets,straps,ropes),(pots,ladles,baskets),(madonna,garments,straps)),
    "Carpenter":((saws,frames,saws,frames),(pots,ladles,frames),(madonna,garments,saws)),
    "Washerwoman":((washboards,linens,baskets,washboards),(pots,ladles,linens),(madonna,linens,garments)),
    "Cobbler":((shoes,leather,straps,shoes),(pots,ladles,shoes),(madonna,garments,leather)),
    "Cutpurse":((cloaks,masks,purses,cloaks),(plunder,pots,purses),(plunder,keys,purses)),
    "Burglar":((ropes,keys,cloaks,ropes),(plunder,pots,keys),(plunder,cloaks,ropes)),
}


def walls(canvas,wall,room,spans,counter):
    """Fills the free stretches of one side of a home's room, the household's image first."""
    listed=WALLS[room["trade"]][ROOMS.index(room["use"])]
    kinds=[kind for kind in listed if kind is not madonna]
    for a,b in spans:
        length=b-a
        if length<.45:continue
        slots=max(1,int(length/1.15+.35))
        for s in range(slots):
            n=next(counter)
            kind=madonna if n==0 and madonna in listed else kinds[n%len(kinds)]
            kind(Hung(canvas,wall,a+(s+.5)*length/slots,room["height"],length/slots-.1,
                      chance(room["trade"],wall.name,s,int(a*10))))


def braid(canvas,x,y,z,tone,seed):
    canvas.rod((x,y,z),(x,y,z-.56),.016,"Straw",False,"home")
    for k in range(7):
        canvas.add("Sphere",(x+((k%2)*2-1)*.035,y,z-.16-k*.063),(.095,.095,.088),tone,feature="home")


def sausages(canvas,x,y,z,tone,seed):
    for k in range(3):
        at=x+(k-1)*.075
        canvas.rod((at,y,z),(at,y,z-.12),.008,"Straw",False,"home")
        canvas.add("Sphere",(at,y,z-.32-(k%2)*.05),(.07,.07,.38),"Sausage",feature="home")


def ham(canvas,x,y,z,tone,seed):
    canvas.rod((x,y,z),(x,y,z-.18),.012,"Straw",False,"home")
    canvas.add("Sphere",(x,y,z-.38),(.22,.19,.38),"Ham",feature="home")
    canvas.add("Sphere",(x,y,z-.18),(.07,.07,.08),"Linen",feature="home")


def herbs(canvas,x,y,z,tone,seed):
    canvas.rod((x,y,z),(x,y,z-.14),.008,"Straw",False,"home")
    for k in range(5):
        canvas.add("Sphere",(x+((k%3)-1)*.05,y+((k%2)-.5)*.07,z-.3-(k%2)*.07),(.1,.1,.3),
                   pick(("Moss","Olive","Leaf","Straw"),seed,k),feature="home")


def basket(canvas,x,y,z,tone,seed):
    for side in (-.14,.14):canvas.rod((x+side,y,z-.3),(x,y,z),.012,"Straw",False,"home")
    canvas.add("Cylinder",(x,y,z-.4),(.34,.34,.2),"Wicker",feature="home")
    canvas.add("Cylinder",(x,y,z-.45),(.36,.36,.025),"Walnut",feature="home")
    canvas.add("Cylinder",(x,y,z-.3),(.37,.37,.03),"Leather",feature="home")


def lantern(canvas,x,y,z,tone,seed):
    canvas.rod((x,y,z),(x,y,z-.24),.012,"Iron",False,"home")
    canvas.box((x,y,z-.26),(.2,.2,.05),"Iron",feature="home")
    canvas.box((x,y,z-.39),(.14,.14,.2),"Lantern",shadow=False,feature="home")
    canvas.box((x,y,z-.51),(.18,.18,.04),"Iron",feature="home")


def sheet(canvas,x,y,z,tone,seed):
    wide=.62+(seed%3)*.08
    for i in range(4):
        drop=.58-((seed+i)%3)*.04
        canvas.box((x+(i-1.5)*wide/4,y+((i%2)-.5)*.045,z-drop/2),(wide/4+.006,.016,drop),tone,feature="home")
    canvas.box((x,y,z),(wide+.02,.085,.05),tone,shadow=False,feature="home")
    for side in (-.22,.22):canvas.box((x+side,y,z+.035),(.03,.1,.07),"PaleWood",shadow=False,feature="home")


def shirt(canvas,x,y,z,tone,seed):
    canvas.box((x,y,z-.3),(.34,.035,.52),tone,feature="home")
    canvas.box((x,y,z-.1),(.6,.03,.11),tone,feature="home")
    canvas.box((x,y,z),(.36,.07,.05),tone,shadow=False,feature="home")


def yarn(canvas,x,y,z,tone,seed):
    canvas.add("Sphere",(x,y,z-.3),(.13,.13,.5),tone,feature="home")
    canvas.add("Sphere",(x,y,z-.04),(.09,.09,.12),tone,feature="home")
    canvas.box((x,y,z-.3),(.136,.136,.03),"Leather",shadow=False,feature="home")


def tow(canvas,x,y,z,tone,seed):
    canvas.add("Sphere",(x,y,z-.3),(.2,.16,.56),"Flax",feature="home")
    canvas.box((x,y,z-.04),(.1,.1,.06),"Sack",shadow=False,feature="home")


def bread_board(canvas,x,y,z,tone,seed):
    # The loaves ride on a board slung from the pole, where no mouse reaches.
    for side in (-.36,.36):canvas.rod((x+side,y,z),(x+side,y,z-.4),.014,"Straw",False,"home")
    canvas.box((x,y,z-.42),(.86,.34,.04),"PaleWood",feature="home")
    for k in range(3):canvas.add("Sphere",(x-.26+k*.26,y,z-.34),(.23,.18,.12),"Bread",feature="home")


def shoe_string(canvas,x,y,z,tone,seed):
    canvas.rod((x,y,z),(x,y,z-.4),.012,"Leather",False,"home")
    for k,side in enumerate((-.05,.05)):
        canvas.add("Sphere",(x+side,y,z-.46-k*.04),(.09,.22,.085),pick(("Leather","Hide","Soot"),seed,k),feature="home")


def purse_string(canvas,x,y,z,tone,seed):
    for k in range(3):
        at=x+(k-1)*.1;drop=.18+(k%2)*.14
        canvas.rod((at,y,z),(at,y,z-drop),.008,"Leather",False,"home")
        canvas.add("Sphere",(at,y,z-drop-.07),(.11,.11,.14),pick(("Leather","Hide","Velvet"),seed,k),feature="home")


def timber(canvas,x,y,z,tone,seed):
    for side in (-.2,.2):
        canvas.rod((x+side,y,z),(x+side,y,z-.34),.012,"Straw",False,"home")
    for k in range(3):canvas.box((x,y+(k-1)*.09,z-.37),(.66,.07,.05),"PaleWood" if k%2 else "Oak",feature="home")


def coil(canvas,x,y,z,tone,seed):
    canvas.rod((x,y,z),(x,y,z-.14),.02,"Sack",False,"home")
    for k,d in enumerate((.42,.37,.32)):
        points=[(x+math.cos(math.pi*i/6)*d/2,y+(k-1)*.026,z-.35+math.sin(math.pi*i/6)*d/2) for i in range(12)]
        for a,b in zip(points,points[1:]+points[:1]):canvas.rod(a,b,.03,"Sack",False,"home")


# What each household slings under its beams: where it works, by the fire and over the bed.
BEAMS={
    "Baker":(((bread_board,None),(bread_board,None),(braid,"Linen")),
             ((braid,"Onion"),(sausages,None),(braid,"Linen"),(herbs,None),(ham,None)),((shirt,"Linen"),(shirt,"Wool"),(braid,"Onion"))),
    "Weaver":(((yarn,"Indigo"),(yarn,"Crimson"),(yarn,"Saffron"),(yarn,"Wool"),(yarn,"Verdigris"),(yarn,"Velvet")),
              ((herbs,None),(braid,"Onion"),(yarn,"Linen"),(sausages,None),(braid,"Linen")),((shirt,"Moss"),(yarn,"Linen"),(shirt,"Crimson"))),
    "Spinner":(((tow,None),(tow,None),(yarn,"Linen"),(tow,None),(tow,None)),
               ((braid,"Linen"),(herbs,None),(tow,None),(braid,"Onion"),(herbs,None)),((herbs,None),(shirt,"Wool"),(herbs,None))),
    "Dyer":(((sheet,"Crimson"),(sheet,"Indigo"),(sheet,"Saffron"),(sheet,"Verdigris"),(yarn,"Crimson")),
            ((yarn,"Indigo"),(sausages,None),(braid,"Onion"),(yarn,"Saffron"),(herbs,None)),((yarn,"Indigo"),(shirt,"Sack"),(yarn,"Saffron"))),
    "Porter":(((basket,None),(coil,None),(basket,None),(coil,None),(basket,None)),
              ((sausages,None),(braid,"Onion"),(ham,None),(braid,"Linen"),(sausages,None)),((shirt,"Linen"),(shirt,"Sack"),(basket,None),(shirt,"Wool"))),
    "Carpenter":(((timber,None),(lantern,None),(timber,None),(coil,None),(timber,None)),
                 ((braid,"Onion"),(herbs,None),(sausages,None),(braid,"Linen")),((shirt,"Moss"),(herbs,None),(shirt,"Linen"))),
    "Washerwoman":(((sheet,"Linen"),(shirt,"Linen"),(sheet,"Wool"),(shirt,"Indigo"),(sheet,"Linen"),(shirt,"Moss")),
                   ((shirt,"Linen"),(herbs,None),(sheet,"Linen"),(braid,"Onion"),(shirt,"Crimson")),((sheet,"Linen"),(sheet,"Linen"),(shirt,"Wool"))),
    "Cobbler":(((shoe_string,None),(shoe_string,None),(shoe_string,None),(shoe_string,None),(shoe_string,None)),
               ((sausages,None),(braid,"Linen"),(herbs,None),(shoe_string,None),(braid,"Onion")),((shirt,"Sack"),(shoe_string,None),(shirt,"Wool"))),
    "Cutpurse":(((shirt,"Velvet"),(purse_string,None),(shirt,"Crimson"),(purse_string,None),(shirt,"Soot")),
                ((ham,None),(sausages,None),(lantern,None),(ham,None),(purse_string,None)),((shirt,"Velvet"),(purse_string,None),(shirt,"Soot"))),
    "Burglar":(((coil,None),(lantern,None),(coil,None),(shirt,"Soot"),(coil,None)),
               ((ham,None),(sausages,None),(coil,None),(ham,None),(sausages,None)),((shirt,"Soot"),(coil,None),(shirt,"Indigo"))),
}


def doorway(data,room):
    """The doorway from the camera to the sala."""
    (x0,y0),(x1,y1)=room["min"],room["max"]
    return next(o for o in data["piazza"]["openings"] if o["kind"]=="inner" and o["building"]==room["building"]
                and o["floor"]==room["floor"] and x0<o["x"]<x1 and min(abs(o["z"]-y0),abs(o["z"]-y1))<.2)


def beams(data,canvas,number,room):
    """Poles across the room with the household's things slung from them, over everybody's head."""
    (x0,y0),(x1,y1)=room["min"],room["max"]
    base,use=room["height"],room["use"]
    things=BEAMS[room["trade"]][ROOMS.index(use)]
    cy,deep=(y0+y1)/2,y1-y0
    # Two poles over the sala, one where they work and one over the bed, away from the doorway.
    if use=="Dwelling":lines=(cy-deep*.17,cy+deep*.19)
    elif use=="Workroom":lines=(cy,)
    else:lines=(cy+deep*.14 if doorway(data,room)["z"]<cy else cy-deep*.14,)
    n=0
    for line,y in enumerate(lines):
        canvas.rod((x0+.02,y,base+POLE),(x1-.02,y,base+POLE),.055,"Walnut",False,"home")
        count=max(2,int((x1-x0-.5)/.82))
        step=(x1-x0-1.)/max(1,count-1)
        for k in range(count):
            hang,tone=things[n%len(things)];n+=1
            x=x0+.5+k*step+(.14 if line else -.02)
            hang(canvas,min(x,x1-.45),y,base+POLE-.02,tone or "Linen",chance(number,line,k))


def landing(data,canvas,number,room):
    """What the neighbours hang out over the common corridor, between one front door and the next."""
    (x0,y0),(x1,y1)=room["min"],room["max"]
    base=room["height"]
    fronts=[o["x"] for o in data["piazza"]["openings"] if o["kind"]=="front" and o["building"]==room["building"]]
    x,n=x0+.8,0
    while x<x1-.6:
        if all(abs(x-door)>1.4 for door in fronts):
            canvas.rod((x,y0,base+POLE),(x,y1,base+POLE),.05,"Walnut",False,"home")
            for k in range(3):
                hang=(basket,herbs,braid,lantern,sausages)[(n+k)%5]
                hang(canvas,x,y0+(y1-y0)*(.25+.25*k),base+POLE-.02,"Onion" if (n+k)%2 else "Linen",chance(number,n,k))
            x+=1.9;n+=1
        else:x+=.3


def pitcher(h):
    tone=pick(("Terracotta","Glaze","Terracotta","Pewter"),h.seed,"pitcher")
    h.ball(0,.15,.17,.22,.22,.28,tone)
    h.canvas.add("Cylinder",h.at(0,.32,.17),(.09,.09,.1),tone,feature="home")
    h.canvas.add("Cylinder",h.at(0,.375,.17),(.12,.12,.02),tone,feature="home")
    h.rod((.12,.18,.17),(.07,.34,.17),.025,tone,False)


def crock(h):
    h.canvas.add("Cylinder",h.at(0,.16,.17),(.27,.27,.32),"Terracotta",feature="home")
    h.canvas.add("Cylinder",h.at(0,.335,.17),(.29,.29,.03),"PaleWood",feature="home")
    h.box(0,.365,.17,.05,.16,.03,"Walnut",False)


def wicker(h,filling,tone):
    h.canvas.add("Cylinder",h.at(0,.12,.19),(.32,.32,.24),"Wicker",feature="home")
    for z in (.05,.14,.235):h.canvas.add("Cylinder",h.at(0,z,.19),(.345,.345,.022),"Walnut",feature="home")
    for i,(u,out) in enumerate(((-.07,.16),(.07,.21),(0,.2),(.02,.14))):
        h.ball(u,.26+(i>1)*.05,out,*filling,tone if tone else pick(DYES,h.seed,"fill",i))


def loaf_basket(h):wicker(h,(.16,.13,.09),"Bread")
def yarn_basket(h):wicker(h,(.13,.13,.12),None)
def linen_pile_basket(h):wicker(h,(.19,.15,.07),"Linen")
def flax_basket(h):wicker(h,(.1,.1,.2),"Flax")
def apple_basket(h):wicker(h,(.09,.09,.09),"Apple")


def bucket(h):
    h.canvas.add("Cylinder",h.at(0,.15,.18),(.3,.3,.3),"Oak",feature="home")
    for z in (.06,.25):h.canvas.add("Cylinder",h.at(0,z,.18),(.315,.315,.03),"Iron",feature="home")
    h.canvas.add("Cylinder",h.at(0,.303,.18),(.25,.25,.006),"Water",shadow=False,feature="home")
    h.rod((-.15,.3,.18),(0,.44,.18),.012,"Iron",False)
    h.rod((0,.44,.18),(.15,.3,.18),.012,"Iron",False)


def broom(h):
    h.rod((0,.2,.24),(.07,1.35,.04),.03,"PaleWood")
    for u,out in ((-.07,.28),(0,.3),(.07,.27),(-.03,.22),(.04,.21)):
        h.rod((0,.24,.235),(u,.02,out),.035,"Straw",False)
    h.box(0,.2,.24,.08,.06,.04,"Leather",False)


def sack(h):
    h.canvas.add("Cylinder",h.at(0,.17,.19),(.3,.3,.34),"Sack",feature="home")
    h.ball(0,.07,.19,.34,.33,.14,"Sack")
    h.ball(0,.33,.19,.29,.29,.16,"Sack")
    h.canvas.add("Cylinder",h.at(0,.43,.19),(.07,.07,.06),"Sack",feature="home")
    h.canvas.add("Cylinder",h.at(0,.42,.19),(.09,.09,.02),"Leather",feature="home")


def bundle(h):
    tone=pick(("Sack","Wool","Moss","Indigo"),h.seed,"bundle")
    h.ball(0,.12,.18,.36,.28,.24,tone)
    h.ball(0,.25,.18,.11,.11,.1,tone)
    for u in (-.06,.06):h.rod((0,.25,.18),(u,.33,.18),.04,tone,False)


def footwear(h):
    for side,turn in ((-.07,0),(.07,.03)):
        h.ball(side,.045,.16+turn,.09,.23,.08,"Leather")
        h.ball(side,.09,.11+turn,.08,.1,.09,"Leather")


def chamber_pot(h):
    h.canvas.add("Cylinder",h.at(0,.08,.18),(.24,.24,.15),"Glaze",feature="home")
    h.canvas.add("Cylinder",h.at(0,.162,.18),(.28,.28,.022),"Glaze",feature="home")
    h.rod((.12,.13,.18),(.17,.09,.18),.022,"Glaze",False)


def basin(h):
    h.canvas.add("Cylinder",h.at(0,.05,.19),(.34,.34,.1),"Copper",feature="home")
    h.canvas.add("Cylinder",h.at(0,.102,.19),(.29,.29,.006),"Water",shadow=False,feature="home")
    h.box(.02,.115,.19,.2,.3,.02,"Linen",False)


def kindling(h):
    for i,(out,z) in enumerate(((.1,.05),(.19,.05),(.28,.05),(.145,.13),(.235,.13),(.19,.21))):
        h.rod((-.2+(i%2)*.04,z,out),(.19-(i%3)*.03,z,out),.085,"Walnut" if i%2 else "Oak")


def toolbox(h):
    h.box(0,.09,.17,.38,.22,.17,"Walnut")
    for u in (-.18,.18):h.box(u,.22,.17,.025,.05,.1,"Walnut",False)
    h.rod((-.18,.27,.17),(.18,.27,.17),.028,"PaleWood",False)
    for u,tone in ((-.1,"Iron"),(0,"PaleWood"),(.1,"Iron")):h.rod((u,.15,.15),(u+.03,.33,.11),.025,tone,False)


def offcuts(h):
    for i,u in enumerate((-.14,-.04,.05,.15)):
        h.rod((u,.02,.25-(i%2)*.05),(u+.02,.72+(i*7%4)*.17,.035),.055,"PaleWood" if i%2 else "Oak")


def paddle(h):
    h.rod((0,.3,.2),(.09,1.4,.04),.04,"Oak")
    h.box(-.012,.17,.215,.14,.035,.3,"DyeIndigo")


def dye_pot(h):
    crock_tone=pick(("DyeIndigo","DyeCrimson","DyeSaffron"),h.seed,"dye")
    h.canvas.add("Cylinder",h.at(0,.13,.18),(.27,.27,.26),"Terracotta",feature="home")
    h.canvas.add("Cylinder",h.at(0,.263,.18),(.22,.22,.008),crock_tone,shadow=False,feature="home")
    h.ball(.09,.16,.3,.08,.02,.2,crock_tone)


def cloth_rolls(h):
    for i,u in enumerate((-.13,0,.13)):
        h.rod((u,.02,.2),(u+.02,.82+(i%2)*.14,.07),.11,pick(DYES,h.seed,"roll",i))


def floor_rope(h):
    for level,d in ((.022,.33),(.052,.28),(.082,.23)):ring(h,0,level,.19,d,.034,"Sack",True)
    h.rod((.1,.09,.19),(.22,.02,.28),.03,"Sack",False)


def soap(h):
    h.box(0,.02,.18,.3,.2,.04,"PaleWood")
    for i,(u,out,z) in enumerate(((-.08,.16,.065),(.05,.19,.065),(-.02,.18,.11))):
        h.box(u,z,out,.11,.07,.05,"Parchment" if i%2 else "Saffron")


def leather_roll(h):
    h.rod((-.18,.07,.17),(.18,.07,.17),.13,"Hide")
    h.rod((-.14,.19,.18),(.16,.18,.18),.1,"Leather")
    for u in (-.08,.08):h.box(u,.1,.17,.025,.16,.15,"Walnut",False)


def swag(h):
    # A night's takings still in the cloth they came home in.
    h.ball(-.03,.11,.19,.32,.28,.21,"Soot" if h.seed%2 else "Velvet")
    h.canvas.add("Cylinder",h.at(.14,.012,.24),(.18,.18,.016),"Silver",feature="home")
    h.canvas.add("Cylinder",h.at(-.14,.1,.27),(.05,.05,.2),"Gold",feature="home")
    for u,out in ((.09,.29),(.02,.31),(-.06,.3),(.17,.14)):
        h.canvas.add("Cylinder",h.at(u,.012,out),(.045,.045,.012),"Gold",shadow=False,feature="home")


def hook(h):
    h.rod((0,.06,.3),(.02,.62,.05),.028,"Iron")
    for u in (-.12,0,.12):h.rod((.02,.62,.05),(.02+u,.74,.08+abs(u)*.3),.022,"Iron",False)
    for d,level in ((.3,.022),(.24,.052)):ring(h,0,level,.18,d,.032,"Sack",True)


# What stands along the foot of the walls: where each household works, by the fire and by the bed.
FLOOR={
    "Baker":((sack,loaf_basket,broom,bucket,sack,crock),(pitcher,kindling,crock,apple_basket,broom),(chamber_pot,footwear,bundle,pitcher)),
    "Weaver":((yarn_basket,cloth_rolls,bundle,yarn_basket,crock),(pitcher,kindling,crock,yarn_basket,broom),(chamber_pot,footwear,cloth_rolls,pitcher)),
    "Spinner":((flax_basket,yarn_basket,bundle,flax_basket,pitcher),(pitcher,kindling,apple_basket,broom,crock),(chamber_pot,footwear,basin,flax_basket)),
    "Dyer":((dye_pot,paddle,bucket,dye_pot,bundle),(pitcher,kindling,crock,bucket,broom),(chamber_pot,footwear,basin,bundle)),
    "Porter":((floor_rope,sack,bundle,crock,floor_rope),(pitcher,kindling,apple_basket,bucket,broom),(chamber_pot,footwear,bundle,footwear)),
    "Carpenter":((offcuts,toolbox,bucket,offcuts,broom),(pitcher,kindling,crock,offcuts,apple_basket),(chamber_pot,footwear,basin,toolbox)),
    "Washerwoman":((bucket,soap,linen_pile_basket,basin,bucket,broom),(pitcher,kindling,linen_pile_basket,crock,bucket),(chamber_pot,footwear,linen_pile_basket,basin)),
    "Cobbler":((footwear,leather_roll,toolbox,footwear,bucket),(pitcher,kindling,crock,footwear,apple_basket),(chamber_pot,footwear,basin,leather_roll)),
    "Cutpurse":((bundle,swag,crock,bundle,footwear),(pitcher,swag,apple_basket,bundle,crock),(chamber_pot,footwear,swag,pitcher)),
    "Burglar":((hook,floor_rope,bundle,hook,swag),(pitcher,kindling,crock,swag,floor_rope),(chamber_pot,hook,swag,footwear)),
}
# What the neighbours leave standing in the common rooms of the floor.
COMMON=(bucket,broom,crock,kindling,pitcher,sack,apple_basket,kindling,bundle,footwear)


def floor_spans(data,number,wall):
    """Where the foot of a wall is free: clear of the doorways and of whatever stands against it."""
    plan=data["piazza"]
    room=plan["rooms"][number]
    gaps=[]
    for opening in plan["openings"]:
        if opening["building"]!=room["building"] or opening["floor"]!=room["floor"]:continue
        x,y,half=opening["x"],opening["z"],opening["width"]/2
        across,t,deep,wide=(y,x,0 if opening["alongX"] else half,half if opening["alongX"] else 0) if wall.along_x \
            else (x,y,half if opening["alongX"] else 0,0 if opening["alongX"] else half)
        if abs(across-wall.line)<deep+.8:gaps.append((t-wide-.45,t+wide+.45))
    for item in plan["furniture"]:
        if item["room"]!=number:continue
        half_x,half_y=item["size"][0]/2,item["size"][1]/2
        across,t,deep,wide=(item["z"],item["x"],half_y,half_x) if wall.along_x else (item["x"],item["z"],half_x,half_y)
        if abs(across-wall.line)<deep+.45:gaps.append((t-wide-.25,t+wide+.25))
    free=[(wall.start+.12,wall.end-.12)]
    for low,high in gaps:
        free=[piece for a,b in free for piece in ((a,min(b,low)),(max(a,high),b)) if piece[1]-piece[0]>=.4]
    return free


def odds(data,canvas,side,number,room,things,skip):
    """Lines the free feet of the walls with pots, baskets and the rest, leaving the odd gap."""
    n=chance(number,"odds")
    for name in ("W","E","N","S"):
        wall=side(room,name)
        for a,b in floor_spans(data,number,wall):
            count=int((b-a)/.46)
            for k in range(count):
                if chance(number,name,k,int(a*10))%skip==0:continue
                things[n%len(things)](Hung(canvas,wall,a+(k+.5)*(b-a)/count,room["height"],.4,chance(number,name,k)))
                n+=1


def cat(canvas,x,y,base,tone):
    """A household cat asleep by the fire."""
    canvas.add("Sphere",(x,y,base+.08),(.34,.23,.16),tone,feature="home")
    canvas.add("Sphere",(x+.17,y+.03,base+.12),(.14,.13,.12),tone,feature="home")
    for side in (-.035,.035):canvas.add("Cone",(x+.19,y+.03+side,base+.195),(.045,.045,.07),tone,feature="home")
    canvas.rod((x-.15,y,base+.04),(x+.02,y-.15,base+.035),.045,tone,False,"home")


def curtain(canvas,room,opening):
    """The cloth drawn back from the doorway to the camera, on the side of the sala."""
    x,y,base,half=opening["x"],opening["z"],opening["height"],opening["width"]/2
    face=1 if (room["min"][1]+room["max"][1])/2<y else -1
    at=y+face*.15
    side=1 if x<(room["min"][0]+room["max"][0])/2 else -1
    canvas.rod((x-half-.08,at,base+2.68),(x+half+.08,at,base+2.68),.04,"Iron",False,"home")
    tone=pick(("Moss","Crimson","Indigo","Velvet","Sack"),room["trade"],"curtain")
    for k in range(5):
        u=x+side*(half-.04+k*.085)
        deep=at+face*(k%2)*.05
        canvas.box((u,deep,base+1.9),(.1,.055,1.5),tone,feature="home")
        canvas.box((x+side*(half+.02+k*.05),deep,base+1.05),(.065,.06,.24),tone,feature="home")
        canvas.box((u,deep,base+.5),(.095,.055,.9),tone,feature="home")
    canvas.box((x+side*(half+.12),at+face*.03,base+1.13),(.34,.13,.06),"Straw",shadow=False,feature="home")


def floor(data,canvas,number,room):
    """The dirt and odds of the trade underfoot, all of it flat or tiny."""
    (x0,y0),(x1,y1)=room["min"],room["max"]
    base,trade=room["height"],room["trade"]
    cx,cy=(x0+x1)/2,(y0+y1)/2
    top=base+.02
    mine=[f for f in data["piazza"]["furniture"] if f["room"]==number]

    def by(kind):
        """Just in front of the household's first piece of a kind."""
        for f in mine:
            if f["kind"]!=kind:continue
            fx,fy=f["face"] if any(f["face"]) else (0,-1)
            reach=(f["size"][0] if fx else f["size"][1])/2+.22
            return f["x"]+fx*reach,f["z"]+fy*reach
        return None

    def scatter(centre,count,spread,along,across,tone,key,spill=False):
        if centre is None:return
        for i in range(count):
            x=centre[0]+((chance(key,i,"x")%17)-8)*spread/8
            y=centre[1]+((chance(key,i,"y")%17)-8)*spread/11
            if not(x0+.2<x<x1-.2 and y0+.2<y<y1-.2):continue
            grow=.6+(chance(key,i,"size")%9)/10
            canvas.add("Cylinder" if spill else "Cube",(x,y,top+(i%4)*.001),(along*grow,across*grow,.006),tone,
                       (0,chance(key,i,"yaw")%180,0),False,"home")

    if room["use"]=="Dwelling":
        # Ash by the hearth, and what falls from the table.
        scatter(by("cooking_hearth"),9,.35,.13,.09,"Soot",number,True)
        scatter((cx,cy),18,.8,.05,.035,"Bread",number+1)
        fire=by("cooking_hearth")
        if fire and chance(trade,"cat")%2:
            cat(canvas,min(max(fire[0],x0+.4),x1-.4),min(max(fire[1],y0+.4),y1-.4),base,pick(("Soot","Hide","Wool"),trade,"fur"))
        return
    if room["use"]=="Chamber":
        # A mat by the side of the bed, plaited straw or a worn rag rug.
        bed=next((f for f in mine if f["kind"] in ("bed","cot")),None)
        if bed:
            fx,fy=bed["face"] if any(bed["face"]) else (0,-1)
            mx=bed["x"]+fx*(bed["size"][0]/2+.3)*abs(fx)
            my=bed["z"]+fy*(bed["size"][1]/2+.3)*abs(fy)
            long_,short=.9+(chance(trade,"mat")%4)*.1,.42
            mw,md=(short,long_) if fx else (long_,short)
            mx,my=min(max(mx,x0+mw/2+.05),x1-mw/2-.05),min(max(my,y0+md/2+.05),y1-md/2-.05)
            weave=pick((("Sack","Straw"),("Crimson","Wool"),("Moss","Sack"),("Indigo","Wool"),("Wool","Walnut")),trade,"weave")
            canvas.slab(mx-mw/2,mx+mw/2,my-md/2,my+md/2,top,.008,weave[0],"home")
            for k in range(4):
                offset=-.36+k*.24
                if fx:canvas.slab(mx-mw/2,mx+mw/2,my+offset*md-.025,my+offset*md+.025,top+.002,.004,weave[1],"home")
                else:canvas.slab(mx+offset*mw-.025,mx+offset*mw+.025,my-md/2,my+md/2,top+.002,.004,weave[1],"home")
        # Folded linen and a little casket on the chest.
        for f in mine:
            if f["kind"]!="cassone":continue
            x,y,z=f["x"],f["z"],base+f["size"][2]
            along_x=f["size"][0]>=f["size"][1]
            for k,(off,tone) in enumerate(((-.36,"Linen"),(-.36,pick(CLOTHES,trade,"fold")),(.34,"Walnut"))):
                px,py=(x+off,y) if along_x else (x,y+off)
                if k<2:canvas.box((px,py,z+.03+k*.05),(.36,.28,.045) if along_x else (.28,.36,.045),tone,feature="home")
                else:
                    canvas.box((px,py,z+.07),(.22,.16,.12) if along_x else (.16,.22,.12),tone,feature="home")
                    canvas.box((px,py,z+.135),(.05,.05,.02),"Brass",shadow=False,feature="home")
        return
    if trade=="Baker":
        scatter(by("madia"),44,.4,.09,.07,"Flour",number,True)
        scatter(by("sacks"),18,.25,.07,.06,"Flour",number+1,True)
    elif trade=="Dyer":
        scatter(by("cauldron"),8,.25,.36,.26,"DyeIndigo",number,True)
        scatter(by("washtub"),6,.2,.3,.22,"DyeCrimson",number+1,True)
    elif trade=="Washerwoman":
        scatter(by("washtub"),9,.22,.5,.36,"Water",number,True)
    elif trade=="Carpenter":
        scatter(by("workbench"),34,.75,.09,.035,"PaleWood",number)
    elif trade=="Cobbler":
        scatter(by("cobbler_bench"),18,.55,.09,.055,"Hide",number)
        scatter(by("lasts"),6,.35,.11,.04,"Leather",number+1)
    elif trade in("Weaver","Spinner"):
        scatter(by("loom") or by("spinning_wheel"),24,.6,.14,.012,"Linen",number)
    elif trade=="Porter":
        scatter((cx,cy),40,1.3,.15,.018,"Straw",number)
        # A child's wooden horse left under foot.
        x,y=x0+1.1,cy-.2
        canvas.box((x,y,base+.11),(.2,.07,.08),"Oak",feature="home")
        canvas.box((x+.09,y,base+.19),(.07,.06,.09),"Oak",feature="home")
        for side in (-.07,.07):canvas.add("Cylinder",(x+side,y,base+.045),(.07,.07,.09),"Walnut",(0,0,90),False,"home")
    else:
        scatter(by("loot_heap"),22,.6,.04,.04,"Gold",number)
        scatter((cx,cy),10,1.1,.07,.1,"Parchment",number+1)


def screens(data,canvas):
    """The posts and rails that hold the boards between sala and camera."""
    for index,box in enumerate(data["boxes"]):
        if not data["piazza"]["roles"][index].startswith("screen:"):continue
        (x,y,z),(w,d,h)=box["center"],box["size"]
        if h<1.:continue
        count=max(1,int(w/.7))
        for face in (-1,1):
            side=y+face*(d/2+.012)
            for k in range(count+1):
                canvas.box((x-w/2+.04+k*(w-.08)/count,side,z),(.08,.024,h),"Walnut",shadow=False,feature="home")
            for level in (z-h/2+.09,z+h/2-.06):canvas.box((x,side,level),(w,.03,.12),"Walnut",shadow=False,feature="home")


def lamp(canvas,room):
    """The trade's room has no window on the street: an oil lantern lights the work."""
    (x0,y0),(x1,y1)=room["min"],room["max"]
    x,y,base=(x0+x1)/2,(y0+y1)/2,room["height"]
    lantern(canvas,x,y,base+POLE-.02,None,0)
    canvas.light((x,y,base+POLE-.66),(255,170,88),520,560,"lantern")


def furnish(data,canvas,side):
    screens(data,canvas)
    plan=data["piazza"]
    tenements={r["building"] for r in plan["rooms"] if r.get("trade","None")!="None"}
    for number,room in enumerate(plan["rooms"]):
        if room["use"]=="Landing" and room["building"] in tenements:
            landing(data,canvas,number,room)
            odds(data,canvas,side,number,room,COMMON,2)
        if room.get("trade","None")=="None":continue
        odds(data,canvas,side,number,room,FLOOR[room["trade"]][ROOMS.index(room["use"])],5)
        beams(data,canvas,number,room)
        floor(data,canvas,number,room)
        if room["use"]=="Workroom":lamp(canvas,room)
        if room["use"]=="Chamber":curtain(canvas,room,doorway(data,room))
