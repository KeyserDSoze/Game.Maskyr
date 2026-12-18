"""Original metric meshes for the piazza. Coordinates are X, Y, Z in metres."""
import math

TAU=math.tau

class Mesh:
    def __init__(self):
        self.vertices=[];self.faces=[];self.smooth=[]
    def vertex(self,point):
        self.vertices.append(tuple(round(v,6) for v in point))
        return len(self.vertices)-1
    def face(self,indices,smooth=True):
        self.faces.append(tuple(indices));self.smooth.append(smooth)
    def rings(self,rings,smooth=True,closed=False):
        rows=[[self.vertex(p) for p in ring] for ring in rings]
        for j in range(len(rows) if closed else len(rows)-1):
            a,b=rows[j],rows[(j+1)%len(rows)]
            for i in range(len(a)):
                n=(i+1)%len(a)
                self.face((a[i],a[n],b[n],b[i]),smooth)
        return rows
    def lathe(self,profile,n=64,flutes=0,depth=0,scallops=0):
        if profile[0]==profile[-1]:profile=profile[:-1]
        rings=[]
        for radius,z,flute in profile:
            ring=[]
            for i in range(n):
                a=TAU*i/n
                r=radius+depth*flute*(.5+.5*math.cos(flutes*a)) if flutes else radius
                if scallops:r*=1+.018*flute*math.cos(scallops*a)
                ring.append((r*math.cos(a),r*math.sin(a),z))
            rings.append(ring)
        self.rings(rings,closed=True)
    def ellipsoid(self,center,radii,axis=(0,0,1),n=16,m=10):
        length=math.sqrt(sum(v*v for v in axis))
        w=tuple(v/length for v in axis)
        ref=(0,0,1) if abs(w[2])<.9 else (0,1,0)
        def cross(a,b):
            return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
        u=cross(ref,w);l=math.sqrt(sum(v*v for v in u));u=tuple(v/l for v in u)
        v=cross(w,u)
        rings=[]
        # Tiny end rings avoid degenerate triangles at the poles.
        for j in range(m+1):
            t=-math.pi/2+.001+(math.pi-.002)*j/m
            rings.append([tuple(center[k]+u[k]*radii[0]*math.cos(t)*math.cos(TAU*i/n)
                +v[k]*radii[1]*math.cos(t)*math.sin(TAU*i/n)+w[k]*radii[2]*math.sin(t)
                for k in range(3)) for i in range(n)])
        self.rings(rings)
    def limb(self,a,b,width):
        delta=tuple(b[i]-a[i] for i in range(3))
        length=math.sqrt(sum(v*v for v in delta))
        self.ellipsoid(tuple((a[i]+b[i])/2 for i in range(3)),(width,width,length/2+width*.45),delta)
    def data(self):
        return {"vertices":self.vertices,"faces":self.faces,"smooth":self.smooth}

