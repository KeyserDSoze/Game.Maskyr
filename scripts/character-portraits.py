"""Small deterministic front portraits from the original glTF rest meshes.
Not an Unreal renderer: a software orthographic shaded portrait for target identification.
"""
import base64
import json
import math
from pathlib import Path
import struct
import zlib

ROOT=Path(__file__).resolve().parents[1]
NAMES=("noble","alchemist","mercenary","phantom","merchant","scholar","artisan","pilgrim")
WIDTH,HEIGHT=160,192

def chunk(name,data):return struct.pack(">I",len(data))+name+data+struct.pack(">I",zlib.crc32(name+data)&0xffffffff)
def encode(pixels):
    raw=b"".join(b"\x00"+bytes(pixels[y*WIDTH*3:(y+1)*WIDTH*3]) for y in range(HEIGHT))
    return b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",WIDTH,HEIGHT,8,2,0,0,0))+chunk(b"IDAT",zlib.compress(raw,9))+chunk(b"IEND",b"")
def render(name):
    if name not in NAMES:raise ValueError("Unknown appearance")
    doc=json.loads((ROOT/"art/characters"/(name+".gltf")).read_text())
    raw=base64.b64decode(doc["buffers"][0]["uri"].split(",",1)[1],validate=True)
    def read(index,components,fmt):
        a=doc["accessors"][index];view=doc["bufferViews"][a["bufferView"]]
        offset=view.get("byteOffset",0)+a.get("byteOffset",0)
        record=struct.Struct("<"+fmt*components)
        return [record.unpack_from(raw,offset+i*record.size) for i in range(a["count"])]
    pixels=bytearray(WIDTH*HEIGHT*3);depth=[-math.inf]*(WIDTH*HEIGHT)
    for y in range(HEIGHT):
        for x in range(WIDTH):
            i=(y*WIDTH+x)*3
            glow=max(0.,1.-math.hypot((x-WIDTH/2)/WIDTH,(y-HEIGHT*.43)/HEIGHT)*1.8)
            pixels[i:i+3]=bytes((round(24+15*glow),round(28+15*glow),round(29+12*glow)))
    def project(p):
        return (WIDTH/2+p[0]*264,(2.065-p[1])*264+5,p[2])
    def illumination(n):
        return .43+.57*max(0.,-.35*n[0]+.48*n[1]+.805*n[2])
    def edge(a,b,x,y):
        return (x-a[0])*(b[1]-a[1])-(y-a[1])*(b[0]-a[0])
    for primitive in doc["meshes"][0]["primitives"]:
        attributes=primitive["attributes"]
        pos=[project(v) for v in read(attributes["POSITION"],3,"f")]
        shades=[illumination(n) for n in read(attributes["NORMAL"],3,"f")]
        indices=read(primitive["indices"],1,"H")
        color=doc["materials"][primitive["material"]]["pbrMetallicRoughness"]["baseColorFactor"][:3]
        for j in range(0,len(indices),3):
            ia,ib,ic=(indices[j+k][0] for k in range(3));a,b,c=(pos[k] for k in (ia,ib,ic))
            area=edge(a,b,c[0],c[1])
            if abs(area)<1e-8:continue
            xmin=max(0,math.floor(min(a[0],b[0],c[0])));xmax=min(WIDTH-1,math.ceil(max(a[0],b[0],c[0])))
            ymin=max(0,math.floor(min(a[1],b[1],c[1])));ymax=min(HEIGHT-1,math.ceil(max(a[1],b[1],c[1])))
            for y in range(ymin,ymax+1):
                for x in range(xmin,xmax+1):
                    wa=edge(b,c,x+.5,y+.5)/area;wb=edge(c,a,x+.5,y+.5)/area;wc=1-wa-wb
                    if min(wa,wb,wc)<-1e-7:continue
                    z=wa*a[2]+wb*b[2]+wc*c[2];i=y*WIDTH+x
                    if z<=depth[i]:continue
                    depth[i]=z
                    shade=wa*shades[ia]+wb*shades[ib]+wc*shades[ic]
                    pixels[i*3:i*3+3]=bytes(round(255*min(1,max(0,k*shade))**(1/2.2)) for k in color)
    if sum(math.isfinite(z) for z in depth)<WIDTH*HEIGHT*.12:raise ValueError("Portrait coverage too small")
    return encode(pixels)
def generate(directory):
    directory=Path(directory);directory.mkdir(parents=True,exist_ok=True)
    files={}
    for name in NAMES:
        key="T_Look_"+name;path=directory/(key+".png");path.write_bytes(render(name));files[key]=path
    return files
if __name__=="__main__":
    import sys
    generate(sys.argv[1])
