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
        private int ledgeSurface=200,ledgeLink=1000,ledgeId=1,bridgeSurface=160,bridgeLink=900,bridgeId=1;
        public VerticalCityBuilder(List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links)
        {this.boxes=boxes;this.surfaces=surfaces;this.links=links;}

        private void Add(float minX,float maxX,float minZ,float maxZ,float bottom,float top)
        {
            if(maxX-minX<.01f||maxZ-minZ<.01f||top-bottom<.01f)return;
            boxes.Add(new SpatialBox(new SpatialPoint((minX+maxX)/2,(minZ+maxZ)/2,(bottom+top)/2),new SpatialPoint(maxX-minX,maxZ-minZ,top-bottom)));
        }
        private void Add((float MinX,float MaxX,float MinZ,float MaxZ) r,float bottom,float top)=>Add(r.MinX,r.MaxX,r.MinZ,r.MaxZ,bottom,top);
        private bool Free((float MinX,float MaxX,float MinZ,float MaxZ) r)=>
            // The ground slab (top at zero) never counts as an obstacle.
            !boxes.Any(b=>b.Center.Height+b.Size.Height/2>.05f&&b.Center.X-b.Size.X/2<r.MaxX-.001f&&b.Center.X+b.Size.X/2>r.MinX+.001f&&
                          b.Center.Z-b.Size.Z/2<r.MaxZ-.001f&&b.Center.Z+b.Size.Z/2>r.MinZ+.001f);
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
            // Upper storeys over the whole footprint.
            Add(f.Rect(-lt/2,lt/2,0,-depth),RoomHeight,h);
            // Ground storey minus the room: two wings, the back, and the front wall split by the door.
            Add(f.Rect(-lt/2,u0,0,-depth),0,RoomHeight);
            Add(f.Rect(u1,lt/2,0,-depth),0,RoomHeight);
            Add(f.Rect(u0,u1,-back,-depth),0,RoomHeight);
            Add(f.Rect(u0,doorU-1.2f,0,-front),0,RoomHeight);
            Add(f.Rect(doorU+1.2f,u1,0,-front),0,RoomHeight);
            // Counter and shelves are real obstacles; tables, barrels and crates are dressing only.
            Add(f.Rect(uc-width*.3f,uc+width*.3f,-6.8f,-7.6f),0,1.2f);
            Add(f.Rect(u0,u0+.5f,-1.5f,-6f),0,2.2f);
            Add(f.Rect(u1-.5f,u1,-1.5f,-6f),0,2.2f);
            var room=f.Rect(u0,u1,-front,-back);
            var door=f.At(doorU,0);
            Rooms.Add(new VerticalRoom(blockIndex,blockIndex%4,room.MinX,room.MaxX,room.MinZ,room.MaxZ,RoomHeight,door.X,door.Z,f.NX,f.NZ,doorU,width));
            AddStations(f,h,roofSurface,blockIndex,doorU,true);
        }

        // Stations on a second face (an alley side) of a block, without a doorway or a second quick drop.
        public void AddSideStations(FaceFrame f,float h,int roofSurface,int blockIndex)=>AddStations(f,h,roofSurface,blockIndex,float.NaN,false);

        private void AddStations(FaceFrame f,float h,int roofSurface,int blockIndex,float doorU,bool quickDrop)
        {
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
