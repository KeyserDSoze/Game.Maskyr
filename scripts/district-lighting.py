"""Presentation settings for the district's local lanterns."""

VERSION=5

def lantern(feature):
    if feature=="street-light":
        return {"units":"Lumens","intensity":800.0,"radius":270.0,"color":(255,216,169),"shadows":True}
    if feature not in ("interior-light","loft-light"):
        raise ValueError("Unknown lantern")
    loft=feature=="loft-light"
    return {"units":"Lumens","intensity":450.0 if loft else 700.0,"radius":190.0 if loft else 240.0,
        "color":(255,216,169),"shadows":True}

def source_position(part):
    """Place shadowed sources below opaque indoor fixtures."""
    x,z,h=part['center']
    if part['feature']=='street-light':return [x,z,h]
    if part['feature'] not in ('interior-light','loft-light'):
        raise ValueError('Unknown lantern')
    return [x,z,h-part['size'][2]/2-.12]
