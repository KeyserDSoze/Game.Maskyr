"""Presentation settings for daylight and period flames, and the scene's light roster."""
import runpy
from pathlib import Path

VERSION=11
# Lights fade out beyond this distance to bound their cost (centimetres).
DRAW_DISTANCE=3500
FADE_RANGE=500
# Daylight is neutral warm; flames sit near 1900 K.
DAY=(255,224,184)
FLAME=(255,147,41)
EMBER=(255,121,35)

def _flame(intensity,radius,color=FLAME):
    return {"units":"Lumens","intensity":float(intensity),"radius":float(radius),"color":color,"shadows":True}

def _opening(intensity,radius,width,height):
    return dict(_flame(intensity,radius,DAY),width=width,height=height,barn=75.0)

PRESETS={
    "window-light":_opening(650,1100,1.0,1.55),
    "pane-light":_opening(450,700,.9,1.1),
    "door-light":_opening(900,1000,2.0,2.2),
    "hearth":_flame(550,750,EMBER),
    "lumiera":_flame(420,800),
    "lamp":_flame(220,650),
    "candle":_flame(150,450),
    "tabernacle":_flame(90,350),
    "devotion":_flame(60,250),
}

def unreal_color(factory,rgb):
    """Unreal Python Color takes BGRA positional arguments."""
    r,g,b=rgb
    return factory(r=r,g=g,b=b,a=255)

def lantern(feature):
    if feature not in PRESETS:raise ValueError("Unknown light")
    return dict(PRESETS[feature])

def scene_lights(data,street=()):
    """Every local light in the district: daylight openings, period flames and the street lamps."""
    here=Path(__file__).parent
    daylight=runpy.run_path(str(here/"district-daylight.py"))["lights"](data)
    flames=runpy.run_path(str(here/"district-flames.py"))["plan"](data)["lights"]
    return daylight+flames+list(street)
