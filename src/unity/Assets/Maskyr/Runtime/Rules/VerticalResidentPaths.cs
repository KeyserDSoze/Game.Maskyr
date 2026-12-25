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
                // The piazza's townsfolk go up and down the stairs of its houses.
                if(district.Piazza!=null)
                {
                    Edges=district.Links.Where(l=>l.IsStair).OrderBy(l=>l.Id).GroupBy(l=>l.From).ToDictionary(g=>g.Key,g=>g.ToArray());
                    return;
                }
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
        // Someone standing in a cell or across a shortcut, seen only when looking for a way round.
        public static bool Taken(SpatialPoint p,IReadOnlyList<SpatialPoint>? crowd)=>crowd!=null&&
            crowd.Any(c=>Math.Abs(p.X-c.X)<.9f&&Math.Abs(p.Z-c.Z)<.9f);
        public static bool Crosses(SpatialPoint a,SpatialPoint b,IReadOnlyList<SpatialPoint>? crowd)=>crowd!=null&&
            crowd.Any(c=>SpatialBlockoutWorld.Segment(a,b,new SpatialBox(new SpatialPoint(c.X,c.Z,c.Height+1),
                new SpatialPoint(.8f,.8f,2)),SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height));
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
        // The cells joined to the streets; alleys the grid cannot leave are not a place to start from.
        private readonly bool[] streets;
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
            streets=Largest();
        }
        private bool[] Largest()
        {
            var seen=new bool[blocked.Length];var best=new List<int>();
            for(int first=0;first<blocked.Length;first++)
            {
                if(blocked[first]||seen[first])continue;
                var region=new List<int>{first};seen[first]=true;
                for(int i=0;i<region.Count;i++)
                {
                    int c=region[i],x=c%width,z=c/width;
                    void Visit(int n){if(!blocked[n]&&!seen[n]){seen[n]=true;region.Add(n);}}
                    if(x>0)Visit(c-1);if(x+1<width)Visit(c+1);
                    if(z>0)Visit(c-width);if(z+1<depth)Visit(c+width);
                }
                if(region.Count>best.Count)best=region;
            }
            var result=new bool[blocked.Length];
            foreach(int c in best)result[c]=true;
            return result;
        }
        private SpatialPoint Point(int cell)=>new(x0+cell%width,z0+cell/width,0);
        // Open places of the streets, one every few metres.
        public IEnumerable<SpatialPoint> Streets(int every)
        {
            for(int i=0;i<streets.Length;i++)if(streets[i]&&i%width%every==0&&i/width%every==0)yield return Point(i);
        }
        public bool Clear(SpatialPoint a,SpatialPoint b)=>district.ClearForBody(a,b);
        // A shortcut keeps a shoulder's width from corners, so there is room to pass someone.
        private bool Wide(SpatialPoint a,SpatialPoint b)
        {
            foreach(var box in district.Index.Along(a,b,SpatialBlockoutWorld.Radius+.16f))
                if(SpatialBlockoutWorld.Segment(a,b,box,SpatialBlockoutWorld.Radius+.15f,SpatialBlockoutWorld.Height))return false;
            return !district.Map.StairBlocks(a,b);
        }
        private int Nearest(SpatialPoint p)
        {
            int Search(int reach,bool[]? only)
            {
                int best=-1;float distance=float.MaxValue;
                int x=(int)Math.Round(p.X)-x0,z=(int)Math.Round(p.Z)-z0;
                for(int j=Math.Max(0,z-reach);j<=Math.Min(depth-1,z+reach);j++)
                for(int i=Math.Max(0,x-reach);i<=Math.Min(width-1,x+reach);i++)
                {
                    int cell=j*width+i;if(blocked[cell]||only!=null&&!only[cell])continue;
                    var q=Point(cell);float d=p.Distance(q);
                    if(d<distance&&Clear(p,q)){distance=d;best=cell;}
                }
                return best;
            }
            int street=Search(4,streets);
            return street>=0?street:Search(3,null);
        }
        // For a walker already in the street: beside a column no cell is in a straight line,
        // so step clear of it first. Too costly for goals that may be inside something.
        public SpatialPoint[] Unstuck(SpatialPoint from,SpatialPoint goal,IReadOnlyList<SpatialPoint>? crowd)
        {
            var path=Path(from,goal,crowd);
            if(path.Length>0||Nearest(goal)<0)return path;
            foreach(float reach in new[]{.5f,1f})
                for(int turn=0;turn<8;turn++)
                {
                    double angle=turn*Math.PI/4;
                    var aside=new SpatialPoint(from.X+reach*(float)Math.Cos(angle),from.Z+reach*(float)Math.Sin(angle),0);
                    if(!Clear(from,aside))continue;
                    path=Path(aside,goal,crowd);
                    if(path.Length>0)return path.Prepend(aside).ToArray();
                }
            return path;
        }
        public SpatialPoint[] Path(SpatialPoint from,SpatialPoint goal,IReadOnlyList<SpatialPoint>? crowd=null)
        {
            int end=Nearest(goal),start=end<0?-1:Nearest(from);
            if(start<0)return Array.Empty<SpatialPoint>();
            var parent=new int[blocked.Length];Array.Fill(parent,-1);
            var queue=new Queue<int>();parent[start]=start;queue.Enqueue(start);
            while(queue.Count>0&&parent[end]<0)
            {
                int c=queue.Dequeue(),x=c%width,z=c/width;
                void Visit(int n){if(!blocked[n]&&parent[n]<0&&(n==end||!VerticalRoutes.Taken(Point(n),crowd))){parent[n]=c;queue.Enqueue(n);}}
                if(x>0)Visit(c-1);if(x+1<width)Visit(c+1);
                if(z>0)Visit(c-width);if(z+1<depth)Visit(c+width);
            }
            if(parent[end]<0)return Array.Empty<SpatialPoint>();
            var result=new List<SpatialPoint>{goal};
            for(int c=end;;c=parent[c]){result.Add(Point(c));if(c==start)break;}
            result.Reverse();
            return VerticalRoutes.Straighten(from,result,(a,b)=>Wide(a,b)&&!VerticalRoutes.Crosses(a,b,crowd));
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
        // The ground floor of a piazza house and its doorsteps: its doors are too narrow for the street grid.
        public static VerticalFloorGrid ForHouse(VerticalDistrict district,int building)
        {
            var floors=grids.GetValue(district,_=>new Dictionary<int,VerticalFloorGrid>());
            lock(floors)
            {
                int key=-1000-building;
                if(!floors.TryGetValue(key,out var grid))
                {
                    var b=district.Buildings[building];
                    floors.Add(key,grid=new VerticalFloorGrid(district,
                        new WalkSurface(1,b.MinX-Doorstep,b.MaxX+Doorstep,b.MinZ-Doorstep,b.MaxZ+Doorstep,0),.5f));
                }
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
        // Whether the step east (odd) or north (even) of a cell is clear, once tried: 1 yes, 2 no.
        private readonly byte[] edges;
        private readonly SpatialBox[] supports;
        private VerticalFloorGrid(VerticalDistrict district,WalkSurface area,float step)
        {
            this.district=district;this.step=step;floor=area;
            width=(int)Math.Ceiling((floor.MaxX-floor.MinX)/step)+1;
            depth=(int)Math.Ceiling((floor.MaxZ-floor.MinZ)/step)+1;
            supports=district.Boxes.Where(b=>Math.Abs(b.Center.Height+b.Size.Height/2-floor.Height)<.001f&&
                b.Center.X+b.Size.X/2>=floor.MinX&&b.Center.X-b.Size.X/2<=floor.MaxX&&
                b.Center.Z+b.Size.Z/2>=floor.MinZ&&b.Center.Z-b.Size.Z/2<=floor.MaxZ).ToArray();
            open=new bool[width*depth];edges=new byte[width*depth*2];
            for(int i=0;i<open.Length;i++)open[i]=Stand(Point(i));
        }
        private SpatialPoint Point(int i)=>new(floor.MinX+i%width*step,floor.MinZ+i/width*step,floor.Height);
        private bool Stand(SpatialPoint p)
        {
            const float r=SpatialBlockoutWorld.Radius;
            return floor.Contains(p)&&SpatialBlockoutWorld.SupportsFootprint(supports,p)&&!district.Map.StairBlocks(p,p)&&
                !Hits(p,p,r);
        }
        private bool Hits(SpatialPoint a,SpatialPoint b,float radius)
        {
            foreach(var box in district.Index.Along(a,b,radius+.01f))
                if(SpatialBlockoutWorld.Segment(a,b,box,radius,SpatialBlockoutWorld.Height))return true;
            return false;
        }
        private bool Passage(int from,int to)
        {
            int key=Math.Min(from,to)*2+(Math.Abs(from-to)==1?1:0);
            if(edges[key]==0)edges[key]=Clear(Point(from),Point(to))?(byte)1:(byte)2;
            return edges[key]==1;
        }
        private bool Clear(SpatialPoint a,SpatialPoint b)
        {
            if(district.Map.StairBlocks(a,b)||Hits(a,b,SpatialBlockoutWorld.Radius))return false;
            int samples=Math.Max(1,(int)Math.Ceiling(a.Distance(b)/.25f));
            for(int i=0;i<=samples;i++)if(!Stand(a.Toward(b,(float)i/samples)))return false;
            return true;
        }
        // A shortcut must not graze a corner, or rounding errors would catch on it.
        private bool Shortcut(SpatialPoint a,SpatialPoint b)=>Clear(a,b)&&!Hits(a,b,SpatialBlockoutWorld.Radius+.05f);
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
        public SpatialPoint[] Path(SpatialPoint from,SpatialPoint goal,IReadOnlyList<SpatialPoint>? crowd=null)
        {
            int start=Nearest(from),end=Nearest(goal);
            if(start<0||end<0)return Array.Empty<SpatialPoint>();
            var parent=new int[open.Length];Array.Fill(parent,-1);
            var queue=new Queue<int>();parent[start]=start;queue.Enqueue(start);
            while(queue.Count>0&&parent[end]<0)
            {
                int c=queue.Dequeue(),x=c%width,z=c/width;
                void Visit(int n){if(open[n]&&parent[n]<0&&(n==end||!VerticalRoutes.Taken(Point(n),crowd))&&Passage(c,n)){parent[n]=c;queue.Enqueue(n);}}
                if(x>0)Visit(c-1);if(x+1<width)Visit(c+1);
                if(z>0)Visit(c-width);if(z+1<depth)Visit(c+width);
            }
            if(parent[end]<0)return Array.Empty<SpatialPoint>();
            var result=new List<SpatialPoint>{goal};
            for(int c=end;;c=parent[c]){result.Add(Point(c));if(c==start)break;}
            result.Reverse();
            return VerticalRoutes.Straighten(from,result,(a,b)=>Shortcut(a,b)&&!VerticalRoutes.Crosses(a,b,crowd));
        }
    }

    internal sealed class VerticalResidentRoutine
    {
        private readonly VerticalDistrict district;
        private readonly SpatialPoint origin;
        private readonly int ordinal;
        private readonly VerticalTrade trade;
        private readonly VerticalRoom[] rooms;
        private VerticalRoom room;
        private int houseSurface;
        private int cycle,phase,index,wait,blocked,avoid,stalled,spent;
        private float round=1;
        // Where this body last made headway.
        private SpatialPoint headway;
        private bool detour;
        // The way it came, to walk back out of anywhere no route leaves from.
        private readonly List<SpatialPoint> trail=new();
        private int trailSurface,approach,fails,yielding,replan;
        private SpatialPoint? aside;
        private IReadOnlyList<SocialNeighbor> around=Array.Empty<SocialNeighbor>();
        private int[] outward=Array.Empty<int>(),homeward=Array.Empty<int>();
        private SpatialPoint[] ground=Array.Empty<SpatialPoint>();
        private SpatialPoint groundGoal;
        private int groundIndex;
        private bool hasGoal,lingering;
        private VerticalActivitySpot? spot;
        // The errand in the street; none while visiting a room.
        private VerticalActivitySpot? street;
        // The piece being used, while standing at it.
        public SpatialPoint? Attention=>lingering&&spot is {} s?
            new SpatialPoint(s.Stand.X+s.FaceX,s.Stand.Z+s.FaceZ,s.Stand.Height):(SpatialPoint?)null;
        public VerticalResidentRoutine(VerticalDistrict district,SpatialPoint origin,int ordinal,VerticalTrade trade=VerticalTrade.None)
        {
            this.district=district;this.origin=origin;this.ordinal=ordinal;this.trade=trade;
            var destinations=district.Rooms.ToList();
            var households=new VerticalPalaceHouseholds(district).Palaces;
            for(int i=0;i<district.Buildings.Count;i++)
            {
                // A lord's household is private: nobody calls there uninvited.
                var b=district.Buildings[i];if(b.Kind!="house")continue;
                if(households.Any(p=>p.X>b.MinX&&p.X<b.MaxX&&p.FrontZ+1>b.MinZ&&p.FrontZ+1<b.MaxZ))continue;
                destinations.Add(new VerticalRoom(i,4,b.MinX,b.MaxX,b.MinZ,b.MaxZ,3,
                    (b.MinX+b.MaxX)/2,b.MinZ,0,-1,0,b.MaxX-b.MinX));
            }
            rooms=destinations.ToArray();Prepare();
        }
        private void Prepare()
        {
            room=rooms[(int)(((long)ordinal*7+(long)cycle*3)%rooms.Length)];
            street=null;
            // A trade decides the next call; without one the visit goes from room to room and home again.
            if(trade!=VerticalTrade.None)
            {
                var stop=VerticalTrades.Stop(trade,ordinal+cycle);
                if(VerticalTrades.RoomKind(stop) is int kind)
                {
                    var fitting=rooms.Where(r=>r.Kind==kind).ToArray();
                    if(fitting.Length>0)room=fitting[(int)(((long)ordinal*5+(long)cycle*3)%fitting.Length)];
                }
                else
                {
                    var places=VerticalTrades.Places(district,stop);
                    if(places.Length>0)street=places[(int)(((long)ordinal*5+(long)cycle*3)%places.Length)];
                }
            }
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
            index=blocked=avoid=stalled=spent=approach=fails=0;hasGoal=lingering=detour=false;spot=street;aside=null;
            phase=street==null?0:7;
        }
        public void Reset(){cycle=0;wait=0;trail.Clear();Prepare();}
        // A conversation led this body away: carry on from wherever it stands now.
        public void Interrupt(TraversalBody body)
        {
            hasGoal=lingering=false;blocked=fails=0;aside=null;
            if(street!=null||body.SurfaceId!=1)return;
            if((phase==1||phase==6)&&!Within(body.Position,VerticalFloorGrid.Doorstep))phase=0;
            else if(phase==3||phase==4)phase=5;
        }
        // Eight seconds without headway: turn back from a floor, or call elsewhere.
        private void GiveUp(TraversalBody body)
        {
            fails=0;hasGoal=false;
            if(body.SurfaceId!=1)
            {
                if(phase==2||phase==3){homeward=VerticalResidentPaths.Find(district,body.SurfaceId,1);phase=4;index=0;}
            }
            else if(trade!=VerticalTrade.None)Next();
        }
        // Two people face to face, or someone coming off a flight onto a taken landing:
        // make room, then try again.
        private bool StepBack(TraversalBody body,SpatialPoint from)
        {
            SpatialPoint? best=null;float far=1.6f;
            for(int turn=0;turn<16;turn++)
            {
                double angle=(turn+ordinal%16)*Math.PI/8;
                foreach(float reach in new[]{2.4f,1.6f})
                {
                    var p=new SpatialPoint(body.Position.X+reach*(float)Math.Cos(angle),
                        body.Position.Z+reach*(float)Math.Sin(angle),body.Position.Height);
                    if(p.Distance(from)<=far||!district.Map.Contains(body.SurfaceId,p)||!district.ClearForBody(body.Position,p)||
                       around.Any(n=>n.Surface==body.SurfaceId&&n.Position.Distance(p)<.8f))continue;
                    best=p;far=p.Distance(from);
                }
            }
            if(best==null)return false;
            aside=best;yielding=0;fails=0;hasGoal=false;return true;
        }
        private SpatialPoint? Crowding(TraversalBody body)=>around
            .Where(n=>n.Surface==body.SurfaceId&&n.Position.Distance(body.Position) is >.05f and <1.3f)
            .OrderBy(n=>n.Position.Distance(body.Position)).Select(n=>(SpatialPoint?)n.Position).FirstOrDefault();
        // Straight to the chosen place, which was in plain reach when chosen.
        private bool Retreat(TraversalBody body,SpatialPoint back)
        {
            float dx=back.X-body.Position.X,dz=back.Z-body.Position.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<=.1f)return true;
            foreach(float turn in new[]{0f,45f,-45f,90f,-90f})
            {
                var (x,z)=Turn(dx/length,dz/length,turn);
                if(body.TryWalk(x,z,false))break;
            }
            return false;
        }
        private SpatialPoint Outside()=>new(room.DoorX+room.NormalX*1.8f,room.DoorZ+room.NormalZ*1.8f,0);
        private void Next()
        {
            cycle++;Prepare();
            wait=trade==VerticalTrade.Messenger?15:60+(ordinal%7)*15;
        }
        private bool Within(SpatialPoint p,float margin)=>p.Height<.05f&&
            p.X>=room.MinX-(room.NormalX<0?margin:0)&&p.X<=room.MaxX+(room.NormalX>0?margin:0)&&
            p.Z>=room.MinZ-(room.NormalZ<0?margin:0)&&p.Z<=room.MaxZ+(room.NormalZ>0?margin:0);
        // Everyone else on this floor near enough to be in the way.
        private List<SpatialPoint> Others(TraversalBody body,SpatialPoint goal)=>around
            .Where(n=>n.Surface==body.SurfaceId&&n.Position.Distance(body.Position) is >.05f and <8f&&n.Position.Distance(goal)>.9f)
            .Select(n=>n.Position).ToList();
        // Like anyone on foot, veer round someone just ahead; head on, both keep to the same side.
        private (float X,float Z) Past(TraversalBody body,float x,float z)
        {
            float length=(float)Math.Sqrt(x*x+z*z);
            if(length<.001f)return (x,z);
            float dx=x/length,dz=z/length;
            foreach(var n in around)
            {
                if(n.Surface!=body.SurfaceId||Math.Abs(n.Position.Height-body.Position.Height)>.5f)continue;
                float px=n.Position.X-body.Position.X,pz=n.Position.Z-body.Position.Z;
                float ahead=px*dx+pz*dz,aside=dx*pz-dz*px;
                if(ahead<=.05f||ahead>1.6f||Math.Abs(aside)>.85f)continue;
                return Turn(x,z,Math.Abs(aside)<.15f?40:-40*Math.Sign(aside));
            }
            return (x,z);
        }
        private static (float X,float Z) Turn(float x,float z,float degrees)
        {
            double a=degrees*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a);
            return (Math.Clamp((float)(x*c-z*s),-1,1),Math.Clamp((float)(z*c+x*s),-1,1));
        }
        private bool Move(TraversalBody body,SpatialPoint goal)
        {
            if(body.Position.Distance(goal)<=.10f){stalled=0;return true;}
            if(trailSurface!=body.SurfaceId){trail.Clear();trailSurface=body.SurfaceId;}
            // A metre of headway; shuffling to and fro in front of someone does not count.
            if(body.Position.Distance(headway)>1f)
            {
                headway=body.Position;stalled=fails=0;
                if(body.SurfaceId==1&&(trail.Count==0||trail[trail.Count-1].Distance(headway)>.7f))
                {
                    trail.Add(headway);
                    if(trail.Count>32)trail.RemoveAt(0);
                }
            }
            // A second without headway: plan again from here, round whoever is standing about.
            else if(++stalled>=30){stalled=0;detour=true;hasGoal=false;fails++;}
            var target=goal;
            bool indoors=false;
            if(body.SurfaceId==1&&room.Kind!=4&&street==null)
            {
                // Leave through the doorway before taking to the street.
                if(Within(body.Position,0)&&!Within(goal,VerticalFloorGrid.Doorstep))
                    goal=new SpatialPoint(room.DoorX+room.NormalX*1.8f,room.DoorZ+room.NormalZ*1.8f,0);
                // The finer grid is for crossing the threshold, not for the street past the door.
                indoors=(Within(body.Position,0)||Within(goal,0))&&
                    Within(body.Position,VerticalFloorGrid.Doorstep)&&Within(goal,VerticalFloorGrid.Doorstep);
            }
            if(body.SurfaceId>0)
            {
                // Looking for a way is costly: with none, look again only twice a second.
                if(!hasGoal||!groundGoal.Equals(goal)||ground.Length==0&&--replan<=0)
                {
                    SpatialPoint[] Plan(IReadOnlyList<SpatialPoint>? crowd)=>
                        indoors?VerticalFloorGrid.ForRoom(district,room).Path(body.Position,goal,crowd):
                        body.SurfaceId==1?VerticalGroundGrid.For(district).Unstuck(body.Position,goal,crowd):
                        VerticalFloorGrid.For(district,body.SurfaceId).Path(body.Position,goal,crowd);
                    ground=Plan(detour?Others(body,goal):null);
                    if(ground.Length==0&&detour)ground=Plan(null);
                    groundGoal=goal;groundIndex=0;hasGoal=true;detour=false;replan=15;
                }
                if(ground.Length==0)
                {
                    // Retrace a step in the street, or feel the way on a floor, then plan again.
                    while(trail.Count>0&&body.Position.Distance(trail[trail.Count-1])<=.3f)trail.RemoveAt(trail.Count-1);
                    if(body.SurfaceId==1)
                    {
                        if(trail.Count==0){blocked++;return false;}
                        target=trail[trail.Count-1];
                    }
                }
                else
                {
                    // Turn only at the corner itself, or the next leg clips it.
                    while(groundIndex<ground.Length-1&&body.Position.Distance(ground[groundIndex])<=.02f)groundIndex++;
                    target=ground[groundIndex];
                }
            }
            float dx=target.X-body.Position.X,dz=target.Z-body.Position.Z;
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<.00001f)return false;
            float step=TraversalBody.WalkSpeed/AuthoritativeArena.TickRate;
            float scale=Math.Min(1,length/step)/length;
            float x=dx*scale,z=dz*scale;
            // Going round something, do not turn straight back into it; a corner close by is just walked to.
            if(avoid>0)avoid--;
            if(avoid==0||length<.3f)
            {
                var (ax,az)=Past(body,x,z);
                if(body.TryWalk(ax,az,false)||body.TryWalk(x,z,false)){blocked=0;return false;}
            }
            // Keep going round the same way; only try the other when it is shut.
            if(avoid==0)round=ordinal%2==0?1:-1;
            foreach(float way in new[]{round,-round})
                foreach(float turn in new[]{45f,90f,135f})
                {
                    var (tx,tz)=Turn(x,z,way*turn);
                    if(!body.TryWalk(tx,tz,false))continue;
                    if(avoid==0||way!=round){round=way;avoid=20;}
                    blocked=0;return false;
                }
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
                // A piece that cannot be reached in twenty seconds is left alone.
                if(++approach>20*AuthoritativeArena.TickRate){approach=0;spot=null;blocked=0;hasGoal=false;return true;}
                if(Move(body,chosen.Stand))
                {lingering=true;wait=street==null?150+(ordinal%5)*45:VerticalTrades.Linger(trade,ordinal);return false;}
                if(blocked<40)return false; // Someone else may be standing there.
            }
            lingering=false;spot=null;blocked=0;hasGoal=false;return true;
        }
        public void Step(TraversalBody body,IReadOnlyList<SocialNeighbor>? neighbors=null)
        {
            if(body.State==TraversalState.Interrupted){body.TryRecoverFall();return;}
            if(body.State!=TraversalState.Grounded){body.Step();return;}
            if(wait>0){wait--;return;}
            around=neighbors??Array.Empty<SocialNeighbor>();
            if(aside is {} back)
            {
                if(!Retreat(body,back)&&++yielding<3*AuthoritativeArena.TickRate)return;
                aside=null;hasGoal=false;fails=0;wait=2*AuthoritativeArena.TickRate+ordinal%5*20;return;
            }
            if(fails>=8){GiveUp(body);return;}
            if(fails>=4&&Crowding(body) is {} other&&StepBack(body,other))return;
            // No call is worth two minutes in the street.
            if(trade!=VerticalTrade.None&&++spent>120*AuthoritativeArena.TickRate&&!lingering&&body.SurfaceId==1){Next();return;}
            if(phase==0)
            {
                if(Move(body,Outside())){phase=room.Kind==4?2:1;index=0;hasGoal=false;}
            }
            else if(phase==7){if(Use(body))Next();}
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
                    if(link.IsStair&&fails>=3&&body.Position.Distance(link.Entry)<1.5f&&StepBack(body,link.Entry))return;
                    if(Move(body,link.Entry))
                    {
                        if(body.TryStart(link.Id)){index++;hasGoal=false;blocked=0;}
                        else blocked++;
                    }
                }
            }
            else if(phase==3){if(Use(body)){phase=4;index=0;hasGoal=false;}}
            else if(Move(body,trade==VerticalTrade.None?origin:Outside()))Next();
            if(blocked>=120)
            {
                blocked=0;hasGoal=false;wait=30;
                if(body.SurfaceId!=1)
                {homeward=VerticalResidentPaths.Find(district,body.SurfaceId,1);phase=4;index=0;}
                // Someone with a trade gives up a call they cannot leave from and tries the next.
                else if(trade!=VerticalTrade.None&&phase==5)Next();
                else {phase=5;index=0;}
            }
        }
    }
}
