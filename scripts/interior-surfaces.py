"""Original terracotta floor maps: bricks laid herringbone, as in Florentine houses."""
import math
from pathlib import Path
import runpy

SIZE=256
# A brick is two cells long and one wide; the pattern repeats every four cells.
CELLS=4
CELL=SIZE//CELLS
JOINT=2
# One repeat covers this much floor, giving bricks of 30 by 15 centimetres.
PERIOD_CM=60
CHANNELS=("Color","Normal","Roughness")

def brick(x,y):
    """The brick covering a pixel, as its origin cell and the pixel inside it."""
    x%=SIZE;y%=SIZE
    i,j=x//CELL,y//CELL;u,v=x%CELL,y%CELL
    part=(i-j)%4
    if part==0:return (i,j),u,v,2*CELL,CELL
    if part==1:return ((i-1)%CELLS,j),u+CELL,v,2*CELL,CELL
    if part==3:return (i,j),u,v,CELL,2*CELL
    return (i,(j-1)%CELLS),u,v+CELL,CELL,2*CELL

def height(x,y):
    origin,u,v,width,depth=brick(x,y)
    edge=min(u,width-1-u,v,depth-1-v)
    if edge<JOINT:return 0.
    wear=.05*math.sin(math.tau*(x*3+y*5)/SIZE)+.03*math.cos(math.tau*(x*11-y*7)/SIZE)
    return min(1.,(edge-JOINT+1)/5)*(.8+wear)

def sample(channel,x,y):
    h=height(x,y)
    if channel=="Normal":
        dx=(height(x+1,y)-height(x-1,y))*1.2
        dy=(height(x,y+1)-height(x,y-1))*1.2
        length=math.sqrt(1+dx*dx+dy*dy)
        return tuple(round((v/length*.5+.5)*255) for v in (-dx,-dy,1))
    if channel=="Roughness":
        return (round(235-25*h),)*3
    if channel=="Color":
        if h==0.:return (150,128,104)
        (i,j),*_=brick(x,y)
        fired=(.9,1.,.82,1.08,.95,1.04,.87)[(i*3+j*5)%7]
        return tuple(min(255,round(c*fired*(.82+.22*h))) for c in (176,94,62))
    raise ValueError("Unknown floor channel")

def prepare(directory):
    surface=runpy.run_path(str(Path(__file__).with_name("district-surfaces.py")))
    chunk=surface["chunk"];struct=surface["struct"];zlib=surface["zlib"]
    files={}
    for channel in CHANNELS:
        path=directory/("T_Interior1_Cotto"+channel+".png")
        raw=b"".join(b"\0"+bytes(v for x in range(SIZE) for v in sample(channel,x,y)) for y in range(SIZE))
        path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",SIZE,SIZE,8,2,0,0,0))
            +chunk(b"IDAT",zlib.compress(raw,9))+chunk(b"IEND",b""))
        files["Cotto"+channel]=path
    return files
