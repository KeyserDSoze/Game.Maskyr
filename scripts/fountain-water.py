"""Original periodic normal map for the district fountain, in tangent space."""
import math
from pathlib import Path
import runpy

SIZE=256

def height(x,y):
    a=math.tau*x/SIZE;b=math.tau*y/SIZE
    return (.30*math.sin(4*a+2*b)+.19*math.sin(3*b-a)
        +.10*math.cos(9*a-5*b)+.055*math.sin(13*b+7*a))

def normal(x,y):
    dx=(height(x+1,y)-height(x-1,y))*2.2
    dy=(height(x,y+1)-height(x,y-1))*2.2
    length=math.sqrt(1+dx*dx+dy*dy)
    return tuple(round((v/length*.5+.5)*255) for v in (-dx,-dy,1))

def prepare(directory):
    surface=runpy.run_path(str(Path(__file__).with_name("district-surfaces.py")))
    chunk=surface["chunk"];struct=surface["struct"];zlib=surface["zlib"]
    path=directory/"T_Fountain1_Normal.png"
    raw=b"".join(b"\0"+bytes(v for x in range(SIZE) for v in normal(x,y)) for y in range(SIZE))
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",SIZE,SIZE,8,2,0,0,0))
        +chunk(b"IDAT",zlib.compress(raw,9))+chunk(b"IEND",b""))
    return path
