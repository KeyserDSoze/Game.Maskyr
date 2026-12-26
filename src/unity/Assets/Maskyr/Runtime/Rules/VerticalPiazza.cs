#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // A walkable room of the atlas: the inside of one cell on one floor, between the wall faces.
    public readonly struct PiazzaRoom
    {
        public readonly int Building,Floor,Cell,Surface;
        public readonly RoomUse Use;
        public readonly float MinX,MaxX,MinZ,MaxZ,Height,Ceiling;
        public readonly HomeTrade Trade;
        public PiazzaRoom(int building,int floor,int cell,int surface,RoomUse use,float minX,float maxX,float minZ,float maxZ,float height,float ceiling,
            HomeTrade trade=HomeTrade.None)
        {Building=building;Floor=floor;Cell=cell;Surface=surface;Use=use;MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;Height=height;Ceiling=ceiling;Trade=trade;}
        public float CentreX=>(MinX+MaxX)/2;
        public float CentreZ=>(MinZ+MaxZ)/2;
    }
    // A door, arch or window in a wall. AlongX: the wall runs east-west.
    public readonly struct PiazzaOpening
    {
        public readonly int Building,Floor;
        public readonly string Kind;
        public readonly float X,Z,Height,Width,Bottom,Top;
        public readonly bool AlongX;
        public PiazzaOpening(int building,int floor,string kind,float x,float z,float height,float width,float bottom,float top,bool alongX)
        {Building=building;Floor=floor;Kind=kind;X=x;Z=z;Height=height;Width=width;Bottom=bottom;Top=top;AlongX=alongX;}
    }
    // A piece of furniture or street fitting. Box is its collision box, or -1 for decoration.
    public readonly struct PiazzaFurniture
    {
        public readonly string Kind;
        public readonly float X,Z,Height,SizeX,SizeZ,SizeY,FaceX,FaceZ;
        public readonly int Room,Box,Surface;
        public PiazzaFurniture(string kind,int surface,float x,float z,float height,float sizeX,float sizeZ,float sizeY,float faceX,float faceZ,int room,int box)
        {Kind=kind;Surface=surface;X=x;Z=z;Height=height;SizeX=sizeX;SizeZ=sizeZ;SizeY=sizeY;FaceX=faceX;FaceZ=faceZ;Room=room;Box=box;}
    }
    // One straight flight of a dog-leg stair: it climbs from Bottom to Rim and lands just past it.
    public readonly struct PiazzaFlight
    {
        public readonly int Building,Cell,Floor,Link;
        public readonly SpatialPoint Bottom,Rim,Landing;
        public readonly float HalfWidth,OutwardX,OutwardZ;
        public PiazzaFlight(int building,int cell,int floor,int link,SpatialPoint bottom,SpatialPoint rim,SpatialPoint landing,float halfWidth,float outwardX,float outwardZ)
        {Building=building;Cell=cell;Floor=floor;Link=link;Bottom=bottom;Rim=rim;Landing=landing;HalfWidth=halfWidth;OutwardX=outwardX;OutwardZ=outwardZ;}
    }
    // Public layout of the Piazza del Pavone, for drawing it and for those who live in it.
    public sealed class PiazzaPlan
    {
        public readonly List<PiazzaRoom> Rooms=new();
        public readonly List<PiazzaOpening> Openings=new();
        public readonly List<VerticalDoor> Doors=new();
        public readonly List<PiazzaFurniture> Furniture=new();
        public readonly List<PiazzaFlight> Flights=new();
        // What each collision box is, in box order: "wall:A", "floor:H", "backdrop" and so on.
        public readonly List<string> Roles=new();
        public readonly List<VerticalHandhold> Handholds=new();
        public readonly List<VerticalActivitySpot> Spots=new();
        public readonly List<VerticalMovableSpawn> Movables=new();
        public readonly List<VerticalWindow> Windows=new();
        // A few places in every room and on every roof that can certainly be walked to.
        internal readonly List<(int Surface,SpatialPoint Point)> Walkable=new();
        internal readonly List<VerticalPulley> Pulleys=new();
    }

    public sealed partial class VerticalDistrict
    {
        public const string IdPiazza="piazza-del-pavone-v1";
        // The atlas quarter: 160 x 128 m, eight buildings around the square (#312).
        public static VerticalDistrict CreatePiazza()=>new PiazzaBuilder().Build();

        internal static VerticalDistrict FromPiazza(SpatialBounds bounds,List<SpatialBox> boxes,List<WalkSurface> surfaces,
            List<TraversalLink> links,List<VerticalBuilding> buildings,VerticalRoster roster,List<VerticalProp> props,PiazzaPlan plan)=>
            new VerticalDistrict(IdPiazza,bounds,boxes,surfaces,links,roster,buildings,props,movables:plan.Movables,windows:plan.Windows,
                piazza:plan);
    }

    internal sealed partial class PiazzaBuilder
    {
        public const float Slab=.2f,Outer=.4f,Inner=.3f,Strip=2.2f,StripGap=.2f,RailHeight=1f;
        private const float HalfWidth=Strip/2;
        private static float WX(float x)=>x-PiazzaAtlas.Width/2;
        private static float WZ(float y)=>PiazzaAtlas.Depth/2-y;

        private readonly List<SpatialBox> boxes=new();
        private readonly List<WalkSurface> surfaces=new();
        private readonly List<TraversalLink> links=new();
        private readonly PiazzaPlan plan=new();
        private readonly List<VerticalProp> props=new();
        private int wallLink=1000,stairLink=2000,walkLink=3000,jumpLink=3500,propLink=4000,propSurface=500,platformSurface=400,bridgeSurface=300,balconySurface=700;
        // A balcony off a tenement kitchen: half its width, how far it reaches out and its door.
        public const float BalconyHalf=1f,BalconyDepth=1.4f,BalconyDoorWidth=1.1f,BalconyDoorHeight=2.4f;
        // How far apart the windows of a face stand, at least.
        private const float WindowSpacing=4f;

        public VerticalDistrict Build()
        {
            var bounds=new SpatialBounds(-PiazzaAtlas.Width/2,PiazzaAtlas.Width/2,-PiazzaAtlas.Depth/2,PiazzaAtlas.Depth/2,-2,22);
            Box("ground",bounds.MinX,bounds.MaxX,bounds.MinZ,bounds.MaxZ,-.4f,0);
            surfaces.Add(new WalkSurface(1,bounds.MinX+.5f,bounds.MaxX-.5f,bounds.MinZ+.5f,bounds.MaxZ-.5f,0));
            // Centred on the bounds: the native world refuses a box whose centre lies outside them.
            Box("boundary",bounds.MinX-.2f,bounds.MinX+.2f,bounds.MinZ-.2f,bounds.MaxZ+.2f,0,22);
            Box("boundary",bounds.MaxX-.2f,bounds.MaxX+.2f,bounds.MinZ-.2f,bounds.MaxZ+.2f,0,22);
            Box("boundary",bounds.MinX-.2f,bounds.MaxX+.2f,bounds.MinZ-.2f,bounds.MinZ+.2f,0,22);
            Box("boundary",bounds.MinX-.2f,bounds.MaxX+.2f,bounds.MaxZ-.2f,bounds.MaxZ+.2f,0,22);
            var buildings=new List<VerticalBuilding>();
            var backdrop=PiazzaAtlas.Backdrop;
            for(int i=0;i<backdrop.Length;i++)
            {
                var b=backdrop[i];float height=10+i%3*2;
                Box("backdrop",WX(b.X0),WX(b.X1),WZ(b.Y1),WZ(b.Y0),0,height);
            }
            for(int i=0;i<PiazzaAtlas.Buildings.Length;i++)
            {
                var b=PiazzaAtlas.Buildings[i];
                buildings.Add(new VerticalBuilding("piazza",WX(b.X),WX(b.X+b.Width),WZ(b.Y+b.Depth),WZ(b.Y),Height(b,b.Floors.Length),"NegZ"));
                Shell(i);
                Stairs(i);
            }
            Bridges();
            RoofLinks();
            Parkour();
            Climbs();
            Hoists();
            Reservations();
            Square();
            Furnish();
            var spawns=PiazzaAtlas.Spawns.Take(8).Select((p,i)=>new SpatialSpawn(i+1,new SpatialPoint(WX(p.X),WZ(p.Y),0))).ToArray();
            var roster=PiazzaPeople.Roster(spawns,plan,boxes,surfaces);
            return VerticalDistrict.FromPiazza(bounds,boxes,surfaces,links,buildings,roster,props,plan);
        }

        // Raised where the atlas height would leave a room too low to walk in (B's second floor).
        public static float Height(AtlasBuilding b,int level)=>b.Id=='B'&&level==3?10.8f:b.Heights[level];
        public static int Surface(int building,int floor)=>floor==0?1:100+building*10+floor;
        private static int Index(char id)=>Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id==id);
        private static bool Courtyard(AtlasBuilding b)=>b.Floors[0].Rooms[4]==RoomUse.Courtyard||b.Floors[0].Rooms[4]==RoomUse.Garden;

        private int Box(string role,float x0,float x1,float z0,float z1,float y0,float y1)
        {
            if(x1-x0<.01f||z1-z0<.01f||y1-y0<.01f)return -1;
            boxes.Add(new SpatialBox(new SpatialPoint((x0+x1)/2,(z0+z1)/2,(y0+y1)/2),new SpatialPoint(x1-x0,z1-z0,y1-y0)));
            plan.Roles.Add(role);
            return boxes.Count-1;
        }

        // The cell between grid lines, and the part of it inside the walls.
        public static (float X0,float X1,float Z0,float Z1) Cell(AtlasBuilding b,int cell)
        {
            int c=cell%3,r=cell/3;
            return (WX(b.X+b.Width*b.AxisX[c]),WX(b.X+b.Width*b.AxisX[c+1]),WZ(b.Y+b.Depth*b.AxisY[r+1]),WZ(b.Y+b.Depth*b.AxisY[r]));
        }
        public static (float X0,float X1,float Z0,float Z1) Inside(AtlasBuilding b,int cell)
        {
            var (x0,x1,z0,z1)=Cell(b,cell);int c=cell%3,r=cell/3;
            return (x0+(c==0?Outer:Inner/2),x1-(c==2?Outer:Inner/2),z0+(r==2?Outer:Inner/2),z1-(r==0?Outer:Inner/2));
        }

        private readonly struct Gap
        {
            public readonly float Centre,Width,Bottom,Top;
            public readonly string Kind;
            public Gap(string kind,float centre,float width,float bottom,float top){Kind=kind;Centre=centre;Width=width;Bottom=bottom;Top=top;}
        }
        // A wall from y0 to y1 with openings; line0..line1 is its thickness, from..to its length.
        private void Wall(int building,int floor,string role,bool alongX,float line0,float line1,float from,float to,float y0,float y1,List<Gap> gaps)
        {
            void Piece(float a,float b,float low,float high)
            {
                if(alongX)Box(role,a,b,line0,line1,low,high);else Box(role,line0,line1,a,b,low,high);
            }
            float at=from;
            foreach(var gap in gaps.OrderBy(g=>g.Centre))
            {
                float start=gap.Centre-gap.Width/2,end=gap.Centre+gap.Width/2;
                Piece(at,start,y0,y1);
                if(gap.Bottom>0)Piece(start,end,y0,Math.Min(y1,y0+gap.Bottom));
                if(y0+gap.Top<y1)Piece(start,end,y0+gap.Top,y1);
                at=end;
                float line=(line0+line1)/2;
                plan.Openings.Add(new PiazzaOpening(building,floor,gap.Kind,alongX?gap.Centre:line,alongX?line:gap.Centre,
                    y0,gap.Width,gap.Bottom,Math.Min(gap.Top,y1-y0),alongX));
            }
            Piece(at,to,y0,y1);
        }

        // Walls, floors and roof of one building.
        private void Shell(int index)
        {
            var b=PiazzaAtlas.Buildings[index];
            float x0=WX(b.X),x1=WX(b.X+b.Width),z0=WZ(b.Y+b.Depth),z1=WZ(b.Y);
            int floors=b.Floors.Length;
            string Role(string what)=>what+":"+b.Id;
            var lit=new HashSet<(int Floor,int Cell)>();
            for(int f=0;f<floors;f++)
            {
                var floor=b.Floors[f];float y0=Height(b,f),y1=Height(b,f+1)-Slab;
                float door=Math.Min(PiazzaAtlas.DoorHeight,y1-y0);
                // Outer walls: the north and south ones take the corners.
                foreach(var (side,cells) in new[]{('N',new[]{0,1,2}),('S',new[]{6,7,8}),('W',new[]{0,3,6}),('E',new[]{2,5,8})})
                {
                    bool alongX=side=='N'||side=='S';
                    foreach(int cell in cells)
                    {
                        var (cx0,cx1,cz0,cz1)=Cell(b,cell);
                        float from=alongX?cx0:Math.Max(cz0,z0+Outer),to=alongX?cx1:Math.Min(cz1,z1-Outer);
                        var gaps=new List<Gap>();
                        float middle=alongX?(cx0+cx1)/2:(cz0+cz1)/2;
                        float line0=side=='N'?z1-Outer:side=='S'?z0:side=='W'?x0:x1-Outer;
                        if(f==0&&floor.Entrances.Any(e=>e.Side==side&&e.Cell==cell))
                        {
                            float height=Math.Min(2.8f,y1-y0),line=line0+Outer/2;
                            gaps.Add(new Gap("entrance",middle,PiazzaAtlas.PortalWidth,0,height));
                            var kind=PiazzaAtlas.Portal(b,side,cell);
                            plan.Doors.Add(new VerticalDoor(plan.Doors.Count+1,kind,alongX?middle:line,alongX?line:middle,y0,
                                PiazzaAtlas.PortalWidth,height,side=='W'?-1:side=='E'?1:0,side=='S'?-1:side=='N'?1:0,
                                PiazzaAtlas.ShutsAtNight(b,kind)));
                        }
                        if(f==1)
                        {
                            foreach(var bridge in PiazzaAtlas.Bridges)
                            {
                                bool north=bridge.To==b.Id&&side=='N'&&bridge.ToCell==cell;
                                bool south=bridge.From==b.Id&&side=='S'&&bridge.FromCell==cell;
                                if(north||south)gaps.Add(new Gap("bridge",WX(bridge.X0),bridge.Width-.4f,0,door));
                            }
                            foreach(var leap in Leaps)
                                if(leap.Building==b.Id&&leap.Side==side&&leap.Cell==cell)gaps.Add(new Gap("leap",middle,leap.Width,1f,Math.Min(3.4f,y1-y0)));
                        }
                        // The homes whose kitchen reaches this face each get a balcony before it.
                        var balconies=new List<float>();
                        if((side=='N'&&cell/3==0||side=='S'&&cell/3==2)&&floor.Homes.FirstOrDefault(h=>h.Cell==cell).Trades is {} trades)
                            foreach(var (s0,s1) in Spans(b,cell,trades.Length))
                            {
                                balconies.Add(BalconyAt(b,side,cell,s0,s1));
                                gaps.Add(new Gap("balcony",balconies[^1],BalconyDoorWidth,0,Math.Min(BalconyDoorHeight,y1-y0)));
                            }
                        // No window looks down on the roof of a covered bridge, or behind the stones of a fixed route up.
                        var taken=gaps.ToList();
                        if((side,cell) is ('N',1) or ('S',7) or ('W',3) or ('E',5))
                            taken.Add(new Gap("climb",alongX?cx0+(cx1-cx0)*.22f:cz0+(cz1-cz0)*.22f,.6f,0,0));
                        if(f==2)
                            foreach(var bridge in PiazzaAtlas.Bridges)
                                if(bridge.To==b.Id&&side=='N'&&bridge.ToCell==cell||bridge.From==b.Id&&side=='S'&&bridge.FromCell==cell)
                                    taken.Add(new Gap("bridge",WX(bridge.X0),bridge.Width+.4f,0,0));
                        // Nor behind the braces of a walkway between roofs.
                        if(f==b.Floors.Length-1)
                            foreach(var link in PiazzaAtlas.RoofLinks)
                                if(side=='E'&&link.From==b.Id||side=='W'&&link.To==b.Id)
                                    taken.Add(new Gap("walkway",WZ(link.Y0),link.Width+.2f,0,0));
                        // A room to sleep in has one window: its other walls are for the beds.
                        bool sleeping=floor.Rooms[cell] is RoomUse.Bedroom or RoomUse.GuestRoom or RoomUse.ServantRoom or
                            RoomUse.PrivateRoom or RoomUse.Dormitory;
                        if(f>0&&y1-y0>VerticalWindow.Head&&!(sleeping&&lit.Contains((f,cell))))
                            foreach(float centre in WindowsAlong(b,f,cell,alongX,from,to,taken).Take(sleeping?1:int.MaxValue).ToArray())
                            {
                                gaps.Add(new Gap("window",centre,VerticalWindow.Width,VerticalWindow.Sill,VerticalWindow.Head));
                                var (wx,wz)=Face(b,side,centre);var (nx,nz)=Normal(side);
                                plan.Windows.Add(new VerticalWindow(plan.Windows.Count+1,index,Surface(index,f),0,wx,wz,y0,nx,nz,0,true,
                                    b.Id is 'A' or 'B' or 'D'));
                                lit.Add((f,cell));
                            }
                        Wall(index,f,Role("wall"),alongX,line0,line0+Outer,from,to,y0,y1,gaps);
                        foreach(float centre in balconies)
                            Balcony(index,f,centre,side=='N'?z1:z0,side=='N'?1:-1,y0,Math.Min(BalconyDoorHeight,y1-y0));
                    }
                }
                // Inner walls along the grid lines.
                foreach(var (a,c) in new[]{(0,1),(1,2),(3,4),(4,5),(6,7),(7,8),(0,3),(3,6),(1,4),(4,7),(2,5),(5,8)})
                {
                    if(floor.Open.Any(o=>o.A==a&&o.B==c||o.A==c&&o.B==a))continue;
                    bool alongX=c-a==3;
                    // A home runs on across this line, up to the corridor.
                    if(alongX&&(Shared(floor,a)&&c/3==1||Shared(floor,c)&&a/3==1))continue;
                    var (ax0,ax1,az0,az1)=Cell(b,a);
                    float line=alongX?az0:ax1,from=(alongX?ax0:az0)-Inner/2,to=(alongX?ax1:az1)+Inner/2;
                    bool voidA=floor.Rooms[a]==RoomUse.Void,voidC=floor.Rooms[c]==RoomUse.Void;
                    var other=floor.Rooms[voidA?c:a];
                    if((voidA||voidC)&&(other==RoomUse.Loggia||other==RoomUse.Gallery))
                    {
                        // An open loggia over the courtyard: a parapet to vault and columns.
                        float inward=voidA?-1:1;
                        float line0=alongX?line-Inner/2:line-(inward>0?Inner/2:0),line1=line0+Inner/2;
                        Wall(index,f,Role("parapet"),alongX,line0,line1,from,to,y0,y0+RailHeight,new List<Gap>());
                        float length=to-from,centre=(from+to)/2;
                        foreach(float at in new[]{from+.3f,centre-length*.25f,centre+length*.25f,to-.3f})
                        {
                            if(alongX)Box(Role("column"),at-.18f,at+.18f,line-.18f,line+.18f,y0,y1);
                            else Box(Role("column"),line-.18f,line+.18f,at-.18f,at+.18f,y0,y1);
                        }
                        continue;
                    }
                    var gaps=new List<Gap>();
                    if(floor.Doors.Any(d=>d.A==a&&d.B==c||d.A==c&&d.B==a))
                        gaps.Add(new Gap("door",(from+to)/2,PiazzaAtlas.DoorWidth,0,door));
                    // Walls run into the outer ones and never out of the face, which would break the holds on it.
                    Wall(index,f,Role("wall"),alongX,line-Inner/2,line+Inner/2,Math.Max(from,(alongX?x0:z0)+Inner/2),
                        Math.Min(to,(alongX?x1:z1)-Inner/2),y0,y1,gaps);
                }
                Partitions(index,f,y0,y1,door);
            }
            // Floors above the ground, and the roof.
            for(int level=1;level<=floors;level++)
            {
                float top=Height(b,level);
                bool roof=level==floors;
                for(int cell=0;cell<9;cell++)
                {
                    if(Courtyard(b)&&cell==4)continue;
                    var (cx0,cx1,cz0,cz1)=Cell(b,cell);
                    var holes=b.Stairs.Contains(cell)?new[]{Hole(b,cell,level-1)}:Array.Empty<(float,float,float,float)>();
                    foreach(var r in Without((cx0,cx1,cz0,cz1),holes))
                        Box((roof?"roof:":"floor:")+b.Id,r.X0,r.X1,r.Z0,r.Z1,top-Slab,top);
                }
                surfaces.Add(new WalkSurface(Surface(index,level),x0+Outer,x1-Outer,z0+Outer,z1-Outer,top));
            }
            for(int f=0;f<floors;f++)
                for(int cell=0;cell<9;cell++)
                {
                    var use=b.Floors[f].Rooms[cell];
                    if(use==RoomUse.Void)continue;
                    var (ix0,ix1,iz0,iz1)=Inside(b,cell);
                    float ceiling=Courtyard(b)&&cell==4?Height(b,floors):Height(b,f+1)-Slab;
                    var shared=b.Floors[f].Homes.FirstOrDefault(h=>h.Cell==cell);
                    if(shared.Trades==null)
                    {
                        if(b.Floors[f].Corridor>0&&cell/3==1)(iz0,iz1)=Common(b,f,cell);
                        plan.Rooms.Add(new PiazzaRoom(index,f,cell,Surface(index,f),use,ix0,ix1,iz0,iz1,Height(b,f),ceiling));
                        continue;
                    }
                    var depths=Divided(b,f,cell);
                    var spans=Spans(b,cell,shared.Trades.Length);
                    for(int k=0;k<spans.Length;k++)
                        foreach(var (room,z) in new[]{(RoomUse.Workroom,depths.Work),(RoomUse.Dwelling,depths.Sala),(RoomUse.Chamber,depths.Camera)})
                            plan.Rooms.Add(new PiazzaRoom(index,f,cell,Surface(index,f),room,spans[k].X0,spans[k].X1,z.Z0,z.Z1,
                                Height(b,f),ceiling,shared.Trades[k]));
                }
        }

        // Where a face of an upper room takes its windows: evenly along it, clear of every other opening.
        private static IEnumerable<float> WindowsAlong(AtlasBuilding b,int floor,int cell,bool alongX,float from,float to,List<Gap> gaps)
        {
            var storey=b.Floors[floor];
            if(storey.Rooms[cell]==RoomUse.Void||b.Stairs.Contains(cell))yield break;
            if(Shared(storey,cell))
            {
                // The homes' front faces have their balconies; to the side, the window is where the household cooks.
                if(alongX)yield break;
                var sala=Divided(b,floor,cell).Sala;
                from=Math.Max(from,sala.Z0);to=Math.Min(to,sala.Z1);
            }
            int count=Math.Max(1,(int)((to-from)/WindowSpacing));
            float half=VerticalWindow.Width/2+.2f,last=float.NegativeInfinity;
            for(int i=0;i<count;i++)
                // A little to one side where something is in the way.
                foreach(float shift in new[]{0f,.7f,-.7f,1.3f,-1.3f})
                {
                    float centre=from+(to-from)*(i+.5f)/count+shift;
                    if(centre-half<from||centre+half>to||centre-last<2*half||gaps.Any(g=>Math.Abs(g.Centre-centre)<g.Width/2+half))continue;
                    last=centre;yield return centre;break;
                }
        }

        // In the middle of the home, clear of the fixed route up the face and of a hoist's rope.
        private static float BalconyAt(AtlasBuilding b,char side,int cell,float from,float to)
        {
            var (x0,x1,_,_)=Cell(b,cell);
            var taken=new List<float>();
            if(side=='N'&&cell==1||side=='S'&&cell==7)taken.Add(x0+(x1-x0)*.22f);
            if(side=='N')foreach(var p in PiazzaAtlas.Pulleys)
                if(p.Building==b.Id&&p.Y<=b.Y)taken.Add(WX(p.Id=="C3"?p.X+3.5f:p.X));
            float middle=(from+to)/2;
            foreach(float shift in new[]{0f,.5f,-.5f,1f,-1f,1.5f,-1.5f})
            {
                float at=middle+shift;
                if(at-BalconyHalf>=from&&at+BalconyHalf<=to&&taken.All(t=>Math.Abs(t-at)>=BalconyHalf+SpatialBlockoutWorld.Radius+.05f))
                    return at;
            }
            return middle;
        }
        private void Balcony(int building,int floor,float x,float face,int way,float y,float height)
        {
            var b=PiazzaAtlas.Buildings[building];
            float far=face+way*BalconyDepth,line=face-way*Outer/2;
            Box("balcony:"+b.Id,x-BalconyHalf,x+BalconyHalf,Math.Min(face,far),Math.Max(face,far),y-Slab,y);
            int surface=balconySurface++;
            // A body stands where the slab carries the whole of its footprint.
            float stand=BalconyHalf-SpatialBlockoutWorld.Radius,edge=far-way*SpatialBlockoutWorld.Radius;
            surfaces.Add(new WalkSurface(surface,x-stand,x+stand,Math.Min(face+way*.1f,edge),Math.Max(face+way*.1f,edge),y));
            Walkway(Surface(building,floor),surface,new SpatialPoint(x,face-way*.9f,y),new SpatialPoint(x,face+way*.6f,y));
            plan.Doors.Add(new VerticalDoor(plan.Doors.Count+1,DoorKind.Balcony,x,line,y,BalconyDoorWidth,height,0,way,false));
        }

        private static bool Shared(AtlasFloor floor,int cell)=>floor.Homes.Any(h=>h.Cell==cell);
        // The width of each home in a shared cell, between the party walls.
        private static (float X0,float X1)[] Spans(AtlasBuilding b,int cell,int homes)
        {
            var (x0,x1,_,_)=Inside(b,cell);
            float width=(x1-x0-(homes-1)*PiazzaAtlas.PartyWall)/homes;
            return Enumerable.Range(0,homes).Select(k=>(x0+k*(width+PiazzaAtlas.PartyWall),x0+k*(width+PiazzaAtlas.PartyWall)+width)).ToArray();
        }
        // The two faces of the corridor along the middle of the house.
        private static (float Z0,float Z1) Corridor(AtlasBuilding b,int floor)
        {
            var (_,_,z0,z1)=Cell(b,4);
            float middle=(z0+z1)/2,half=b.Floors[floor].Corridor/2;
            return (middle-half,middle+half);
        }
        // What is left to all of a cell of the middle row: the corridor, and the floor beyond it where no home is.
        private static (float Z0,float Z1) Common(AtlasBuilding b,int floor,int cell)
        {
            var (_,_,z0,z1)=Inside(b,cell);
            var corridor=Corridor(b,floor);
            // Rows run north to south: the cell above lies beyond the greater z.
            return (Shared(b.Floors[floor],cell+3)?corridor.Z0:z0,Shared(b.Floors[floor],cell-3)?corridor.Z1:z1);
        }
        // Front to back from the corridor: the room of the trade, the camera and, on the facade with its
        // balcony, the sala where the household cooks.
        private static ((float Z0,float Z1) Work,(float Z0,float Z1) Sala,(float Z0,float Z1) Camera) Divided(AtlasBuilding b,int floor,int cell)
        {
            var (_,_,z0,z1)=Inside(b,cell);
            var corridor=Corridor(b,floor);
            float way=cell/3==0?1:-1,front=(way>0?corridor.Z1:corridor.Z0)+way*Inner,back=way>0?z1:z0;
            float At(float depth)=>front+way*depth;
            (float,float) Between(float near,float far)=>(Math.Min(At(near),At(far)),Math.Max(At(near),At(far)));
            float total=Math.Abs(back-front),sala=PiazzaAtlas.WorkroomDepth+PiazzaAtlas.CameraDepth+2*PiazzaAtlas.Screen;
            return (Between(0,PiazzaAtlas.WorkroomDepth),
                Between(sala,total),
                Between(PiazzaAtlas.WorkroomDepth+PiazzaAtlas.Screen,sala-PiazzaAtlas.Screen));
        }
        // The corridor wall with its front doors, the walls between households and, in each home,
        // two screens with a doorway from one room to the next.
        private void Partitions(int building,int floor,float y0,float y1,float door)
        {
            var b=PiazzaAtlas.Buildings[building];
            foreach(var (cell,trades) in b.Floors[floor].Homes)
            {
                var spans=Spans(b,cell,trades.Length);
                var depths=Divided(b,floor,cell);
                var (cx0,cx1,_,_)=Cell(b,cell);
                bool north=cell/3==0;
                float back=north?depths.Sala.Z1:depths.Sala.Z0,front=north?depths.Work.Z0:depths.Work.Z1;
                Wall(building,floor,"wall:"+b.Id,true,north?front-Inner:front,north?front:front+Inner,
                    Math.Max(cx0-Inner/2,WX(b.X)+Inner/2),Math.Min(cx1+Inner/2,WX(b.X+b.Width)-Inner/2),y0,y1,
                    spans.Select(s=>new Gap("front",(s.X0+s.X1)/2,PiazzaAtlas.DoorWidth,0,door)).ToList());
                // Every household has its own door onto the corridor.
                foreach(var s in spans)
                    plan.Doors.Add(new VerticalDoor(plan.Doors.Count+1,DoorKind.Home,(s.X0+s.X1)/2,north?front-Inner/2:front+Inner/2,y0,
                        PiazzaAtlas.DoorWidth,door,0,north?-1:1,false));
                for(int k=0;k<spans.Length;k++)
                {
                    var (x0,x1)=spans[k];
                    if(k>0)Wall(building,floor,"wall:"+b.Id,false,x0-PiazzaAtlas.PartyWall,x0,Math.Min(front,back),Math.Max(front,back),y0,y1,new List<Gap>());
                    // The doorways of a home stand in line beside one wall, so the camera is walked through
                    // along that side and the bed takes the other; from home to home they change sides.
                    float beside=k%2==0?x0+PiazzaAtlas.InnerDoor/2+.25f:x1-PiazzaAtlas.InnerDoor/2-.25f;
                    foreach(float line in new[]{north?depths.Work.Z1:depths.Camera.Z1,north?depths.Camera.Z1:depths.Sala.Z1})
                        Wall(building,floor,"screen:"+b.Id,true,line,line+PiazzaAtlas.Screen,x0,x1,y0,y1,
                            new List<Gap>{new Gap("inner",beside,PiazzaAtlas.InnerDoor,0,door)});
                }
            }
        }

        private static IEnumerable<(float X0,float X1,float Z0,float Z1)> Without((float X0,float X1,float Z0,float Z1) r,(float X0,float X1,float Z0,float Z1)[] holes)
        {
            var parts=new List<(float X0,float X1,float Z0,float Z1)>{r};
            foreach(var h in holes)
            {
                var next=new List<(float X0,float X1,float Z0,float Z1)>();
                foreach(var p in parts)
                {
                    if(h.X1<=p.X0||h.X0>=p.X1||h.Z1<=p.Z0||h.Z0>=p.Z1){next.Add(p);continue;}
                    if(h.X0>p.X0)next.Add((p.X0,h.X0,p.Z0,p.Z1));
                    if(h.X1<p.X1)next.Add((h.X1,p.X1,p.Z0,p.Z1));
                    float left=Math.Max(p.X0,h.X0),right=Math.Min(p.X1,h.X1);
                    if(h.Z0>p.Z0)next.Add((left,right,p.Z0,h.Z0));
                    if(h.Z1<p.Z1)next.Add((left,right,h.Z1,p.Z1));
                }
                parts=next;
            }
            return parts.Where(p=>p.X1-p.X0>.01f&&p.Z1-p.Z0>.01f);
        }

        // A stair room holds a dog-leg against one outer wall: s runs along it from the corner,
        // t across from the wall. It never stands where a door or a covered bridge needs the floor.
        internal readonly struct StairFrame
        {
            public readonly float CornerX,CornerZ,AlongX,AlongZ,AcrossX,AcrossZ,Length;
            public StairFrame(float cx,float cz,float ax,float az,float tx,float tz,float length)
            {CornerX=cx;CornerZ=cz;AlongX=ax;AlongZ=az;AcrossX=tx;AcrossZ=tz;Length=length;}
            public (float X,float Z) At(float s,float t)=>(CornerX+AlongX*s+AcrossX*t,CornerZ+AlongZ*s+AcrossZ*t);
            public SpatialPoint P(float s,float t,float height){var p=At(s,t);return new SpatialPoint(p.X,p.Z,height);}
            public (float X0,float X1,float Z0,float Z1) Rect(float s0,float s1,float t0,float t1)
            {
                var a=At(s0,t0);var b=At(s1,t1);
                return (Math.Min(a.X,b.X),Math.Max(a.X,b.X),Math.Min(a.Z,b.Z),Math.Max(a.Z,b.Z));
            }
        }
        internal static StairFrame Frame(AtlasBuilding b,int cell)
        {
            var (x0,x1,z0,z1)=Inside(b,cell);
            bool west=cell%3==0,north=cell/3==0;
            float cx=west?x0:x1,cz=north?z1:z0,ux=west?1:-1,vz=north?-1:1;
            // Along the longer wall, except where a covered bridge comes through the north or south one.
            bool bridged=PiazzaAtlas.Bridges.Any(g=>g.From==b.Id&&g.FromCell==cell||g.To==b.Id&&g.ToCell==cell);
            bool alongZ=bridged||z1-z0>=x1-x0;
            // In a long hall the stair keeps to its corner.
            return alongZ?new StairFrame(cx,cz,0,vz,ux,0,Math.Min(Longest,z1-z0)):new StairFrame(cx,cz,ux,0,0,vz,Math.Min(Longest,x1-x0));
        }
        private const float Headroom=.95f;
        private const float Longest=9.5f,BottomInset=.7f,RimNearCorner=1.9f,LandingPast=1.1f,CornerStart=1.2f,RimBeforeEnd=1.9f;
        // Even floors climb toward the corner against the wall, odd ones away from it beside them.
        private static (float Bottom,float Rim,float Landing,float Across) Flight(StairFrame frame,int floor)=>
            floor%2==0?(frame.Length-BottomInset,RimNearCorner,RimNearCorner-LandingPast,HalfWidth):
                (CornerStart,frame.Length-RimBeforeEnd,frame.Length-RimBeforeEnd+LandingPast,Strip+StripGap+HalfWidth);
        private static (float S0,float S1) Open(StairFrame frame,AtlasBuilding b,int floor)
        {
            var (bottom,rim,_,_)=Flight(frame,floor);
            float rise=Height(b,floor+1)-Height(b,floor);
            // Open wherever a climbing head would meet the slab above, with room for
            // whoever set off from a step behind the foot and so climbs a little early.
            float low=Math.Max(0,1-(SpatialBlockoutWorld.Height+Slab)/rise);
            float from=bottom+(rim-bottom)*low;
            return floor%2==0?(rim-.65f,Math.Min(frame.Length,from+Headroom)):(Math.Max(0,from-Headroom),rim+.65f);
        }
        private static (float X0,float X1,float Z0,float Z1) Hole(AtlasBuilding b,int cell,int floor)
        {
            var frame=Frame(b,cell);var (s0,s1)=Open(frame,b,floor);
            var across=Flight(frame,floor).Across;
            float t0=floor%2==0?-Outer:across-HalfWidth,t1=floor%2==0?Strip:across+HalfWidth;
            return frame.Rect(s0,s1,t0,t1);
        }

        private void Stairs(int index)
        {
            var b=PiazzaAtlas.Buildings[index];
            foreach(int cell in b.Stairs)
            {
                var frame=Frame(b,cell);
                for(int f=0;f<b.Floors.Length;f++)
                {
                    float low=Height(b,f),high=Height(b,f+1);
                    var (bottom,rim,landing,across)=Flight(frame,f);
                    var start=frame.P(bottom,across,low);var top=frame.P(rim,across,high);var end=frame.P(landing,across,high);
                    float length=Math.Abs(bottom-rim)+LandingPast;
                    int up=stairLink++,down=stairLink++;
                    links.Add(new TraversalLink(up,Surface(index,f),Surface(index,f+1),TraversalKind.Climb,start,end,
                        Math.Min(300,(int)Math.Ceiling(length/1.8f*AuthoritativeArena.TickRate)),top){IsStair=true,SolidHalfWidth=HalfWidth});
                    links.Add(new TraversalLink(down,Surface(index,f+1),Surface(index,f),TraversalKind.Drop,end,start,
                        Math.Min(300,(int)Math.Ceiling(length/2.2f*AuthoritativeArena.TickRate)),top){IsStair=true,SolidHalfWidth=HalfWidth});
                    // Where the stair comes out on the roof a hatch keeps out the rain and strangers.
                    if(f==b.Floors.Length-1)
                    {
                        var hole=Hole(b,cell,f);float sizeX=hole.X1-hole.X0,sizeZ=hole.Z1-hole.Z0;
                        bool alongX=frame.AcrossX!=0;
                        plan.Doors.Add(new VerticalDoor(plan.Doors.Count+1,DoorKind.Hatch,(hole.X0+hole.X1)/2,(hole.Z0+hole.Z1)/2,
                            high-Slab,alongX?sizeZ:sizeX,Slab,frame.AcrossX,frame.AcrossZ,false,alongX?sizeX:sizeZ));
                    }
                    var outward=(-frame.AcrossX,-frame.AcrossZ);
                    plan.Flights.Add(new PiazzaFlight(index,cell,f,up,start,top,end,HalfWidth,outward.Item1,outward.Item2));
                    // Masonry under the low end, so nobody walks into the steps.
                    for(float s=0;s<Math.Abs(bottom-rim)-.45f;s+=.5f)
                    {
                        float direction=Math.Sign(rim-bottom);
                        float a=bottom+direction*s,c=bottom+direction*Math.Min(Math.Abs(bottom-rim),s+.5f);
                        float under=low+(high-low)*Math.Max(0,s-.45f)/Math.Abs(bottom-rim)-.02f;
                        if(under-low<.3f)continue;
                        if(under-low>SpatialBlockoutWorld.Height+.35f)break;
                        var r=frame.Rect(Math.Min(a,c),Math.Max(a,c),across-HalfWidth,across+HalfWidth);
                        Box("stairfill:"+b.Id,r.X0,r.X1,r.Z0,r.Z1,low,under);
                    }
                    // Rails around the opening in the floor above.
                    var (h0,h1)=Open(frame,b,f);
                    float side=f%2==0?Strip+.05f:across-HalfWidth-.15f;
                    var rail=frame.Rect(h0,h1,side,side+.1f);
                    Box("rail:"+b.Id,rail.X0,rail.X1,rail.Z0,rail.Z1,high,high+RailHeight);
                    if(f%2==1)
                    {
                        var far=frame.Rect(h0,h1,across+HalfWidth,across+HalfWidth+.1f);
                        Box("rail:"+b.Id,far.X0,far.X1,far.Z0,far.Z1,high,high+RailHeight);
                    }
                    float cap=f%2==0?h1:h0-.1f;
                    if(f%2==0?h1<frame.Length-.2f:h0>.2f)
                    {
                        var end0=frame.Rect(cap,cap+.1f,f%2==0?0:across-HalfWidth,f%2==0?Strip+.05f:across+HalfWidth+.1f);
                        Box("rail:"+b.Id,end0.X0,end0.X1,end0.Z0,end0.Z1,high,high+RailHeight);
                    }
                }
            }
        }

        private void Walkway(int from,int to,SpatialPoint a,SpatialPoint b)
        {
            links.Add(new TraversalLink(walkLink++,from,to,TraversalKind.Door,a,b,30));
            links.Add(new TraversalLink(walkLink++,to,from,TraversalKind.Door,b,a,30));
        }

        // The two covered bridges at the first floor.
        private void Bridges()
        {
            foreach(var span in PiazzaAtlas.Bridges)
            {
                float x=WX(span.X0),north=WZ(span.Y0),south=WZ(span.Y1),half=span.Width/2,floor=span.Z0;
                int surface=bridgeSurface++;
                Box("bridge",x-half,x+half,south-Slab,north+Slab,floor-.25f,floor);
                surfaces.Add(new WalkSurface(surface,x-half+.2f,x+half-.2f,south,north,floor));
                Box("bridge",x-half,x-half+.2f,south,north,floor,floor+2.7f);
                Box("bridge",x+half-.2f,x+half,south,north,floor,floor+2.7f);
                Box("bridgeroof",x-half-.2f,x+half+.2f,south,north,floor+2.7f,floor+2.9f);
                Walkway(Surface(Index(span.From),1),surface,new SpatialPoint(x,north+.9f,floor),new SpatialPoint(x,north-.9f,floor));
                Walkway(surface,Surface(Index(span.To),1),new SpatialPoint(x,south+.9f,floor),new SpatialPoint(x,south-.9f,floor));
            }
        }

        private void Jump(int from,int to,SpatialPoint a,SpatialPoint b)
        {
            links.Add(new TraversalLink(jumpLink++,from,to,TraversalKind.Jump,a,b,24,
                new SpatialPoint((a.X+b.X)/2,(a.Z+b.Z)/2,Math.Max(a.Height,b.Height)+.7f)));
        }
        private int Platform(float x0,float x1,float z,float width,float height)
        {
            int surface=platformSurface++;
            Box("scaffold",x0,x1,z-width/2,z+width/2,height-Slab,height);
            surfaces.Add(new WalkSurface(surface,x0,x1,z-width/2,z+width/2,height));
            return surface;
        }
        private int Roof(char id)=>Surface(Index(id),PiazzaAtlas.Buildings[Index(id)].Floors.Length);
        private float RoofHeight(char id){var b=PiazzaAtlas.Buildings[Index(id)];return Height(b,b.Floors.Length);}

        // R1 platforms and a short jump, R2 a beam, R3 a stepped scaffold.
        private void RoofLinks()
        {
            {
                float z=WZ(27),a=RoofHeight('A'),b=RoofHeight('B');
                int first=Platform(WX(51),WX(55),z,2.4f,a),second=Platform(WX(56.8f),WX(61),z,2.4f,b);
                Walkway(Roof('A'),first,new SpatialPoint(WX(49.8f),z,a),new SpatialPoint(WX(52),z,a));
                Walkway(second,Roof('B'),new SpatialPoint(WX(60.2f),z,b),new SpatialPoint(WX(62.2f),z,b));
                Jump(first,second,new SpatialPoint(WX(54.6f),z,a),new SpatialPoint(WX(57.4f),z,b));
                Jump(second,first,new SpatialPoint(WX(57.4f),z,b),new SpatialPoint(WX(54.6f),z,a));
            }
            {
                float z=WZ(104),h=RoofHeight('G');
                int beam=Platform(WX(54),WX(65),z,1.5f,h);
                Walkway(Roof('G'),beam,new SpatialPoint(WX(53.2f),z,h),new SpatialPoint(WX(54.8f),z,h));
                Walkway(beam,Roof('F'),new SpatialPoint(WX(64.2f),z,h),new SpatialPoint(WX(65.8f),z,h));
            }
            {
                float z=WZ(103),low=RoofHeight('F'),high=RoofHeight('E'),middle=(low+high)/2;
                int first=Platform(WX(108),WX(111.5f),z,1.6f,low),second=Platform(WX(112.6f),WX(115.4f),z,1.6f,middle),
                    third=Platform(WX(116.4f),WX(119),z,1.6f,high);
                Walkway(Roof('F'),first,new SpatialPoint(WX(107.2f),z,low),new SpatialPoint(WX(109),z,low));
                Walkway(third,Roof('E'),new SpatialPoint(WX(118.2f),z,high),new SpatialPoint(WX(120),z,high));
                Jump(first,second,new SpatialPoint(WX(111.1f),z,low),new SpatialPoint(WX(113),z,middle));
                Jump(second,first,new SpatialPoint(WX(113),z,middle),new SpatialPoint(WX(111.1f),z,low));
                Jump(second,third,new SpatialPoint(WX(115),z,middle),new SpatialPoint(WX(116.8f),z,high));
                Jump(third,second,new SpatialPoint(WX(116.8f),z,high),new SpatialPoint(WX(115),z,middle));
            }
        }

        // Openings on the first floor to vault out of: the atlas's window and balcony routes.
        private static readonly (char Building,char Side,int Cell,float Width)[] Leaps=
        {
            ('C','W',3,1.6f),('D','E',5,3.2f),('H','E',5,1.6f)
        };
        private static (float X,float Z) Normal(char side)=>side=='N'?(0,1):side=='S'?(0,-1):side=='W'?(-1,0):(1,0);
        // The point of a building's face at the given place along it.
        private static (float X,float Z) Face(AtlasBuilding b,char side,float along)=>side=='N'?(along,WZ(b.Y)):
            side=='S'?(along,WZ(b.Y+b.Depth)):side=='W'?(WX(b.X),along):(WX(b.X+b.Width),along);

        // Interior acrobatics: out of loggias into the courts, and out of low windows.
        private void Parkour()
        {
            void Down(int from,SpatialPoint entry,SpatialPoint beyond)
            {
                float lift=entry.Height+1.15f;
                var exit=new SpatialPoint(beyond.X,beyond.Z,0);
                var link=new TraversalLink(wallLink++,from,1,TraversalKind.Drop,entry,exit,36,
                    new SpatialPoint(entry.X,entry.Z,lift),new SpatialPoint(beyond.X,beyond.Z,lift));
                links.Add(link);
            }
            foreach(char id in new[]{'A','B'})
            {
                var b=PiazzaAtlas.Buildings[Index(id)];
                var (x0,x1,z0,z1)=Cell(b,4);
                float z=(z0+z1)/2;
                // A's west loggia and B's east gallery look into their courts.
                bool west=id=='A';
                float line=west?x0:x1,inside=line+(west?-1.1f:1.1f),outside=line+(west?.95f:-.95f);
                Down(Surface(Index(id),1),new SpatialPoint(inside,z,Height(b,1)),new SpatialPoint(outside,z,Height(b,1)));
            }
            foreach(var leap in Leaps)
            {
                var b=PiazzaAtlas.Buildings[Index(leap.Building)];
                var (x0,x1,z0,z1)=Cell(b,leap.Cell);
                var (nx,nz)=Normal(leap.Side);
                var face=Face(b,leap.Side,nx!=0?(z0+z1)/2:(x0+x1)/2);
                float floor=Height(b,1);
                Down(Surface(Index(leap.Building),1),new SpatialPoint(face.X-nx*1.2f,face.Z-nz*1.2f,floor),
                    new SpatialPoint(face.X+nx*.95f,face.Z+nz*.95f,floor));
            }
        }

        // Ways up every face of every building without a hoist, and the way down again.
        private void Climbs()
        {
            for(int index=0;index<PiazzaAtlas.Buildings.Length;index++)
            {
                var b=PiazzaAtlas.Buildings[index];
                float top=Height(b,b.Floors.Length);int roof=Surface(index,b.Floors.Length);
                foreach(var (side,cell) in new[]{('N',1),('S',7),('W',3),('E',5)})
                {
                    if(PiazzaAtlas.Pulleys.Any(p=>p.Building==b.Id&&(side=='N'&&p.Y<=b.Y||side=='E'&&p.X>=b.X+b.Width)))continue;
                    var (x0,x1,z0,z1)=Cell(b,cell);
                    var (nx,nz)=Normal(side);
                    float along=nx!=0?z0+(z1-z0)*.22f:x0+(x1-x0)*.22f;
                    var face=Face(b,side,along);
                    var foot=new SpatialPoint(face.X+nx*.55f,face.Z+nz*.55f,0);
                    var rim=new SpatialPoint(foot.X,foot.Z,top);
                    var up=new SpatialPoint(face.X-nx*1.05f,face.Z-nz*1.05f,top);
                    if(!Clear(foot,rim)||!Clear(rim,up))continue;
                    var climb=new TraversalLink(wallLink++,1,roof,TraversalKind.Climb,foot,up,
                        Math.Min(300,(int)Math.Ceiling(top/3f*AuthoritativeArena.TickRate)),rim){Outward=(nx,nz)};
                    links.Add(climb);
                    links.Add(new TraversalLink(wallLink++,roof,1,TraversalKind.Drop,up,foot,Math.Min(300,(int)Math.Ceiling(top/6f*AuthoritativeArena.TickRate)),rim));
                    // Stones and iron rings for the hands, alternating up the face.
                    for(int i=1;i*.55f<top;i++)
                    {
                        float offset=i%2==0?.22f:-.22f;
                        plan.Handholds.Add(new VerticalHandhold(face.X+(nx!=0?nx*.04f:offset),face.Z+(nx!=0?offset:nz*.04f),i*.55f,nx,nz));
                    }
                }
            }
        }

        private bool Clear(SpatialPoint from,SpatialPoint to)
        {
            foreach(var box in boxes)
                if(SpatialBlockoutWorld.Segment(from,to,box,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))return false;
            return true;
        }

        private void Hoists()
        {
            foreach(var (id,building,x,y,height) in PiazzaAtlas.Pulleys)
            {
                var b=PiazzaAtlas.Buildings[Index(building)];
                char side=y<=b.Y?'N':'E';
                var (nx,nz)=Normal(side);
                // Moved along the face where the atlas point would block a doorway.
                float along=id=="C2"?WZ(y+1.5f):id=="C3"?WX(x+3.5f):side=='N'?WX(x):WZ(y);
                var face=Face(b,side,along);
                var foot=new SpatialPoint(face.X+nx*1.5f,face.Z+nz*1.5f,0);
                var rim=new SpatialPoint(foot.X,foot.Z,height);
                var top=new SpatialPoint(face.X-nx*.9f,face.Z-nz*.9f,height);
                int ticks=(int)Math.Ceiling((foot.Distance(rim)+rim.Distance(top))*AuthoritativeArena.TickRate/5f);
                var ride=new TraversalLink(plan.Pulleys.Count+1,1,Roof(building),TraversalKind.Climb,foot,top,ticks,rim);
                plan.Pulleys.Add(new VerticalPulley(plan.Pulleys.Count+1,ride,nx,nz));
            }
        }
    }
}
