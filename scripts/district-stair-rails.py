"""Renaissance iron rails along the authored upper-storey stair flights.

All dimensions are metres in district coordinates. Rails are visual only.
"""
import math

VERSION=1
STEPS=18
POSTS=(0,4,8,12,17)
OFFSET=.56

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    parts=[]
    for floor in data["storeys"]:
        nx,nz=floor["normal"]
        if abs(abs(nx)+abs(nz)-1)>1e-6 or (nx and nz):
            raise ValueError("Cardinal stair direction required")
        a=[floor["stairFrom"][i]+floor["normal"][i]*.5 for i in (0,1)]
        b=[floor["stairTo"][i]-floor["normal"][i]*1.2 for i in (0,1)]
        run=math.dist(a,b)
        if run<1 or abs((b[0]-a[0])*nz-(b[1]-a[1])*nx)>1e-5 or (b[0]-a[0])*nx+(b[1]-a[1])*nz<=0:
            raise ValueError("Invalid stair flight")
        def emit(side,tag,feature,center,size,tone,rotation=(0,0,0)):
            parts.append({"name":f"StairRail_{floor['surface']}_{side}_{tag}",
                "surface":floor["surface"],"side":side,"feature":feature,
                "center":center,"size":size,"tone":tone,"shape":"Cube",
                "rotation":list(rotation),"collision":False})
        for side in (-1,1):
            posts=[]
            for step in POSTS:
                t=(step+.5)/STEPS
                x=a[0]+(b[0]-a[0])*t-side*nz*OFFSET
                z=a[1]+(b[1]-a[1])*t+side*nx*OFFSET
                top=floor["floor"]-3.6+3.6*(step+1)/STEPS
                emit(side,f"{step}_base","base",[x,z,top+.025],[.12,.12,.05],"Sandstone")
                emit(side,f"{step}_post","post",[x,z,top+.48],[.045,.045,.88],"Iron")
                emit(side,f"{step}_cap","cap",[x,z,top+.94],[.075,.075,.075],"Iron")
                posts.append((x,z,top))
            for j,(p,q) in enumerate(zip(posts,posts[1:])):
                dx,dz,dh=q[0]-p[0],q[1]-p[1],q[2]-p[2]
                length=math.hypot(dx,dz)
                pitch=math.degrees(math.atan2(dh,length))
                yaw=math.degrees(math.atan2(dz,dx))
                for feature,height,thickness in (("rail",.91,.055),("midrail",.48,.028)):
                    emit(side,f"{j}_{feature}",feature,
                        [(p[0]+q[0])/2,(p[1]+q[1])/2,(p[2]+q[2])/2+height],
                        [math.hypot(length,dh),thickness,thickness],"Iron",(pitch,yaw,0))
    if len(parts)>1000:raise ValueError("Stair rail budget exceeded")
    return parts
