"""Primitive shapes and local frames for the Piazza del Pavone dressing (#317).

Coordinates are metres: x east, y north (the layout's z), z up. Rotations are Unreal
(pitch, yaw, roll) degrees. Nothing here collides: the C# layout owns every collision.
"""
import math


def chance(*key):
    """A stable small random number for a place, the same on every run and machine."""
    value=2166136261
    for part in key:
        for byte in str(part).encode("utf-8"):
            value=((value^byte)*16777619)&0xffffffff
    return value


def pick(options,*key):
    return options[chance(*key)%len(options)]


class Canvas:
    def __init__(self):
        self.parts=[]
        self.lights=[]
        self.models=[]

    def add(self,shape,center,size,tone,rotation=(0,0,0),shadow=True,feature=""):
        # Small things cast no shadow and are dropped at a distance: there are tens of thousands of them.
        largest=max(size)
        cull=4500 if largest<.3 else 9000 if largest<1. else 0
        self.parts.append({"shape":shape,"center":[round(float(v),4) for v in center],"size":[round(float(v),4) for v in size],
                           "tone":tone,"rotation":[round(float(v),3) for v in rotation],"shadow":shadow and largest>=.3,
                           "cull":cull,"feature":feature,"collision":False})

    def box(self,center,size,tone,rotation=(0,0,0),shadow=True,feature=""):
        self.add("Cube",center,size,tone,rotation,shadow,feature)

    def slab(self,x0,x1,y0,y1,top,thickness,tone,feature=""):
        """A flat surface lying on something, without a shadow of its own."""
        if x1-x0>.01 and y1-y0>.01:
            self.box(((x0+x1)/2,(y0+y1)/2,top-thickness/2),(x1-x0,y1-y0,thickness),tone,shadow=False,feature=feature)

    def rod(self,a,b,thickness,tone,shadow=True,feature=""):
        """A round bar between any two points."""
        dx,dy,dz=(b[i]-a[i] for i in range(3))
        length=math.sqrt(dx*dx+dy*dy+dz*dz)
        if length<.01:return
        tilt=math.degrees(math.acos(max(-1.,min(1.,dz/length))))
        heading=math.degrees(math.atan2(dy,dx)) if abs(dx)+abs(dy)>1e-6 else 0.
        self.add("Cylinder",[(a[i]+b[i])/2 for i in range(3)],(thickness,thickness,length),tone,(-tilt,heading,0),shadow,feature)

    def light(self,position,color,lumens,radius,feature):
        self.lights.append({"position":[round(float(v),3) for v in position],"color":list(color),
                            "lumens":round(float(lumens),1),"radius":round(float(radius),1),"feature":feature})


class Frame:
    """A piece of furniture's own axes: u to its right, v out of its front, w up from its foot."""

    def __init__(self,canvas,x,y,base,face,feature):
        self.canvas,self.x,self.y,self.base,self.feature=canvas,x,y,base,feature
        fx,fy=face
        self.front=(float(fx),float(fy))
        self.right=(float(fy),float(-fx))
        self.yaw=math.degrees(math.atan2(fy,fx))

    def at(self,u,v,w):
        return (self.x+self.right[0]*u+self.front[0]*v,self.y+self.right[1]*u+self.front[1]*v,self.base+w)

    def _size(self,du,dv,dw):
        return (abs(self.right[0])*du+abs(self.front[0])*dv,abs(self.right[1])*du+abs(self.front[1])*dv,dw)

    def box(self,u,v,w,du,dv,dw,tone,shadow=True):
        self.canvas.box(self.at(u,v,w),self._size(du,dv,dw),tone,shadow=shadow,feature=self.feature)

    def cyl(self,u,v,w,diameter,height,tone,shadow=True):
        self.canvas.add("Cylinder",self.at(u,v,w),(diameter,diameter,height),tone,shadow=shadow,feature=self.feature)

    def ball(self,u,v,w,du,dv,dw,tone,shadow=True):
        self.canvas.add("Sphere",self.at(u,v,w),self._size(du,dv,dw),tone,shadow=shadow,feature=self.feature)

    def cone(self,u,v,w,diameter,height,tone,shadow=True):
        self.canvas.add("Cone",self.at(u,v,w),(diameter,diameter,height),tone,shadow=shadow,feature=self.feature)

    def rod(self,a,b,thickness,tone,shadow=True):
        self.canvas.rod(self.at(*a),self.at(*b),thickness,tone,shadow,self.feature)

    def tilted(self,u,v,w,du,dv,dw,pitch,tone):
        """A board tipped about the right-hand axis: a negative pitch lowers its front edge."""
        self.canvas.box(self.at(u,v,w),(dv,du,dw),tone,rotation=(pitch,self.yaw,0),feature=self.feature)
