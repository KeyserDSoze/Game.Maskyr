"""Original deterministic tileable 128px surface detail maps, stdlib-only PNG."""
import math
from pathlib import Path
import struct
import zlib

SIZE=128
TAU=2*math.pi

def height(x,y):
    a=TAU*(x%SIZE)/SIZE
    b=TAU*(y%SIZE)/SIZE
    return (.55*math.sin(5*a+3*b)+.24*math.cos(13*a-7*b)+
            .13*math.sin(31*a+19*b)+.08*math.cos(43*a-37*b))

def byte(value):
    return round(max(0,min(255,value)))

def normal(x,y):
    dx=(height(x+1,y)-height(x-1,y))*.65
    dy=(height(x,y+1)-height(x,y-1))*.65
    length=math.sqrt(dx*dx+dy*dy+1)
    return tuple(byte((v/length*.5+.5)*255) for v in (-dx,-dy,1))

def chunk(name,data):
    return struct.pack(">I",len(data))+name+data+struct.pack(">I",zlib.crc32(name+data)&0xffffffff)

def png(path,sample):
    raw=b"".join(b"\x00"+bytes(c for x in range(SIZE) for c in sample(x,y)) for y in range(SIZE))
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+
        chunk(b"IHDR",struct.pack(">IIBBBBB",SIZE,SIZE,8,2,0,0,0))+
        chunk(b"IDAT",zlib.compress(raw,9))+chunk(b"IEND",b""))

def generate(directory):
    directory=Path(directory);directory.mkdir(parents=True,exist_ok=True)
    maps={"DetailColor":lambda x,y:(byte(218+height(x,y)*28),)*3,
          "DetailRoughness":lambda x,y:(byte(210+height(x,y)*31),)*3,
          "DetailNormal":normal}
    files={}
    for name,sample in maps.items():
        path=directory/(name+".png");png(path,sample);files[name]=path
    return files
