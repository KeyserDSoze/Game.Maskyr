"""Supported Renaissance ceiling coffers and wall friezes for ground rooms."""
import math

VERSION=1
MAX_PARTS=4000

def plan(data):
    if (data.get("version"),data.get("map"))!=(3,"hollow-district-v3"):
        raise ValueError("District v3 required")
    parts=[]
    for room,r in enumerate(data["rooms"]):
        dx,dz=r["door"];nx,nz=r["normal"];tx,tz=-nz,nx
        if abs(abs(nx)+abs(nz)-1)>1e-6 or (nx and nz):raise ValueError("Cardinal room required")
        w=r["width"]/2;ce=r["height"]
        def project(box):
            c,s=box["center"],box["size"]
            u=(c[0]-dx)*tx+(c[1]-dz)*tz
            v=-(c[0]-dx)*nx-(c[1]-dz)*nz
            su=abs(tx)*s[0]+abs(tz)*s[1]
            sv=abs(nx)*s[0]+abs(nz)*s[1]
            return (u,v,c[2]),(su,sv,s[2])
        boxes=[project(b) for b in data["boxes"]]
        def emit(support,axis,sign,face,feature,u,v,z,su,sv,sz,tone,diamond=False):
            center=[dx+tx*u-nx*v,dz+tz*u-nz*v,z]
            size=[abs(tx)*su+abs(nx)*sv,abs(tz)*su+abs(nz)*sv,sz]
            rotation=[0,0,0]
            extent=None
            if diamond:
                rotation=[45,0,0] if axis==1 else [0,0,45]
                extent=list(size)
                tangent=1-axis
                extent[tangent]=extent[2]=(size[tangent]+size[2])/math.sqrt(2)
            p={"name":f"GroundInterior_{room}_{len(parts)}","room":room,"support":support,
               "axis":axis,"sign":sign,"face":face,"feature":feature,"center":center,
               "size":size,"tone":tone,"shape":"Cube","rotation":rotation,"collision":False}
            if extent:p["extent"]=extent
            parts.append(p)
            if len(parts)>MAX_PARTS:raise ValueError("Ground interior budget exceeded")

        # Each wall segment is clipped to an actual full-height canonical face.
        for face,local_axis,inward,plane,lo,hi in (
            ("left",0,1,-w,.80,8.20),("right",0,-1,w,.80,8.20),
            ("back",1,-1,8.5,-w+.25,w-.25)):
            direction=(tx*inward,tz*inward) if local_axis==0 else (-nx*inward,-nz*inward)
            axis=0 if direction[0] else 1
            sign=1 if direction[axis]>0 else -1
            for support,(c,s) in enumerate(boxes):
                if abs(c[local_axis]+inward*s[local_axis]/2-plane)>.025:continue
                if c[2]-s[2]/2>ce-.86 or c[2]+s[2]/2<ce-.42:continue
                tangent=1-local_axis
                a=max(lo,c[tangent]-s[tangent]/2+.12)
                b=min(hi,c[tangent]+s[tangent]/2-.12)
                if b-a<.8:continue
                count=max(1,math.ceil((b-a)/2.5))
                for j in range(count):
                    left=a+(b-a)*j/count+.035;right=a+(b-a)*(j+1)/count-.035
                    def wall(tag,t,z,span,height,offset,depth,tone,diamond=False):
                        loc=plane+inward*(offset+depth/2)
                        u,v=(loc,t) if local_axis==0 else (t,loc)
                        su,sv=(depth,span) if local_axis==0 else (span,depth)
                        emit(support,axis,sign,face,tag,u,v,z,su,sv,height,tone,diamond)
                    mid=(left+right)/2
                    wall("frieze",mid,ce-.64,right-left,.40,.002,.018,"Sage" if r["kind"]%2 else "Terracotta")
                    for z in (ce-.84,ce-.44):
                        wall("frieze-moulding",mid,z,right-left,.035,.019,.035,"Limestone")
                    wall("frieze-inlay",mid,ce-.64,.13,.13,.021,.035,"Sandstone",True)

        # The existing transverse beams sit at v=2, 4.2 and 6.4.
        # Leave gaps around them and the hanging lantern.
        us=(-w+.30,-w/3,w/3,w-.30)
        vs=((.80,1.80),(2.20,4.00),(4.40,6.20),(6.60,8.20))
        for support,(c,s) in enumerate(boxes):
            if abs(c[2]-s[2]/2-ce)>.025:continue
            for u0,u1 in zip(us,us[1:]):
                for v0,v1 in vs:
                    a=max(u0,c[0]-s[0]/2+.12);b=min(u1,c[0]+s[0]/2-.12)
                    e=max(v0,c[1]-s[1]/2+.12);f=min(v1,c[1]+s[1]/2-.12)
                    if b-a<.65 or f-e<.65:continue
                    emit(support,2,-1,"ceiling","coffer-panel",(a+b)/2,(e+f)/2,ce-.012,
                         b-a-.10,f-e-.10,.024,"PlasterCream")
                    for u in (a+.04,b-.04):
                        emit(support,2,-1,"ceiling","coffer-rib",u,(e+f)/2,ce-.05,.08,f-e,.10,"Timber")
                    for v in (e+.04,f-.04):
                        emit(support,2,-1,"ceiling","coffer-rib",(a+b)/2,v,ce-.05,b-a-.16,.08,.10,"Timber")
    return parts
