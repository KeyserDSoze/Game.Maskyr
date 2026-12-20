"""Original cosmetic oak boards for the district's room and loft floors."""

from pathlib import Path
import runpy
flight=runpy.run_path(str(Path(__file__).with_name("district-stair-paths.py")))["flight"]

VERSION=3
WIDTH=.38
LENGTH=2.65
GAP=.008
THICKNESS=.006
TONES=("FloorOak","FloorOakLight","FloorOakDark")

def overlaps(a,b):
    return min(a[1],b[1])-max(a[0],b[0])>1e-8 and min(a[3],b[3])-max(a[2],b[2])>1e-8

def subtract(rect,hole):
    if not hole or not overlaps(rect,hole):return [rect]
    a,b,c,d=rect;x,y,z,w=hole
    x=max(a,x);y=min(b,y);z=max(c,z);w=min(d,w)
    return [r for r in ((a,x,c,d),(y,b,c,d),(x,y,c,z),(x,y,w,d))
            if r[1]-r[0]>.08 and r[3]-r[2]>.08]

def regions(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    result={}
    for i,r in enumerate(data["rooms"]):
        x,z=r["door"];nx,nz=r["normal"];tx,tz=-nz,nx;w=r["width"]/2-.08
        points=[(x+tx*u-nx*v,z+tz*u-nz*v) for u in (-w,w) for v in (.64,8.4)]
        rect=(min(p[0] for p in points),max(p[0] for p in points),min(p[1] for p in points),max(p[1] for p in points))
        result[("room",i)]={"rect":rect,"hole":None,"top":.048,"axis":0 if nx else 1}
    for i,l in enumerate(data["lofts"]):
        x0,z0=l["min"];x1,z1=l["max"];nx,nz=l["normal"];tx,tz=-nz,nx
        x,z=l["stairFrom"]
        a=(x+nx*.9,z+nz*.9);b=(x-nx*4.7,z-nz*4.7)
        well=(min(a[0],b[0])-(.7 if abs(tx)>.5 else 0),max(a[0],b[0])+(.7 if abs(tx)>.5 else 0),
              min(a[1],b[1])-(.7 if abs(tz)>.5 else 0),max(a[1],b[1])+(.7 if abs(tz)>.5 else 0))
        result[("loft",i)]={"rect":(x0,x1,z0,z1),"hole":well,"top":l["floor"]+.038,
                            "axis":0 if x1-x0>=z1-z0 else 1}
    for floor in data.get("storeys",[]):
        x0,z0=floor["min"];x1,z1=floor["max"];nx,nz=floor["normal"]
        tx,tz=-nz,nx
        a,b=flight(data,floor["surface"])
        # The slab opening extends 0.4 m beyond the upper end of the ramp.
        sign=1 if (b[0]-a[0])*nx+(b[1]-a[1])*nz>0 else -1
        end=(b[0]+nx*sign*.4,b[1]+nz*sign*.4)
        well=(min(a[0],end[0])-abs(tx)*.7,max(a[0],end[0])+abs(tx)*.7,
              min(a[1],end[1])-abs(tz)*.7,max(a[1],end[1])+abs(tz)*.7)
        result[("storey",floor["surface"])]={"rect":(x0,x1,z0,z1),"hole":well,"top":floor["floor"]+.038,
            "axis":0 if x1-x0>=z1-z0 else 1}
    return result

def board_tone(index,row,col):
    # A stable integer mix avoids a repeating diagonal color pattern.
    h=(index*73856093 ^ row*19349663 ^ col*83492791)&0xffffffff
    h^=h>>16;h=(h*0x45d9f3b)&0xffffffff;h^=h>>16
    return TONES[h%len(TONES)]

def plan(data):
    parts=[]
    for (level,index),region in regions(data).items():
        x0,x1,z0,z1=region["rect"];axis=region["axis"]
        lo,hi,c,d=(x0,x1,z0,z1) if axis==0 else (z0,z1,x0,x1)
        row=0;cross=c
        while cross<d-.08:
            end=min(d,cross+WIDTH);start=lo-(LENGTH/2 if row%2 else 0);col=0
            while start<hi-.08:
                a=max(lo,start)+GAP/2;b=min(hi,start+LENGTH)-GAP/2
                e=cross+GAP/2;f=end-GAP/2
                rect=(a,b,e,f) if axis==0 else (e,f,a,b)
                if b-a>.08 and f-e>.08:
                    for piece,clipped in enumerate(subtract(rect,region["hole"])):
                        u,v,y,w=clipped
                        tone=board_tone(index,row,col)
                        parts.append({"name":f"FloorOak_{level}_{index}_{row}_{col}_{piece}",
                            "level":level,"room":index,"rect":clipped,"tone":tone,"collision":False,
                            "center":[(u+v)/2,(y+w)/2,region["top"]-THICKNESS/2],
                            "size":[v-u,w-y,THICKNESS],"rotation":[0,180 if (row+col)%2 else 0,0]})
                start+=LENGTH;col+=1
            cross=end;row+=1
    if len(parts)>20000:raise ValueError("Floorboard budget exceeded")
    return parts

