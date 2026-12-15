"""Original periodic surface textures; no third-party inputs."""
import math
import struct
import zlib
from pathlib import Path
SIZE=256
TAU=math.tau
KINDS=("Limestone","Timber","Textile")

def height(kind,x,y):
    a=TAU*(x%SIZE)/SIZE;b=TAU*(y%SIZE)/SIZE
    if kind=="Limestone":
        return .34*math.sin(3*a+5*b)+.16*math.cos(17*a-11*b)+.09*math.sin(49*a+31*b)+.06*math.cos(73*a-53*b)
    if kind=="Timber":
        grain=17*a+1.6*math.sin(2*b)+.6*math.sin(5*b+a)
        return .42*math.sin(grain)+.12*math.sin(2*grain)+.12*math.cos(53*a+3*b)+.08*math.sin(97*a+5*b)
    if kind=="Textile":
        return .24*math.cos(32*a)*math.cos(32*b)+.12*math.cos(64*a)+.12*math.cos(64*b)+.045*math.sin(3*a+2*b)
    raise ValueError("Unknown material family")
def byte(v):return round(max(0,min(255,v)))
def normal(kind,x,y):
    dx=(height(kind,x+1,y)-height(kind,x-1,y))*.72
    dy=(height(kind,x,y+1)-height(kind,x,y-1))*.72
    n=math.sqrt(1+dx*dx+dy*dy)
    return tuple(byte((v/n*.5+.5)*255) for v in (-dx,-dy,1))
def chunk(name,data):return struct.pack(">I",len(data))+name+data+struct.pack(">I",zlib.crc32(name+data)&0xffffffff)
def png(path,sample):
    raw=b"".join(b"\x00"+bytes(c for x in range(SIZE) for c in sample(x,y)) for y in range(SIZE))
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",SIZE,SIZE,8,2,0,0,0))+chunk(b"IDAT",zlib.compress(raw,9))+chunk(b"IEND",b""))
def generate(directory):
    directory=Path(directory);directory.mkdir(parents=True,exist_ok=True)
    files={}
    for kind in KINDS:
        for channel in ("Color","Normal","Roughness"):
            name="T_Art2_"+kind+channel
            path=directory/(name+".png")
            if channel=="Normal":sample=lambda x,y:normal(kind,x,y)
            elif channel=="Color":sample=lambda x,y:(byte(215+45*height(kind,x,y)),)*3
            else:sample=lambda x,y:(byte((190 if kind=="Timber" else 224)+36*height(kind,x,y)),)*3
            png(path,sample);files[name]=path
    return files
