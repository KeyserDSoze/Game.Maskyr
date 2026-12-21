"""Read flight segments and their slab openings from the district layout."""

HALF_WELL=1.25

def _well(a,b,normal):
    nx,nz=normal
    tx,tz=-nz,nx
    return (min(a[0],b[0])-abs(tx)*HALF_WELL,max(a[0],b[0])+abs(tx)*HALF_WELL,
            min(a[1],b[1])-abs(tz)*HALF_WELL,max(a[1],b[1])+abs(tz)*HALF_WELL)

def loft_well(loft):
    x,z=loft["stairFrom"];nx,nz=loft["normal"]
    b=loft["stairTo"]
    return _well((x+nx*.9,z+nz*.9),(b[0]-nx*.8,b[1]-nz*.8),(nx,nz))

def storey_well(data,floor):
    a,b=flight(data,floor["surface"])
    nx,nz=floor["normal"]
    sign=1 if (b[0]-a[0])*nx+(b[1]-a[1])*nz>0 else -1
    return _well(a,(b[0]+nx*sign*.4,b[1]+nz*sign*.4),(nx,nz))
def flight(data,surface):
    links=[l for l in data["links"] if l["to"]==surface and l["kind"]=="climb"]
    if len(links)!=1 or len(links[0]["path"])!=4:
        raise ValueError("Expected one stair link with foot, rim and exit")
    return links[0]["path"][1:3]
