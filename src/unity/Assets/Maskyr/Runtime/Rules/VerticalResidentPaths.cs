using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Maskyr.Rules
{
    // Only inhabited floors and covered passages participate in civilian routes.
    public static class VerticalResidentPaths
    {
        private sealed class Graph
        {
            public readonly Dictionary<int,TraversalLink[]> Edges;
            public Graph(VerticalDistrict district)
            {
                var allowed=new HashSet<int>{1};
                foreach(var l in district.Lofts)allowed.Add(l.Surface);
                foreach(var p in district.Passages)allowed.Add(p.Surface);
                foreach(var s in district.Storeys)allowed.Add(s.Surface);
                foreach(var door in district.Links.Where(l=>l.From==1&&l.Kind==TraversalKind.Door))
                {
                    allowed.Add(door.To);
                    foreach(var up in district.Links.Where(l=>l.From==door.To&&l.Kind==TraversalKind.Climb))
                        allowed.Add(up.To);
                }
                Edges=district.Links.Where(l=>allowed.Contains(l.From)&&allowed.Contains(l.To))
                    .OrderBy(l=>l.Id).GroupBy(l=>l.From).ToDictionary(g=>g.Key,g=>g.ToArray());
            }
        }
        private static readonly ConditionalWeakTable<VerticalDistrict,Graph> graphs=new();
        public static int[] Find(VerticalDistrict district,int from,int to)
        {
            if(from==to)return Array.Empty<int>();
            var graph=graphs.GetValue(district,d=>new Graph(d));
            var previous=new Dictionary<int,TraversalLink>();
            var seen=new HashSet<int>{from};var queue=new Queue<int>();queue.Enqueue(from);
            while(queue.Count>0)
            {
                int surface=queue.Dequeue();
                if(!graph.Edges.TryGetValue(surface,out var edges))continue;
                foreach(var edge in edges)
                {
                    if(!seen.Add(edge.To))continue;
                    previous.Add(edge.To,edge);
                    if(edge.To==to)
                    {
                        var result=new List<int>();int at=to;
                        while(at!=from){var link=previous[at];result.Add(link.Id);at=link.From;}
                        result.Reverse();return result.ToArray();
                    }
                    queue.Enqueue(edge.To);
                }
            }
            return Array.Empty<int>();
        }
    }

    internal static class VerticalRoutes
    {
        // Grid cells only join along the axes. Keep a corner only where the straight way is not open.
        public static SpatialPoint[] Straighten(SpatialPoint from,List<SpatialPoint> cells,Func<SpatialPoint,SpatialPoint,bool> open)
        {
            var corners=new List<SpatialPoint>();var anchor=from;
            for(int i=1;i<cells.Count;i++)
                if(!open(anchor,cells[i])){anchor=cells[i-1];corners.Add(anchor);}
            corners.Add(cells[cells.Count-1]);
            return corners.ToArray();
        }
    }

    // Orthogonal ground routes use conservative clearance. Physical sweeps
    // still decide every step, including contacts with other residents.
    internal sealed class VerticalGroundGrid
    {
        private static readonly ConditionalWeakTable<VerticalDistrict,VerticalGroundGrid> grids=new();
        public static VerticalGroundGrid For(VerticalDistrict district)=>grids.GetValue(district,d=>new VerticalGroundGrid(d));
        private readonly VerticalDistrict district;
        private readonly int x0,z0,width,depth;
        private readonly bool[] blocked;
        private VerticalGroundGrid(VerticalDistrict district)
        {
            this.district=district;var bounds=district.Map.Bounds;
            x0=(int)Math.Ceiling(bounds.MinX+1);z0=(int)Math.Ceiling(bounds.MinZ+1);
            width=(int)Math.Floor(bounds.MaxX-1)-x0+1;depth=(int)Math.Floor(bounds.MaxZ-1)-z0+1;
            blocked=new bool[width*depth];
            const float margin=.51f;
            foreach(var box in district.Boxes)
            {
                var c=box.Center;var s=box.Size;
                if(c.Height+s.Height/2<=.001f||c.Height-s.Height/2>=SpatialBlockoutWorld.Height)continue;
                int a=Math.Max(0,(int)Math.Ceiling(c.X-s.X/2-margin)-x0);
                int b=Math.Min(width-1,(int)Math.Floor(c.X+s.X/2+margin)-x0);
                int e=Math.Max(0,(int)Math.Ceiling(c.Z-s.Z/2-margin)-z0);
                int f=Math.Min(depth-1,(int)Math.Floor(c.Z+s.Z/2+margin)-z0);
                for(int z=e;z<=f;z++)for(int x=a;x<=b;x++)blocked[z*width+x]=true;
            }
            // The solid underside and flanks of a flight are not boxes.
            for(int i=0;i<blocked.Length;i++)
            {
                var p=Point(i);
                if(district.Map.StairBlocks(new SpatialPoint(p.X-.11f,p.Z,0),new SpatialPoint(p.X+.11f,p.Z,0))||
                   district.Map.StairBlocks(new SpatialPoint(p.X,p.Z-.11f,0),new SpatialPoint(p.X,p.Z+.11f,0)))blocked[i]=true;
            }
        }
        private SpatialPoint Point(int cell)=>new(x0+cell%width,z0+cell/width,0);
        public bool Clear(SpatialPoint a,SpatialPoint b)=>district.ClearForBody(a,b);
        // A shortcut keeps a shoulder's width from corners, so there is room to pass someone.
        private bool Wide(SpatialPoint a,SpatialPoint b)
        {
            foreach(var box in district.Boxes)
                if(SpatialBlockoutWorld.Segment(a,b,box,SpatialBlockoutWorld.Radius+.15f,SpatialBlockoutWorld.Height))return false;
            return !district.Map.StairBlocks(a,b);
        }
        private int Nearest(SpatialPoint p)
        {
            int best=-1;float distance=float.MaxValue;
            int x=(int)Math.Round(p.X)-x0,z=(int)Math.Round(p.Z)-z0;
            for(int j=Math.Max(0,z-3);j<=Math.Min(depth-1,z+3);j++)
            for(int i=Math.Max(0,x-3);i<=Math.Min(width-1,x+3);i++)
            {
                int cell=j*width+i;if(blocked[cell])continue;
                var q=Point(cell);float d=p.Distance(q);
                if(d<distance&&Clear(p,q)){distance=d;best=cell;}
            }
            return best;
        }
        public SpatialPoint[] Path(SpatialPoint from,SpatialPoint goal)
        {
            int start=Nearest(from),end=Nearest(goal);
            if(start<0||end<0)return Array.Empty<SpatialPoint>();
            var parent=new int[blocked.Length];Array.Fill(parent,-1);
            var queue=new Queue<int>();parent[start]=start;queue.Enqueue(start);
            while(queue.Count>0&&parent[end]<0)
            {
                int c=queue.Dequeue(),x=c%width,z=c/width;
                void Visit(int n){if(!blocked[n]&&parent[n]<0){parent[n]=c;queue.Enqueue(n);}}
                if(x>0)Visit(c-1);if(x+1<width)Visit(c+1);
                if(z>0)Visit(c-width);if(z+1<depth)Visit(c+width);
            }
            if(parent[end]<0)return Array.Empty<SpatialPoint>();
            var result=new List<SpatialPoint>{goal};
            for(int c=end;;c=parent[c]){result.Add(Point(c));if(c==start)break;}
            result.Reverse();return VerticalRoutes.Straighten(from,result,Wide);
        }
    }

    // Interior routes must go around stair openings, partitions and furniture.
    // Nodes and edges use the same body dimensions as the physical world.
    internal sealed class VerticalFloorGrid
    {
        private static readonly ConditionalWeakTable<VerticalDistrict,Dictionary<int,VerticalFloorGrid>> grids=new();
        public static VerticalFloorGrid For(VerticalDistrict district,int surface)
        {
            var floors=grids.GetValue(district,_=>new Dictionary<int,VerticalFloorGrid>());
            lock(floors)
            {
                if(!floors.TryGetValue(surface,out var grid))
                    floors.Add(surface,grid=new VerticalFloorGrid(district,district.Surfaces.First(s=>s.Id==surface),.5f));
                return grid;
            }
        }
        // A ground-floor room and its doorstep need finer cells than the street grid.
        public const float Doorstep=2.5f;
        public static VerticalFloorGrid ForRoom(VerticalDistrict district,VerticalRoom room)
        {
            var floors=grids.GetValue(district,_=>new Dictionary<int,VerticalFloorGrid>());
            lock(floors)
            {
                int key=-1-room.Block;
                if(!floors.TryGetValue(key,out var grid))floors.Add(key,grid=new VerticalFloorGrid(district,
                    new WalkSurface(1,room.MinX-(room.NormalX<0?Doorstep:0),room.MaxX+(room.NormalX>0?Doorstep:0),
                        room.MinZ-(room.NormalZ<0?Doorstep:0),room.MaxZ+(room.NormalZ>0?Doorstep:0),0),.25f));
                return grid;
            }
        }
        private readonly float step;
        private readonly VerticalDistrict district;
        private readonly WalkSurface floor;
        private readonly int width,depth;
        private readonly bool[] open;
        private readonly SpatialBox[] obstacles,supports;
        private VerticalFloorGrid(VerticalDistrict district,WalkSurface area,float step)
        {
            this.district=district;this.step=step;floor=area;
            width=(int)Math.Ceiling((floor.MaxX-floor.MinX)/step)+1;
            depth=(int)Math.Ceiling((floor.MaxZ-floor.MinZ)/step)+1;
            obstacles=district.Boxes.Where(b=>b.Center.Height+b.Size.Height/2>floor.Height+.001f&&
                b.Center.Height-b.Size.Height/2<floor.Height+SpatialBlockoutWorld.Height&&
                b.Center.X+b.Size.X/2+.5f>=floor.MinX&&b.Center.X-b.Size.X/2-.5f<=floor.MaxX&&
                b.Center.Z+b.Size.Z/2+.5f>=floor.MinZ&&b.Center.Z-b.Size.Z/2-.5f<=floor.MaxZ).ToArray();
            supports=district.Boxes.Where(b=>Math.Abs(b.Center.Height+b.Size.Height/2-floor.Height)<.001f&&
                b.Center.X+b.Size.X/2>=floor.MinX&&b.Center.X-b.Size.X/2<=floor.MaxX&&
                b.Center.Z+b.Size.Z/2>=floor.MinZ&&b.Center.Z-b.Size.Z/2<=floor.MaxZ).ToArray();
            open=new bool[width*depth];
            for(int i=0;i<open.Length;i++)open[i]=Stand(Point(i));
        }
        private SpatialPoint Point(int i)=>new(floor.MinX+i%width*step,floor.MinZ+i/width*step,floor.Height);
        private bool Stand(SpatialPoint p)
        {
            const float r=SpatialBlockoutWorld.Radius;
            return floor.Contains(p)&&SpatialBlockoutWorld.SupportsFootprint(supports,p)&&!district.Map.StairBlocks(p,p)&&
                !obstacles.Any(b=>SpatialBlockoutWorld.Segment(p,p,b,r,SpatialBlockoutWorld.Height));
        }
        private bool Clear(SpatialPoint a,SpatialPoint b)
        {
            if(district.Map.StairBlocks(a,b)||
               obstacles.Any(box=>SpatialBlockoutWorld.Segment(a,b,box,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height)))return false;
            int samples=Math.Max(1,(int)Math.Ceiling(a.Distance(b)/.25f));
            for(int i=0;i<=samples;i++)if(!Stand(a.Toward(b,(float)i/samples)))return false;
            return true;
        }
        // A shortcut must not graze a corner, or rounding errors would catch on it.
        private bool Shortcut(SpatialPoint a,SpatialPoint b)=>Clear(a,b)&&
            !obstacles.Any(box=>SpatialBlockoutWorld.Segment(a,b,box,SpatialBlockoutWorld.Radius+.05f,SpatialBlockoutWorld.Height));
        private int Nearest(SpatialPoint p)
        {
            int best=-1;float distance=float.MaxValue;
            int x=(int)Math.Round((p.X-floor.MinX)/step),z=(int)Math.Round((p.Z-floor.MinZ)/step);
            int reach=(int)Math.Ceiling(2/step);
            for(int j=Math.Max(0,z-reach);j<=Math.Min(depth-1,z+reach);j++)
            for(int i=Math.Max(0,x-reach);i<=Math.Min(width-1,x+reach);i++)
            {
                int cell=j*width+i;if(!open[cell])continue;
                var q=Point(cell);float d=p.Distance(q);
                if(d<distance&&Clear(p,q)){distance=d;best=cell;}
            }
            return best;
        }
        public SpatialPoint[] Path(SpatialPoint from,SpatialPoint goal)
        {
            int start=Nearest(from),end=Nearest(goal);
            if(start<0||end<0)return Array.Empty<SpatialPoint>();
            var parent=new int[open.Length];Array.Fill(parent,-1);
            var queue=new Queue<int>();parent[start]=start;queue.Enqueue(start);
            while(queue.Count>0&&parent[end]<0)
            {
                int c=queue.Dequeue(),x=c%width,z=c/width;
                void Visit(int n){if(open[n]&&parent[n]<0&&Clear(Point(c),Point(n))){parent[n]=c;queue.Enqueue(n);}}
                if(x>0)Visit(c-1);if(x+1<width)Visit(c+1);
                if(z>0)Visit(c-width);if(z+1<depth)Visit(c+width);
            }
            if(parent[end]<0)return Array.Empty<SpatialPoint>();
            var result=new List<SpatialPoint>{goal};
            for(int c=end;;c=parent[c]){result.Add(Point(c));if(c==start)break;}
            result.Reverse();return VerticalRoutes.Straighten(from,result,Shortcut);
        }
    }

    internal sealed class VerticalResidentRoutine
    {
        private readonly VerticalDistrict district;
        private readonly SpatialPoint origin;
        private readonly int ordinal;
        private readonly VerticalRoom[] rooms;
        private VerticalRoom room;
        private int houseSurface;
        private int cycle,phase,index,wait,blocked,avoid;
        private int[] outward=Array.Empty<int>(),homeward=Array.Empty<int>();
        private SpatialPoint[] ground=Array.Empty<SpatialPoint>();
        private SpatialPoint groundGoal;
        private int groundIndex;
        private bool hasGoal,lingering;
        private VerticalActivitySpot? spot;
        // The piece being used, while standing at it.
        public SpatialPoint? Attention=>lingering&&spot is {} s?
            new SpatialPoint(s.Stand.X+s.FaceX,s.Stand.Z+s.FaceZ,s.Stand.Height):(SpatialPoint?)null;
        public VerticalResidentRoutine(VerticalDistrict district,SpatialPoint origin,int ordinal)
        {
            this.district=district;this.origin=origin;this.ordinal=ordinal;
            var destinations=district.Rooms.ToList();
            for(int i=0;i<district.Buildings.Count;i++)
            {
                var b=district.Buildings[i];if(b.Kind!="house"&&b.Kind!="palazzo")continue;
                destinations.Add(new VerticalRoom(i,4,b.MinX,b.MaxX,b.MinZ,b.MaxZ,b.Kind=="palazzo"?VerticalPalazzo.Upper:3,
                    (b.MinX+b.MaxX)/2,b.MinZ,0,-1,0,b.MaxX-b.MinX));
            }
            rooms=destinations.ToArray();Prepare();
        }
        private void Prepare()
        {
            room=rooms[(int)(((long)ordinal*7+(long)cycle*3)%rooms.Length)];
            houseSurface=0;
            outward=homeward=Array.Empty<int>();
            var loft=district.Lofts.FirstOrDefault(l=>l.Block==room.Block);
            int target=loft.Surface;
            // Some residents use the upper floors. Rotate the destination
            // between visits so the same trade does not always get the same route.
            if(loft.Surface>0&&(ordinal+cycle)%4==1)
            {
                var upper=district.Storeys.Where(s=>s.Block==room.Block).OrderByDescending(s=>s.Floor).ToArray();
                if(upper.Length>0)target=upper[(ordinal/4+cycle)%upper.Length].Surface;
            }
            if(room.Kind==4)
            {
                var door=district.Links.Where(l=>l.From==1&&l.Kind==TraversalKind.Door&&
                    l.Entry.Distance(new SpatialPoint(room.DoorX,room.DoorZ,0))<2.5f).OrderBy(l=>l.Id).FirstOrDefault();
                if(door!=null)
                {
                    houseSurface=door.To;
                    var climb=district.Links.FirstOrDefault(l=>l.From==houseSurface&&l.Kind==TraversalKind.Climb);
                    target=climb?.To??houseSurface;
                }
            }
            if((ordinal%3!=0||room.Kind==4)&&target>0)
            {
                var path=VerticalResidentPaths.Find(district,1,target).ToList();
                if(room.Kind==4&&ordinal%3==0&&houseSurface>0)
                    path=VerticalResidentPaths.Find(district,1,houseSurface).ToList();
                int end=path.Count==0?1:district.Links.First(l=>l.Id==path[path.Count-1]).To;
                if(path.Count>0&&ordinal%3==2)
                {
                    var passage=district.Passages.FirstOrDefault(p=>p.FromLoft==end||p.ToLoft==end);
                    if(passage.Surface>0)
                    {
                        int other=passage.FromLoft==end?passage.ToLoft:passage.FromLoft;
                        var into=district.Links.First(l=>l.From==end&&l.To==passage.Surface);
                        var outOf=district.Links.First(l=>l.From==passage.Surface&&l.To==other);
                        path.Add(into.Id);path.Add(outOf.Id);end=other;
                    }
                }
                outward=path.ToArray();homeward=VerticalResidentPaths.Find(district,end,1);
            }
            phase=index=blocked=avoid=0;hasGoal=lingering=false;spot=null;
        }
        public void Reset(){cycle=0;wait=0;Prepare();}
        private bool Within(SpatialPoint p,float margin)=>p.Height<.05f&&
            p.X>=room.MinX-(room.NormalX<0?margin:0)&&p.X<=room.MaxX+(room.NormalX>0?margin:0)&&
            p.Z>=room.MinZ-(room.NormalZ<0?margin:0)&&p.Z<=room.MaxZ+(room.NormalZ>0?margin:0);
        private bool Move(TraversalBody body,SpatialPoint goal)
        {
            if(body.Position.Distance(goal)<=.10f)return true;
            var target=goal;
            bool indoors=false;
            if(body.SurfaceId==1&&room.Kind!=4)
            {
                // Leave through the doorway before taking to the street.
                if(Within(body.Position,0)&&!Within(goal,VerticalFloorGrid.Doorstep))
                    goal=new SpatialPoint(room.DoorX+room.NormalX*1.8f,room.DoorZ+room.NormalZ*1.8f,0);
                indoors=Within(body.Position,VerticalFloorGrid.Doorstep)&&Within(goal,VerticalFloorGrid.Doorstep);
            }
            if(body.SurfaceId>0)
            {
                if(!hasGoal||!groundGoal.Equals(goal))
                {
                    ground=indoors?VerticalFloorGrid.ForRoom(district,room).Path(body.Position,goal):
                        body.SurfaceId==1?VerticalGroundGrid.For(district).Path(body.Position,goal):
                        VerticalFloorGrid.For(district,body.SurfaceId).Path(body.Position,goal);
                    groundGoal=goal;groundIndex=0;hasGoal=true;
                }
                if(ground.Length==0){blocked++;return false;}
                while(groundIndex<ground.Length-1&&body.Position.Distance(ground[groundIndex])<=.10f)groundIndex++;
                target=ground[groundIndex];
            }
            float dx=target.X-body.Position.X,dz=target.Z-body.Position.Z;
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<.00001f)return false;
            float step=TraversalBody.WalkSpeed/AuthoritativeArena.TickRate;
            float scale=Math.Min(1,length/step)/length;
            float x=dx*scale,z=dz*scale;
            if(avoid>0)avoid--;
            else if(body.TryWalk(x,z,false)){blocked=0;return false;}
            float side=ordinal%2==0?1:-1;
            const float cos=.7071068f;
            if(body.TryWalk((x-side*z)*cos,(z+side*x)*cos,false)||
               body.TryWalk(-side*z,side*x,false))
            {if(avoid==0)avoid=8;blocked=0;return false;}
            blocked++;return false;
        }
        // A stair or a furnishing may occupy the spot straight past the door.
        private SpatialPoint Inside()
        {
            var straight=new SpatialPoint(room.DoorX-room.NormalX*2,room.DoorZ-room.NormalZ*2,0);
            foreach(float side in new[]{0f,.75f,1.5f,-.75f,-1.5f})
            {
                var p=new SpatialPoint(straight.X-room.NormalZ*side,straight.Z+room.NormalX*side,0);
                if(district.ClearForBody(p,p))return p;
            }
            return straight;
        }
        // On the street floor only the furniture of the visited room; upstairs, the whole floor.
        private VerticalActivitySpot? Choose(int surface)
        {
            var near=district.Activities.Where(a=>a.Surface==surface&&(surface!=1||Within(a.Stand,0))).ToArray();
            return near.Length==0?(VerticalActivitySpot?)null:near[(int)(((long)ordinal*5+(long)cycle*3)%near.Length)];
        }
        // Walks to the chosen piece, stays at it for a while, then reports that it is done.
        private bool Use(TraversalBody body)
        {
            if(!(spot is {} chosen))return true;
            if(!lingering)
            {
                if(Move(body,chosen.Stand)){lingering=true;wait=150+(ordinal%5)*45;return false;}
                if(blocked<40)return false; // Someone else may be standing there.
            }
            lingering=false;spot=null;blocked=0;hasGoal=false;return true;
        }
        public void Step(TraversalBody body)
        {
            if(body.State==TraversalState.Interrupted){body.TryRecoverFall();return;}
            if(body.State!=TraversalState.Grounded){body.Step();return;}
            if(wait>0){wait--;return;}
            if(phase==0)
            {
                var outside=new SpatialPoint(room.DoorX+room.NormalX*1.8f,room.DoorZ+room.NormalZ*1.8f,0);
                if(Move(body,outside)){phase=room.Kind==4?2:1;index=0;hasGoal=false;}
            }
            else if(phase==1)
            {
                if(Move(body,Inside())){spot=Choose(1);phase=spot==null?2:6;index=0;hasGoal=false;}
            }
            else if(phase==6){if(Use(body)){phase=2;index=0;hasGoal=false;}}
            else if(phase==2||phase==4)
            {
                var path=phase==2?outward:homeward;
                if(index>=path.Length)
                {
                    phase=phase==2?3:5;index=0;hasGoal=false;
                    if(phase==3){spot=Choose(body.SurfaceId);if(spot==null)wait=90+(ordinal%5)*30;}
                }
                else if(district.Map.TryLink(path[index],out var link)&&link!=null)
                {
                    if(body.SurfaceId!=link.From)
                    {
                        homeward=VerticalResidentPaths.Find(district,body.SurfaceId,1);
                        phase=4;index=0;hasGoal=false;return;
                    }
                    if(Move(body,link.Entry))
                    {
                        if(body.TryStart(link.Id)){index++;hasGoal=false;blocked=0;}
                        else blocked++;
                    }
                }
            }
            else if(phase==3){if(Use(body)){phase=4;index=0;hasGoal=false;}}
            else if(Move(body,origin)){cycle++;Prepare();wait=60+(ordinal%7)*15;}
            if(blocked>=120)
            {
                blocked=0;hasGoal=false;wait=30;
                if(body.SurfaceId!=1)
                {homeward=VerticalResidentPaths.Find(district,body.SurfaceId,1);phase=4;index=0;}
                else {phase=5;index=0;}
            }
        }
    }
}
