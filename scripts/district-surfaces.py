"""Original district PBR maps and opt-in, locally supplied CC0 texture packs."""
import hashlib
import json
import math
from pathlib import Path
import re
import struct
from urllib.parse import urlparse
import zlib

SIZE=256
KINDS=("Masonry","Paving","Roofing")
CHANNELS=("Color","Normal","Roughness")
KEYS=tuple(k+c for k in KINDS for c in CHANNELS)

def grain(x,y):
    a=math.tau*x/SIZE;b=math.tau*y/SIZE
    return .045*math.sin(13*a+7*b)+.025*math.cos(37*a-29*b)+.012*math.sin(61*a+53*b)

def height(kind,x,y):
    x%=SIZE;y%=SIZE
    if kind=="Masonry":
        w,h=64,32
    elif kind=="Paving":
        w,h=32,32
    elif kind=="Roofing":
        w,h=32,16
    else:
        raise ValueError("Unknown district material")
    row=int(y//h);u=(x+(row%2)*w/2)%w;v=y%h
    edge=min(u,w-u,v,h-v)
    bevel=min(1.,edge/(3. if kind=="Masonry" else 4.))
    bevel=bevel*bevel*(3-2*bevel)
    stone=.05*math.sin(math.tau*(int((x+(row%2)*w/2)%SIZE//w)*3+row*5)/8)
    return -.24+.55*bevel+bevel*(stone+grain(x,y))

def byte(v):return round(max(0,min(255,v)))

def sample(kind,channel,x,y):
    h=height(kind,x,y)
    if channel=="Normal":
        dx=(height(kind,x+1,y)-height(kind,x-1,y))*1.6
        dy=(height(kind,x,y+1)-height(kind,x,y-1))*1.6
        n=math.sqrt(1+dx*dx+dy*dy)
        return tuple(byte((v/n*.5+.5)*255) for v in (-dx,-dy,1))
    if channel=="Roughness":
        return (byte(224-30*h),)*3
    base=(173,161,142) if kind=="Masonry" else (145,140,130) if kind=="Paving" else (139,63,42)
    return tuple(byte(c*(.77+.68*h)) for c in base)

def chunk(tag,data):
    return struct.pack(">I",len(data))+tag+data+struct.pack(">I",zlib.crc32(tag+data)&0xffffffff)

def png(path,kind,channel):
    raw=b"".join(b"\0"+bytes(v for x in range(SIZE) for v in sample(kind,channel,x,y)) for y in range(SIZE))
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",SIZE,SIZE,8,2,0,0,0))
                     +chunk(b"IDAT",zlib.compress(raw,9))+chunk(b"IEND",b""))

def surface_plan(index,size):
    """Approximate two-metre repeat on the longest visible dimension of a box."""
    if type(index) is not int or not 0<=index<33 or len(size)!=3 or not all(
        type(n) in (float,int) and math.isfinite(n) and 0<n<=100 for n in size):
        raise ValueError("Invalid canonical surface")
    return ("Paving" if index==0 else "Roofing" if index>=5 and size[2]<=.21 else "Masonry",
            max(1.,round(max(size)/2,2)))

def https(value):
    if not isinstance(value,str):return False
    url=urlparse(value)
    return url.scheme=="https" and bool(url.hostname) and not url.username and not url.password

def inspect_png(raw):
    if len(raw)<33 or raw[:8]!=b"\x89PNG\r\n\x1a\n" or raw[8:16]!=b"\x00\x00\x00\rIHDR":
        raise ValueError("Expected PNG")
    w,h,depth,color,compression,filtering,interlace=struct.unpack(">IIBBBBB",raw[16:29])
    if w!=h or w not in (256,512,1024,2048) or depth!=8 or color not in (2,6) or any((compression,filtering,interlace)):
        raise ValueError("Expected square RGB/RGBA 8-bit non-interlaced PNG, 256–2048px")
    offset=8;image=[]
    while offset<len(raw):
        if offset+12>len(raw):raise ValueError("Truncated PNG")
        n=struct.unpack_from(">I",raw,offset)[0];end=offset+12+n
        if end>len(raw):raise ValueError("Truncated PNG chunk")
        tag=raw[offset+4:offset+8];data=raw[offset+8:end-4]
        if zlib.crc32(tag+data)&0xffffffff!=struct.unpack_from(">I",raw,end-4)[0]:
            raise ValueError("PNG CRC mismatch")
        if tag==b"IDAT":image.append(data)
        if tag==b"IEND":
            if n or end!=len(raw) or not image:raise ValueError("Invalid PNG end")
            expected=h*(1+w*(3 if color==2 else 4))
            try:
                decoder=zlib.decompressobj();pixels=decoder.decompress(b"".join(image),expected+1)
            except zlib.error as exc:raise ValueError("Invalid PNG pixels") from exc
            if len(pixels)!=expected or not decoder.eof or decoder.unused_data:
                raise ValueError("Invalid PNG pixel size")
            return w
        offset=end
    raise ValueError("Missing PNG end")

def local_pack(manifest):
    manifest=Path(manifest)
    if manifest.stat().st_size>64*1024:raise ValueError("Oversized manifest")
    doc=json.loads(manifest.read_text(encoding="utf-8-sig"))
    if not isinstance(doc,dict) or set(doc)!={"version","license","author","source","licenseEvidence","files"} or type(doc["version"]) is not int or doc["version"]!=1 or doc["license"]!="CC0-1.0":
        raise ValueError("CC0-1.0 manifest required")
    if not isinstance(doc["author"],str) or not doc["author"].strip() or not all(https(doc[k]) for k in ("source","licenseEvidence")):
        raise ValueError("Missing author/source/license evidence")
    if not isinstance(doc["files"],dict) or set(doc["files"])!=set(KEYS):
        raise ValueError("All district material channels required")
    payload={};sizes={}
    for key in KEYS:
        e=doc["files"][key]
        if not isinstance(e,dict) or set(e)!={"file","sha256"} or not isinstance(e["file"],str) or not re.fullmatch(r"[A-Za-z0-9_-]+\.png",e["file"]) or not isinstance(e["sha256"],str) or not re.fullmatch(r"[a-f0-9]{64}",e["sha256"]):
            raise ValueError("Invalid local texture entry")
        path=manifest.parent/e["file"]
        if path.is_symlink() or not path.is_file() or path.stat().st_size>24*1024*1024:
            raise ValueError("Invalid local texture file")
        raw=path.read_bytes()
        if hashlib.sha256(raw).hexdigest()!=e["sha256"]:raise ValueError("Texture hash mismatch: "+key)
        sizes[key]=inspect_png(raw);payload[key]=raw
    for kind in KINDS:
        if len({sizes[kind+c] for c in CHANNELS})!=1:raise ValueError("Channel dimensions mismatch")
    evidence={k:doc[k] for k in ("license","author","source","licenseEvidence")}
    return payload,evidence

def prepare(directory,manifest=None):
    directory=Path(directory)
    if manifest is not None:
        payload,evidence=local_pack(manifest)
        directory.mkdir(parents=True,exist_ok=True)
        for key,raw in payload.items():(directory/(key+".png")).write_bytes(raw)
        evidence["origin"]="local-cc0"
    else:
        directory.mkdir(parents=True,exist_ok=True)
        for kind in KINDS:
            for channel in CHANNELS:png(directory/(kind+channel+".png"),kind,channel)
        evidence={"origin":"original","author":"Maskyr"}
    files={key:directory/(key+".png") for key in KEYS}
    evidence["sha256"]={key:hashlib.sha256(path.read_bytes()).hexdigest() for key,path in files.items()}
    evidence["packId"]=hashlib.sha256(json.dumps(evidence["sha256"],sort_keys=True).encode()).hexdigest()[:16]
    return files,evidence
