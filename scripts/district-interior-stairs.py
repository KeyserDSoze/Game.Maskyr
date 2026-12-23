"""Visual timber flights inside the authored loft stair wells."""
import math

VERSION=2
STEPS=18
WIDTH=2.4

def plan(data):
    if (data.get('version'),data.get('map'))!=(3,'hollow-district-v3'):
        raise ValueError('District v3 required')
    parts=[]
    for loft in data['lofts']:
        nx,nz=loft['normal']
        a,b=loft['stairFrom'],loft['stairTo']
        if (nx,nz) not in ((1,0),(-1,0),(0,1),(0,-1)):
            raise ValueError('Cardinal stair direction required')
        dx,dz=b[0]-a[0],b[1]-a[1]
        length=math.hypot(dx,dz)
        if length<3 or abs(dx*nz-dz*nx)>1e-4 or dx*nx+dz*nz>=0:
            raise ValueError('Stairs must rise into the building')
        ux,uz=dx/length,dz/length
        tx,tz=-uz,ux
        rise=loft['floor'];run=length/STEPS
        def emit(tag,feature,center,size,tone='Timber',rotation=(0,0,0)):
            parts.append({'name':f"LoftStair_{loft['surface']}_{tag}",'surface':loft['surface'],
                'feature':feature,'center':list(center),'size':list(size),'tone':tone,
                'shape':'Cube','rotation':list(rotation),'collision':False})
        def footprint(along,width):
            return (along,width) if nx else (width,along)
        for i in range(STEPS):
            t=(i+.5)/STEPS
            x,z=a[0]+dx*t,a[1]+dz*t
            top=rise*(i+1)/STEPS
            sx,sz=footprint(run,WIDTH)
            emit(f'{i}_tread','tread',(x,z,top-.035),(sx,sz,.07),'Limestone' if loft['surface']%3==0 else 'Timber')
            sx,sz=footprint(.035,WIDTH)
            emit(f'{i}_riser','riser',(x-ux*run/2,z-uz*run/2,top-.14),(sx,sz,.19),
                 'Sandstone' if loft['surface']%3==0 else 'Timber')
            if loft['surface']%3==1:
                sx,sz=footprint(run-.012,1.05)
                emit(f'{i}_runner','runner',(x,z,top+.006),(sx,sz,.012),'Terracotta' if loft['surface']%2 else 'Sage')
        # Bridge the final tread to the slab at the far end of the well.
        sx,sz=footprint(1.0,WIDTH)
        emit('landing','landing',(b[0]+ux*.5,b[1]+uz*.5,rise-.015),(sx,sz,.08))
        for side in (-1,1):
            posts=[]
            for step in (0,4,8,12,17):
                t=(step+.5)/STEPS
                x=a[0]+dx*t+tx*side*1.14
                z=a[1]+dz*t+tz*side*1.14
                top=rise*(step+1)/STEPS
                emit(f'{side}_{step}_post','post',(x,z,top+.46),(.065,.065,.92))
                posts.append((x,z,top))
            for i,(p,q) in enumerate(zip(posts,posts[1:])):
                vx,vz,vh=q[0]-p[0],q[1]-p[1],q[2]-p[2]
                horizontal=math.hypot(vx,vz)
                pitch=math.degrees(math.atan2(vh,horizontal))
                yaw=math.degrees(math.atan2(vz,vx))
                for tag,height,thickness in (('handrail',.92,.07),('midrail',.48,.04)):
                    emit(f'{side}_{i}_{tag}',tag,((p[0]+q[0])/2,(p[1]+q[1])/2,(p[2]+q[2])/2+height),
                        (math.hypot(horizontal,vh),thickness,thickness),'Timber',(pitch,yaw,0))
    return parts
