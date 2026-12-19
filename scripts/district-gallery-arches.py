"""Original stone arches and plaster spandrels for the covered street galleries."""
import math

VERSION=1
SPRING=1.77
CROWN=.30
HIGH=2.10
SEGMENTS=12

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    parts=[]
    for p in data["passages"]:
        x0,z0=p["min"];x1,z1=p["max"];along=p["alongX"];fl=p["height"]
        cx,cz=(x0+x1)/2,(z0+z1)/2
        length=x1-x0 if along else z1-z0
        count=max(1,int(length//2.4));gap=length/count
        def add(tag,u,v,h,sl,sw,sh,tone,shape,feature,scale=False):
            center=[cx+u,cz+v,h] if along else [cx+v,cz+u,h]
            # Metric arch meshes use local scale and yaw, cubes use world dimensions.
            size=[sl,sw,sh] if along or scale else [sw,sl,sh]
            rotation=[0,0 if along or not scale else 90,0]
            parts.append({"name":f"Gallery_{p['id']}_{tag}","passage":p["id"],"center":center,
                "size":size,"rotation":rotation,"tone":tone,"shape":shape,
                "feature":feature,"collision":False})
        for side in (-1,1):
            wall=side*1.3
            for i in range(count):
                left=-length/2+i*gap+(.25 if i==0 else .14)
                right=-length/2+(i+1)*gap-(.25 if i==count-1 else .14)
                mid=(left+right)/2;span=right-left
                if span<=1.:continue
                scale_x=span/1.56
                radius=.60*scale_x
                # Fill the rectangular corners above the curved opening.
                # Small strips sit inside the stone ring and share the wall plane.
                for j in range(SEGMENTS):
                    a=left+span*j/SEGMENTS;b=left+span*(j+1)/SEGMENTS
                    near=max(0.,max(a-mid,mid-b))
                    curve=SPRING+CROWN*math.sqrt(max(0.,1.-(near/radius)**2))
                    bottom=min(HIGH,curve+.005)
                    if HIGH-bottom>1e-4:
                        add(f"Spandrel_{side}_{i}_{j}",(a+b)/2,wall,fl+(bottom+HIGH)/2,
                            b-a,.19,HIGH-bottom,"PlasterCream","Cube","gallery-spandrel")
                for face in (-1,1):
                    face_pos=wall+face*.12
                    add(f"Arch_{side}_{i}_{face}",mid,face_pos,fl+SPRING,scale_x,.35,1.2,
                        "Limestone","ArchStone","gallery-arch",True)
                    parts[-1]["face"]=face
                    add(f"Key_{side}_{i}_{face}",mid,wall+face*.16,fl+2.25,.16,.055,.18,
                        "Sandstone","Cube","gallery-keystone")
    if len(parts)>500:raise ValueError("Gallery detail budget exceeded")
    return parts
