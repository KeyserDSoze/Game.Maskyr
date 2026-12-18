"""Original seamless lime plaster maps for the district facades."""
import math
from pathlib import Path
import runpy

SIZE=256
CHANNELS=("Color","Normal","Roughness")

def height(x,y):
    a=math.tau*x/SIZE;b=math.tau*y/SIZE
    return (.22*math.sin(3*a+2*b)*math.cos(2*a-3*b)
        +.08*math.sin(11*a-7*b)+.035*math.cos(29*a+23*b)+.018*math.sin(61*a-47*b))

def sample(channel,x,y):
    h=height(x,y)
    if channel=="Normal":
        dx=(height(x+1,y)-height(x-1,y))*1.4
        dy=(height(x,y+1)-height(x,y-1))*1.4
        length=math.sqrt(1+dx*dx+dy*dy)
        return tuple(round((v/length*.5+.5)*255) for v in (-dx,-dy,1))
    if channel=="Roughness":
        return (round(224+18*h),)*3
    if channel=="Color":
        return tuple(round(c+14*h) for c in (229,225,218))
    raise ValueError("Unknown plaster channel")

def prepare(directory):
    surface=runpy.run_path(str(Path(__file__).with_name("district-surfaces.py")))
    chunk=surface["chunk"];struct=surface["struct"];zlib=surface["zlib"]
    files={}
    for channel in CHANNELS:
        path=directory/("T_Facade1_Plaster"+channel+".png")
        raw=b"".join(b"\0"+bytes(v for x in range(SIZE) for v in sample(channel,x,y)) for y in range(SIZE))
        path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",SIZE,SIZE,8,2,0,0,0))
            +chunk(b"IDAT",zlib.compress(raw,9))+chunk(b"IEND",b""))
        files["Plaster"+channel]=path
    return files
