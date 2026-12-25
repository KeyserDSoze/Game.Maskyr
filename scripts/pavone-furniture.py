"""Every kind of piece the piazza's layout places, modelled from primitives (#317).

Each model takes the piece's frame, its width (across the front), depth, height, the house's
style and a stable seed, and stays within the piece's own footprint.
"""
import math
import runpy
from pathlib import Path

shapes=runpy.run_path(str(Path(__file__).with_name("pavone-shapes.py")))
chance,pick=shapes["chance"],shapes["pick"]

CERAMICS=("Terracotta","Pewter","Glaze","Glass","Linen")
BOOKS=("Velvet","Indigo","Moss","Leather","Parchment","Crimson")
PRODUCE=("Apple","Bread","Saffron","Moss","Crimson")


def legs(f,w,d,height,thickness,tone,inset=.08):
    for u in (-w/2+inset,w/2-inset):
        for v in (-d/2+inset,d/2-inset):
            f.box(u,v,height/2,thickness,thickness,height,tone)


def candle(f,u,v,w,tall=.16):
    f.cyl(u,v,w+tall/2,.035,tall,"Linen",False)
    f.cone(u,v,w+tall+.035,.028,.07,"Flame",False)


def jug(f,u,v,w,tone="Terracotta",scale=1.):
    f.ball(u,v,w+.09*scale,.16*scale,.16*scale,.18*scale,tone)
    f.cyl(u,v,w+.21*scale,.07*scale,.09*scale,tone)


def plate(f,u,v,w):
    f.cyl(u,v,w+.008,.24,.016,"Pewter",False)


def loaf(f,u,v,w):
    f.ball(u,v,w+.05,.24,.17,.11,"Bread")


def food(f,w,d,top,seed,count):
    for i in range(count):
        u=-w/2+.22+(w-.44)*((i+.5)/count)
        v=((chance(seed,i)%5)-2)*d*.09
        what=chance(seed,i,"food")%4
        if what==0:plate(f,u,v,top);f.ball(u,v,top+.06,.1,.1,.09,pick(PRODUCE,seed,i))
        elif what==1:jug(f,u,v,top,pick(CERAMICS,seed,i),.9)
        elif what==2:loaf(f,u,v,top)
        else:plate(f,u,v,top);f.cyl(u+.14,v,top+.05,.06,.1,"Pewter",False)


def bench(f,w,d,h,style,seed):
    f.box(0,0,h-.035,w,d,.07,"Oak")
    for u in (-w/2+.14,w/2-.14):f.box(u,0,(h-.07)/2,.08,d*.8,h-.07,"Walnut")
    f.box(0,0,(h-.07)*.45,w-.3,.05,.07,"Walnut")
    if style["noble"] and chance(seed)%2==0:f.box(0,0,h+.025,w*.8,d*.8,.05,style["accent"])


def settle(f,w,d,h,style,seed):
    # A chest-bench with a back, arms and cushions: the sofa of its day. The front is at +d/2.
    seat=.45
    cloth=style["accent"] if style["noble"] else pick(("Wool","Indigo","Moss","Crimson"),seed)
    f.box(0,0,(seat-.06)/2,w-.08,d*.9,seat-.06,"Walnut")
    f.box(0,0,seat-.04,w,d,.06,"Oak")
    f.box(0,-d/2+.05,(h+seat)/2,w,.1,h-seat,"Walnut")
    f.box(0,-d/2+.07,h-.03,w,.14,.06,"Oak")
    for u in (-w/2+.05,w/2-.05):
        f.box(u,0,seat+.1,.1,d,.22,"Walnut")
        f.ball(u,d/2-.07,seat+.24,.1,.13,.11,"Oak")
    for k in range(3):
        u=-w/2+w*(k+.5)/3
        f.box(u,d*.455,seat*.45,w/3-.16,.012,seat*.55,"Gold" if style["noble"] else "PaleWood",False)
        f.box(u,.05,seat+.015,w/3-.1,d*.72,.06,cloth)
        f.box(u,-d/2+.11,(h+seat)/2,w/3-.14,.03,h-seat-.2,cloth,False)


def barrel(f,w,d,h,style,seed):
    g=min(w,d)
    f.cyl(0,0,h*.47,g*.86,h*.94,"Oak")
    f.cyl(0,0,h*.47,g*.98,h*.5,"Oak")
    for level,size in ((.12,.89),(.34,1.),(.62,1.),(.84,.89)):f.cyl(0,0,h*level,g*size,.04,"Iron",False)
    f.cyl(0,0,h*.95,g*.78,.03,"PaleWood",False)


def tavern_barrel(f,w,d,h,style,seed):
    g=min(w,h*.78)
    for v in (-d*.28,d*.28):f.box(0,v,h*.14,w*.8,.12,h*.28,"Walnut")
    centre=h*.28+g*.42
    for offset,size,length in ((0,.84,d*.96),(0,.98,d*.55)):
        f.canvas.add("Cylinder",f.at(0,offset,centre),(g*size,g*size,length),"Oak",
                     (90,f.yaw,0),True,f.feature)
    for v in (-d*.4,-d*.2,d*.2,d*.4):
        f.canvas.add("Cylinder",f.at(0,v,centre),(g*(.99 if abs(v)<d*.3 else .87),)*2+(.045,),"Iron",(90,f.yaw,0),False,f.feature)
    f.box(0,d*.49,centre-g*.2,.05,.1,.05,"Brass")
    f.cyl(0,d*.42,.06,.2,.12,"Pewter")


