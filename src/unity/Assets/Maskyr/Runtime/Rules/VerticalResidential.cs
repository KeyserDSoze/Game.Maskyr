#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // A window belongs to a room and opens onto a supported exterior balcony, or, on the
    // piazza, onto the holds of the facade (#343). X and Z lie on the outer face.
    public readonly struct VerticalWindow
    {
        // The opening of a facade window: its width and, above the floor, its sill and head.
        public const float Width=1.5f,Sill=.8f,Head=2.9f;
        public readonly int Id,Block,Surface,BalconySurface;
        public readonly float X,Z,Floor,NormalX,NormalZ,BalconyOffset;
        public readonly bool Facade,LocksAtNight;
        public VerticalWindow(int id,int block,int surface,int balcony,float x,float z,float floor,float nx,float nz,float balconyOffset=0,
            bool facade=false,bool locksAtNight=false)
        {Id=id;Block=block;Surface=surface;BalconySurface=balcony;X=x;Z=z;Floor=floor;NormalX=nx;NormalZ=nz;BalconyOffset=balconyOffset;
            Facade=facade;LocksAtNight=locksAtNight;}
        // Positive outside, negative inside.
        public float Outward(SpatialPoint p)=>(p.X-X)*NormalX+(p.Z-Z)*NormalZ;
        public float Along(SpatialPoint p)=>(p.Z-Z)*NormalX-(p.X-X)*NormalZ;
        public SpatialPoint At(float tangent,float outward,float height)=>
            new SpatialPoint(X-NormalZ*tangent+NormalX*outward,Z+NormalX*tangent+NormalZ*outward,Floor+height);
        public SpatialBox Box(float a,float b,float c,float d,float low,float high)
        {
            var p=At(a,c,low);var q=At(b,d,high);
            return new SpatialBox(new SpatialPoint((p.X+q.X)/2,(p.Z+q.Z)/2,(p.Height+q.Height)/2),
                new SpatialPoint(Math.Abs(q.X-p.X),Math.Abs(q.Z-p.Z),high-low));
        }
    }

    internal static class VerticalResidential
    {
        private static bool Overlap(SpatialBox a,SpatialBox b)
        {
            var p=a.Center;var q=b.Center;var s=a.Size;var t=b.Size;
            return Math.Abs(p.X-q.X)<(s.X+t.X)/2-.015f&&Math.Abs(p.Z-q.Z)<(s.Z+t.Z)/2-.015f&&
                   Math.Abs(p.Height-q.Height)<(s.Height+t.Height)/2-.015f;
        }
        // Keep authored paths and their capsule clearance free of new walls and balconies.
        private static bool RouteHits(SpatialBox box,IReadOnlyList<TraversalLink> links)
        {
            var c=box.Center;var s=box.Size;
            foreach(var l in links)
            {
                var path=l.PathFrom(l.Entry);
                for(int i=1;i<path.Length;i++)
                {
                    var a=path[i-1];var b=path[i];float lo=0,hi=1;
                    bool Axis(float start,float end,float min,float max)
                    {
                        float delta=end-start;
                        if(Math.Abs(delta)<.00001f)return start>=min&&start<=max;
                        float t=(min-start)/delta,u=(max-start)/delta;
                        if(t>u){float tmp=t;t=u;u=tmp;}
                        lo=Math.Max(lo,t);hi=Math.Min(hi,u);return lo<=hi;
                    }
                    if(Axis(a.X,b.X,c.X-s.X/2-.38f,c.X+s.X/2+.38f)&&
                       Axis(a.Z,b.Z,c.Z-s.Z/2-.38f,c.Z+s.Z/2+.38f)&&
                       Axis(a.Height,b.Height,c.Height-s.Height/2-1.85f,c.Height+s.Height/2+.08f))return true;
                }
            }
            return false;
        }
        private static SpatialBox Between(float x0,float x1,float z0,float z1,float h0,float h1)=>
            new SpatialBox(new SpatialPoint((x0+x1)/2,(z0+z1)/2,(h0+h1)/2),new SpatialPoint(x1-x0,z1-z0,h1-h0));

        internal static void Build(IReadOnlyList<VerticalBuilding> buildings,
            IReadOnlyList<VerticalRoom> rooms,IReadOnlyList<VerticalLoft> lofts,IReadOnlyList<VerticalStorey> storeys,
            List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links,List<VerticalWindow> windows,out int partitions)
        {
            int count=0;
            void Partition(int block,float floor,float ceiling,float nx,float nz,float x0,float x1,float z0,float z1)
            {
                var b=buildings[block];
                float px=nx>0?b.MaxX:nx<0?b.MinX:(x0+x1)/2;
                float pz=nz>0?b.MaxZ:nz<0?b.MinZ:(z0+z1)/2;
                float half=nx!=0?(z1-z0)/2:(x1-x0)/2;
                var frame=new VerticalWindow(0,block,0,0,px,pz,floor,nx,nz);
                float depth=nx!=0?x1-x0:z1-z0;
                foreach(float d in depth>19?new[]{8f,15f,22f}:new[]{7.5f,14.5f})
                {
                    if(d>depth-2||half<2.8f)continue;
                    var pieces=new[]{frame.Box(-half+.08f,-1.05f,-d-.1f,-d+.1f,0,2.55f),
                        frame.Box(1.05f,half-.08f,-d-.1f,-d+.1f,0,2.55f),
                        frame.Box(-half+.08f,half-.08f,-d-.1f,-d+.1f,2.55f,ceiling-floor)};
                    if(pieces.Any(p=>boxes.Any(q=>Overlap(p,q))||RouteHits(p,links)))continue;
                    boxes.AddRange(pieces);count++;
                }
            }
            foreach(var f in rooms)
                Partition(f.Block,0,f.Height,f.NormalX,f.NormalZ,f.MinX,f.MaxX,f.MinZ,f.MaxZ);
            foreach(var f in lofts.Where(f=>f.Kind==0))
                Partition(f.Block,f.Floor,f.Ceiling,f.NormalX,f.NormalZ,f.MinX,f.MaxX,f.MinZ,f.MaxZ);
            foreach(var f in storeys)
                Partition(f.Block,f.Floor,f.Ceiling,f.NormalX,f.NormalZ,f.MinX,f.MaxX,f.MinZ,f.MaxZ);
            partitions=count;
            void AddWindow(int block,int surface,float floor,float nx,float nz,float cx,float cz,float half,bool house)
            {
                // Prefer the middle, then move toward either side to avoid stairs and passages.
                foreach(float u in house?new[]{-2.6f,2.6f}:new[]{0f,2.8f,-2.8f,5.6f,-5.6f,8.4f,-8.4f})
                {
                    if(Math.Abs(u)>half-(house?1.4f:2f))continue;
                    var w=new VerticalWindow(windows.Count+1,block,surface,40000+windows.Count,
                        cx-nz*u,cz+nx*u,floor,nx,nz);
                    int wall=-1;
                    for(int i=0;i<boxes.Count;i++)
                    {
                        var q=boxes[i];var c=q.Center;var s=q.Size;
                        float normal=(c.X-w.X)*nx+(c.Z-w.Z)*nz;
                        float tangent=(c.X-w.X)*(-nz)+(c.Z-w.Z)*nx;
                        float sn=Math.Abs(nx)*s.X+Math.Abs(nz)*s.Z;
                        float st=Math.Abs(nz)*s.X+Math.Abs(nx)*s.Z;
                        if(Math.Abs(normal+sn/2)<.02f&&sn>.15f&&sn<.8f&&
                           Math.Abs(tangent)+.75f<st/2-.1f&&c.Height-s.Height/2<=floor+.01f&&
                           c.Height+s.Height/2>=floor+2.9f){wall=i;break;}
                    }
                    if(wall<0)continue;
                    float offset=0;
                    foreach(float side in new[]{2.6f,-2.6f})
                    {
                        if(house&&Math.Abs(u+side)+1.25f>half)continue;
                        var clearance=new[]{w.Box(-1.25f,1.25f,-1.8f,.01f,.02f,2.9f),
                            w.Box(Math.Min(-1.25f,side-1.25f),Math.Max(1.25f,side+1.25f),.01f,1.28f,-.85f,2.9f)};
                        if(clearance.Any(p=>boxes.Where((q,i)=>i!=wall).Any(q=>Overlap(p,q))||RouteHits(p,links)))continue;
                        offset=side;break;
                    }
                    if(offset==0)continue;
                    w=new VerticalWindow(w.Id,w.Block,w.Surface,w.BalconySurface,w.X,w.Z,w.Floor,nx,nz,offset);
                    var original=boxes[wall];var oc=original.Center;var os=original.Size;
                    float t=(oc.X-w.X)*(-nz)+(oc.Z-w.Z)*nx;
                    float wallDepth=Math.Abs(nx)*os.X+Math.Abs(nz)*os.Z;
                    float wallWidth=Math.Abs(nz)*os.X+Math.Abs(nx)*os.Z;
                    float bottom=oc.Height-os.Height/2,top=oc.Height+os.Height/2;
                    var pieces=new[]{w.Box(t-wallWidth/2,-.75f,-wallDepth,0,bottom-floor,top-floor),
                        w.Box(.75f,t+wallWidth/2,-wallDepth,0,bottom-floor,top-floor),
                        w.Box(-.75f,.75f,-wallDepth,0,bottom-floor,.8f),
                        w.Box(-.75f,.75f,-wallDepth,0,2.9f,top-floor)};
                    boxes[wall]=pieces[0];boxes.AddRange(pieces.Skip(1));
                    boxes.Add(w.Box(offset-1.25f,offset+1.25f,-.02f,1.28f,-.22f,0));
                    var a=w.Box(offset-1.15f,offset+1.15f,.04f,1.20f,-.1f,0);
                    var ac=a.Center;var az=a.Size;
                    surfaces.Add(new WalkSurface(w.BalconySurface,ac.X-az.X/2,ac.X+az.X/2,
                        ac.Z-az.Z/2,ac.Z+az.Z/2,floor));
                    // The sill is clear below. A hanging player can release into the
                    // street or climb sideways onto the neighbouring balcony.
                    var entry=w.At(0,-1.35f,0);var exit=w.At(offset,.85f,0);
                    var rise=w.At(0,-1.05f,.85f);var outside=w.At(0,.85f,.85f);
                    var hang=w.At(0,.85f,-.8f);var sideHigh=w.At(offset,.85f,.85f);
                    int id=50000+w.Id*2;
                    links.Add(new TraversalLink(id,surface,w.BalconySurface,TraversalKind.Door,entry,exit,72,
                        rise,outside,hang,outside,sideHigh){WindowId=w.Id,WindowExit=true,WindowHang=hang});
                    links.Add(new TraversalLink(id+1,w.BalconySurface,surface,TraversalKind.Door,exit,entry,60,
                        sideHigh,outside,rise){WindowId=w.Id});
                    windows.Add(w);break;
                }
            }

            foreach(var f in lofts)
            {
                var b=buildings[f.Block];float nx=f.NormalX,nz=f.NormalZ;
                float cx=nx>0?b.MaxX:nx<0?b.MinX:(b.MinX+b.MaxX)/2;
                float cz=nz>0?b.MaxZ:nz<0?b.MinZ:(b.MinZ+b.MaxZ)/2;
                float half=nx!=0?(b.MaxZ-b.MinZ)/2:(b.MaxX-b.MinX)/2;
                AddWindow(f.Block,f.Surface,f.Floor,nx,nz,cx,cz,half,false);
            }
            // The two piazza palazzi have their own upper surfaces and thin walls.
            for(int block=0;block<buildings.Count;block++)
            {
                var b=buildings[block];
                if(b.Kind!="house")continue;
                AddWindow(block,(block+1)*10+2,3,0,1,(b.MinX+b.MaxX)/2,b.MaxZ,(b.MaxX-b.MinX)/2,true);
            }
        }
    }

    // Window state is owned by the match. Closing is refused while a body occupies the opening.
    public sealed class VerticalWindowState
    {
        private readonly IReadOnlyList<VerticalWindow> windows;
        private readonly VerticalWindow[] facades;
        private readonly HashSet<int> open=new HashSet<int>();
        public VerticalWindowState(IReadOnlyList<VerticalWindow> windows)
        {this.windows=windows;facades=windows.Where(w=>w.Facade).ToArray();}
        public int[] OpenIds()=>open.OrderBy(id=>id).ToArray();
        public bool IsOpen(int id)=>open.Contains(id);
        internal void Set(int id,bool value){if(value)open.Add(id);else open.Remove(id);}
        internal void ShutFacades(){foreach(var w in facades)open.Remove(w.Id);}
        // Whether shut shutters on a facade stand in the way of a body, or with no size of a look.
        internal bool Shuttered(SpatialPoint from,SpatialPoint to,float radius,float height)
        {
            const float thickness=.16f,set=.2f;
            float reach=VerticalWindow.Width+radius;
            foreach(var w in facades)
            {
                if(Math.Min(from.Height,to.Height)>w.Floor+VerticalWindow.Head||
                   Math.Max(from.Height,to.Height)+height<w.Floor+VerticalWindow.Sill||
                   Math.Min(from.X,to.X)>w.X+reach||Math.Max(from.X,to.X)<w.X-reach||
                   Math.Min(from.Z,to.Z)>w.Z+reach||Math.Max(from.Z,to.Z)<w.Z-reach||open.Contains(w.Id))continue;
                var leaf=w.Box(-VerticalWindow.Width/2,VerticalWindow.Width/2,-set-thickness/2,-set+thickness/2,VerticalWindow.Sill,VerticalWindow.Head);
                if(!SpatialBlockoutWorld.Segment(from,to,leaf,radius,height))continue;
                // A body already against them may always step back.
                if(radius>0&&SpatialBlockoutWorld.Segment(from,from,leaf,radius,height)&&
                   Math.Abs(w.Outward(to)+set)>=Math.Abs(w.Outward(from)+set))continue;
                return true;
            }
            return false;
        }
        public bool Allows(TraversalLink link)=>link.WindowId==0||open.Contains(link.WindowId);
        public bool AllowsMove(SpatialPoint a,SpatialPoint b)
        {
            foreach(var w in windows)
            {
                // A facade's window is shut by its own leaves, in a wall that is there anyway.
                if(w.Facade||open.Contains(w.Id))continue;
                float da=(a.X-w.X)*w.NormalX+(a.Z-w.Z)*w.NormalZ;
                float db=(b.X-w.X)*w.NormalX+(b.Z-w.Z)*w.NormalZ;
                // Permit retreat from the edge of a closed frame.
                if(!((da<=-.95f&&db>-.95f)||(da>=.35f&&db<.35f)))continue;
                float ta=(a.X-w.X)*(-w.NormalZ)+(a.Z-w.Z)*w.NormalX;
                float tb=(b.X-w.X)*(-w.NormalZ)+(b.Z-w.Z)*w.NormalX;
                if(Math.Min(ta,tb)>1.1f||Math.Max(ta,tb)<-1.1f)continue;
                if(Math.Min(a.Height,b.Height)>w.Floor+2.9f||Math.Max(a.Height,b.Height)+1.85f<w.Floor+.8f)continue;
                return false;
            }
            return true;
        }
        public bool TryToggle(SpatialPoint p,float fx,float fz,IEnumerable<SpatialPoint> occupants)
        {
            VerticalWindow? best=null;float distance=2.2f;
            foreach(var w in windows)
            {
                if(w.Facade||Math.Abs(p.Height-w.Floor)>.5f)continue;
                float dx=w.X-p.X,dz=w.Z-p.Z,d=(float)Math.Sqrt(dx*dx+dz*dz);
                if(d>distance||d<.01f||(dx*fx+dz*fz)/d<.55f)continue;
                best=w;distance=d;
            }
            if(!best.HasValue)return false;
            var win=best.Value;
            if(open.Contains(win.Id))
            {
                if(occupants.Any(q=>Math.Abs(q.Height-win.Floor)<2f&&
                    Math.Abs((q.X-win.X)*win.NormalX+(q.Z-win.Z)*win.NormalZ)<.95f&&
                    Math.Abs((q.X-win.X)*(-win.NormalZ)+(q.Z-win.Z)*win.NormalX)<1.1f))return false;
                open.Remove(win.Id);
            }
            else open.Add(win.Id);
            return true;
        }
    }
}
