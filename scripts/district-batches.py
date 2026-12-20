"""Group collision-free district primitives by their exact rendering settings."""

BUCKETS=(1,2,3,4,6,8,12,16,24,32,48)

def tile_bucket(size):
    wanted=max(1.,max(size[0],size[1])/2 if size[2]<.5 else max(size)/2)
    return min(BUCKETS,key=lambda b:abs(b-wanted))

def key(part):
    if part.get("collision") is not False:raise ValueError("Only visual primitives can be batched")
    size=part["size"]
    floor=size[2]<=.05 or part["center"][2]<=.1 and part["shape"]=="Cylinder" and size[2]<=.2
    # Emissive glass must not occlude the light inside the lantern.
    shadow=size[2]>.1 and part["tone"]!="LanternGlass"
    return (part["shape"],part["tone"],tile_bucket(size),floor,shadow)

def group(parts):
    groups={}
    for part in parts:groups.setdefault(key(part),[]).append(part)
    return [{"key":k,"parts":groups[k]} for k in sorted(groups)]
