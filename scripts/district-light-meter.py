"""A portable light meter for the district's interiors.

It applies Unreal's inverse-square falloff and attenuation window to the planned
lumens, treats canonical boxes inside a room as opaque, and adds the split-flux
estimate of light bounced off plaster, which Lumen supplies in the game. It is a
design check, not a rendering: native review still decides how a room looks.
"""
import math

# Height of the measuring plane above the floor, and the grid spacing.
HEIGHT=1.0
STEP=1.2
# Direct illuminance below which a spot counts as dark. The sun is 20 lux.
READABLE=2.0
# Average reflectance of lime plaster, timber and terracotta together.
REFLECTANCE=.35

def occluders(data,space):
    """Boxes that stand inside the room: partitions, walls and tall furniture."""
    lo,hi=space["min"],space["max"]
    result=[]
    for box in data["boxes"]:
        c,s=box["center"],box["size"]
        a=[c[i]-s[i]/2 for i in range(3)];b=[c[i]+s[i]/2 for i in range(3)]
        if (min(b[0],hi[0])-max(a[0],lo[0])<.05 or min(b[1],hi[1])-max(a[1],lo[1])<.05
                or min(b[2],space["ceiling"])-max(a[2],space["floor"])<1.0):continue
        result.append((a,b))
    return result

def blocked(a,b,boxes):
    for lo,hi in boxes:
        enter,leave=0.,1.
        for i in range(3):
            delta=b[i]-a[i]
            if abs(delta)<1e-9:
                if not lo[i]<a[i]<hi[i]:break
                continue
            t,u=(lo[i]-a[i])/delta,(hi[i]-a[i])/delta
            if t>u:t,u=u,t
            enter=max(enter,t);leave=min(leave,u)
            if enter>=leave:break
        else:return True
    return False

def samples(space,boxes):
    lo,hi=space["min"],space["max"]
    counts=[max(1,round((hi[i]-lo[i]-.8)/STEP)) for i in (0,1)]
    result=[]
    for i in range(counts[0]):
        x=lo[0]+.4+(hi[0]-lo[0]-.8)*(i+.5)/counts[0]
        for j in range(counts[1]):
            z=lo[1]+.4+(hi[1]-lo[1]-.8)*(j+.5)/counts[1]
            h=space["floor"]+HEIGHT
            if any(a<x<b and c<z<d for a,b,c,d in space["holes"]):continue
            if any(p[0]<x<q[0] and p[1]<z<q[1] and p[2]<h<q[2] for p,q in boxes):continue
            result.append((x,z,h))
    return result

def illuminance(point,light,preset,boxes):
    """Direct lux from one source; light is a planned position, yaw and pitch."""
    source=light["position"]
    delta=[point[i]-source[i] for i in range(3)]
    distance=math.sqrt(sum(v*v for v in delta))
    radius=preset["radius"]/100
    if distance>=radius:return 0.
    if "width" in preset:
        yaw,pitch=math.radians(light["yaw"]),math.radians(light["pitch"])
        aim=(math.cos(pitch)*math.cos(yaw),math.cos(pitch)*math.sin(yaw),math.sin(pitch))
        facing=sum(delta[i]*aim[i] for i in range(3))/max(distance,1e-6)
        if facing<=.05:return 0.
        candela=preset["intensity"]*light.get("weight",1.)*facing/math.pi
        # A window is an area source: it does not grow without bound close up.
        spread=preset["width"]*preset["height"]/math.pi
    else:
        candela=preset["intensity"]/(4*math.pi)
        spread=0.
    if boxes and blocked(source,point,boxes):return 0.
    window=max(0.,1-(distance/radius)**4)**2
    return candela*window/(max(distance,.6)**2+spread)

def bounce(space,lights,presets):
    width,depth=(space["max"][i]-space["min"][i] for i in (0,1))
    area=2*width*depth+2*(width+depth)*(space["ceiling"]-space["floor"])
    lumens=sum(presets(l["feature"])["intensity"]*l.get("weight",1.) for l in lights)
    return REFLECTANCE*lumens/(area*(1-REFLECTANCE))

def reading(values,points=(),lights=()):
    """Share of readable spots, the median, and the brightest spot away from a source."""
    ordered=sorted(values)
    far=[v for v,p in zip(values,points)
         if all(math.dist(p,l["position"])>1.2 for l in lights)]
    return {"readable":sum(v>=READABLE for v in values)/max(1,len(values)),
            "median":ordered[len(ordered)//2] if ordered else 0.,
            "brightest":max(far,default=0.)}

def measure(data,space,lights,presets):
    boxes=occluders(data,space)
    points=samples(space,boxes)
    base=bounce(space,lights,presets)
    values=[base+sum(illuminance(p,l,presets(l["feature"]),boxes) for l in lights) for p in points]
    return reading(values,points,lights)
