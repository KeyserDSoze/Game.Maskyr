"""Stone walls and soffits around selected stair flights."""
import math

VERSION=1
def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    surfaces={r["surface"] for r in data["lofts"]+data["storeys"]}|{12,22}
    parts=[]
    for link in data["links"]:
        surface=link["to"]
        if surface not in surfaces or surface==12 or surface%3 or link["kind"]!="climb":continue
        path=link["path"]
        rise=next((i for i in range(1,len(path)) if path[i][2]>path[i-1][2]+.001),None)
        if rise is None:continue
        a,b=path[rise-1],path[rise]
        length=math.hypot(b[0]-a[0],b[1]-a[1])
        if length<3:raise ValueError("Invalid stair flight")
        dx,dz=(b[0]-a[0])/length,(b[1]-a[1])/length
        if abs(dx)>1e-5 and abs(dz)>1e-5:raise ValueError("Cardinal stair required")
        def emit(tag,feature,x,z,h,along,across,vertical,tone):
            sx,sz=(along,across) if abs(dx)>.5 else (across,along)
            parts.append(dict(name=f"EnclosedStair_{surface}_{tag}",surface=surface,feature=feature,
                center=[x,z,h],size=[sx,sz,vertical],tone=tone,shape="Cube",rotation=[0,0,0],collision=False))
        for i in range(18):
            t=(i+.5)/18
            x,z=a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t
            top=a[2]+(b[2]-a[2])*(i+1)/18
            # Keep the approach clear so walkers can centre before entering.
            for side in (-1,1) if .9<=length*t<=length-.9 else ():
                emit(f"{i}_{side}","wall",x-dz*side*1.30,z+dx*side*1.30,
                     top+1.12,length/18,.10,2.50,"Limestone")
            emit(f"{i}_ceiling","ceiling",x,z,top+2.46,length/18,2.7,.08,"PlasterOchre")
    return parts

