"""Presentation settings for the district's local lanterns."""
VERSION=2

def lantern(feature):
    if feature=="street-light":
        return {"intensity":220.0,"radius":550.0,"color":(255,195,135),"shadows":False}
    if feature not in ("interior-light","loft-light"):
        raise ValueError("Unknown lantern")
    loft=feature=="loft-light"
    return {"intensity":120.0 if loft else 180.0,"radius":280.0 if loft else 450.0,
        "color":(255,195,135),"shadows":not loft}
