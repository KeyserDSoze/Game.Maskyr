"""Unpack the EXT_meshopt_compression buffers of a binary glTF, which Blender 4 cannot read.

Only what animation files use is handled: the vertex codec, version 0, with its
exponential and quaternion filters. Anything else is refused rather than guessed.
"""
import json
import math
import struct

GROUP=16


def _groups(data,at,size):
    """One byte column: `size` bytes stored as groups of sixteen, each 0, 2, 4 or 8 bits wide."""
    header=at
    at+=(size//GROUP+3)//4
    out=bytearray(size)
    for group in range(size//GROUP):
        code=(data[header+group//4]>>(group%4*2))&3
        start=group*GROUP
        if code==0:continue
        if code==3:
            out[start:start+GROUP]=data[at:at+GROUP]
            at+=GROUP
            continue
        bits=2 if code==1 else 4
        escape=(1<<bits)-1
        more=at+GROUP*bits//8
        for k in range(GROUP):
            value=(data[at+k*bits//8]>>(8-bits-k*bits%8))&escape
            if value==escape:
                value=data[more]
                more+=1
            out[start+k]=value
        at=more
    return out,at


def vertices(data,count,stride):
    """Decode `count` vertices of `stride` bytes."""
    if not data or data[0]!=0xa0:raise ValueError("Only version 0 of the vertex codec is supported")
    if not 0<stride<=256 or stride%4:raise ValueError("Unsupported vertex stride")
    block=min(256,(8192//stride)&~(GROUP-1))
    last=bytearray(data[len(data)-stride:])
    out=bytearray(count*stride)
    at=1
    for first in range(0,count,block):
        number=min(block,count-first)
        size=(number+GROUP-1)//GROUP*GROUP
        for column in range(stride):
            deltas,at=_groups(data,at,size)
            value=last[column]
            for k in range(number):
                delta=deltas[k]
                value=(value+((delta>>1)^-(delta&1)))&255
                out[(first+k)*stride+column]=value
        last=out[(first+number-1)*stride:(first+number)*stride]
    if len(data)-at!=max(32,stride):raise ValueError("Vertex stream has the wrong length")
    return bytes(out)


def exponential(data):
    """Each word is an 8 bit exponent and a 24 bit mantissa of one float."""
    words=len(data)//4
    out=[]
    for value in struct.unpack("<%di"%words,data):
        exponent=value>>24
        mantissa=((value&0xffffff)^0x800000)-0x800000
        out.append(math.ldexp(mantissa,exponent))
    return struct.pack("<%df"%words,*out)


def quaternions(data):
    """Three components and, in the fourth, the scale and which component was left out."""
    values=struct.unpack("<%dh"%(len(data)//2),data)
    out=[0]*len(values)
    for start in range(0,len(values),4):
        x,y,z,last=values[start:start+4]
        scale=1/math.sqrt(2)/(last|3)
        x,y,z=x*scale,y*scale,z*scale
        w=math.sqrt(max(0.,1-x*x-y*y-z*z))
        largest=last&3
        for offset,component in enumerate((w,x,y,z)):
            out[start+(largest+offset)%4]=int(component*32767+(.5 if component>=0 else -.5))
    return struct.pack("<%dh"%len(out),*out)


FILTERS={"NONE":lambda data:data,"EXPONENTIAL":exponential,"QUATERNION":quaternions}


def unpack(glb):
    """The same binary glTF with every compressed buffer view written out plain."""
    magic,version,length=struct.unpack_from("<4sII",glb,0)
    if magic!=b"glTF" or version!=2 or length!=len(glb):raise ValueError("Not a binary glTF 2")
    size=struct.unpack_from("<I",glb,12)[0]
    document=json.loads(glb[20:20+size])
    packed=glb[28+size:] if len(glb)>20+size else b""
    plain=bytearray()
    for view in document.get("bufferViews",[]):
        extension=view.get("extensions",{}).pop("EXT_meshopt_compression",None)
        if extension:
            if extension["mode"]!="ATTRIBUTES" or extension.get("filter","NONE") not in FILTERS:
                raise ValueError("Unsupported compression: "+extension["mode"])
            start=extension.get("byteOffset",0)
            raw=vertices(packed[start:start+extension["byteLength"]],extension["count"],extension["byteStride"])
            data=FILTERS[extension.get("filter","NONE")](raw)
        else:
            if view.get("buffer",0)!=0:raise ValueError("Unexpected second buffer")
            start=view.get("byteOffset",0)
            data=packed[start:start+view["byteLength"]]
        if len(data)!=view["byteLength"]:raise ValueError("Buffer view has the wrong length")
        while len(plain)%4:plain.append(0)
        view.update({"buffer":0,"byteOffset":len(plain)})
        if not view.get("extensions"):view.pop("extensions",None)
        plain+=data
    while len(plain)%4:plain.append(0)
    document["buffers"]=[{"byteLength":len(plain)}]
    for key in ("extensionsUsed","extensionsRequired"):
        left=[name for name in document.get(key,[]) if name!="EXT_meshopt_compression"]
        if left:document[key]=left
        else:document.pop(key,None)
    text=json.dumps(document,separators=(",",":")).encode("utf-8")
    text+=b" "*(-len(text)%4)
    return b"".join((struct.pack("<4sII",b"glTF",2,28+len(text)+len(plain)),
                     struct.pack("<I4s",len(text),b"JSON"),text,
                     struct.pack("<I4s",len(plain),b"BIN\0"),bytes(plain)))
