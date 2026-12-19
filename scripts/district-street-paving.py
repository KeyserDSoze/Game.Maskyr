"""Original, flush stone paving along the district's outer street frontages."""
import math

VERSION=1
NORMALS={"NegX":(-1,0),"PosX":(1,0),"NegZ":(0,-1),"PosZ":(0,1)}
PLAZA=(-17.1,17.1,-19.1,19.1)

def overlaps(a,b):
    return min(a[1],b[1])-max(a[0],b[0])>1e-8 and min(a[3],b[3])-max(a[2],b[2])>1e-8

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    buildings=[(b["min"][0],b["max"][0],b["min"][1],b["max"][1]) for b in data["buildings"]]
    parts=[]
    for index,b in enumerate(data["buildings"]):
        nx,nz=NORMALS[b["street"]];tx,tz=-nz,nx
        x0,z0=b["min"];x1,z1=b["max"]
        x=x1 if nx>0 else x0 if nx<0 else (x0+x1)/2
        z=z1 if nz>0 else z0 if nz<0 else (z0+z1)/2
        half=(z1-z0 if nx else x1-x0)/2-.5
        def piece(row,col,a,c,v0,v1,tone,feature):
            corners=[(x+tx*u+nx*v,z+tz*u+nz*v) for u in (a,c) for v in (v0,v1)]
            r=(min(p[0] for p in corners),max(p[0] for p in corners),
               min(p[1] for p in corners),max(p[1] for p in corners))
            if (r[0]<-59.7 or r[1]>59.7 or r[2]<-49.7 or r[3]>49.7 or
                overlaps(r,PLAZA) or any(overlaps(r,other) for other in buildings)):
                return
            parts.append({"name":f"StreetFlag_{index}_{row}_{col}","building":index,
                "rect":r,"center":[(r[0]+r[1])/2,(r[2]+r[3])/2,.014],
                "size":[r[1]-r[0],r[3]-r[2],.008],"tone":tone,"feature":feature,
                "collision":False})
        # Stagger the short joints. The narrow outer course defines the edge.
        for row,(v0,v1,length,feature) in enumerate(((.12,.66,1.05,"street-stone"),
                (.68,1.23,1.05,"street-stone"),(1.25,1.39,1.55,"street-edge"))):
            start=-half-(length/2 if row%2 else 0);col=0
            while start<half-.12:
                a=max(-half,start)+.008;c=min(half,start+length)-.008
                if c-a>.12:
                    tone="Sandstone" if row==2 else ("Limestone" if
                        (index*17+row*7+col*13+col*col)%11<3 else "Paving")
                    piece(row,col,a,c,v0,v1,tone,feature)
                start+=length;col+=1
    if len(parts)>3000:raise ValueError("Street paving budget exceeded")
    return parts
