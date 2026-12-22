#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // A balcony ledge on a facade: a real collision box with a walkable top.
    public readonly struct VerticalLedge
    {
        public readonly int Id,Surface,Block;
        public readonly float Height,X,Z,NormalX,NormalZ;
        public VerticalLedge(int id,int surface,int block,float height,float x,float z,float nx,float nz)
        {Id=id;Surface=surface;Block=block;Height=height;X=x;Z=z;NormalX=nx;NormalZ=nz;}
    }
    // A plank bridge between two roofs of equal height across a street.
    public readonly struct VerticalRoofBridge
    {
        public readonly int Id,Surface,From,To;
        public readonly bool AlongX;
        public readonly float Height,MinX,MaxX,MinZ,MaxZ;
        public VerticalRoofBridge(int id,int surface,int from,int to,bool alongX,float height,float minX,float maxX,float minZ,float maxZ)
        {Id=id;Surface=surface;From=from;To=to;AlongX=alongX;Height=height;MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;}
    }
    // The open ground-floor room of a block. The door faces (NormalX,NormalZ); the rectangle is the walkable interior.
    public readonly struct VerticalRoom
    {
        public readonly int Block,Kind;
        public readonly float MinX,MaxX,MinZ,MaxZ,Height,DoorX,DoorZ,NormalX,NormalZ,DoorU,Width;
        public VerticalRoom(int block,int kind,float minX,float maxX,float minZ,float maxZ,float height,float doorX,float doorZ,float nx,float nz,float doorU,float width)
        {Block=block;Kind=kind;MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;Height=height;DoorX=doorX;DoorZ=doorZ;NormalX=nx;NormalZ=nz;DoorU=doorU;Width=width;}
    }

    // A stone peg on a facade between two ledges; presentation only.
    public readonly struct VerticalHandhold
    {
        public readonly float X,Z,Height,NormalX,NormalZ;
        public VerticalHandhold(float x,float z,float height,float nx,float nz){X=x;Z=z;Height=height;NormalX=nx;NormalZ=nz;}
    }
    // The inhabited upper floor of a block: a hollow storey over the ground room, reached by an interior stair.
    // Kind selects the partition layout: 0 open hall, 1 transverse chambers, 2 two flats side by side.
    public readonly struct VerticalLoft
    {
        public readonly int Block,Surface,Kind;
        public readonly float MinX,MaxX,MinZ,MaxZ,Floor,Ceiling,StairX0,StairZ0,StairX1,StairZ1,NormalX,NormalZ;
        public VerticalLoft(int block,int surface,int kind,float minX,float maxX,float minZ,float maxZ,float floor,float ceiling,
            float stairX0,float stairZ0,float stairX1,float stairZ1,float nx,float nz)
        {Block=block;Surface=surface;Kind=kind;MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;Floor=floor;Ceiling=ceiling;
         StairX0=stairX0;StairZ0=stairZ0;StairX1=stairX1;StairZ1=stairZ1;NormalX=nx;NormalZ=nz;}
    }
    // A roofed walkway at upper-floor level that crosses a street between two lofts.
    public readonly struct VerticalPassage
    {
        public readonly int Id,Surface,FromLoft,ToLoft;
        public readonly bool AlongX;
        public readonly float Height,MinX,MaxX,MinZ,MaxZ;
        public VerticalPassage(int id,int surface,int fromLoft,int toLoft,bool alongX,float height,float minX,float maxX,float minZ,float maxZ)
        {Id=id;Surface=surface;FromLoft=fromLoft;ToLoft=toLoft;AlongX=alongX;Height=height;MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;}
    }
    // A solid turret on a roof; Style picks the cap in the presentation layer.
    public readonly struct VerticalTower
    {
        public readonly int Block,Style;
        public readonly float X,Z,SizeX,SizeZ,BaseHeight,Height;
        public VerticalTower(int block,int style,float x,float z,float sizeX,float sizeZ,float baseHeight,float height)
        {Block=block;Style=style;X=x;Z=z;SizeX=sizeX;SizeZ=sizeZ;BaseHeight=baseHeight;Height=height;}
    }

    // A block face: origin at the middle of the face, outward unit normal, tangent along the face.
    internal readonly struct FaceFrame
    {
        public readonly float OriginX,OriginZ,NX,NZ,Length,Depth;
        public FaceFrame(float ox,float oz,float nx,float nz,float length,float depth){OriginX=ox;OriginZ=oz;NX=nx;NZ=nz;Length=length;Depth=depth;}
        public float TX=>-NZ;
        public float TZ=>NX;
        public (float X,float Z) At(float u,float d)=>(OriginX+TX*u+NX*d,OriginZ+TZ*u+NZ*d);
        public SpatialPoint P(float u,float d,float height){var p=At(u,d);return new SpatialPoint(p.X,p.Z,height);}
        // Axis-aligned world rectangle of a local rectangle (u along the face, d outward).
        public (float MinX,float MaxX,float MinZ,float MaxZ) Rect(float u0,float u1,float d0,float d1)
        {
            var a=At(u0,d0);var b=At(u1,d1);
            return (Math.Min(a.X,b.X),Math.Max(a.X,b.X),Math.Min(a.Z,b.Z),Math.Max(a.Z,b.Z));
        }
    }

    // Builds the explorable layer of the piazza district: stepped wall climbs, bridges and enterable rooms.
    internal sealed class VerticalCityBuilder
    {
        public const float LedgeThickness=.3f,RoomHeight=3.4f;
        private readonly List<SpatialBox> boxes;
        private readonly List<WalkSurface> surfaces;
        private readonly List<TraversalLink> links;
        public readonly List<VerticalLedge> Ledges=new();
        public readonly List<VerticalRoofBridge> Bridges=new();
        public readonly List<VerticalRoom> Rooms=new();
        public readonly List<VerticalHandhold> Handholds=new();
        public readonly List<VerticalLoft> Lofts=new();
        public readonly List<VerticalPassage> Passages=new();
        public readonly List<VerticalTower> Towers=new();
        public const float LoftFloor=3.6f,LoftCeiling=6.8f,LoftWall=.6f,DoorHalf=1.2f;
        private readonly List<(bool AlongX,float A,float B,float Across)> plannedPassages=new();
        private readonly HashSet<(int Block,int X,int Z)> stationFaces=new();
        private int ledgeSurface=200,ledgeLink=1000,ledgeId=1,bridgeSurface=160,bridgeLink=900,bridgeId=1;
        private int loftSurface=100,loftLink=2000,passageSurface=140,passageLink=2200,passageId=1;
        public VerticalCityBuilder(List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links)
        {this.boxes=boxes;this.surfaces=surfaces;this.links=links;}

        private void Add(float minX,float maxX,float minZ,float maxZ,float bottom,float top)
        {
            if(maxX-minX<.01f||maxZ-minZ<.01f||top-bottom<.01f)return;
            boxes.Add(new SpatialBox(new SpatialPoint((minX+maxX)/2,(minZ+maxZ)/2,(bottom+top)/2),new SpatialPoint(maxX-minX,maxZ-minZ,top-bottom)));
        }
        private void Add((float MinX,float MaxX,float MinZ,float MaxZ) r,float bottom,float top)=>Add(r.MinX,r.MaxX,r.MinZ,r.MaxZ,bottom,top);
        private bool Free((float MinX,float MaxX,float MinZ,float MaxZ) r)=>
            // The ground slab (top at zero) never counts as an obstacle; planned passage corridors stay clear of ledges.
            !boxes.Any(b=>b.Center.Height+b.Size.Height/2>.05f&&b.Center.X-b.Size.X/2<r.MaxX-.001f&&b.Center.X+b.Size.X/2>r.MinX+.001f&&
                          b.Center.Z-b.Size.Z/2<r.MaxZ-.001f&&b.Center.Z+b.Size.Z/2>r.MinZ+.001f)&&
            !plannedPassages.Any(p=>{var c=Corridor(p);return c.MinX<r.MaxX&&c.MaxX>r.MinX&&c.MinZ<r.MaxZ&&c.MaxZ>r.MinZ;});
        private static (float MinX,float MaxX,float MinZ,float MaxZ) Corridor((bool AlongX,float A,float B,float Across) p)=>
            p.AlongX?(p.A-1.4f,p.B+1.4f,p.Across-2.2f,p.Across+2.2f):(p.Across-2.2f,p.Across+2.2f,p.A-1.4f,p.B+1.4f);
        private static int Ticks(IEnumerable<SpatialPoint> path,float metresPerSecond,int minimum)
        {
            var points=path.ToArray();float length=0;
            for(int i=1;i<points.Length;i++)length+=points[i-1].Distance(points[i]);
            return Math.Clamp((int)Math.Ceiling(length/metresPerSecond*30f),minimum,300);
        }
        private void Link(int id,int from,int to,TraversalKind kind,SpatialPoint entry,SpatialPoint exit,int ticks,FaceFrame? face,params SpatialPoint[] via)
        {
            var link=new TraversalLink(id,from,to,kind,entry,exit,ticks,via);
            if(face.HasValue)link.Outward=(face.Value.NX,face.Value.NZ);
            links.Add(link);
        }

        // Solid mass of a block: an open ground-floor room behind a doorway, then solid storeys above it.
        public void AddBlock(float x0,float x1,float z0,float z1,float h,FaceFrame f,int blockIndex,int roofSurface)
        {
            float lt=f.Length,depth=f.Depth;
            bool small=lt<14f;
            float width=small?6f:10f,doorU=small?-(lt/2-3.9f):0f;
            // The doorway sits at the middle of a facade module (modules are about two metres wide) so the visual arch and the gap agree.
            int modules=Math.Max(1,(int)Math.Round(lt/2f,MidpointRounding.ToEven));
            float module=lt/modules,snapped=float.MaxValue;
            for(int k=0;k<modules;k++){float mid=-lt/2+(k+.5f)*module;if(Math.Abs(mid-doorU)<Math.Abs(snapped-doorU))snapped=mid;}
            doorU=snapped;
            float uc=doorU,u0=uc-width/2,u1=uc+width/2;
            const float front=.5f,back=8.5f;
            // Upper storeys: a hollow inhabited floor with a slab, walls with door gaps, partitions, then solid up to the roof.
            // Ground storey minus the room: two wings, the back, and the front wall split by the door.
            Add(f.Rect(-lt/2,u0,0,-depth),0,RoomHeight);
            Add(f.Rect(u1,lt/2,0,-depth),0,RoomHeight);
            Add(f.Rect(u0,u1,-back,-depth),0,RoomHeight);
            Add(f.Rect(u0,doorU-1.2f,0,-front),0,RoomHeight);
            Add(f.Rect(doorU+1.2f,u1,0,-front),0,RoomHeight);
            var room=f.Rect(u0,u1,-front,-back);
            var door=f.At(doorU,0);
            Rooms.Add(new VerticalRoom(blockIndex,blockIndex%4,room.MinX,room.MaxX,room.MinZ,room.MaxZ,RoomHeight,door.X,door.Z,f.NX,f.NZ,doorU,width));
            AddLoft(x0,x1,z0,z1,h,f,blockIndex,u0);
            AddStations(f,h,roofSurface,blockIndex,doorU,true);
        }

        // Interior floor above the ground room. The stair runs along the left wall of the room and opens a well in the slab.
        private void AddLoft(float x0,float x1,float z0,float z1,float h,FaceFrame f,int blockIndex,float u0)
        {
            float lt=f.Length,depth=f.Depth;
            const float well0=-.6f,well1=-6.2f,wellWidth=2.5f;
            Add(f.Rect(-lt/2,u0,0,-depth),RoomHeight,LoftFloor);
            Add(f.Rect(u0+wellWidth,lt/2,0,-depth),RoomHeight,LoftFloor);
            Add(f.Rect(u0,u0+wellWidth,0,well0),RoomHeight,LoftFloor);
            Add(f.Rect(u0,u0+wellWidth,well1,-depth),RoomHeight,LoftFloor);
            // Outer walls with a lintel-topped gap wherever a passage leaves the building.
            var gaps=plannedPassages.ToList();
            void Wall(bool alongX,float fixedMin,float fixedMax,float runMin,float runMax,List<float> cuts)
            {
                float cursor=runMin;
                foreach(float c in cuts.OrderBy(v=>v))
                {
                    float g0=c-DoorHalf,g1=c+DoorHalf;
                    if(alongX){Add(cursor,g0,fixedMin,fixedMax,LoftFloor,LoftCeiling);Add(g0,g1,fixedMin,fixedMax,LoftFloor+2.6f,LoftCeiling);}
                    else{Add(fixedMin,fixedMax,cursor,g0,LoftFloor,LoftCeiling);Add(fixedMin,fixedMax,g0,g1,LoftFloor+2.6f,LoftCeiling);}
                    cursor=g1;
                }
                if(alongX)Add(cursor,runMax,fixedMin,fixedMax,LoftFloor,LoftCeiling);else Add(fixedMin,fixedMax,cursor,runMax,LoftFloor,LoftCeiling);
            }
            List<float> Cuts(bool alongXPassage,bool atMin,float edge,float lo,float hi)=>gaps.Where(g=>g.AlongX==alongXPassage&&g.Across>lo&&g.Across<hi&&
                Math.Abs((atMin?g.B:g.A)-edge)<.01f).Select(g=>g.Across).ToList();
            // West and east walls run along Z; passages with AlongX attach to them at x0 (their B edge) and x1 (their A edge).
            Wall(false,x0,x0+LoftWall,z0,z1,Cuts(true,true,x0,z0,z1));
            Wall(false,x1-LoftWall,x1,z0,z1,Cuts(true,false,x1,z0,z1));
            Wall(true,z0,z0+LoftWall,x0+LoftWall,x1-LoftWall,Cuts(false,true,z0,x0,x1));
            Wall(true,z1-LoftWall,z1,x0+LoftWall,x1-LoftWall,Cuts(false,false,z1,x0,x1));
            // The remaining mass above the ceiling.
            if(h-LoftCeiling>.05f)Add(x0,x1,z0,z1,LoftCeiling,h);
            int kind=blockIndex%3;
            float iu0=-lt/2+LoftWall,iu1=lt/2-LoftWall,dEnd=-(depth-LoftWall);
            const float thin=.1f,gap=1.3f;
            if(kind==1)
            {
                // Chambers one behind the other, each partition opened by two doorways.
                foreach(float d in depth>26f?new[]{-10.5f,-19f}:new[]{-10.5f})
                {
                    float a=iu0,c1=-lt/4-gap,c2=-lt/4+gap,c3=lt/4-gap,c4=lt/4+gap,e=iu1;
                    Add(f.Rect(a,c1,d-thin,d+thin),LoftFloor,LoftCeiling);Add(f.Rect(c2,c3,d-thin,d+thin),LoftFloor,LoftCeiling);Add(f.Rect(c4,e,d-thin,d+thin),LoftFloor,LoftCeiling);
                }
            }
            else if(kind==2)
            {
                // Two flats: a long wall beside the stair hall with doorways into each half; it never crosses the stair well.
                float u=u0+4.6f;
                Add(f.Rect(u-thin,u+thin,-LoftWall,-3.5f+gap),LoftFloor,LoftCeiling);
                Add(f.Rect(u-thin,u+thin,-3.5f-gap,-9f+gap),LoftFloor,LoftCeiling);
                if(depth>26f)
                {
                    Add(f.Rect(u-thin,u+thin,-9f-gap,-18f+gap),LoftFloor,LoftCeiling);
                    Add(f.Rect(u-thin,u+thin,-18f-gap,dEnd),LoftFloor,LoftCeiling);
                }
                else Add(f.Rect(u-thin,u+thin,-9f-gap,dEnd),LoftFloor,LoftCeiling);
            }
            int surface=loftSurface++;
            surfaces.Add(new WalkSurface(surface,x0+LoftWall,x1-LoftWall,z0+LoftWall,z1-LoftWall,LoftFloor));
            float su=u0+1.25f;
            var entry=f.P(su,-1.1f,0);var rise0=f.P(su,-1.5f,0);var rise1=f.P(su,-5.4f,LoftFloor);var exit=f.P(su,-6.6f,LoftFloor);
            var upPath=new[]{entry,rise0,rise1,exit};
            Link(loftLink++,1,surface,TraversalKind.Climb,entry,exit,Ticks(upPath,2.3f,60),null,rise0,rise1);
            links[links.Count-1].IsStair=true;links[links.Count-1].SolidHalfWidth=1.17f;
            Link(loftLink++,surface,1,TraversalKind.Drop,exit,entry,Ticks(upPath,2.6f,50),null,rise1,rise0);
            links[links.Count-1].IsStair=true;links[links.Count-1].SolidHalfWidth=1.17f;
            Lofts.Add(new VerticalLoft(blockIndex,surface,kind,x0+LoftWall,x1-LoftWall,z0+LoftWall,z1-LoftWall,LoftFloor,LoftCeiling,
                rise0.X,rise0.Z,rise1.X,rise1.Z,f.NX,f.NZ));
        }

        // Reserve the corridor of a covered passage before the neighbouring blocks are built.
        public void PlanPassage(bool alongX,float a,float b,float across)=>plannedPassages.Add((alongX,a,b,across));

        // Roofed walkways at upper-floor level between two lofts; call after every block exists.
        public void BuildPassages()
        {
            foreach(var p in plannedPassages)
            {
                var from=Lofts.Single(l=>p.AlongX?Math.Abs(l.MaxX+LoftWall-p.A)<.01f&&p.Across>l.MinZ&&p.Across<l.MaxZ:
                    Math.Abs(l.MaxZ+LoftWall-p.A)<.01f&&p.Across>l.MinX&&p.Across<l.MaxX);
                var to=Lofts.Single(l=>p.AlongX?Math.Abs(l.MinX-LoftWall-p.B)<.01f&&p.Across>l.MinZ&&p.Across<l.MaxZ:
                    Math.Abs(l.MinZ-LoftWall-p.B)<.01f&&p.Across>l.MinX&&p.Across<l.MaxX);
                const float half=1.4f,wall=.2f;
                float minX,maxX,minZ,maxZ;
                if(p.AlongX){minX=p.A;maxX=p.B;minZ=p.Across-half;maxZ=p.Across+half;}
                else{minZ=p.A;maxZ=p.B;minX=p.Across-half;maxX=p.Across+half;}
                Add(minX-(p.AlongX?LoftWall:0),maxX+(p.AlongX?LoftWall:0),minZ-(p.AlongX?0:LoftWall),maxZ+(p.AlongX?0:LoftWall),RoomHeight,LoftFloor);
                Add(minX,maxX,minZ,maxZ,LoftFloor+2.8f,LoftCeiling);
                if(p.AlongX){Add(minX,maxX,minZ,minZ+wall,LoftFloor,LoftFloor+2.8f);Add(minX,maxX,maxZ-wall,maxZ,LoftFloor,LoftFloor+2.8f);}
                else{Add(minX,minX+wall,minZ,maxZ,LoftFloor,LoftFloor+2.8f);Add(maxX-wall,maxX,minZ,maxZ,LoftFloor,LoftFloor+2.8f);}
                int id=passageSurface++;
                if(p.AlongX)surfaces.Add(new WalkSurface(id,p.A-.1f,p.B+.1f,p.Across-1f,p.Across+1f,LoftFloor));
                else surfaces.Add(new WalkSurface(id,p.Across-1f,p.Across+1f,p.A-.1f,p.B+.1f,LoftFloor));
                SpatialPoint At(float along)=>p.AlongX?new SpatialPoint(along,p.Across,LoftFloor):new SpatialPoint(p.Across,along,LoftFloor);
                Link(passageLink++,from.Surface,id,TraversalKind.Door,At(p.A-1.2f),At(p.A+.3f),24,null);
                Link(passageLink++,id,from.Surface,TraversalKind.Door,At(p.A+.3f),At(p.A-1.2f),24,null);
                Link(passageLink++,id,to.Surface,TraversalKind.Door,At(p.B-.3f),At(p.B+1.2f),24,null);
                Link(passageLink++,to.Surface,id,TraversalKind.Door,At(p.B+1.2f),At(p.B-.3f),24,null);
                Passages.Add(new VerticalPassage(passageId++,id,from.Surface,to.Surface,p.AlongX,LoftFloor,minX,maxX,minZ,maxZ));
            }
        }

        // A solid turret in the middle of a roof, clear of chimneys and of every roof edge.
        public void AddTower(int blockIndex,float x0,float x1,float z0,float z1,float roofHeight,int style)
        {
            float sx=style==0?3.6f:style==1?4f:5f,sz=style==0?3.6f:style==1?4f:4f,height=style==0?3.5f:style==1?4.4f:5f;
            float x=(x0+x1)/2,z=(z0+z1)/2;
            boxes.Add(new SpatialBox(new SpatialPoint(x,z,roofHeight+height/2),new SpatialPoint(sx,sz,height)));
            Towers.Add(new VerticalTower(blockIndex,style,x,z,sx,sz,roofHeight,height));
        }

        // Stations on a second face (an alley side) of a block, without a doorway or a second quick drop.
        public void AddSideStations(FaceFrame f,float h,int roofSurface,int blockIndex)=>AddStations(f,h,roofSurface,blockIndex,float.NaN,false);

        // Add balconies to the remaining faces only after all buildings and
        // passages exist, so the clearance check sees the entire district.
        public void AddRemainingStations(IReadOnlyList<VerticalBuilding> buildings)
        {
            ledgeSurface=10000;ledgeLink=10000;
            for(int i=2;i<buildings.Count;i++)
            {
                var b=buildings[i];
                float x=(b.MinX+b.MaxX)/2,z=(b.MinZ+b.MaxZ)/2;
                float sx=b.MaxX-b.MinX,sz=b.MaxZ-b.MinZ;
                var faces=new[]{new FaceFrame(b.MinX,z,-1,0,sz,sx),new FaceFrame(b.MaxX,z,1,0,sz,sx),
                    new FaceFrame(x,b.MinZ,0,-1,sx,sz),new FaceFrame(x,b.MaxZ,0,1,sx,sz)};
                foreach(var f in faces)
                {
                    if(stationFaces.Contains((i,(int)f.NX,(int)f.NZ)))continue;
                    var r=f.Rect(-f.Length/2,f.Length/2,0,1.1f);
                    if(r.MinX< -59.5f||r.MaxX>59.5f||r.MinZ< -49.5f||r.MaxZ>49.5f)continue;
                    AddStations(f,b.Height,40+i-2,i,float.NaN,false);
                }
            }
        }

        private void AddStations(FaceFrame f,float h,int roofSurface,int blockIndex,float doorU,bool quickDrop)
        {
            if(!stationFaces.Add((blockIndex,(int)f.NX,(int)f.NZ)))return;
            int ledges=Math.Max(1,(int)Math.Ceiling(h/3.4f)-1);
            float limit=f.Length/2-3f,last=float.NegativeInfinity;
            int index=0;
            for(float u=-limit;u<=limit+.001f;u+=.5f)
            {
                if((!float.IsNaN(doorU)&&Math.Abs(u-doorU)<4.3f)||u-last<5.8f)continue;
                // Core of a station: ledges, strips and the climber, never more than 1.1 m out of the wall.
                if(!Free(f.Rect(u-2.7f,u+2.7f,0,1.1f)))continue;
                BuildStation(f,u,h,ledges,roofSurface,blockIndex,index++%2==0?1:-1);
                last=u;
            }
            if(quickDrop)AddQuickDrop(f,h,roofSurface);
        }

        // A leap down from the roof straight to the street, wherever a free column exists along the face.
        private void AddQuickDrop(FaceFrame f,float h,int roofSurface)
        {
            float limit=f.Length/2-2f;
            for(float u=-limit;u<=limit+.001f;u+=.5f)
            {
                if(!Free(f.Rect(u-.8f,u+.8f,0,2.6f)))continue;
                var roofPoint=f.P(u,-.9f,h);var out1=f.P(u,1.9f,h);var ground=f.P(u,1.9f,0);
                Link(ledgeLink++,roofSurface,1,TraversalKind.Drop,roofPoint,ground,Math.Max(30,(int)Math.Ceiling(Length(new[]{roofPoint,out1,ground})*3.3f)),f,out1);
                return;
            }
        }

        private void BuildStation(FaceFrame f,float u,float h,int ledges,int roofSurface,int blockIndex,int firstSide)
        {
            float step=h/(ledges+1);
            var level=new float[ledges+2];var surface=new int[ledges+2];
            surface[0]=1;surface[ledges+1]=roofSurface;level[ledges+1]=h;
            for(int k=1;k<=ledges;k++)
            {
                level[k]=step*k;
                // Embedded half a metre into the wall so the top is firm, and 1.1 m out into the street.
                Add(f.Rect(u-1.5f,u+1.5f,-.5f,1.1f),level[k]-LedgeThickness,level[k]);
                int id=ledgeSurface++;
                var top=f.Rect(u-1.1f,u+1.1f,.4f,.7f);
                surfaces.Add(new WalkSurface(id,top.MinX,top.MaxX,top.MinZ,top.MaxZ,level[k]));
                var center=f.At(u,.3f);
                Ledges.Add(new VerticalLedge(ledgeId++,id,blockIndex,level[k],center.X,center.Z,f.NX,f.NZ));
                surface[k]=id;
            }
            for(int k=1;k<=ledges+1;k++)
            {
                // Alternate sides: each climb goes up a strip beside the balcony, then steps over its rail.
                int side=firstSide*(k%2==1?1:-1);
                float strip=u+side*2.1f;
                bool roof=k==ledges+1;
                var rim=f.P(strip,.55f,level[k]);
                var entry=k==1?f.P(strip,.55f,0):f.P(u+side*1.0f,.55f,level[k-1]);
                var exit=roof?f.P(strip,-.9f,h):f.P(u+side*1.0f,.55f,level[k]);
                var via=new List<SpatialPoint>();
                if(k>1)via.Add(f.P(strip,.55f,level[k-1]));
                via.Add(rim);
                var path=new[]{entry}.Concat(via).Append(exit);
                Link(ledgeLink++,surface[k-1],surface[k],TraversalKind.Climb,entry,exit,Ticks(path,1.8f,36),f,via.ToArray());
                // Stone pegs up the strip, staggered left and right like real handholds.
                for(float z=level[k-1]+.8f,s=1;z<=level[k]-.5f;z+=1.0f,s=-s)
                {
                    var p=f.At(strip+s*.28f,.12f);
                    Handholds.Add(new VerticalHandhold(p.X,p.Z,z,f.NX,f.NZ));
                }
                var down=via.AsEnumerable().Reverse().ToArray();
                var downPath=new[]{exit}.Concat(down).Append(entry);
                Link(ledgeLink++,surface[k],surface[k-1],TraversalKind.Drop,exit,entry,Math.Max(24,(int)Math.Ceiling(Length(downPath)*3.3f)),f,down);
            }
        }
        private static float Length(IEnumerable<SpatialPoint> path)
        {
            var p=path.ToArray();float length=0;
            for(int i=1;i<p.Length;i++)length+=p[i-1].Distance(p[i]);
            return length;
        }

        // A plank bridge along X or Z across a gap between two roofs of the same height.
        public void AddBridge(float height,bool alongX,float a,float b,float across,int from,int to)
        {
            const float halfWidth=1.4f,embed=.6f;
            float minX,maxX,minZ,maxZ;
            if(alongX){minX=a-embed;maxX=b+embed;minZ=across-halfWidth;maxZ=across+halfWidth;}
            else{minZ=a-embed;maxZ=b+embed;minX=across-halfWidth;maxX=across+halfWidth;}
            Add(minX,maxX,minZ,maxZ,height-LedgeThickness,height);
            int id=bridgeSurface++;
            if(alongX)surfaces.Add(new WalkSurface(id,a-.1f,b+.1f,across-1f,across+1f,height));
            else surfaces.Add(new WalkSurface(id,across-1f,across+1f,a-.1f,b+.1f,height));
            SpatialPoint At(float along)=>alongX?new SpatialPoint(along,across,height):new SpatialPoint(across,along,height);
            Link(bridgeLink++,from,id,TraversalKind.Door,At(a-1.2f),At(a+.3f),24,null);
            Link(bridgeLink++,id,from,TraversalKind.Door,At(a+.3f),At(a-1.2f),24,null);
            Link(bridgeLink++,id,to,TraversalKind.Door,At(b-.3f),At(b+1.2f),24,null);
            Link(bridgeLink++,to,id,TraversalKind.Door,At(b+1.2f),At(b-.3f),24,null);
            Bridges.Add(new VerticalRoofBridge(bridgeId++,id,from,to,alongX,height,minX,maxX,minZ,maxZ));
        }
    }
}
