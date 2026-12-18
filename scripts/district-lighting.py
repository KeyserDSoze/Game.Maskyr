"""Presentation settings for the district's local lanterns."""
VERSION=1

def lantern(feature):
    if feature not in ("interior-light","loft-light"):
        raise ValueError("Unknown lantern")
    loft=feature=="loft-light"
    return {"intensity":120.0 if loft else 180.0,"radius":280.0 if loft else 450.0,
        "color":(255,195,135),"shadows":not loft}
