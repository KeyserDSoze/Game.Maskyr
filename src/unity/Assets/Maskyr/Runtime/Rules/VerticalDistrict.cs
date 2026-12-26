#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Canonical metres, centre and full dimensions; no engine or art dependency.
    public readonly struct SpatialBox
    {
        public readonly SpatialPoint Center,Size;
        public SpatialBox(SpatialPoint center,SpatialPoint size)
        {
            if(!center.Finite||!size.Finite||!(size.X>0&&size.Z>0&&size.Height>0))throw new ArgumentException("Invalid spatial box.");
            Center=center;Size=size;
        }
    }
    // Presentation-only description of each building mass; gameplay still uses boxes, surfaces and links.
    public readonly struct VerticalBuilding
    {
        public readonly string Kind,Street;
        public readonly float MinX,MaxX,MinZ,MaxZ,Height;
        public VerticalBuilding(string kind,float minX,float maxX,float minZ,float maxZ,float height,string street)
        {Kind=kind;MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;Height=height;Street=street;}
    }
    // A solid plaza object the player may climb: collision box plus a walk surface on its top.
    public readonly struct VerticalProp
    {
        public readonly int Id,SurfaceId;
        public readonly string Kind;
        public readonly float X,Z,Height,SizeX,SizeZ,FaceX,FaceZ;
        public VerticalProp(int id,string kind,float x,float z,float height,float sizeX,float sizeZ,float faceX,float faceZ,int surfaceId)
        {Id=id;Kind=kind;X=x;Z=z;Height=height;SizeX=sizeX;SizeZ=sizeZ;FaceX=faceX;FaceZ=faceZ;SurfaceId=surfaceId;}
    }
    public sealed partial class VerticalDistrict
    {
        public const string Id="hollow-district-v2-study",IdV3="hollow-district-v3";
        public string MapId {get;}
        public VerticalRoster Roster {get;}
        public IReadOnlyList<VerticalBuilding> Buildings {get;}
        public IReadOnlyList<VerticalProp> Props {get;}
        public IReadOnlyList<VerticalLedge> Ledges {get;}
        public IReadOnlyList<VerticalRoofBridge> Bridges {get;}
        public IReadOnlyList<VerticalRoom> Rooms {get;}
        public IReadOnlyList<VerticalHandhold> Handholds {get;}
        public IReadOnlyList<HangEdge> HangEdges {get;}
        public IReadOnlyList<VerticalLoft> Lofts {get;}
        public IReadOnlyList<VerticalWindow> Windows {get;}
        public int ResidentialPartitionCount {get;}
        public IReadOnlyList<VerticalStorey> Storeys {get;}
        public IReadOnlyList<int> HouseFurnitureBoxes {get;}
        public IReadOnlyList<VerticalShopFixture> ShopFixtures {get;}
        public IReadOnlyList<VerticalFurniture> StoreyFurniture {get;}
        public IReadOnlyList<VerticalPassage> Passages {get;}
        public IReadOnlyList<VerticalTower> Towers {get;}
        public IReadOnlyList<VerticalMovableSpawn> Movables {get;}
        public IReadOnlyList<VerticalDoor> Doors {get;}
        public VerticalPalazzo? Palazzo {get;}
        public PiazzaPlan? Piazza {get;}
        public TraversalMap Map {get;}
        public IReadOnlyList<SpatialBox> Boxes {get;}
        internal BoxIndex Index {get;}
        public IReadOnlyList<WalkSurface> Surfaces {get;}
        public IReadOnlyList<TraversalLink> Links {get;}
        public IReadOnlyList<VerticalActivitySpot> Activities {get;}
        public IReadOnlyList<VerticalPulley> Pulleys {get;}
        private VerticalDistrict(string id,SpatialBounds bounds,List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links,        VerticalRoster roster,List<VerticalBuilding> buildings,List<VerticalProp>? props=null,VerticalCityBuilder? city=null,List<VerticalMovableSpawn>? movables=null,List<VerticalStorey>? storeys=null,List<VerticalFurniture>? storeyFurniture=null,List<VerticalShopFixture>? shopFixtures=null,List<int>? houseFurnitureBoxes=null,List<VerticalWindow>? windows=null,int residentialPartitions=0,VerticalPalazzo? palazzo=null,PiazzaPlan? piazza=null)
        {
            Palazzo=palazzo;Piazza=piazza;
            Doors=(piazza?.Doors??new List<VerticalDoor>()).AsReadOnly();
            Windows=(windows??new List<VerticalWindow>()).AsReadOnly();
            ResidentialPartitionCount=residentialPartitions;
            HouseFurnitureBoxes=(houseFurnitureBoxes??new List<int>()).AsReadOnly();
            ShopFixtures=(shopFixtures??new List<VerticalShopFixture>()).AsReadOnly();
            StoreyFurniture=(storeyFurniture??new List<VerticalFurniture>()).AsReadOnly();
            Ledges=(city?.Ledges??new List<VerticalLedge>()).AsReadOnly();
            Bridges=(city?.Bridges??new List<VerticalRoofBridge>()).AsReadOnly();
            Rooms=(city?.Rooms??new List<VerticalRoom>()).AsReadOnly();
            Handholds=(city?.Handholds??piazza?.Handholds??new List<VerticalHandhold>()).AsReadOnly();
            Lofts=(city?.Lofts??new List<VerticalLoft>()).AsReadOnly();
            Storeys=(storeys??new List<VerticalStorey>()).AsReadOnly();
            Passages=(city?.Passages??new List<VerticalPassage>()).AsReadOnly();
            Towers=(city?.Towers??new List<VerticalTower>()).AsReadOnly();
            Movables=(movables??new List<VerticalMovableSpawn>()).AsReadOnly();
                    MapId=id;Roster=roster;Buildings=buildings.AsReadOnly();Props=(props??new List<VerticalProp>()).AsReadOnly();
            Map=new TraversalMap(id,bounds,surfaces,links);
            Boxes=boxes.AsReadOnly();Surfaces=surfaces.AsReadOnly();Links=links.AsReadOnly();
            Index=new BoxIndex(Boxes);
            Map.Edges=VerticalHangEdges.Build(Boxes,Index,Surfaces,Map);
            if(piazza!=null)
            {
                var holds=VerticalFacadeHolds.Build(this,Map.Edges.Length+1);
                VerticalFacadeHolds.Claim(Links,holds);
                Map.Edges=Map.Edges.Concat(holds).ToArray();
            }
            HangEdges=Array.AsReadOnly(Map.Edges);
            Activities=VerticalActivities.Build(this).AsReadOnly();
            Pulleys=(id==IdV3?VerticalPulleys.Build(Surfaces):piazza?.Pulleys??new List<VerticalPulley>()).AsReadOnly();
        }
        // The seats of one match. A map with more starting places than players spreads them evenly.
        public SpatialSpawn[] Seats(int seed,int count=4)
        {
            var all=Roster.Spawns;
            if(all.Length<=count)return all;
            int stride=all.Length/count,first=(int)((uint)seed%(uint)stride);
            return Enumerable.Range(0,count).Select(i=>new SpatialSpawn(i+1,all[first+i*stride].Position,all[first+i*stride].Surface)).ToArray();
        }
        // The floor a point stands on; the street is surface 1.
        internal int SurfaceOf(SpatialPoint p)
        {
            if(Math.Abs(p.Height)<.05f)return 1;
            foreach(var surface in Surfaces)if(surface.Contains(p))return surface.Id;
            return 1;
        }
        // Whether a standing body can move straight between two points, ignoring other bodies.
        public bool ClearForBody(SpatialPoint from,SpatialPoint to)
        {
            foreach(var box in Index.Along(from,to,SpatialBlockoutWorld.Radius+.01f))
                if(SpatialBlockoutWorld.Segment(from,to,box,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))return false;
            return !Map.StairBlocks(from,to);
        }
        private static void Box(List<SpatialBox> boxes,float x,float z,float h,float w,float d,float height)=>
            boxes.Add(new SpatialBox(new SpatialPoint(x,z,h),new SpatialPoint(w,d,height)));
        // An enterable two-storey house: ground, upper deck and roof joined by authored doors, hatches and a side climb.
        private static void AddHouse(List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links,int number,float c,float dz,bool chimney=false,bool palazzo=false)
        {
            void Box(float x,float z,float h,float w,float d,float height)=>VerticalDistrict.Box(boxes,x,z+dz,h,w,d,height);
            // A 1 m masonry stack stands clear of the roof hatch and the climb landing; v2 stays unchanged.
            if(chimney)boxes.Add(new SpatialBox(new SpatialPoint(c+2.4f,dz+1.6f,6+1.5f),new SpatialPoint(1,1,3)));
            int ground=number*10+1,upper=ground+1,roof=ground+2,key=number*100;
            // Thin perimeter walls with a 2.4m-wide, 2.5m-high door at the front.
            Box(c-4,0,3,.2f,8.2f,6);Box(c+4,0,3,.2f,8.2f,6);
            Box(c,4,3,7.8f,.2f,6);
            Box(c-2.55f,-4,3,2.7f,.2f,6);Box(c+2.55f,-4,3,2.7f,.2f,6);
            Box(c,-4,4.25f,2.4f,.2f,3.5f);
            // Both decks have an open 2.4 x 2.4m shaft. Landing is beside it.
            foreach(float h in new[]{3f,6f})
            {
                Box(c-2.6f,0,h-.05f,2.8f,8,.1f);Box(c+2.6f,0,h-.05f,2.8f,8,.1f);
                if(palazzo&&h==3f)
                {
                    // The long opening follows the central flight from the entrance hall.
                    Box(c,-2.9f,h-.05f,2.4f,2.2f,.1f);
                    Box(c,3.35f,h-.05f,2.4f,1.3f,.1f);
                }
                else
                {
                    Box(c,-2.6f,h-.05f,2.4f,2.8f,.1f);Box(c,2.6f,h-.05f,2.4f,2.8f,.1f);
                }
            }
            foreach(var pair in new[]{(ground,0f),(upper,3f),(roof,6f)})
                surfaces.Add(new WalkSurface(pair.Item1,c-3.5f,c+3.5f,dz-3.5f,dz+3.5f,pair.Item2));
            SpatialPoint P(float x,float z,float h)=>new SpatialPoint(c+x,dz+z,h);
            var outside=P(0,-5,0);var inside=P(0,-3,0);
            var climb=P(4.8f,0,0);var roofLanding=P(2,0,6);var upperLanding=P(2,0,3);var bottom=P(0,0,0);
            links.Add(new TraversalLink(key+1,1,ground,TraversalKind.Door,outside,inside,30){DoorApproachReach=palazzo?1.2f:0});
            links.Add(new TraversalLink(key+2,ground,1,TraversalKind.Door,inside,outside,30){DoorApproachReach=palazzo?1.2f:0});
            links.Add(new TraversalLink(key+3,1,roof,TraversalKind.Climb,climb,roofLanding,84,P(4.8f,0,6)));
            links.Add(new TraversalLink(key+4,roof,1,TraversalKind.Drop,roofLanding,climb,48,P(4.8f,0,6)));
            links.Add(new TraversalLink(key+5,roof,upper,TraversalKind.Hatch,roofLanding,upperLanding,90,P(0,0,6),P(0,0,3)));
            links.Add(new TraversalLink(key+6,upper,roof,TraversalKind.Climb,upperLanding,roofLanding,90,P(0,0,3),P(0,0,6)));
            if(palazzo)
            {
                // Walk around the screen on the ground, then enter the flight
                // facing its first riser. A sideways segment here would stop
                // a player holding forward at the foot of the stairs.
                var start=P(0,-1.8f,0);var rim=P(0,2.05f,3);var landing=P(0,3.3f,3);
                links.Add(new TraversalLink(key+7,upper,ground,TraversalKind.Drop,landing,start,100,rim){IsStair=true,SolidHalfWidth=1.2f});
                links.Add(new TraversalLink(key+8,ground,upper,TraversalKind.Climb,start,landing,100,rim){IsStair=true,SolidHalfWidth=1.2f});
            }
            else
            {
                links.Add(new TraversalLink(key+7,upper,ground,TraversalKind.Hatch,upperLanding,bottom,75,P(0,0,3)));
                links.Add(new TraversalLink(key+8,ground,upper,TraversalKind.Climb,bottom,upperLanding,75,P(0,0,3)));
            }
        }
        public static VerticalDistrict Create()
        {
            var bounds=new SpatialBounds(-40,40,-30,30,-2,18);
            var boxes=new List<SpatialBox>();
            var surfaces=new List<WalkSurface>{new WalkSurface(1,-39.5f,39.5f,-29.5f,29.5f,0)};
            var links=new List<TraversalLink>();
            Box(boxes,0,0,-.2f,80,60,.4f);
            Box(boxes,-40,0,9,.4f,60.4f,18);Box(boxes,40,0,9,.4f,60.4f,18);
            Box(boxes,0,-30,9,80.4f,.4f,18);Box(boxes,0,30,9,80.4f,.4f,18);
            AddHouse(boxes,surfaces,links,1,-10,0);AddHouse(boxes,surfaces,links,2,10,0);
            return new VerticalDistrict(Id,bounds,boxes,surfaces,links,VerticalStudyRoster.Study(),new List<VerticalBuilding>());
        }

        private enum Street{NegX,PosX,NegZ,PosZ}
        // 120 x 100 m district: an open piazza with fountain and arcade pillars, four access streets,
        // two enterable houses and closed building masses split by jumpable alleys.
        public static VerticalDistrict CreateV3(bool residential=true)
        {
            var bounds=new SpatialBounds(-60,60,-50,50,-2,20);
            var boxes=new List<SpatialBox>();
            var surfaces=new List<WalkSurface>{new WalkSurface(1,-59.5f,59.5f,-49.5f,49.5f,0)};
            var links=new List<TraversalLink>();
            Box(boxes,0,0,-.2f,120,100,.4f);
            Box(boxes,-60,0,10,.4f,100.4f,20);Box(boxes,60,0,10,.4f,100.4f,20);
            Box(boxes,0,-50,10,120.4f,.4f,20);Box(boxes,0,50,10,120.4f,.4f,20);
            // Fountain basin and two arcade rows frame the piazza without blocking the four streets.

            // Arcade rows sit before the facades; house doors at x=+-9 stay clear.
            // Only the corner columns stand before the noble house, so it shows its whole front.
            foreach(float x in new[]{-15f,-12f,-6f,-3f,3f,6f,12f,15f})
            {if(x!=-12f&&x!=-6f)Box(boxes,x,17.5f,2.25f,.8f,.8f,4.5f);Box(boxes,x,-17.5f,2.25f,.8f,.8f,4.5f);}
            AddHouse(boxes,surfaces,links,2,9,23,true,true);
            var buildings=new List<VerticalBuilding>
            {
                new("palazzo",VerticalPalazzo.MinX,VerticalPalazzo.MaxX,VerticalPalazzo.MinZ,VerticalPalazzo.MaxZ,VerticalPalazzo.Roof,"NegZ"),
                new("house",4.9f,13.1f,18.9f,27.1f,6,"NegZ")
            };
            int roofId=40,linkId=300;
            var city=new VerticalCityBuilder(boxes,surfaces,links);
            int Block(float x0,float x1,float z0,float z1,float h,Street street)
            {
                buildings.Add(new("block",x0,x1,z0,z1,h,street.ToString()));
                int blockIndex=buildings.Count-1;
                float cx=(x0+x1)/2,cz=(z0+z1)/2;
                FaceFrame face=street switch
                {
                    Street.PosZ=>new FaceFrame(cx,z1,0,1,x1-x0,z1-z0),
                    Street.NegZ=>new FaceFrame(cx,z0,0,-1,x1-x0,z1-z0),
                    Street.PosX=>new FaceFrame(x1,cz,1,0,z1-z0,x1-x0),
                    _=>new FaceFrame(x0,cz,-1,0,z1-z0,x1-x0)
                };
                // Two 1 m chimney stacks give each roof a different silhouette and real obstacles to run around.
                foreach(var (fx,fz) in new[]{(.28f,.34f),(.7f,.66f)})
                    boxes.Add(new SpatialBox(new SpatialPoint(x0+(x1-x0)*fx,z0+(z1-z0)*fz,h+1.5f),new SpatialPoint(1,1,3)));
                int id=roofId++;
                surfaces.Add(new WalkSurface(id,x0+.5f,x1-.5f,z0+.5f,z1-.5f,h));
                // Open ground-floor room, solid storeys, and a stepped wall climb of balcony ledges up to this roof.
                city.AddBlock(x0,x1,z0,z1,h,face,blockIndex,id);
                if((blockIndex-2)%3==1)city.AddTower(blockIndex,x0,x1,z0,z1,h,((blockIndex-2)/3)%3);
                return id;
            }
            (int A,int B) Pair(float x0,float x1,float z0,float z1,bool splitX,float ha,float hb,Street street)
            {
                const float gap=3f;
                if(splitX)
                {
                    float m=(x0+x1)/2;float ax1=m-gap/2,bx0=m+gap/2;
                    int a=Block(x0,ax1,z0,z1,ha,street),b=Block(bx0,x1,z0,z1,hb,street);
                    city.AddSideStations(new FaceFrame(ax1,(z0+z1)/2,1,0,z1-z0,ax1-x0),ha,a,buildings.Count-2);
                    float q=(z1-z0)/4;
                    foreach(float z in new[]{z0+q,z1-q})
                    {
                        links.Add(new TraversalLink(linkId++,a,b,TraversalKind.Jump,new(ax1-.5f,z,ha),new(bx0+.5f,z,hb),40,
                            new SpatialPoint(ax1+.6f,z,ha),new SpatialPoint(bx0-.6f,z,hb)));
                        links.Add(new TraversalLink(linkId++,b,a,TraversalKind.Jump,new(bx0+.5f,z,hb),new(ax1-.5f,z,ha),40,
                            new SpatialPoint(bx0-.6f,z,hb),new SpatialPoint(ax1+.6f,z,ha)));
                    }
                    return (a,b);
                }
                else
                {
                    float m=(z0+z1)/2;float az1=m-gap/2,bz0=m+gap/2;
                    int a=Block(x0,x1,z0,az1,ha,street),b=Block(x0,x1,bz0,z1,hb,street);
                    city.AddSideStations(new FaceFrame((x0+x1)/2,az1,0,1,x1-x0,az1-z0),ha,a,buildings.Count-2);
                    float q=(x1-x0)/4;
                    foreach(float x in new[]{x0+q,x1-q})
                    {
                        links.Add(new TraversalLink(linkId++,a,b,TraversalKind.Jump,new(x,az1-.5f,ha),new(x,bz0+.5f,hb),40,
                            new SpatialPoint(x,az1+.6f,ha),new SpatialPoint(x,bz0-.6f,hb)));
                        links.Add(new TraversalLink(linkId++,b,a,TraversalKind.Jump,new(x,bz0+.5f,hb),new(x,az1-.5f,ha),40,
                            new SpatialPoint(x,bz0-.6f,hb),new SpatialPoint(x,az1+.6f,ha)));
                    }
                    return (a,b);
                }
            }
            // Heights are paired so every six-metre street can be crossed by a level bridge; the skyline still varies by 6.5 m.
            // Jump pairs across an alley differ by at most 2.5 m. One covered passage joins two lofts on the west side.
            city.PlanPassage(false,-19,-13,-31.45f);
            var s1=Pair(-59.8f,-23,-49.8f,-19,true,7.5f,9.5f,Street.PosZ);
            var s2=Pair(-17,17,-49.8f,-19,true,9.5f,11.5f,Street.PosZ);
            var s3=Pair(23,59.8f,-49.8f,-19,true,11.5f,14,Street.PosZ);
            var w=Pair(-59.8f,-17,-13,13,false,9.5f,12,Street.PosX);
            var e=Pair(17,59.8f,-13,13,false,11.5f,12,Street.NegX);
            var n1=Pair(-59.8f,-23,19,49.8f,true,14,12,Street.NegZ);
            var n2=Pair(23,59.8f,19,49.8f,true,12,9.6f,Street.NegZ);
            int nc=Block(-17,17,30,49.8f,12,Street.NegZ);
            // Roof bridges are rare landmarks, and never sit above the passage.
            city.AddBridge(11.5f,true,17,23,-34.4f,s2.B,s3.A);
            city.AddBridge(12,true,-23,-17,40,n1.B,nc);
            city.BuildPassages();
            city.AddRemainingStations(buildings);
            // Climbable plaza props: each is a collision box with a walk surface on top and authored climb/drop links.
            var props=new List<VerticalProp>();int propId=1,propSurface=70,propLink=600;
            void Prop(string kind,float x,float z,float height,float sx,float sz,float fx,float fz,params (float dx,float dz)[] sides)
            {
                int surface=propSurface++;
                Box(boxes,x,z,height/2,sx,sz,height);
                surfaces.Add(new WalkSurface(surface,x-sx/2,x+sx/2,z-sz/2,z+sz/2,height));
                props.Add(new VerticalProp(propId++,kind,x,z,height,sx,sz,fx,fz,surface));
                foreach(var (dx,dz) in sides)
                {
                    float hx=sx/2,hz=sz/2;
                    var entry=new SpatialPoint(x+dx*(hx+.55f),z+dz*(hz+.55f),0);
                    var top=new SpatialPoint(x+dx*Math.Max(0,hx-.5f),z+dz*Math.Max(0,hz-.5f),height);
                    var rim=new SpatialPoint(entry.X,entry.Z,height);
                    links.Add(new TraversalLink(propLink++,1,surface,TraversalKind.Climb,entry,top,36,rim));
                    links.Add(new TraversalLink(propLink++,surface,1,TraversalKind.Drop,top,entry,24,rim));
                }
            }
            Prop("fountain",0,0,.9f,3.6f,3.6f,0,0,(1,0),(-1,0),(0,1),(0,-1));
            Box(boxes,0,0,.9f+1.5f,.6f,.6f,3);
            Prop("crate",-13,5,1.06f,2.16f,2.16f,0,0,(0,1),(-1,0));
            Prop("crate",13,-5,1.06f,2.16f,2.16f,0,0,(0,-1),(1,0));
            Prop("crate",-6,-14,1.06f,2.16f,2.16f,0,0,(1,0),(0,1));
            Prop("crate",6,14,1.06f,2.16f,2.16f,0,0,(-1,0),(0,-1));
            Prop("stall",-11,2,1f,1.6f,2.6f,1,0,(1,0),(0,1));
            Prop("stall",11,-2,1f,1.6f,2.6f,-1,0,(-1,0),(0,1));
            Prop("stall",-8,13.5f,1f,2.6f,1.6f,0,-1,(0,-1),(1,0));
            Prop("stall",8,-13.5f,1f,2.6f,1.6f,0,1,(0,1),(1,0));
            Prop("wagon",13,-15,1f,4f,2f,0,0,(0,1),(1,0));
            // Loose objects on free ground: jugs by the stalls, baskets and barrels along the arcades, crates near the wagon.
            var movables=new List<VerticalMovableSpawn>();
            void Loose(MovableKind kind,params (float x,float z)[] points){foreach(var (x,z) in points)movables.Add(new VerticalMovableSpawn(kind,x,z));}
            Loose(MovableKind.Jug,(-9.5f,-3.5f),(-3.5f,9.5f),(4.5f,-9.5f),(9.5f,5.5f),(-14.5f,-2.5f),(14.5f,2.5f),(-7f,2f),(7f,-2f));
            Loose(MovableKind.Basket,(-9.5f,9f),(9.5f,-9f),(-4.5f,-8.5f),(4.5f,8.5f),(-15f,12f),(15f,-12f));
            Loose(MovableKind.Barrel,(-5f,-3.6f),(5f,3.6f),(-16f,10f),(16f,-10f),(-2.5f,-13f),(2.5f,13f));
            Loose(MovableKind.Crate,(-10f,-12f),(10f,12f),(-16f,-8f),(16f,8f));
            var storeys=VerticalStoreys.Build(buildings,city.Lofts,boxes,surfaces,links);
            var shops=VerticalFurnishings.Build(buildings,city.Rooms,boxes,surfaces,links,out var houseFurnitureBoxes,residential);
            var furniture=VerticalStoreyFurnishings.Build(storeys,boxes,links);
            // A freestanding stone screen turns the second entrance into a short vestibule.
            // Both sides remain open to the central stair.
            boxes.Add(new SpatialBox(new SpatialPoint(9,20.55f,1.2f),new SpatialPoint(1.3f,.24f,2.4f)));
            var windows=new List<VerticalWindow>();
            var palazzo=VerticalPalazzo.Build(0,boxes,surfaces,links,windows);
            int partitions=0;
            if(residential)VerticalResidential.Build(buildings,city.Rooms,city.Lofts,storeys,boxes,surfaces,links,windows,out partitions);
            return new VerticalDistrict(IdV3,bounds,boxes,surfaces,links,VerticalStudyRoster.Piazza(props,city.Rooms,boxes),buildings,props,city,movables,storeys,furniture,shops,houseFurnitureBoxes,windows,partitions,palazzo);
        }
    }

    public interface ISpatialArenaWorld:ISpatialTraversalWorld,ISpatialSight
    {
        bool Register(int entity,SpatialPoint position);
        bool TryPlace(int entity,SpatialPoint position);
        void SetVisible(int entity,bool visible);
    }

    // Conservative swept rectangular body reference for deterministic tests and offline probe.
    // Not Chaos, never selected as fallback for an Unreal match.
    // A thin inclined slab follows the treads. The space below a flight remains
    // open, while its continuous top permits smooth travel across the risers.
    internal sealed class SolidStairFlight
    {
        private readonly SpatialPoint start,rim;
        private readonly float dx,dz,length,halfWidth;
        private readonly bool enclosed;
        private const float TreadTolerance=.18f,SlabThickness=.20f;
        public readonly TraversalLink Link;
        public SolidStairFlight(TraversalLink up,bool enclosed)
        {
            Link=up;this.enclosed=enclosed;
            var path=up.PathFrom(up.Entry);
            int rise=1;
            while(rise<path.Length&&path[rise].Height<=path[rise-1].Height+.001f)rise++;
            if(rise==path.Length)throw new ArgumentException("Missing stair rise.");
            start=path[rise-1];rim=path[rise];halfWidth=up.SolidHalfWidth;
            float x=rim.X-start.X,z=rim.Z-start.Z;
            length=(float)Math.Sqrt(x*x+z*z);
            if(length<.01f||rim.Height<=start.Height||halfWidth<=SpatialBlockoutWorld.Radius)
                throw new ArgumentException("Invalid solid stair flight.");
            dx=x/length;dz=z/length;
        }
        private float Along(SpatialPoint p)=>(p.X-start.X)*dx+(p.Z-start.Z)*dz;
        private float Side(SpatialPoint p)=>-(p.X-start.X)*dz+(p.Z-start.Z)*dx;
        private float Top(float along)=>start.Height+(rim.Height-start.Height)*Math.Max(0,Math.Min(1,along/length));
        public bool Supports(SpatialPoint p)
        {
            float along=Along(p);
            return along>=0&&along<=length&&Math.Abs(Side(p))<=halfWidth-SpatialBlockoutWorld.Radius&&
                Math.Abs(p.Height-Top(along))<=TreadTolerance;
        }
        // Find a descending crossing of the tread plane within the usable width.
        public bool TryLanding(SpatialPoint a,SpatialPoint b,out SpatialPoint landing)
        {
            landing=default;
            float aa=Along(a),ab=Along(b);
            float ga=a.Height-(start.Height+(rim.Height-start.Height)*aa/length);
            float gb=b.Height-(start.Height+(rim.Height-start.Height)*ab/length);
            if(ga<-.001f||gb>0||ga-gb<.000001f)return false;
            float t=Math.Max(0,Math.Min(1,ga/(ga-gb)));
            var p=a.Toward(b,t);float along=Along(p);
            if(along<0||along>length||Math.Abs(Side(p))>halfWidth-SpatialBlockoutWorld.Radius)return false;
            landing=new SpatialPoint(p.X,p.Z,Top(along));return true;
        }
        private bool EnclosureBlocks(SpatialPoint a,SpatialPoint b)
        {
            if(!enclosed)return false;
            float radius=SpatialBlockoutWorld.Radius;
            bool Intersects(float sideMin,float sideMax,float gapMin,float gapMax,float setback)
            {
                float lo=0,hi=1;
                bool Clip(float from,float to,float min,float max)
                {
                    float d=to-from;
                    if(Math.Abs(d)<.000001f)return from>=min&&from<=max;
                    float t=(min-from)/d,u=(max-from)/d;
                    if(t>u){float swap=t;t=u;u=swap;}
                    lo=Math.Max(lo,t);hi=Math.Min(hi,u);return lo<=hi;
                }
                float aa=Along(a),ab=Along(b),rise=rim.Height-start.Height;
                return Clip(aa,ab,setback-radius,length-setback+radius)&&Clip(Side(a),Side(b),sideMin,sideMax)&&
                    Clip(a.Height-(start.Height+rise*aa/length),b.Height-(start.Height+rise*ab/length),gapMin,gapMax);
            }
            float low=-SpatialBlockoutWorld.Height-.15f,high=2.5f;
            return Intersects(1.25f-radius,1.35f+radius,low,high,.9f)||
                Intersects(-1.35f-radius,-1.25f+radius,low,high,.9f)||
                Intersects(-1.35f-radius,1.35f+radius,2.42f-SpatialBlockoutWorld.Height,2.54f,0);
        }
        public bool Blocks(SpatialPoint a,SpatialPoint b)
        {
            if(EnclosureBlocks(a,b))return true;
            float lo=0,hi=1;
            bool Clip(float from,float to,float min,float max)
            {
                float delta=to-from;
                if(Math.Abs(delta)<.000001f)return from>=min&&from<=max;
                float t=(min-from)/delta,u=(max-from)/delta;
                if(t>u){float swap=t;t=u;u=swap;}
                lo=Math.Max(lo,t);hi=Math.Min(hi,u);return lo<=hi;
            }
            float aa=Along(a),ab=Along(b),width=halfWidth+SpatialBlockoutWorld.Radius;
            if(!Clip(aa,ab,0,length)||!Clip(Side(a),Side(b),-width,width))return false;
            // Clip the feet against the two sloped planes. The upper tolerance
            // allows feet on the continuous tread surface. The lower plane
            // preserves head clearance below the flight.
            float rise=rim.Height-start.Height;
            float gapA=a.Height-(start.Height+rise*aa/length);
            float gapB=b.Height-(start.Height+rise*ab/length);
            return Clip(gapA,gapB,-SpatialBlockoutWorld.Height-SlabThickness+.001f,-TreadTolerance);

        }
    }

    // Apply the same stair slabs to native and reference worlds. The native
    // scene supplies the remaining collision and support queries.
    public sealed class VerticalStairWorld:ISpatialArenaWorld
    {
        private readonly ISpatialArenaWorld inner;
        private readonly SolidStairFlight[] flights;
        public VerticalStairWorld(VerticalDistrict district,ISpatialArenaWorld inner)
        {
            this.inner=inner;
            flights=district.Links.Where(l=>l.IsStair&&l.SolidHalfWidth>0&&l.Exit.Height>l.Entry.Height)
                .Select(l=>new SolidStairFlight(l,district.MapId==VerticalDistrict.IdV3&&StairEnclosure.Closed(l.To))).ToArray();
        }
        public bool Register(int entity,SpatialPoint p)=>!flights.Any(f=>f.Blocks(p,p))&&inner.Register(entity,p);
        public bool TryPlace(int entity,SpatialPoint p)=>!flights.Any(f=>f.Blocks(p,p))&&inner.TryPlace(entity,p);
        public bool TrySweep(int entity,SpatialPoint a,SpatialPoint b)=>
            !flights.Any(f=>f.Blocks(a,b))&&inner.TrySweep(entity,a,b);
        public bool HasSupport(int entity,SpatialPoint p)=>flights.Any(f=>f.Supports(p))||inner.HasSupport(entity,p);
        public void SetVisible(int entity,bool visible)=>inner.SetVisible(entity,visible);
        public bool ClearLine(int actor,int candidate,SpatialPoint from,SpatialPoint to)=>inner.ClearLine(actor,candidate,from,to);
    }

    public sealed class SpatialBlockoutWorld:ISpatialArenaWorld
    {
        public const float Radius=.4f,Height=2f;
        private readonly VerticalDistrict district;
        private readonly SolidStairFlight[] solidStairs;
        private readonly Dictionary<int,SpatialPoint> bodies=new();
        private readonly HashSet<int> hidden=new();
        public SpatialBlockoutWorld(VerticalDistrict district)
        {
            this.district=district??throw new ArgumentNullException(nameof(district));
            solidStairs=district.Links.Where(l=>l.IsStair&&l.SolidHalfWidth>0&&l.Exit.Height>l.Entry.Height)
                .Select(l=>new SolidStairFlight(l,district.MapId==VerticalDistrict.IdV3&&StairEnclosure.Closed(l.To))).ToArray();
        }
        internal static bool Segment(SpatialPoint a,SpatialPoint b,SpatialBox box,float radius,float height)
        {
            // Minkowski expansion in foot coordinates; shrink a tiny epsilon to permit touching support.
            const double epsilon=.0001;
            double lo=0,hi=1;
            bool Axis(double start,double end,double min,double max)
            {
                min+=epsilon;max-=epsilon;
                double d=end-start;
                if(Math.Abs(d)<1e-10)return start>min&&start<max;
                double t=(min-start)/d,u=(max-start)/d;
                if(t>u){double swap=t;t=u;u=swap;}
                lo=Math.Max(lo,t);hi=Math.Min(hi,u);return lo<=hi;
            }
            var c=box.Center;var s=box.Size;
            return Axis(a.X,b.X,c.X-s.X/2-radius,c.X+s.X/2+radius)&&
                Axis(a.Z,b.Z,c.Z-s.Z/2-radius,c.Z+s.Z/2+radius)&&
                Axis(a.Height,b.Height,c.Height-s.Height/2-height,c.Height+s.Height/2);
        }
        private bool Bounded(SpatialPoint p)=>district.Map.Bounds.Contains(p)&&
            district.Map.Bounds.Contains(new SpatialPoint(p.X-Radius,p.Z-Radius,p.Height))&&
            district.Map.Bounds.Contains(new SpatialPoint(p.X+Radius,p.Z+Radius,p.Height+Height));
        private static SpatialBox Body(SpatialPoint p)=>new SpatialBox(new SpatialPoint(p.X,p.Z,p.Height+Height/2),new SpatialPoint(Radius*2,Radius*2,Height));
        private bool Clear(int id,SpatialPoint from,SpatialPoint to)
        {
            if(!Bounded(from)||!Bounded(to))return false;
            foreach(var box in district.Index.Along(from,to,Radius+.01f))if(Segment(from,to,box,Radius,Height))return false;
            foreach(var stair in solidStairs)if(stair.Blocks(from,to))return false;
            foreach(var other in bodies)if(other.Key!=id&&!hidden.Contains(other.Key)&&Segment(from,to,Body(other.Value),Radius,Height))return false;
            return true;
        }
        public bool Register(int entity,SpatialPoint position)
        {
            if(entity<=0||bodies.Count>=308||bodies.ContainsKey(entity)||!HasSupport(entity,position)||!Clear(entity,position,position))return false;
            bodies.Add(entity,position);return true;
        }
        public bool TryPlace(int entity,SpatialPoint position)
        {
            if(!bodies.ContainsKey(entity)||!HasSupport(entity,position)||!Clear(entity,position,position))return false;
            bodies[entity]=position;return true;
        }
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)
        {
            if(!bodies.TryGetValue(entity,out var actual)||!actual.Equals(from)||hidden.Contains(entity)||!Clear(entity,from,to))return false;
            bodies[entity]=to;return true;
        }
        public bool HasSupport(int entity,SpatialPoint point)
        {
            if(!Bounded(point))return false;
            return Floor(point)||solidStairs.Any(stair=>stair.Supports(point));
        }
        private bool Floor(SpatialPoint point)
        {
            const float epsilon=.001f;
            float x0=point.X-Radius,x1=point.X+Radius,z0=point.Z-Radius,z1=point.Z+Radius;
            List<SpatialBox>? level=null;
            foreach(var box in district.Index.Around(x0,x1,z0,z1))
            {
                var c=box.Center;var s=box.Size;
                if(Math.Abs(point.Height-(c.Height+s.Height/2))>=epsilon)continue;
                if(x0>=c.X-s.X/2-epsilon&&x1<=c.X+s.X/2+epsilon&&
                   z0>=c.Z-s.Z/2-epsilon&&z1<=c.Z+s.Z/2+epsilon)return true;
                (level??=new List<SpatialBox>()).Add(box);
            }
            return level!=null&&level.Count>1&&SupportsFootprint(level,point);
        }
        // Adjacent slabs can jointly support a body crossing their seam.
        // Check the union of their top faces without bridging real openings.
        internal static bool SupportsFootprint(IReadOnlyList<SpatialBox> boxes,SpatialPoint point)
        {
            const float epsilon=.001f;
            float x0=point.X-Radius,x1=point.X+Radius,z0=point.Z-Radius,z1=point.Z+Radius;
            int count=0;
            foreach(var box in boxes)
            {
                var c=box.Center;var s=box.Size;
                if(Math.Abs(point.Height-(c.Height+s.Height/2))>=epsilon)continue;
                if(x0>=c.X-s.X/2-epsilon&&x1<=c.X+s.X/2+epsilon&&
                   z0>=c.Z-s.Z/2-epsilon&&z1<=c.Z+s.Z/2+epsilon)return true;
                if(c.X+s.X/2>x0&&c.X-s.X/2<x1&&c.Z+s.Z/2>z0&&c.Z-s.Z/2<z1)count++;
            }
            if(count<2)return false;
            var touching=boxes.Where(b=>Math.Abs(point.Height-(b.Center.Height+b.Size.Height/2))<epsilon&&
                b.Center.X+b.Size.X/2>x0&&b.Center.X-b.Size.X/2<x1&&
                b.Center.Z+b.Size.Z/2>z0&&b.Center.Z-b.Size.Z/2<z1).ToList();
            var cuts=new List<float>{x0,x1};
            foreach(var b in touching)
            {
                cuts.Add(Math.Max(x0,b.Center.X-b.Size.X/2));
                cuts.Add(Math.Min(x1,b.Center.X+b.Size.X/2));
            }
            cuts.Sort();
            for(int i=1;i<cuts.Count;i++)
            {
                if(cuts[i]-cuts[i-1]<epsilon)continue;
                float x=(cuts[i]+cuts[i-1])/2,covered=z0;
                foreach(var b in touching.Where(b=>x>=b.Center.X-b.Size.X/2-epsilon&&x<=b.Center.X+b.Size.X/2+epsilon)
                    .OrderBy(b=>b.Center.Z-b.Size.Z/2))
                {
                    if(b.Center.Z-b.Size.Z/2>covered+epsilon)break;
                    covered=Math.Max(covered,b.Center.Z+b.Size.Z/2);
                }
                if(covered<z1-epsilon)return false;
            }
            return true;
        }
        public void SetVisible(int entity,bool visible)
        {
            if(!bodies.ContainsKey(entity))throw new ArgumentException("Unknown body.");
            if(visible)hidden.Remove(entity);else hidden.Add(entity);
        }
        public bool ClearLine(int actor,int candidate,SpatialPoint from,SpatialPoint to)
        {
            if(!bodies.ContainsKey(actor)||!bodies.ContainsKey(candidate)||hidden.Contains(actor)||hidden.Contains(candidate)||
               !district.Map.Bounds.Contains(from)||!district.Map.Bounds.Contains(to))return false;
            foreach(var box in district.Index.Along(from,to,.01f))if(Segment(from,to,box,0,0))return false;
            foreach(var other in bodies)if(other.Key!=actor&&other.Key!=candidate&&!hidden.Contains(other.Key)&&
                Segment(from,to,Body(other.Value),0,0))return false;
            return true;
        }
    }
}


