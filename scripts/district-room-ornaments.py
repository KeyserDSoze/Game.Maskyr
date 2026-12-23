"""Large, wall-mounted paintings and textiles for inhabited district interiors."""
VERSION=1

def rooms(data):
    for r in data["rooms"]:
        yield f"shop-{r['block']}",dict(r,floor=0,ceiling=r["height"])
    for kind in ("lofts","storeys"):
        for r in data[kind]:
            yield f"{kind[:-1]}-{r['surface']}",r
    houses=[b for b in data["buildings"] if b["kind"] in ("house","palazzo")]
    for i,b in enumerate(houses,1):
        if b["kind"]=="palazzo":continue
        for level in (0,1):
            yield f"palace-{i}-{level}",dict(min=[v+.1 for v in b["min"]],
                max=[v-.1 for v in b["max"]],floor=level*3,ceiling=(level+1)*3)

def walls(room,boxes):
    for axis,sign,boundary in ((0,1,room["min"][0]),(0,-1,room["max"][0]),
                               (1,1,room["min"][1]),(1,-1,room["max"][1])):
        tangent=1-axis
        for index,box in enumerate(boxes):
            c,s=box["center"],box["size"]
            if s[axis]>.7:continue
            plane=c[axis]+sign*s[axis]/2
            if abs(plane-boundary)>.32:continue
            if c[2]-s[2]/2>room["floor"]+.12 or c[2]+s[2]/2<room["floor"]+2.45:continue
            lo=max(room["min"][tangent],c[tangent]-s[tangent]/2)+.18
            hi=min(room["max"][tangent],c[tangent]+s[tangent]/2)-.18
            if hi-lo>=1.05:yield axis,sign,index,plane,lo,hi

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    parts=[]
    colors=("Terracotta","Sage","PlasterRose","PlasterOchre")
    for number,(key,r) in enumerate(rooms(data)):
        for axis,sign,support,plane,lo,hi in walls(r,data["boxes"]):
            tangent=1-axis
            count=max(1,int((hi-lo)/3.8))
            for j in range(count):
                mid=lo+(hi-lo)*(j+.5)/count
                width=min(2.5,(hi-lo)/count-.16)
                height=min(1.65,r["ceiling"]-r["floor"]-1.05)
                if width<.85 or height<.85:continue
                z=r["floor"]+.83+height/2
                def piece(tag,feature,u,h,w,sz,offset,depth,tone,shape="Cube"):
                    center=[0.,0.,h];size=[0.,0.,sz]
                    center[axis]=plane+sign*(offset+depth/2)
                    center[tangent]=u;size[axis]=depth;size[tangent]=w
                    parts.append(dict(name=f"RoomArt_{number}_{support}_{j}_{tag}",room=key,
                        support=support,axis=axis,feature=feature,center=center,size=size,tone=tone,
                        shape=shape,rotation=[0,0,0],collision=False))
                piece("frame","frame",mid,z,width,height,.07,.07,"Timber")
                piece("field","field",mid,z,width-.12,height-.12,.14,.012,colors[(number+j)%4])
                if (number+j)%2:
                    # Woven bands and a central embroidered medallion.
                    for k in (-1,1):
                        piece(f"band{k}","band",mid,z+k*height*.34,width-.20,.045,.153,.008,"Ochre")
                    piece("medallion","medallion",mid,z,width*.27,height*.44,.153,.01,"Limestone","Sphere")
                else:
                    # A painted landscape with a sun and a low horizon.
                    piece("horizon","horizon",mid,z-height*.24,width-.22,height*.22,.153,.008,"Sage")
                    piece("sun","sun",mid+width*.22,z+height*.20,height*.21,height*.21,.153,.01,"Ochre","Sphere")
    return parts
