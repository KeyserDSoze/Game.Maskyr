"""Presentation settings for the district's local lanterns."""

VERSION=4

def lantern(feature):
    if feature=="street-light":
        return {"units":"Lumens","intensity":950.0,"radius":320.0,"color":(255,209,155),"shadows":True}
    if feature not in ("interior-light","loft-light"):
        raise ValueError("Unknown lantern")
    loft=feature=="loft-light"
    return {"units":"Lumens","intensity":650.0 if loft else 900.0,"radius":240.0 if loft else 300.0,
        "color":(255,209,155),"shadows":not loft}

def source_position(part):
    """Place shadowed sources below opaque indoor fixtures."""
    x,z,h=part['center']
    if part['feature']=='street-light':return [x,z,h]
    if part['feature'] not in ('interior-light','loft-light'):
        raise ValueError('Unknown lantern')
    return [x,z,h-part['size'][2]/2-.12]
