"""Presentation settings for the district's local lanterns and window daylight."""
import math

VERSION=10

def unreal_color(factory,rgb):
    """Unreal Python Color takes BGRA positional arguments."""
    r,g,b=rgb
    return factory(r=r,g=g,b=b,a=255)

def lantern(feature):
    # Daylight from a tall shuttered window, and from a small barred ground-floor one.
    if feature=="window-light":
        return {"units":"Lumens","intensity":1100.0,"radius":600.0,"color":(255,224,184),"shadows":True,
            "width":1.4,"height":1.9,"barn":70.0}
    if feature=="pane-light":
        return {"units":"Lumens","intensity":600.0,"radius":450.0,"color":(255,224,184),"shadows":True,
            "width":.9,"height":1.1,"barn":70.0}
    if feature=="street-light":
        return {"units":"Lumens","intensity":600.0,"radius":270.0,"color":(255,151,61),"shadows":True}
    if feature not in ("interior-light","loft-light"):
        raise ValueError("Unknown lantern")
    loft=feature=="loft-light"
    return {"units":"Lumens","intensity":300.0 if loft else 450.0,"radius":190.0 if loft else 240.0,
        "color":(255,151,61),"shadows":True}

def source_position(part):
    """Place shadowed sources below opaque indoor fixtures."""
    x,z,h=part['center']
    if part['feature']=='street-light':return [x,z,h]
    if part['feature'] not in ('interior-light','loft-light'):
        raise ValueError('Unknown lantern')
    return [x,z,h-part['size'][2]/2-.12]

def window_lights(data):
    """One daylight source just inside every window, aimed down into the room."""
    def light(feature,opening,height,depth):
        nx,nz=opening["normal"]
        return {"feature":feature,"position":[opening["x"]-nx*depth,opening["z"]-nz*depth,height],
            "yaw":math.degrees(math.atan2(-nz,-nx)),"pitch":-28.0}
    # The noble house has 0.2 m walls; the residential lofts have 0.6 m ones.
    palazzo={i for i,b in enumerate(data["buildings"]) if b["kind"]=="palazzo"}
    lights=[light("window-light",w,w["floor"]+1.95,.35 if w["block"] in palazzo else .75) for w in data.get("windows",[])]
    lights+=[light("pane-light",p,p["sill"]+p["height"]/2,.35) for p in data.get("palazzo",{}).get("panes",[])]
    return lights