def crate(f,w,d,h,style,seed):
    f.box(0,0,h*.47,w*.94,d*.94,h*.94,"Oak")
    for u in (-w*.47,w*.47):
        for v in (-d*.47,d*.47):f.box(u,v,h*.48,.07,.07,h*.96,"PaleWood")
    for v in (-d*.47,d*.47):
        f.box(0,v,h*.93,w,.05,.08,"PaleWood");f.box(0,v,h*.08,w,.05,.08,"PaleWood")
    if chance(seed)%3==0:
        for i in range(9):
            f.ball(-w*.3+w*.3*(i%3),-d*.3+d*.3*(i//3),h*.96,.17,.17,.15,pick(("Apple","Saffron","Moss"),seed))


def shelf_goods(f,w,d,level,seed,tier):
    u=-w/2+.2
    i=0
    while u<w/2-.14:
        what=chance(seed,tier,i)%5
        if what<2:jug(f,u,0,level,pick(CERAMICS,seed,tier,i),.95);u+=.24
        elif what==2:f.box(u,0,level+.1,.24,d*.6,.2,pick(("Oak","PaleWood","Leather"),seed,i));u+=.32
        elif what==3:f.cyl(u,0,level+.11,.13,.22,pick(CERAMICS,seed,tier,i));u+=.2
        else:f.ball(u,0,level+.1,.26,d*.6,.2,"Sack");u+=.32
        i+=1


def shelves(f,w,d,h,style,seed):
    f.box(0,-d/2+.02,h/2,w,.04,h,"Walnut")
    for u in (-w/2+.025,w/2-.025):f.box(u,0,h/2,.05,d,h,"Walnut")
    tiers=4
    for tier in range(tiers):
        level=.12+tier*(h-.2)/tiers
        f.box(0,0,level,w-.06,d,.04,"Oak")
        shelf_goods(f,w,d,level+.02,seed,tier)
    f.box(0,0,h-.03,w,d,.06,"Oak")


def serving_shelf(f,w,d,h,style,seed):
    f.box(0,0,.42,w,d,.84,"Walnut")
    for u in (-w*.25,w*.25):f.box(u,d/2+.005,.42,w*.42,.01,.62,"Oak",False)
    f.box(0,0,.86,w,d,.04,"PaleWood")
    f.box(0,-d/2+.02,(h+.88)/2,w,.04,h-.88,"Walnut")
    f.box(0,-d*.15,h-.03,w,d*.7,.04,"Oak")
    shelf_goods(f,w,d*.6,.88,seed,0)
    for i in range(int(w/.24)):
        f.cyl(-w/2+.2+i*.24,-d*.2,h+.06,.1,.13,"Pewter",False)


def cassone(f,w,d,h,style,seed):
    for u in (-w/2+.1,w/2-.1):
        for v in (-d/2+.08,d/2-.08):f.box(u,v,.04,.14,.1,.08,"Walnut")
    f.box(0,0,.08+(h-.16)/2,w*.94,d*.9,h-.16,"Walnut")
    f.box(0,0,h-.05,w,d,.1,"Walnut")
    for u in (-w*.23,w*.23):
        f.box(u,d*.455,h*.47,w*.36,.012,h*.46,"Gold",False)
        f.box(u,d*.462,h*.47,w*.31,.012,h*.36,style["accent"],False)
    f.box(0,d*.47,h*.66,.07,.02,.09,"Brass",False)
    if chance(seed)%3==0:f.box(w*.22,0,h+.04,.3,d*.6,.08,pick(BOOKS,seed))


def chest(f,w,d,h,style,seed):
    f.box(0,0,h*.34,w,d,h*.68,"Oak")
    f.canvas.add("Cylinder",f.at(0,0,h*.68),(d*.98,d*.98,w*.98),"Oak",(0,f.yaw,90),True,f.feature)
    for u in (-w*.34,0,w*.34):
        f.box(u,0,h*.34,.05,d+.02,h*.69,"Iron",False)
        f.canvas.add("Cylinder",f.at(u,0,h*.68),(d,d,.05),"Iron",(0,f.yaw,90),False,f.feature)
    f.box(0,d/2+.012,h*.6,.09,.02,.11,"Brass",False)


def safe(f,w,d,h,style,seed):
    # A strongbox: iron all over, strapped, with its great lock on the front.
    for u in (-w/2+.09,w/2-.09):
        for v in (-d/2+.08,d/2-.08):f.box(u,v,.04,.12,.1,.08,"Iron")
    f.box(0,0,.08+(h-.14)/2,w*.96,d*.94,h-.14,"Iron")
    f.box(0,0,h-.03,w,d,.06,"Iron")
    for u in (-w*.3,0,w*.3):f.box(u,0,h*.5,.05,d*.97,h-.1,"Pewter",False)
    f.box(0,d/2-.012,h*.55,.2,.02,.22,"Brass",False)
    f.box(0,d/2,h*.55,.04,.012,.08,"Soot",False)


def planter(f,w,d,h,style,seed):
    f.box(0,0,h*.36,w*.86,d*.86,h*.72,"Terracotta")
    f.box(0,0,h*.74,w*.96,d*.96,h*.12,"Terracotta")
    f.box(0,0,h*.81,w*.8,d*.8,.02,"Soot",False)
    for i in range(5):
        u=((i%3)-1)*w*.22;v=((i*2)%3-1)*d*.2
        f.ball(u,v,h+.14+(chance(seed,i)%3)*.06,w*.38,d*.38,.34,"Leaf" if i%2 else "Moss")
    for i in range(7):
        f.ball(((chance(seed,i,"u")%9)-4)*w*.08,((chance(seed,i,"v")%9)-4)*d*.08,h+.32+(chance(seed,i)%4)*.04,
               .08,.08,.08,pick(("Blossom","Saffron","Linen","Crimson"),seed),False)


def candelabrum(f,w,d,h,style,seed):
    f.cyl(0,0,.03,.34,.06,"Brass")
    f.cyl(0,0,h*.42,.05,h*.8,"Brass")
    f.ball(0,0,h*.5,.11,.11,.09,"Brass")
    f.box(0,0,h*.8,.36,.035,.035,"Brass")
    for u,rise in ((-.16,0),(0,.09),(.16,0)):
        f.cyl(u,0,h*.8+rise/2+.02,.07,.02+rise,"Brass",False)
        candle(f,u,0,h*.8+rise+.03)


def sacks(f,w,d,h,style,seed):
    for i,(u,v,lift,size) in enumerate(((-.24,-.1,0,1.),(.23,.08,0,.9),(0,.02,.42,.75))):
        tall,base=h*.62*size,lift*h
        wide,deep=w*.46*size,d*.56*size
        f.cyl(u*w,v*d,base+tall*.36,min(wide,deep),tall*.72,"Sack")
        f.ball(u*w,v*d,base+tall*.14,wide,deep,tall*.28,"Sack")
        f.ball(u*w,v*d,base+tall*.68,wide*.94,deep*.94,tall*.34,"Sack")
        f.cyl(u*w,v*d,base+tall*.89,.07,tall*.12,"Sack")
        f.cyl(u*w,v*d,base+tall*.9,.09,.025,"Leather",False)
        f.ball(u*w,v*d,base+tall*.98,.13,.11,.06,"Sack")
    f.ball(w*.3,d*.28,.04,.22,.18,.06,"Straw",False)


def table_top(f,w,d,h,tone,leg="Walnut"):
    f.box(0,0,h-.035,w,d,.07,tone)
    legs(f,w,d,h-.07,.09,leg,.1)
    f.box(0,0,h-.13,w-.26,d-.26,.07,leg,False)


def table(f,w,d,h,style,seed):
    table_top(f,w,d,h,"Walnut")
    if style["noble"]:f.box(0,0,h+.006,w*.8,.3,.012,style["accent"],False)
    food(f,w,d,h+.012,seed,max(2,int(w/.55)))
    candle(f,0,d*.25,h)


def kitchen_table(f,w,d,h,style,seed):
    table_top(f,w,d,h,"PaleWood","Oak")
    food(f,w,d,h,seed,max(3,int(w/.45)))
    f.ball(w*.3,-d*.22,h+.11,.26,.22,.22,"Ham")
    for i in range(3):f.ball(-w*.3+i*.16,d*.27,h+.08,.17,.17,.15,"Leaf")


def preparation_table(f,w,d,h,style,seed):
    f.box(0,0,h-.05,w,d,.1,"PaleWood")
    legs(f,w,d,h-.1,.11,"Oak",.09)
    f.box(0,0,.28,w-.14,d-.14,.05,"Oak")
    for i in range(3):f.ball(-w*.3+i*w*.3,0,.4,.3,.3,.2,"Sack")
    f.box(-w*.2,d*.08,h+.018,.46,.3,.036,"Oak",False)
    f.box(-w*.2,d*.08,h+.046,.24,.04,.012,"Pewter",False)
    f.box(-w*.2-.17,d*.08,h+.046,.1,.035,.025,"Walnut",False)
    for i in range(5):f.ball(w*.12+(i%3)*.11,-d*.12+(i//3)*.14,h+.06,.11,.11,.1,pick(PRODUCE,seed,i))
    f.cyl(w*.34,d*.1,h+.11,.28,.2,"Iron")


def banquet_table(f,w,d,h,style,seed):
    f.box(0,0,h-.035,w,d,.07,"Walnut")
    f.box(0,0,h+.006,w+.02,d*.92,.012,"Linen",False)
    for u in (-w/2+.02,w/2-.02):f.box(u,0,h-.2,.015,d*.92,.42,"Linen")
    f.box(0,0,h+.016,w*.96,d*.22,.008,style["accent"],False)
    legs(f,w,d,h-.07,.14,"Walnut",.22)
    for i in range(int(w/.62)):
        u=-w/2+.4+i*.62
        for v in (-d*.3,d*.3):
            plate(f,u,v,h+.012);f.cyl(u+.17,v,h+.075,.06,.12,"Gold",False)
    for u in (-w*.3,w*.3):
        f.cyl(u,0,h+.16,.05,.3,"Gold");candle(f,u,0,h+.3)
    for i in range(9):
        f.ball(-.3+i*.07,((i%3)-1)*.08,h+.1+(i%2)*.06,.13,.13,.12,pick(("Apple","Saffron","Crimson","Moss"),i))
    f.cyl(0,0,h+.03,.44,.04,"Gold",False)


def table_long(f,w,d,h,style,seed):
    table_top(f,w,d,h,"Oak")
    food(f,w,d,h,seed,max(4,int(w/.5)))


def communal_table(f,w,d,h,style,seed):
    table_top(f,w,d,h,"Oak")
    food(f,w,d,h,seed,5)
    candle(f,0,0,h)


def statue(f,w,d,h,style,seed):
    f.box(0,0,.06,w*.92,d*.92,.12,"PietraSerena")
    f.box(0,0,.4,w*.66,d*.66,.56,"Travertine")
    f.box(0,0,.71,w*.8,d*.8,.08,"PietraSerena")
    if chance(seed)%3==0:
        f.cyl(0,0,.98,w*.34,.46,"Marble")
        f.box(0,0,1.25,w*.5,d*.5,.08,"Marble")
        f.ball(0,0,1.42,.46,.3,.3,"Marble")
        f.ball(0,0,1.68,.27,.29,.33,"Marble")
    else:
        f.cone(0,0,1.18,w*.66,.9,"Marble")
        f.cyl(0,0,1.28,.3,.5,"Marble")
        f.ball(0,0,1.5,.5,.3,.3,"Marble")
        f.ball(0,.01,1.74,.23,.25,.28,"Marble")
        side=1 if chance(seed,"arm")%2 else -1
        f.rod((side*.22,0,1.5),(side*.33,.14,1.14),.09,"Marble")
        f.rod((-side*.22,0,1.5),(-side*.3,.1,1.78),.09,"Marble")


def wardrobe(f,w,d,h,style,seed):
    for u in (-w/2+.09,w/2-.09):f.box(u,0,.06,.12,d*.9,.12,"Walnut")
    f.box(0,0,.12+(h-.22)/2,w*.96,d*.94,h-.22,"Walnut")
    for u in (-w*.235,w*.235):
        f.box(u,d*.475,h*.53,w*.4,.015,h*.68,"Oak",False)
        f.box(u,d*.485,h*.53,w*.27,.012,h*.5,"Walnut",False)
    for u in (-.06,.06):f.ball(u,d*.5,h*.52,.05,.05,.05,"Brass",False)
    f.box(0,0,h-.05,w,d,.1,"Walnut")
    f.box(0,0,h+.005,w*.92,d*.9,.03,"Oak",False)


def chair(f,w,d,h,style,seed):
    seat=.46
    f.box(0,.02,seat,.48,.46,.06,"Walnut")
    f.box(0,.03,seat+.05,.42,.38,.05,style["accent"])
    for u in (-.2,.2):
        f.box(u,.2,seat/2,.06,.06,seat,"Walnut")
        f.box(u,-.19,h*.47,.06,.06,h*.94,"Walnut")
        f.ball(u,-.19,h*.96,.08,.08,.09,"Gold" if style["noble"] else "Oak",False)
    f.box(0,-.19,h*.74,.38,.04,.28,"Leather" if not style["noble"] else style["accent"])


def bookcase(f,w,d,h,style,seed):
    f.box(0,-d/2+.02,h/2,w,.04,h,"Walnut")
    for u in (-w/2+.03,w/2-.03):f.box(u,0,h/2,.06,d,h,"Walnut")
    for tier in range(5):
        level=.1+tier*(h-.18)/5
        f.box(0,0,level,w-.08,d,.04,"Walnut")
        u=-w/2+.08;i=0
        while u<w/2-.1:
            thick=.04+(chance(seed,tier,i)%4)*.015;tall=.22+(chance(seed,i,tier)%5)*.02
            if chance(seed,tier,i,"gap")%9==0:u+=.1
            else:
                f.box(u+thick/2,.01,level+.02+tall/2,thick,d*.72,tall,pick(BOOKS,seed,tier,i),False);u+=thick+.006
            i+=1
    f.box(0,.01,h-.03,w,d,.06,"Walnut")


def washstand(f,w,d,h,style,seed):
    f.box(0,0,h*.42,w*.94,d*.9,h*.84,"Walnut")
    f.box(0,d*.455,h*.42,w*.7,.012,h*.5,"Oak",False)
    f.box(0,0,h*.87,w,d,.05,"Marble")
    f.cyl(-w*.14,0,h+.01,min(.38,w*.5),.09,"Pewter")
    f.cyl(-w*.14,0,h+.057,min(.32,w*.42),.008,"Water",False)
    jug(f,w*.28,-d*.1,h*.9,"Glaze",1.2)
    f.box(w*.3,d*.46,h*.66,.18,.02,.36,"Linen",False)


def writing(f,u,v,w):
    f.box(u,v,w+.008,.28,.2,.012,"Parchment",False)
    f.cyl(u+.2,v,w+.04,.07,.08,"Iron",False)
    f.rod((u+.2,v,w+.07),(u+.28,v-.06,w+.28),.018,"Linen",False)


def desk(f,w,d,h,style,seed):
    f.box(0,0,h-.035,w,d,.07,"Walnut")
    f.box(0,.0,h+.004,w*.7,d*.62,.008,"Leather",False)
    for u in (-w/2+.18,w/2-.18):
        f.box(u,0,(h-.07)/2,.3,d*.86,h-.07,"Walnut")
        for k in range(3):f.box(u,d*.435,.16+k*.19,.22,.012,.13,"Oak",False)
    writing(f,0,d*.08,h+.008)
    for i in range(3):f.box(-w*.33+i*.015,-d*.2,h+.03+i*.05,.24,.17,.045,pick(BOOKS,seed,i))
    candle(f,w*.33,-d*.22,h+.01,.2)


def bed(f,w,d,h,style,seed):
    # The head is always at the piece's right hand (+u): that is where the server lays heads.
    # The mattress is as high as the 3D model's and the cot's, so one lying pose rests on all.
    legs(f,w,d,.18,.12,"Walnut",.07)
    f.box(0,0,.24,w,d,.16,"Walnut")
    f.box(0,0,.365,w-.1,d-.1,.13,"Linen")
    f.box(-w*.14,0,.435,w*.6,d-.06,.03,style["accent"])
    f.box(w*.2,0,.445,.14,d-.06,.02,"Linen",False)
    for v in (-d*.22,d*.22):f.ball(w/2-.3,v,.49,.36,d*.34,.14,"Linen")
    f.box(w/2-.04,0,h*.6,.08,d,h*1.2 if style["noble"] else h*.9,"Walnut")
    f.box(-(w/2-.04),0,h*.35,.08,d,h*.7,"Walnut")
    if style["noble"]:
        for v in (-d/2+.06,d/2-.06):f.ball(w/2-.04,v,h*1.23,.13,.13,.15,"Gold",False)
    f.box(-(w/2+.001),0,.4,.02,d*.5,.26,style["accent"],False)


def cot(f,w,d,h,style,seed):
    legs(f,w,d,.24,.09,"Oak",.06)
    f.box(0,0,.28,w,d,.09,"Oak")
    f.box(0,0,.33,w-.08,d-.08,.16,"Straw")
    f.box(-w*.14,0,.43,w*.64,d-.04,.05,pick(("Wool","Sack","Indigo","Moss"),seed))
    f.ball(w/2-.24,0,.47,.34,d*.66,.14,"Linen")
    for u in (-w/2+.03,w/2-.03):f.box(u,0,h*.62,.06,d,h*.5,"Oak")


def drying_rack(f,w,d,h,style,seed):
    for u in (-w/2+.05,w/2-.05):
        f.box(u,0,h/2,.07,.07,h,"Oak");f.box(u,0,.035,.1,d*.9,.07,"Oak")
    for v,level in ((0,h-.03),(-d*.26,h*.72),(d*.26,h*.72)):
        f.box(0,v,level,w-.06,.045,.045,"PaleWood")
    cloths=style["cloth"]
    u=-w/2+.2;i=0
    while u<w/2-.3:
        wide=.3+(chance(seed,i)%3)*.08;drop=h*.45+(chance(seed,i,"d")%4)*.1
        f.box(u+wide/2,0,h-.05-drop/2,wide,.025,drop,pick(cloths,seed,i))
        u+=wide+.06;i+=1


def cloth_rack(f,w,d,h,style,seed):
    for u in (-w/2+.04,w/2-.04):f.box(u,0,h/2,.08,d*.8,h,"Walnut")
    for tier,level in enumerate((.25,.7,1.15,h-.1)):
        f.box(0,0,level,w-.08,d*.8,.04,"Oak")
        if level>=h-.2:continue
        for i,v in enumerate((-d*.18,d*.18)):
            f.canvas.add("Cylinder",f.at(0,v,level+.14),(.22,.22,w-.2),pick(style["cloth"]+("Linen",),seed,tier,i),
                         (90,f.yaw+90,0),True,f.feature)
    f.box(w*.18,d*.42,h*.55,.34,.02,.75,pick(style["cloth"],seed,"drape"),False)


def chimney(f,w,d,h,style,seed):
    f.box(0,0,h*.4,w*.82,d*.82,h*.8,"Brick")
    f.box(0,0,h*.83,w,d,h*.09,"Travertine")
    for u in (-w*.18,w*.18):
        f.cyl(u,0,h*.94,.22,h*.14,"Terracotta")
        f.cyl(u,0,h+.015,.16,.03,"Soot",False)


def dormer(f,w,d,h,style,seed):
    f.box(0,0,h*.34,w*.9,d*.9,h*.68,"WallTrim")
    f.box(0,d*.455,h*.36,w*.42,.015,h*.42,"Glass",False)
    for u in (-w*.23,0,w*.23):f.box(u,d*.47,h*.36,.05,.03,h*.46,"Walnut",False)
    pitch=math.degrees(math.atan2(h*.3,w*.5))
    run=math.hypot(w*.55,h*.32)
    for side in (-1,1):
        f.canvas.box(f.at(side*w*.25,0,h*.82),(d,run,.08),"RoofTrim",
                     rotation=(0,f.yaw,side*pitch),feature=f.feature)
    f.box(0,0,h*.99,.14,d,.08,"RoofTrim")


def washtub(f,w,d,h,style,seed):
    g=min(w,d)
    f.cyl(0,0,h*.36,g*.98,h*.72,"Oak")
    for level in (.14,.6):f.cyl(0,0,h*level,g,.04,"Iron",False)
    f.cyl(0,0,h*.725,g*.86,.012,"Water",False)
    f.ball(g*.12,0,h*.75,.34,.24,.1,"Linen")
    f.box(-g*.34,0,h*.86,.06,.34,.3,"PaleWood")


def hay(f,w,d,h,style,seed):
    f.box(0,0,h*.24,w*.96,d*.96,h*.48,"Straw")
    f.box(w*.08,-d*.05,h*.62,w*.66,d*.7,h*.3,"Straw")
    f.ball(-w*.05,0,h*.82,w*.6,d*.6,h*.36,"Straw")
    for u in (-w*.2,w*.2):f.box(u,0,h*.25,.04,d*.98,h*.49,"Leather",False)


def mirror(f,w,d,h,style,seed):
    f.box(0,0,.04,w*.8,max(d,.2),.08,"Walnut")
    f.box(0,0,h*.55,w*.78,.06,h*.84,"Gold")
    f.box(0,.035,h*.55,w*.62,.012,h*.72,"Mirror",False)
    f.ball(0,0,h*.99,.16,.07,.14,"Gold",False)


def lectern(f,w,d,h,style,seed):
    f.box(0,0,.04,w*.8,d*.8,.08,"Walnut")
    f.cyl(0,0,h*.45,.1,h*.82,"Walnut")
    f.tilted(0,0,h*.93,w*.9,d*.75,.05,-24,"Walnut")
    f.tilted(0,.01,h*.96,w*.68,d*.52,.035,-24,"Parchment")


def prie_dieu(f,w,d,h,style,seed):
    f.box(0,d*.24,.09,w*.9,d*.45,.18,"Walnut")
    f.box(0,d*.24,.2,w*.76,d*.36,.05,style["accent"])
    f.box(0,-d*.24,h*.45,w*.86,d*.22,h*.9,"Walnut")
    f.tilted(0,-d*.18,h*.93,w,d*.46,.05,-18,"Walnut")
    f.box(0,-d*.36,h+.22,.05,.03,.42,"Gold",False)
    f.box(0,-d*.36,h+.3,.22,.03,.05,"Gold",False)


def hearth(f,w,d,h,style,seed):
    f.box(0,-d/2+.05,h/2,w,.1,h,"Brick")
    f.box(0,-d/2+.11,.6,w*.68,.03,1.2,"Soot",False)
    f.box(0,0,.05,w,d,.1,"PietraSerena")
    for u in (-w*.43,w*.43):
        f.box(u,0,.66,w*.14,d*.92,1.22,"PietraSerena")
        f.box(u,.02,1.22,w*.17,d*.98,.1,"Travertine")
    f.box(0,0,1.34,w,d,.14,"Travertine")
    f.box(0,-d*.08,1.62,w*.82,d*.8,.42,"Plaster")
    f.box(0,-d*.16,(h+1.83)/2,w*.56,d*.64,h-1.83,"Plaster")
    for i,u in enumerate((-.22,.02,.2)):
        f.canvas.add("Cylinder",f.at(u*w,0,.17+.03*(i%2)),(.13,.13,w*.34),"Walnut",(90,f.yaw+90+i*18-18,0),True,f.feature)
    for i,(u,tall) in enumerate(((-.16,.34),(-.05,.56),(.06,.42),(.16,.28))):
        f.cone(u*w,0,.2+tall/2,.2,tall,"Flame",False)
    f.rod((0,0,1.27),(0,0,.92),.025,"Iron")
    f.ball(0,0,.76,.42,.42,.34,"Iron")
    for i in range(3):f.cyl(-w*.3+i*w*.3,d*.1,1.53,.17,.22,pick(("Pewter","Glaze","Terracotta"),seed,i))
    front=f.at(0,d*.5+.35,.9)
    f.canvas.light(front,(255,132,48),650,650,"hearth")


def weapon_rack(f,w,d,h,style,seed):
    for u in (-w/2+.05,w/2-.05):f.box(u,-d*.2,h*.45,.09,d*.5,h*.9,"Walnut")
    for level in (.35,h*.72):f.box(0,-d*.2,level,w,.07,.09,"Walnut")
    u=-w/2+.22;i=0
    while u<w/2-.16:
        f.rod((u,-d*.05,.06),(u,-d*.15,h-.02),.04,"Oak")
        f.cone(u,-d*.155,h+.11,.1,.24,"Pewter")
        u+=.26;i+=1
    for u in (-w*.24,w*.24):
        f.canvas.add("Cylinder",f.at(u,d*.28,.45),(.6,.6,.07),style["accent"],(90,f.yaw,0),True,f.feature)
        f.ball(u,d*.34,.45,.16,.1,.16,"Brass",False)


def loom(f,w,d,h,style,seed):
    for u in (-w/2+.05,w/2-.05):
        for v in (-d/2+.05,d/2-.05):f.box(u,v,(h if v<0 else h*.55)/2,.09,.09,h if v<0 else h*.55,"Oak")
        f.box(u,0,h*.5,.06,d-.1,.07,"Oak")
    f.box(0,-d/2+.05,h-.05,w,.11,.11,"Walnut")
    f.box(0,d/2-.05,h*.52,w,.11,.11,"Walnut")
    for i in range(int((w-.3)/.07)):
        u=-w/2+.18+i*.07
        f.rod((u,-d/2+.08,h-.08),(u,d*.1,h*.54),.008,"Linen",False)
    f.tilted(0,d*.28,h*.535,w-.3,d*.42,.02,3,pick(style["cloth"],seed))
    f.box(0,d*.1,h*.62,w-.2,.06,.07,"PaleWood")
    f.box(0,d/2-.02,.26,w*.6,.2,.06,"Oak")


def cutting_table(f,w,d,h,style,seed):
    table_top(f,w,d,h,"PaleWood","Oak")
    f.box(-w*.1,0,h+.012,w*.55,d*.8,.024,pick(style["cloth"],seed),False)
    f.box(w*.28,-d*.1,h+.03,.3,.035,.012,"Iron",False)
    f.box(w*.3,-d*.04,h+.03,.26,.035,.012,"Iron",False)
    f.canvas.add("Cylinder",f.at(w*.34,d*.18,h+.1),(.18,.18,d*.45),pick(style["cloth"],seed,1),(90,f.yaw,0),True,f.feature)


def counter(f,w,d,h,style,seed):
    f.box(0,0,(h-.08)/2,w*.96,d*.86,h-.08,"Walnut")
    for k in range(max(2,int(w/.7))):
        count=max(2,int(w/.7))
        f.box(-w/2+(k+.5)*w/count,d*.435,(h-.08)*.5,w/count-.14,.015,h*.62,"Oak",False)
    f.box(0,0,h-.04,w,d,.08,"PaleWood")
    # Scales and coin stacks: the counter of a shop that takes money.
    f.cyl(w*.22,0,h+.17,.03,.34,"Brass")
    f.box(w*.22,0,h+.33,.42,.02,.02,"Brass",False)
    for u in (w*.22-.2,w*.22+.2):
        f.rod((u,0,h+.33),(u,0,h+.14),.006,"Brass",False);f.cyl(u,0,h+.13,.15,.014,"Brass",False)
    for i in range(6):
        tall=.03+(chance(seed,i)%4)*.02
        f.cyl(-w*.3+(i%3)*.11,(i//3)*.11-.05,h+tall/2,.075,tall,"Gold",False)
    f.box(-w*.05,0,h+.03,.3,d*.5,.06,pick(BOOKS,seed))


def apothecary_cabinet(f,w,d,h,style,seed):
    f.box(0,-d*.04,.6,w,d*.9,1.2,"Walnut")
    columns=max(3,int(w/.24))
    for c in range(columns):
        for r in range(5):
            u=-w/2+(c+.5)*w/columns;level=.16+r*.215
            f.box(u,d*.415,level,w/columns-.035,.015,.17,"Oak",False)
            f.ball(u,d*.445,level,.035,.035,.035,"Brass",False)
    f.box(0,0,1.23,w,d,.06,"PaleWood")
    f.box(0,-d/2+.02,(h+1.26)/2,w,.04,h-1.26,"Walnut")
    f.box(0,-d*.15,1.64,w,d*.66,.035,"Oak")
    for tier,level in enumerate((1.26,1.66)):
        for i in range(int((w-.2)/.21)):
            u=-w/2+.2+i*.21
            tone=pick(("Glaze","Linen","Glass","Terracotta"),seed,tier,i)
            f.cyl(u,-d*.12,level+.13,.15,.24,tone);f.cyl(u,-d*.12,level+.265,.09,.04,"PaleWood",False)


def stall_goods(f,w,d,top,kind,style):
    count=int(w/.62)
    for i in range(count):
        u=-w/2+.34+i*(w-.68)/max(1,count-1)
        f.box(u,0,top+.02,.5,d*.82,.04,"Oak",False)
        if kind==0:
            tone=pick(("Apple","Saffron","Moss","Crimson"),kind,i)
            for k in range(8):f.ball(u-.14+.14*(k%3),-.12+.12*(k//3),top+.09+(k%2)*.03,.13,.13,.12,tone)
        elif kind==1:
            for k in range(4):f.ball(u-.1+.2*(k%2),-.1+.2*(k//2),top+.1,.2,.17,.12,"Bread")
        elif kind==2:
            for k in range(3):
                f.canvas.add("Cylinder",f.at(u,-.16+.16*k,top+.11+(k%2)*.05),(.14,.14,.46),
                             pick(("Crimson","Indigo","Saffron","Verdigris","Velvet"),i,k),(90,f.yaw+90,0),True,f.feature)
        elif kind==3:
            for k in range(3):jug(f,u-.15+.15*k,((k%2)-.5)*.18,top+.04,pick(("Terracotta","Glaze"),i,k),1.)
        elif kind==4:
            for k in range(3):f.cyl(u,0,top+.08+k*.09,.36-k*.04,.08,"Cheese")
        else:
            for k in range(4):
                f.cone(u-.1+.2*(k%2),-.1+.2*(k//2),top+.14,.18,.2,pick(("Saffron","Crimson","Moss","Leather"),i,k))


def stall(f,w,d,h,style,seed):
    f.box(0,0,(h-.07)/2,w-.1,d*.5,h-.07,"Oak")
    f.box(0,0,h-.035,w,d,.07,"PaleWood")
    cloth=pick(("Crimson","Indigo","Verdigris","Saffron"),seed)
    strips=int(w/.55)
    for k in range(strips):
        f.box(-w/2+(k+.5)*w/strips,d*.5+.012,h*.6-(k%2)*.03,w/strips-.02,.02,h*.66,cloth if k%2==0 else "Linen",False)
    stall_goods(f,w,d,h,seed%6,style)


def manger(f,w,d,h,style,seed):
    for u in (-w/2+.08,w/2-.08):f.box(u,0,h*.3,.1,d*.9,h*.6,"Oak")
    f.box(0,0,h*.52,w,d*.66,.08,"Oak")
    for v in (-d*.36,d*.36):f.box(0,v,h*.74,w,.06,h*.4,"Oak")
    f.box(0,0,h*.72,w-.14,d*.6,h*.3,"Straw")
    for i in range(int(w/.22)):f.ball(-w/2+.16+i*.22,0,h*.9,.26,d*.5,.16,"Straw")


def herb_rack(f,w,d,h,style,seed):
    for u in (-w/2+.04,w/2-.04):f.box(u,0,h/2,.07,.07,h,"Oak")
    for level in (h-.04,h*.62):
        f.box(0,0,level,w,.05,.05,"PaleWood")
        for i in range(int((w-.2)/.18)):
            u=-w/2+.16+i*.18
            f.rod((u,0,level-.03),(u,0,level-.14),.008,"Straw",False)
            f.cone(u,0,level-.32,.15,.36,pick(("Moss","Leaf","Straw","Blossom"),seed,i,level),False)
    f.box(0,0,.18,w*.8,d,.36,"Oak")


def wheel(f,u,v,w,radius,turn):
    f.canvas.add("Cylinder",f.at(u,v,w),(radius*2,radius*2,.09),"Walnut",turn,True,f.feature)
    f.canvas.add("Cylinder",f.at(u,v,w),(radius*.35,radius*.35,.16),"Iron",turn,False,f.feature)


def cart(f,w,d,h,style,seed):
    f.box(-w*.06,0,h*.55,w*.8,d*.82,.09,"Oak")
    for v in (-d*.41,d*.41):f.box(-w*.06,v,h*.74,w*.8,.06,h*.3,"PaleWood")
    f.box(-w*.45,0,h*.74,.06,d*.82,h*.3,"PaleWood")
    for v in (-d*.47,d*.47):
        wheel(f,-w*.12,v,h*.4,h*.4,(90,f.yaw,0))
    for v in (-d*.26,d*.26):f.rod((w*.3,v,h*.55),(w*.5,v,.12),.07,"Walnut")
    for i,(u,v) in enumerate(((-.3,-.18),(-.1,.16),(.12,-.1))):
        if (seed+i)%2:f.ball(u*w,v*d,h*.82,.44,.4,.42,"Sack")
        else:
            f.cyl(u*w,v*d,h*.85,.34,.5,"Oak");f.cyl(u*w,v*d,h*.85,.36,.04,"Iron",False)


def lute_stand(f,w,d,h,style,seed):
    for u in (-w*.3,w*.3):f.rod((u,-.08,0),(0,0,h*.55),.035,"Walnut")
    f.rod((0,.2,0),(0,0,h*.55),.035,"Walnut")
    f.ball(0,.06,h*.55,.34,.18,.42,"PaleWood")
    f.ball(0,.14,h*.56,.09,.03,.09,"Soot",False)
    f.rod((0,.05,h*.7),(0,.0,h*1.02),.06,"Walnut")
    f.box(0,.0,h*1.04,.1,.05,.13,"Walnut")


def dye_vat(f,w,d,h,style,seed):
    g=min(w,d)
    f.cyl(0,0,h*.4,g*.98,h*.8,"Oak")
    for level in (.12,.42,.72):f.cyl(0,0,h*level,g,.05,"Iron",False)
    f.cyl(0,0,h*.81,g*.86,.02,pick(("DyeIndigo","DyeCrimson","DyeSaffron"),seed),False)
    f.rod((-g*.25,0,h*.7),(g*.35,g*.2,h*1.5),.06,"PaleWood")
    f.ball(g*.05,-g*.1,h*.83,.4,.26,.12,pick(style["cloth"],seed))


def well(f,w,d,h,style,seed):
    g=min(w,d)
    f.cyl(0,0,h*.42,g*.94,h*.84,"Travertine")
    f.cyl(0,0,h*.89,g,h*.12,"PietraSerena")
    f.cyl(0,0,h*.955,g*.7,.012,"Soot",False)
    for u in (-g*.42,g*.42):f.box(u,0,h+.65,.11,.11,1.3,"Walnut")
    f.box(0,0,h+1.28,g*.96,.1,.1,"Walnut")
    for side in (-1,1):
        f.canvas.box(f.at(0,side*g*.23,h+1.52),(.56,g*1.05,.05),"RoofTrim",
                     rotation=(0,f.yaw,-side*32),feature=f.feature)
    f.canvas.add("Cylinder",f.at(0,0,h+1.14),(.2,.2,.14),"Iron",(0,f.yaw,90),True,f.feature)
    f.rod((0,0,h+1.1),(0,0,h+.42),.022,"Straw")
    f.cyl(0,0,h+.3,.3,.3,"Oak")


def carriage(f,w,d,h,style,seed):
    body=style["accent"]
    f.box(0,0,h*.52,w*.66,d*.84,h*.5,body)
    f.box(0,0,h*.8,w*.72,d*.92,h*.08,"Walnut")
    f.ball(0,0,h*.83,w*.68,d*.88,h*.3,body)
    for v in (-d*.425,d*.425):
        for u in (-w*.16,w*.16):f.box(u,v,h*.62,w*.17,.02,h*.2,"Glass",False)
        f.box(0,v,h*.42,.34,.02,.34,"Gold",False)
    for u,radius in ((-w*.33,h*.27),(w*.34,h*.22)):
        for v in (-d*.47,d*.47):wheel(f,u,v,radius,radius,(90,f.yaw,0))
    f.box(0,0,h*.24,w*.8,d*.2,.08,"Walnut")
    f.box(w*.41,0,h*.58,w*.12,d*.6,.1,"Leather")
    f.rod((w*.42,0,h*.24),(w*.5,0,.5),.08,"Walnut")


def tree(f,w,d,h,style,seed):
    f.box(0,0,.08,w,d,.16,"Travertine")
    f.box(0,0,.17,w*.8,d*.8,.02,"Soot",False)
    if seed%2:
        f.cyl(0,0,.6,.18,.9,"Walnut")
        for k,(wide,level) in enumerate(((1.2,1.55),(1.05,2.2),(.85,2.85),(.6,3.45),(.32,3.95))):
            f.ball(0,0,level,wide,wide,1.05,"Leaf" if k%2 else "Moss")
    else:
        f.cyl(0,0,1.15,.24,2.0,"Walnut")
        for k in range(9):
            f.ball(((k%3)-1)*.55,(((k*2)%3)-1)*.55,2.5+(chance(seed,k)%4)*.2,1.1,1.1,.9,"Olive" if k%2 else "Leaf")
        for k in range(10):
            f.ball(((chance(seed,k)%9)-4)*.2,((chance(k,seed)%9)-4)*.2,2.3+(k%4)*.25,.13,.13,.13,"Saffron",False)


def stack(f,w,d,h,style,seed):
    g=min(w,d)/3.
    for row in range(3):
        for k in range(3-row):
            f.canvas.add("Cylinder",f.at((k-(2-row)/2.)*g,0,g*.5+row*g*.86),(g*.98,g*.98,min(w,d)*.94),
                         "Oak" if (k+row)%2 else "Walnut",(90,f.yaw,0),True,f.feature)


def kiln(f,w,d,h,style,seed):
    f.box(0,0,h*.14,w,d,h*.28,"Brick")
    f.cyl(0,0,h*.46,min(w,d)*.96,h*.38,"Brick")
    f.ball(0,0,h*.66,min(w,d)*.96,min(w,d)*.96,h*.46,"Brick")
    f.cyl(0,0,h*.93,.26,h*.16,"Terracotta")
    f.box(0,d*.47,h*.42,.42,.08,.46,"Soot",False)
    for u in (-.1,.02,.12):f.cone(u,d*.5,h*.3+.1,.1,.2,"Flame",False)


def harpsichord(f,w,d,h,style,seed):
    legs(f,w,d,h*.66,.08,"Walnut",.1)
    f.box(0,0,h*.76,w,d*.88,h*.2,"Walnut")
    f.box(0,0,h*.875,w*.96,d*.82,.03,style["accent"],False)
    f.box(0,d*.47,h*.72,w*.62,d*.12,.04,"Linen")
    for k in range(int(w*.6/.06)):
        f.box(-w*.29+k*.06,d*.45,h*.745,.025,d*.07,.015,"Soot",False)
    f.tilted(0,-d*.2,h*1.14,w*.94,d*.5,.03,32,"Walnut")
    f.box(w*.2,d*.1,h*.92,.3,.2,.01,"Parchment",False)


def shrine(f,w,d,h,style,seed):
    f.box(0,0,.1,w,d,.2,"PietraSerena")
    f.box(0,0,h*.34,w*.7,d*.7,h*.6,"Travertine")
    f.box(0,0,h*.65,w,d*.96,.12,"PietraSerena")
    f.box(0,-d*.15,h*.83,w*.92,d*.5,h*.34,"Travertine")
    f.box(0,d*.11,h*.82,w*.62,.02,h*.27,"Indigo",False)
    f.canvas.add("Cylinder",f.at(0,d*.14,h*.88),(.34,.34,.012),"Gold",(90,f.yaw,0),False,f.feature)
    f.ball(0,d*.17,h*.87,.15,.05,.18,"Linen",False)
    f.cone(0,d*.17,h*.77,.3,.34,"Crimson",False)
    for side in (-1,1):
        f.canvas.box(f.at(side*w*.26,-d*.05,h*1.04),(d*.72,w*.66,.07),"RoofTrim",
                     rotation=(0,f.yaw,side*28),feature=f.feature)
    for u in (-w*.24,w*.24):candle(f,u,d*.28,h*.65+.06,.18)
    f.canvas.light(f.at(0,d*.5+.3,h*.78),(255,160,70),420,500,"shrine")


def throne(f,w,d,h,style,seed):
    f.box(0,0,.1,w,d,.2,"Walnut")
    # The cushion is as high as the settle's, so the same seated pose rests on it.
    f.box(0,0,.32,w*.66,d*.8,.24,"Walnut")
    f.box(0,.02,.465,w*.56,d*.66,.06,style["accent"])
    for u in (-w*.34,w*.34):
        f.box(u,0,.52,.13,d*.82,.4,"Walnut");f.ball(u,d*.38,.79,.15,.15,.13,"Gold")
    f.box(0,-d*.22,h*.62,w*.7,.12,h*.76,"Walnut")
    f.box(0,-d*.14,h*.64,w*.48,.02,h*.56,style["accent"],False)
    for u in (-w*.34,0,w*.34):f.cone(u,-d*.22,h*1.06,.14,.22,"Gold")


def dovecote(f,w,d,h,style,seed):
    f.box(0,0,h*.2,.14,.14,h*.4,"Walnut")
    f.box(0,0,h*.62,w*.9,d*.9,h*.45,"PaleWood")
    for u in (-w*.22,w*.22):f.box(u,d*.455,h*.62,.16,.015,.18,"Soot",False)
    f.cone(0,0,h*.99,max(w,d)*1.15,h*.32,"RoofTrim")


# The things of the tenement homes (#335). They draw what a trade needs in very little room.


def disc(f,u,v,w,diameter,thick,tone,shadow=True):
    """A round face standing upright, looking out of the front."""
    f.canvas.add("Cylinder",f.at(u,v,w),(diameter,diameter,thick),tone,(90,f.yaw,0),shadow,f.feature)


def coil_ring(f,u,v,w,diameter,tone="Sack"):
    """Turns of rope hung flat against the front of a piece."""
    for k in range(3):
        r=diameter/2-k*.024
        points=[(u+math.cos(math.pi*i/6)*r,v+k*.014,w+math.sin(math.pi*i/6)*r) for i in range(12)]
        for a,b in zip(points,points[1:]+points[:1]):f.rod(a,b,.032,tone,k==0)


def lying(f,u,v,w,diameter,length,tone,shadow=True):
    """A roll or a log lying across the front of a piece."""
    f.canvas.add("Cylinder",f.at(u,v,w),(diameter,diameter,length),tone,(90,f.yaw+90,0),shadow,f.feature)


def cooking_hearth(f,w,d,h,style,seed):
    hearth(f,w,d,h,style,seed)


def acquaio(f,w,d,h,style,seed):
    # The stone sink in its niche, water jars on the shelf above, a cupboard below.
    f.box(0,-d/2+.03,h/2,w,.06,h,"PietraSerena")
    for u in (-w/2+.05,w/2-.05):f.box(u,-d*.1,h/2,.1,d*.8,h,"PietraSerena")
    f.box(0,0,.38,w-.2,d*.86,.72,"Walnut")
    f.box(0,d*.44,.38,.02,.012,.6,"Soot",False)
    f.box(0,0,.8,w,d,.1,"PietraSerena")
    f.box(0,.02,.854,w-.24,d-.16,.012,"Water",False)
    f.box(0,-d*.15,1.18,w-.2,d*.62,.05,"PietraSerena")
    jug(f,-w*.22,-d*.12,1.21,"Glaze",1.)
    jug(f,0,-d*.12,1.21,"Terracotta",1.15)
    f.cyl(w*.24,-d*.12,1.27,.14,.12,"Pewter")
    f.box(0,0,h-.04,w,d,.08,"PietraSerena")
    f.rod((w*.18,-d*.38,1.04),(w*.18,.02,.98),.03,"Brass")


def desco(f,w,d,h,style,seed):
    table_top(f,w,d,h,"Oak")
    for u,v in ((-w*.28,-d*.18),(w*.26,d*.16)):
        f.cyl(u,v,h+.03,.2,.06,"Terracotta")
        f.cyl(u,v,h+.062,.15,.01,"Saffron" if seed%2 else "Moss",False)
    loaf(f,0,-d*.14,h)
    jug(f,w*.34,-d*.22,h,"Glaze",.9)
    f.box(-w*.04,d*.26,h+.006,.18,.03,.012,"PaleWood",False)
    candle(f,-w*.36,d*.22,h,.12)


def stool(f,w,d,h,style,seed):
    legs(f,w,d,h-.05,.05,"Walnut",.07)
    f.box(0,0,h-.025,w,d,.05,"Oak")


def madia(f,w,d,h,style,seed):
    # The kneading chest, its lid floured, the dough under a cloth.
    legs(f,w,d,.3,.09,"Walnut",.08)
    f.box(0,0,.3+(h-.36)/2,w*.92,d*.9,h-.36,"Oak")
    f.box(0,0,h-.03,w,d,.06,"Oak")
    f.box(-w*.2,0,h+.004,w*.46,d*.8,.008,"Flour",False)
    f.ball(-w*.24,0,h+.055,.3,.24,.11,"Linen")
    lying(f,w*.18,d*.14,h+.035,.06,.38,"PaleWood")
    f.ball(w*.36,-d*.08,h+.07,.2,.2,.15,"Sack")
    for i in range(3):f.ball(w*.08+i*.11,-d*.26,h+.045,.1,.09,.08,"Bread")
    for u in (-w*.22,w*.22):f.box(u,d*.455,h*.6,w*.36,.012,h*.28,"Walnut",False)


def bread_rack(f,w,d,h,style,seed):
    # Boards of loaves, high from the mice.
    for u in (-w/2+.03,w/2-.03):f.box(u,0,h/2,.06,d*.5,h,"Walnut")
    for tier in range(4):
        level=.32+tier*(h-.45)/3.1
        f.box(0,0,level,w,d,.035,"PaleWood")
        for i in range(int((w-.14)/.23)):
            if chance(seed,tier,i)%7==0:continue
            loaf(f,-w/2+.19+i*.23,((i%2)*2-1)*d*.08,level+.012)


def peels(f,w,d,h,style,seed):
    # Oven peels and the brush, leaning by the wall.
    f.box(0,-d/2+.03,.06,w,.06,.12,"Walnut")
    f.box(0,-d/2+.03,h*.55,w,.06,.06,"Walnut")
    for i in range(3):
        u=-w/2+.16+i*(w-.32)/2
        f.rod((u,d*.2,.05),(u,-d*.28,h*.8),.035,"PaleWood")
        if i<2:f.box(u,-d*.3,h*.89,.22,.03,.32,"PaleWood")
        else:f.ball(u,-d*.28,h*.86,.2,.1,.26,"Straw")


def firewood(f,w,d,h,style,seed):
    g=min(d/4,h/3.6)
    for row,count in enumerate((4,3,2)):
        for k in range(count):
            lying(f,0,-d/2+d*(k+.5+row*.5)/4,g*.5+row*g*.9,g*.95,w*(.94-.05*(chance(seed,row,k)%3)),
                  "Walnut" if (row+k)%2 else "Oak")
    for i in range(6):f.rod((-w*.34+i*w*.13,-d*.14,g*2.7),(-w*.28+i*w*.13,d*.14,h*.96),.012,"Straw",False)
    f.box(w*.22,0,g*2.2,.03,d*.7,.02,"Straw",False)


def spinning_wheel(f,w,d,h,style,seed):
    f.box(0,0,.36,w*.9,d*.3,.07,"Walnut")
    for u in (-w*.38,w*.38):
        for v in (-d*.14,d*.14):f.box(u,v,.17,.05,.05,.34,"Walnut")
    radius=min(w*.3,(h-.5)/2);cu=-w*.18;cw=.45+radius
    def rim(a):return (cu+radius*math.cos(a),0,cw+radius*math.sin(a))
    for k in range(14):
        f.rod(rim(k*math.pi/7),rim((k+1)*math.pi/7),.04,"Oak")
    for k in range(8):f.rod((cu,0,cw),rim(k*math.pi/4),.014,"PaleWood",False)
    f.box(cu,0,.4+(cw-.4)/2,.06,.08,cw-.4,"Walnut")
    f.box(w*.34,0,.62,.05,.05,.5,"Walnut")
    f.rod((w*.2,0,.86),(w*.44,0,.86),.02,"Iron")
    f.ball(w*.3,0,.86,.12,.09,.09,"Linen")
    f.rod((w*.39,0,.4),(w*.39,-d*.2,h-.15),.025,"PaleWood")
    f.ball(w*.39,-d*.2,h-.22,.16,.15,.32,"Flax")
    f.rod(rim(math.pi/3),(w*.3,0,.89),.006,"Linen",False)


def wool_basket(f,w,d,h,style,seed):
    g=min(w,d)
    f.cyl(0,0,h*.22,g*.9,h*.44,"Wicker")
    for level in (.1,.27):f.cyl(0,0,h*level,g*.94,.025,"Walnut")
    f.cyl(0,0,h*.45,g*.98,.05,"Walnut")
    for i,(u,v,z) in enumerate(((-.2,-.15,0),(.18,-.1,.02),(0,.17,0),(-.02,-.02,.16),(.16,.15,.05),(-.2,.14,.04))):
        tone=pick(("Wool","Linen","Wool","Crimson","Indigo","Saffron"),seed,i)
        f.ball(u*g,v*g,h*.52+z*h,g*.32,g*.32,g*.28,tone)
    f.rod((g*.08,0,h*.6),(g*.32,g*.1,h*.98),.012,"PaleWood",False)


def skeins(f,w,d,h,style,seed):
    # Hanks of yarn on three rails, dyed and not.
    for u in (-w/2+.04,w/2-.04):
        f.box(u,0,h/2,.06,.06,h,"Oak");f.box(u,0,.03,.08,d*.9,.06,"Oak")
    for tier,level in enumerate((h-.05,h*.66,h*.36)):
        f.box(0,0,level,w,.05,.05,"PaleWood")
        for i in range(int((w-.2)/.17)):
            u=-w/2+.18+i*.17
            tone=pick(("Indigo","Crimson","Saffron","Verdigris","Wool","Linen","Velvet"),seed,tier,i)
            for v in (-.045,.045):f.rod((u,v,level),(u,v*.4,level-.3),.05,tone)
            f.ball(u,0,level-.31,.12,.13,.11,tone)


def cauldron(f,w,d,h,style,seed):
    # The pot on its tripod, the chain above it and embers under it.
    g=min(w,d)
    for k in range(3):
        a=2.094*k+.5
        f.rod((g*.44*math.cos(a),g*.44*math.sin(a),0),(0,0,h*1.3),.03,"Iron")
    f.ball(0,0,h*.46,g*.8,g*.8,h*.62,"Copper")
    f.cyl(0,0,h*.72,g*.76,.05,"Iron")
    f.cyl(0,0,h*.748,g*.66,.01,pick(("DyeIndigo","DyeCrimson","DyeSaffron"),seed),False)
    f.rod((0,0,h*1.26),(0,0,h*.75),.012,"Iron",False)
    for i in range(3):f.ball((i-1)*g*.18,g*.08,.05,.14,.14,.08,"Soot",False)
    f.cone(0,0,.11,g*.34,.18,"Flame",False)


def dye_jars(f,w,d,h,style,seed):
    # Woad, madder and weld in their jars, sacks of them below, the mortar at one end.
    f.box(0,0,.42,w,d,.05,"Oak")
    legs(f,w,d,.4,.07,"Walnut",.06)
    for u in (-w/2+.03,w/2-.03):f.box(u,-d/2+.04,(h+.44)/2,.05,.07,h-.44,"Walnut")
    f.box(0,-d*.22,h-.03,w,d*.55,.04,"Oak")
    for i,tone in enumerate(("DyeIndigo","DyeCrimson","DyeSaffron")):
        u=-w*.34+i*w*.28
        f.ball(u,.02,.62,.26,.28,.34,"Terracotta")
        f.cyl(u,.02,.8,.18,.06,"Terracotta")
        f.cyl(u,.02,.835,.15,.01,tone,False)
        f.ball(u,0,.14,.28,d*.8,.24,"Sack")
    for i in range(6):
        f.cyl(-w*.4+i*w*.16,-d*.22,h+.06,.11,.13,pick(("Glaze","Linen","Terracotta","Glass"),seed,i))
    f.cyl(w*.4,d*.1,.5,.15,.11,"PietraSerena")
    f.rod((w*.4,d*.1,.52),(w*.46,d*.2,.68),.025,"PaleWood")


def cobbler_bench(f,w,d,h,style,seed):
    # The low bench with its awls, a shoe on the last and the tub for the leather.
    top=h*.72
    f.box(0,0,top-.035,w,d,.07,"Oak")
    legs(f,w,d,top-.07,.08,"Walnut",.07)
    f.box(0,-d/2+.03,(h+top)/2,w,.05,h-top,"Walnut")
    for i in range(6):
        u=-w*.44+i*.06
        f.rod((u,-d*.3,top+.012),(u,-d*.14,top+.016),.012,"Iron",False)
        f.ball(u,-d*.32,top+.018,.03,.05,.03,"Walnut",False)
    f.cyl(w*.08,0,top+.09,.05,.18,"Walnut")
    f.ball(w*.08,0,top+.2,.26,.12,.1,"Leather")
    f.ball(w*.16,0,top+.19,.1,.11,.08,"Soot",False)
    f.cyl(w*.3,d*.14,top+.04,.1,.08,"Flax");f.cyl(w*.4,-d*.12,top+.02,.07,.04,"Saffron")
    f.box(-w*.14,d*.24,top+.008,.2,.03,.012,"Pewter",False)
    f.box(-w*.02,d*.16,top+.025,.04,.14,.035,"Iron",False)
    f.box(-w*.26,d*.1,top+.006,.2,.16,.008,"Hide",False)
    f.cyl(-w*.26,0,.15,.34,.3,"Oak");f.cyl(-w*.26,0,.301,.27,.012,"Water",False)
    f.ball(w*.22,0,.08,.3,d*.8,.14,"Hide")


def lasts(f,w,d,h,style,seed):
    # Wooden feet above, finished shoes below.
    f.box(0,-d/2+.02,h/2,w,.04,h,"Walnut")
    for u in (-w/2+.02,w/2-.02):f.box(u,0,h/2,.04,d,h,"Walnut")
    for tier in range(4):
        level=.16+tier*(h-.3)/4
        f.box(0,0,level,w-.06,d,.03,"Oak")
        for i in range(int((w-.14)/.13)):
            u=-w/2+.13+i*.13
            if tier>=2:
                f.ball(u,.01,level+.055,.08,d*.66,.075,"PaleWood");f.cyl(u,-d*.15,level+.11,.05,.06,"PaleWood",False)
            else:
                tone=pick(("Leather","Soot","Crimson","Hide","Walnut"),seed,tier,i)
                f.ball(u,.02,level+.055,.1,d*.72,.08,tone);f.cyl(u,-d*.18,level+.1,.085,.06,tone,False)
    f.box(0,0,h-.02,w,d,.04,"Walnut")


def hides(f,w,d,h,style,seed):
    for u in (-w/2+.04,w/2-.04):
        f.box(u,0,h/2,.07,.07,h,"Oak");f.box(u,0,.035,.08,d,.07,"Oak")
    f.box(0,0,h-.04,w,.07,.07,"Oak")
    u=-w/2+.2;i=0
    while u<w/2-.18:
        drop=h*.5+(chance(seed,i)%3)*.14
        tone=pick(("Leather","Hide","Walnut","Hide"),seed,i)
        v=((i%3)-1)*d*.14
        f.box(u,v,h-.07-drop/2,.25,.022,drop,tone)
        f.box(u+.03,v,h-.07-drop-.04,.16,.022,.09,tone)
        u+=.23;i+=1


def linen_basket(f,w,d,h,style,seed):
    g=min(w,d)
    f.cyl(0,0,h*.3,g*.9,h*.6,"Wicker")
    for level in (.12,.36):f.cyl(0,0,h*level,g*.94,.025,"Walnut")
    f.cyl(0,0,h*.6,g*.98,.05,"Walnut")
    for i in range(4):
        f.box(((i%2)-.5)*.06,((i//2)-.5)*.06,h*.65+i*.06,w*.6,d*.55,.055,"Wool" if i==2 else "Linen")
    f.box(w*.36,0,h*.46,.02,d*.5,h*.55,"Linen")


def lye_jar(f,w,d,h,style,seed):
    g=min(w,d)
    f.ball(0,0,h*.42,g*.94,g*.94,h*.72,"Terracotta")
    f.cyl(0,0,h*.8,g*.5,h*.18,"Terracotta")
    f.cyl(0,0,h*.9,g*.62,.05,"Terracotta")
    f.box(0,0,h*.95,g*.66,g*.66,.03,"PaleWood")
    f.box(0,0,h*.99,.05,g*.5,.03,"Walnut")
    for u in (-g*.42,g*.42):f.ball(u,0,h*.66,.08,.12,.18,"Terracotta")


def cradle(f,w,d,h,style,seed):
    for u in (-w*.36,w*.36):f.box(u,0,.035,.05,d,.07,"Walnut")
    f.box(0,0,.14,w*.86,d*.7,.05,"Oak")
    for v in (-d*.36,d*.36):f.box(0,v,.3,w*.86,.04,.3,"Walnut")
    f.box(-w*.43,0,.34,.04,d*.76,.38,"Walnut");f.box(w*.43,0,.42,.04,d*.76,.54,"Walnut")
    f.box(0,0,.24,w*.8,d*.66,.14,"Linen")
    f.box(-w*.09,0,.33,w*.56,d*.68,.05,"Crimson")
    f.ball(w*.27,0,.37,.17,.18,.15,"Linen")
    f.ball(w*.27,0,.4,.1,.11,.1,"Parchment")


def porter_gear(f,w,d,h,style,seed):
    # The yoke and its pails, coils of rope, the baskets and a sack still tied.
    f.box(0,-d/2+.02,h-.18,w,.04,.1,"Walnut");f.box(0,-d/2+.02,.9,w,.04,.08,"Walnut")
    for u in (-w/2+.04,w/2-.04):f.box(u,-d/2+.04,h/2,.06,.08,h,"Walnut")
    f.rod((-w*.4,-d*.2,h-.26),(w*.4,-d*.2,h-.26),.055,"Oak")
    for u in (-w*.34,w*.34):
        f.rod((u,-d*.2,h-.26),(u,-d*.12,1.05),.012,"Straw",False)
        f.cyl(u,-d*.1,.93,.2,.24,"Oak");f.cyl(u,-d*.1,.93,.21,.03,"Iron",False)
    coil_ring(f,0,-d*.24,1.34,.42)
    for i in range(2):
        f.cyl(-w*.2,0,.14+i*.28,.34-i*.04,.26,"Wicker");f.cyl(-w*.2,0,.27+i*.28,.36-i*.04,.025,"Walnut",False)
    f.ball(w*.22,0,.2,.38,d*.9,.38,"Sack")
    f.cyl(w*.22,0,.42,.07,.08,"Sack")


def workbench(f,w,d,h,style,seed):
    f.box(0,0,h-.05,w,d,.1,"Oak")
    legs(f,w,d,h-.1,.1,"Walnut",.09)
    f.box(0,0,.24,w-.2,d-.14,.05,"Oak")
    for i in range(4):f.box(-w*.24+i*w*.16,0,.3+.02*(i%2),.1,d*.8,.07,"PaleWood")
    f.box(-w*.12,d*.08,h+.02,w*.52,d*.26,.04,"PaleWood")
    f.box(-w*.26,d*.08,h+.08,.24,.09,.08,"Walnut");f.box(-w*.26,d*.08,h+.14,.04,.05,.05,"Walnut",False)
    f.cyl(w*.3,d*.12,h+.06,.12,.12,"Oak");f.box(w*.3,-d*.1,h+.06,.04,.22,.035,"Walnut")
    f.box(w*.06,-d*.26,h+.006,.5,.09,.008,"Pewter",False);f.box(w*.06+.3,-d*.26,h+.02,.11,.1,.03,"Walnut")
    for i in range(14):
        f.ball(((chance(seed,i)%11)-5)*w*.08,((chance(i,seed)%7)-3)*d*.11,h+.012,.07,.05,.022,"PaleWood",False)
    for i in range(16):
        f.box(((chance(seed,i,"x")%13)-6)*w*.06,((chance(seed,i,"y")%9)-4)*d*.09,.016+.001*(i%3),.08,.035,.006,"PaleWood",False)


def planks(f,w,d,h,style,seed):
    f.box(0,-d/2+.03,h*.45,w,.06,.07,"Walnut")
    u=-w/2+.09;i=0
    while u<w/2-.05:
        tall=h*(.74+(chance(seed,i)%4)*.075)
        f.box(u,-d*.22+(i%3)*.05,tall/2,.13,.045,tall,pick(("PaleWood","Oak","PaleWood","Walnut"),seed,i))
        u+=.14;i+=1
    f.box(0,d*.24,.07,w*.8,d*.4,.14,"Oak")


def loot_table(f,w,d,h,style,seed):
    # What is being shared out: coins, purses, candlesticks that were somebody else's, dice and wine.
    table_top(f,w,d,h,"Walnut")
    for i in range(14):
        tall=.02+(chance(seed,i)%4)*.014
        f.cyl(-w*.3+(i%5)*.06,-d*.14+(i//5)*.07,h+tall/2,.048,tall,"Gold",False)
    for i in range(10):
        f.cyl(((chance(seed,i,"u")%11)-5)*w*.07,((chance(seed,i,"v")%9)-4)*d*.09,h+.004,.038,.006,"Silver" if i%3 else "Gold",False)
    for u,v in ((w*.1,-d*.1),(w*.27,d*.12)):
        f.ball(u,v,h+.065,.16,.14,.13,"Leather");f.cyl(u,v,h+.14,.05,.04,"Leather",False)
    for i in range(3):f.box(w*.02+i*.07,d*.28,h+.018,.034,.034,.034,"Linen",False)
    for i in range(5):f.box(-w*.1+i*.05,d*.18+(i%2)*.02,h+.004+i*.001,.07,.1,.004,"Parchment",False)
    for u in (-w*.4,w*.39):
        f.cyl(u,-d*.26,h+.015,.11,.03,"Silver");f.cyl(u,-d*.26,h+.13,.032,.22,"Silver");candle(f,u,-d*.26,h+.24,.12)
    f.box(w*.2,d*.02,h+.008,.22,.026,.012,"Pewter",False);f.box(w*.2-.14,d*.02,h+.012,.08,.032,.022,"Walnut",False)
    f.box(w*.2-.1,d*.02,h+.012,.016,.09,.016,"Brass",False)
    jug(f,-w*.08,-d*.26,h,"Glaze",1.1);f.cyl(w*.04,-d*.24,h+.05,.06,.1,"Pewter")


def loot_heap(f,w,d,h,style,seed):
    # The takings of many nights: cloth, plate, a painting, a lute, coins spilt over a crate.
    f.box(0,0,.14,w*.86,d*.8,.28,"Oak")
    f.box(0,d*.4+.004,.14,w*.7,.008,.2,"Walnut",False)
    for i,v in enumerate((-d*.2,d*.02,d*.22)):
        lying(f,-w*.12,v,.36+.02*(i%2),.16,w*.6,pick(("Velvet","Indigo","Saffron","Crimson","Verdigris"),seed,i))
    f.box(-w*.14,-d*.38,.72,w*.46,.04,.5,"Gold")
    f.box(-w*.14,-d*.38+.022,.72,w*.36,.006,.4,"Indigo",False)
    f.box(-w*.14,-d*.38+.028,.65,w*.2,.006,.22,"Crimson",False)
    f.cyl(w*.31,d*.08,.3,.26,.03,"Silver");f.cyl(w*.31,d*.08,.322,.2,.012,"Gold",False)
    f.cyl(w*.3,-d*.22,.45,.04,.32,"Silver");f.cyl(w*.3,-d*.22,.29,.12,.02,"Silver")
    candle(f,w*.3,-d*.22,.61,.1)
    f.cyl(w*.18,d*.28,.35,.09,.13,"Gold")
    f.ball(w*.12,0,.52,.24,.2,.12,"PaleWood");f.ball(w*.12,0,.575,.08,.08,.02,"Soot",False)
    f.rod((w*.2,0,.53),(w*.42,d*.08,.66),.035,"Walnut")
    for i in range(16):
        f.ball(((chance(seed,i)%9)-4)*w*.035,d*.34+((chance(i,seed)%5)-2)*d*.025,.29,.045,.045,.022,
               "Crimson" if i%7==0 else "Gold",False)


def rope_coils(f,w,d,h,style,seed):
    # Ropes, a hook to throw, a short ladder and a lantern that shutters.
    for u in (-w/2+.03,w/2-.03):f.box(u,-d/2+.04,h/2,.06,.08,h,"Walnut")
    f.box(0,-d/2+.02,h-.1,w,.04,.1,"Walnut");f.box(0,-d/2+.02,1.1,w,.04,.08,"Walnut")
    for i,(u,z,r) in enumerate(((-w*.24,h-.38,.2),(w*.22,h-.42,.22),(-w*.02,.8,.17))):
        coil_ring(f,u,-d*.3+i*.02,z,r*2)
    f.rod((w*.32,-d*.1,1.4),(w*.32,-d*.1,.98),.035,"Iron")
    for side in (-1,0,1):f.rod((w*.32,-d*.1,.98),(w*.32+side*.09,.04 if side==0 else -d*.1,1.1),.022,"Iron")
    def step(t,u):return (u,d*.34-d*.62*t,.02+(h*.7-.02)*t)
    for u in (-w*.36,-w*.1):f.rod(step(0,u),step(1,u),.04,"PaleWood")
    for k in range(5):
        t=(k+.6)/5.6
        f.rod(step(t,-w*.36),step(t,-w*.1),.03,"PaleWood")
    f.box(w*.24,0,.12,.18,.18,.24,"Iron");f.box(w*.24,.093,.12,.1,.006,.14,"Lantern",False)
    f.cyl(w*.24,0,.27,.1,.06,"Iron")


def disguises(f,w,d,h,style,seed):
    # Cloaks and hoods of other men, a mask, hats, the box of false beards.
    f.box(0,-d/2+.02,h-.1,w,.04,.1,"Walnut")
    for u in (-w/2+.03,w/2-.03):f.box(u,-d/2+.04,h/2,.06,.08,h,"Walnut")
    for i in range(3):
        u=-w*.3+i*w*.3
        tone=pick(("Soot","Walnut","Indigo","Velvet","Moss","Wool"),seed,i)
        f.ball(u,-d*.2,h-.26,.22,d*.5,.24,tone)
        f.box(u,-d*.2,h*.56,.29,.07,h*.52,tone)
        f.box(u,-d*.2+.042,h*.56,.035,.012,h*.48,"Soot",False)
    f.ball(-w*.15,-d*.04,h*.62,.14,.05,.18,"Linen")
    for side in (-1,1):f.ball(-w*.15+side*.032,-d*.04+.026,h*.64,.028,.012,.02,"Soot",False)
    f.box(0,0,.16,w*.82,d*.82,.32,"Walnut")
    f.box(0,d*.42,.2,.07,.02,.09,"Brass",False)
    for i in range(3):
        u=-w*.28+i*w*.28
        tone=pick(("Crimson","Soot","Moss","Indigo"),seed,"hat",i)
        f.cyl(u,0,.34,.23,.04,tone);f.ball(u,0,.39,.15,.15,.1,tone)


MODELS={kind.__name__:kind for kind in (
    apothecary_cabinet,banquet_table,barrel,bed,bench,bookcase,candelabrum,carriage,cart,cassone,chair,chest,chimney,
    cloth_rack,communal_table,cot,counter,crate,cutting_table,desk,dormer,dovecote,drying_rack,dye_vat,harpsichord,hay,
    hearth,herb_rack,kiln,kitchen_table,lectern,loom,lute_stand,manger,mirror,planter,preparation_table,prie_dieu,sacks,
    safe,serving_shelf,settle,shelves,shrine,stack,stall,statue,table,table_long,tavern_barrel,throne,tree,wardrobe,washstand,
    washtub,weapon_rack,well,
    cooking_hearth,acquaio,desco,stool,madia,bread_rack,peels,firewood,spinning_wheel,wool_basket,skeins,cauldron,dye_jars,
    cobbler_bench,lasts,hides,linen_basket,lye_jar,cradle,porter_gear,workbench,planks,loot_table,loot_heap,rope_coils,disguises)}