def fountain():
    stone,trim=Mesh(),Mesh()
    # Broad moulded steps, with a low basin floor below the water plane.
    stone.lathe([( .001,.02,0),(2.78,.02,0),(2.78,.10,0),(2.67,.14,0),
                 (2.31,.14,0),(2.31,.24,0),(2.18,.29,0),(1.78,.29,0),
                 (1.78,.38,0),(.001,.38,0)])
    # The rim is a hollow ring. Its inside remains clear for the water surface.
    stone.lathe([(1.48,.35,0),(1.76,.35,1),(1.80,.43,1),(1.77,.52,1),
                 (1.71,.56,1),(1.72,.80,1),(1.84,.85,1),(1.85,.94,1),
                 (1.79,1.00,1),(1.49,1.00,0),(1.46,.92,0),(1.48,.35,0)],96,scallops=12)
    stone.lathe([(.001,.37,0),(.58,.37,0),(.58,.56,0),(.46,.64,0),(.40,.75,0),
                 (.36,1.02,0),(.26,1.12,1),(.23,1.92,1),(.36,2.02,0),(.43,2.10,0),
                 (.42,2.18,0),(.001,2.18,0)],96,flutes=12,depth=.038)
    stone.lathe([(.001,2.15,0),(.36,2.15,0),(.56,2.22,0),(.79,2.31,1),(.84,2.35,1),
                 (.84,2.42,1),(.72,2.42,0),(.65,2.35,0),(.001,2.32,0)],96,scallops=12)
    stone.lathe([(.001,2.32,0),(.24,2.32,0),(.24,2.49,0),(.15,2.55,0),
                 (.13,2.79,0),(.32,2.86,0),(.44,2.91,1),(.44,2.99,1),
                 (.32,3.04,0),(.001,3.04,0)],64,scallops=8)
    # Draped figure with a turned head, a raised vessel and carved folds.
    stone.lathe([(.001,3.04,0),(.24,3.04,1),(.22,3.13,1),(.16,3.37,1),
                 (.13,3.48,1),(.12,3.52,0),(.001,3.52,0)],64,flutes=10,depth=.018)
    stone.ellipsoid((0,0,3.59),(.16,.105,.23))
    stone.ellipsoid((0,0,3.80),(.052,.052,.09))
    stone.ellipsoid((.018,-.015,3.93),(.103,.091,.14),axis=(.13,0,1),n=24,m=14)
    stone.ellipsoid((.015,-.10,3.93),(.035,.035,.055),axis=(0,-1,.3))
    stone.limb((-.13,0,3.69),(-.22,-.04,3.49),.055)
    stone.limb((-.22,-.04,3.49),(-.13,-.13,3.41),.047)
    stone.limb((.13,0,3.69),(.25,-.04,3.76),.055)
    stone.limb((.25,-.04,3.76),(.25,-.06,3.93),.044)
    stone.ellipsoid((.25,-.06,3.96),(.063,.063,.085))
    stone.ellipsoid((.25,-.06,4.04),(.069,.069,.025))
    for i in range(9):
        a=TAU*i/9
        stone.ellipsoid((.018+.079*math.cos(a),.018+.069*math.sin(a),4.005),
                        (.038,.038,.045),n=10,m=6)
    # Repeated carved shell medallions on the outside of the basin.
    for i in range(12):
        a=TAU*i/12;c,s=math.cos(a),math.sin(a)
        trim.ellipsoid((1.765*c,1.765*s,.66),(.115,.15,.045),axis=(c,s,0))
        for j in (-1,0,1):
            tang=j*.052
            stone.ellipsoid((1.79*c-tang*s,1.79*s+tang*c,.67),
                            (.024,.022,.09),axis=(c*.3-j*s*.4,s*.3+j*c*.4,1),n=10,m=6)
    return stone.data(),trim.data()

def canvas():
    primary,secondary=Mesh(),Mesh()
    for panel in range(5):
        mesh=primary if panel%2==0 else secondary
        x0=-1.4+panel*.56;x1=x0+.56
        # The fabric is a thin closed shell with a shallow ridge and sag.
        def height(x,y):
            t=(y+.8)/1.6
            return 2.42+.26*math.sin(math.pi*t)-.055*math.sin(math.pi*(x-x0)/.56)**2
        layers=[]
        for dz in (0,-.018):
            rows=[]
            for j in range(9):
                y=-.8+1.6*j/8
                rows.append([mesh.vertex((x0+.56*i/4,y,height(x0+.56*i/4,y)+dz)) for i in range(5)])
            layers.append(rows)
            for j in range(8):
                for i in range(4):
                    f=(rows[j][i],rows[j][i+1],rows[j+1][i+1],rows[j+1][i])
                    mesh.face(f if dz==0 else f[::-1])
        top,bot=layers
        for j in range(8):
            for i in (0,4):mesh.face((top[j][i],bot[j][i],bot[j+1][i],top[j+1][i]),False)
        for side,j in ((-1,0),(1,8)):
            for i in range(4):mesh.face((top[j][i],top[j][i+1],bot[j][i+1],bot[j][i]),False)
            # Hanging scalloped hems on both street-facing edges.
            upper=[];lower=[]
            for i in range(9):
                t=i/8;x=x0+.56*t;y=side*.8
                upper.append(mesh.vertex((x,y,height(x,y))))
                lower.append(mesh.vertex((x,y+side*.012,2.29-.14*math.sin(math.pi*t))))
            for i in range(8):
                f=(upper[i],lower[i],lower[i+1],upper[i+1])
                mesh.face(f if side<0 else f[::-1])
    return primary.data(),secondary.data()

def arches():
    stone,glass=Mesh(),Mesh()
    def prism(mesh,outline,depth):
        # The outline is counterclockwise in the X/Z plane.
        front=[mesh.vertex((x,-depth/2,z)) for x,z in outline]
        back=[mesh.vertex((x,depth/2,z)) for x,z in outline]
        mesh.face(front,False)
        mesh.face(back[::-1],False)
        for i in range(len(front)):
            j=(i+1)%len(front)
            mesh.face((front[i],back[i],back[j],front[j]),False)
    def point(r,h,t):return (r*math.cos(t),h*math.sin(t))
    for i in range(9):
        a=math.pi*i/9+.008;b=math.pi*(i+1)/9-.008
        for j in range(4):
            t=a+(b-a)*j/4;u=a+(b-a)*(j+1)/4
            prism(stone,[point(.60,.25,t),point(.78,.46,t),
                         point(.78,.46,u),point(.60,.25,u)],.18)
    # Triangles keep the curved pane planar without relying on FBX ngon triangulation.
    for i in range(24):
        a=math.pi*i/24;b=math.pi*(i+1)/24
        prism(glass,[(0,0),point(.60,.25,a),point(.60,.25,b)],.035)
    return stone.data(),glass.data()

def window_plants():
    leaves,flowers=Mesh(),Mesh()
    def tube(mesh,a,b,r):
        delta=[b[i]-a[i] for i in range(3)]
        length=math.sqrt(sum(v*v for v in delta))
        w=[v/length for v in delta]
        ref=(0,1,0) if abs(w[1])<.9 else (1,0,0)
        def cross(x,y):return (x[1]*y[2]-x[2]*y[1],x[2]*y[0]-x[0]*y[2],x[0]*y[1]-x[1]*y[0])
        u=cross(ref,w);mag=math.sqrt(sum(v*v for v in u));u=[v/mag for v in u]
        v=cross(w,u)
        mesh.rings([[tuple(p[k]+r*(u[k]*math.cos(TAU*i/6)+v[k]*math.sin(TAU*i/6))
                           for k in range(3)) for i in range(6)] for p in (a,b)])
    def blade(base,angle,length,rise):
        dx,dy=math.cos(angle),math.sin(angle)
        layers=[]
        for dz in (0,-.004):
            rows=[]
            for j in range(6):
                t=j/5
                width=.002+.047*math.sin(math.pi*t)
                x=base[0]+dx*length*t;y=base[1]+dy*length*t
                z=base[2]+rise*t+.035*math.sin(math.pi*t)+dz
                rows.append([leaves.vertex((x-dy*width*k,y+dx*width*k,z+(.012 if k==0 else 0)*math.sin(math.pi*t)))
                             for k in (-1,0,1)])
            layers.append(rows)
            for j in range(5):
                for k in range(2):
                    f=(rows[j][k],rows[j+1][k],rows[j+1][k+1],rows[j][k+1])
                    leaves.face(f if dz==0 else f[::-1])
        top,bot=layers
        for j in range(5):
            for k in (0,2):leaves.face((top[j][k],bot[j][k],bot[j+1][k],top[j+1][k]),False)
        for j in (0,5):
            for k in range(2):leaves.face((top[j][k],top[j][k+1],bot[j][k+1],bot[j][k]),False)
    for i,x in enumerate((-.56,-.28,0,.28,.56)):
        y=(-.045,.04,0,-.04,.045)[i]
        height=(.30,.42,.35,.40,.29)[i]
        tip=(x+(.025 if i%2 else -.025),y,height)
        tube(leaves,(x,y,0),tip,.012)
        for j,t in enumerate((.28,.48,.68,.82)):
            base=tuple((x,y,0)[k]*(1-t)+tip[k]*t for k in range(3))
            angle=(i*1.7+j*2.35)
            blade(base,angle,.17 if j>1 else .21,.055 if j>1 else .075)
        if i in (0,2,4):
            for j in range(5):
                a=TAU*j/5
                flowers.ellipsoid((tip[0]+.052*math.cos(a),tip[1]+.052*math.sin(a),tip[2]+.025),
                    (.033,.018,.060),axis=(math.cos(a),math.sin(a),.45),n=8,m=5)
            flowers.ellipsoid((tip[0],tip[1],tip[2]+.035),(.028,.028,.025),n=10,m=6)
    # Lower shoots fill the soil line between the taller flowering stems.
    for i,x in enumerate((-.42,-.14,.14,.42)):
        y=.065 if i%2 else -.065
        tip=(x,y,.17+.025*(i%2))
        tube(leaves,(x,y,0),tip,.009)
        for j,t in enumerate((.3,.55,.78)):
            base=(x,y,tip[2]*t)
            blade(base,i*1.9+j*2.1,.15,.045)
    return leaves.data(),flowers.data()

def build():
    stone,trim=fountain();primary,secondary=canvas();arch,glass=arches();leaves,flowers=window_plants()
    return {"FountainStone":stone,"FountainTrim":trim,"CanvasPrimary":primary,"CanvasSecondary":secondary,"ArchStone":arch,"ArchGlass":glass,"WindowFoliage":leaves,"WindowFlowers":flowers}
