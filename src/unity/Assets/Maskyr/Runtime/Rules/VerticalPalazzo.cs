#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public readonly struct VerticalPalazzoBalcony
    {
        public readonly int Window,Surface;
        public readonly float MinX,MaxX,MinZ,MaxZ,Floor,NormalX,NormalZ;
        public VerticalPalazzoBalcony(int window,int surface,float minX,float maxX,float minZ,float maxZ,float floor,float nx,float nz)
        {Window=window;Surface=surface;MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;Floor=floor;NormalX=nx;NormalZ=nz;}
    }

    // A ground-floor window: open to the eye and the light, as solid as the wall to everything else.
    public readonly struct VerticalPalazzoPane
    {
        public readonly float X,Z,Sill,Height,Width,NormalX,NormalZ;
        public VerticalPalazzoPane(float x,float z,float sill,float height,float width,float nx,float nz)
        {X=x;Z=z;Sill=sill;Height=height;Width=width;NormalX=nx;NormalZ=nz;}
    }

    // The noble house on the piazza: two tall floors, a pitched roof over the
    // front and a roof terrace behind. Its presentation is built from this data.
    public sealed class VerticalPalazzo
    {
        public const float MinX=-15,MaxX=-3,MinZ=18.9f,MaxZ=27.1f,Upper=3.6f,Roof=7.2f,CenterX=-9;
        public const float DoorHalfWidth=1.2f,DoorHeight=3f;
        private const float Wall=.2f,Slab=.2f,BalconyDepth=1.2f,Sill=.8f,Lintel=2.9f;
        private const float PaneSill=1.2f,PaneHeight=1.2f,PaneWidth=1f;
        public const int Ground=11,UpperSurface=12,Terrace=13;

        public IReadOnlyList<VerticalPalazzoBalcony> Balconies {get;}
        public IReadOnlyList<SpatialBox> Partitions {get;}
        public IReadOnlyList<VerticalFurniture> Furniture {get;}
        // Collision the presentation replaces with its own shapes.
        public IReadOnlyList<int> HiddenBoxes {get;}
        public IReadOnlyList<VerticalPalazzoPane> Panes {get;}
        // Openings in the two decks, wide enough for a body climbing each flight.
        public (float MinX,float MaxX,float MinZ,float MaxZ) LowerStairwell=>(-11f,-7f,24.5f,26.9f);
        public (float MinX,float MaxX,float MinZ,float MaxZ) UpperStairwell=>(-14.8f,-12.2f,22.3f,26.05f);

        private VerticalPalazzo(List<VerticalPalazzoBalcony> balconies,List<SpatialBox> partitions,
            List<VerticalFurniture> furniture,List<int> hidden,List<VerticalPalazzoPane> panes)
        {Balconies=balconies;Partitions=partitions;Furniture=furniture;HiddenBoxes=hidden;Panes=panes;}

        internal static VerticalPalazzo Build(int block,List<SpatialBox> boxes,List<WalkSurface> surfaces,
            List<TraversalLink> links,List<VerticalWindow> windows)
        {
            void Box(float x0,float x1,float z0,float z1,float bottom,float top)
            {
                if(x1-x0<.01f||z1-z0<.01f||top-bottom<.01f)return;
                boxes.Add(new SpatialBox(new SpatialPoint((x0+x1)/2,(z0+z1)/2,(bottom+top)/2),
                    new SpatialPoint(x1-x0,z1-z0,top-bottom)));
            }
            // A wall running along X or Z, cut around its openings.
            void Facade(bool alongX,float depth0,float depth1,float from,float to,
                params (float u0,float u1,float h0,float h1)[] openings)
            {
                var cuts=openings.SelectMany(o=>new[]{o.u0,o.u1}).Append(from).Append(to).Distinct().OrderBy(u=>u).ToArray();
                for(int i=1;i<cuts.Length;i++)
                {
                    float a=cuts[i-1],b=cuts[i],middle=(a+b)/2,low=0;
                    void Piece(float bottom,float top)
                    {if(alongX)Box(a,b,depth0,depth1,bottom,top);else Box(depth0,depth1,a,b,bottom,top);}
                    foreach(var o in openings.Where(o=>o.u0<middle&&o.u1>middle).OrderBy(o=>o.h0))
                    {Piece(low,o.h0);low=o.h1;}
                    Piece(low,Roof);
                }
            }
            (float,float,float,float) Opening(float u)=>(u-.75f,u+.75f,Upper+Sill,Upper+Lintel);
            float innerX0=MinX+Wall,innerX1=MaxX-Wall,innerZ0=MinZ+Wall,innerZ1=MaxZ-Wall;
            (float,float,float,float) Pane(float u)=>(u-PaneWidth/2,u+PaneWidth/2,PaneSill,PaneSill+PaneHeight);
            Facade(true,MinZ,innerZ0,MinX,MaxX,(CenterX-DoorHalfWidth,CenterX+DoorHalfWidth,0,DoorHeight),
                Opening(-13.5f),Opening(CenterX),Opening(-4.6f),Pane(-13.5f),Pane(-4.6f));
            Facade(true,innerZ1,MaxZ,MinX,MaxX,Opening(-4.6f),Pane(-13.2f),Pane(-4.6f));
            Facade(false,MinX,innerX0,innerZ0,innerZ1,Opening(20.2f),Pane(24.7f));
            Facade(false,innerX1,MaxX,innerZ0,innerZ1,Opening(25.7f),Pane(22.5f));

            void Deck(float top,(float MinX,float MaxX,float MinZ,float MaxZ) hole)
            {
                Box(innerX0,hole.MinX,innerZ0,innerZ1,top-Slab,top);
                Box(hole.MaxX,innerX1,innerZ0,innerZ1,top-Slab,top);
                Box(hole.MinX,hole.MaxX,innerZ0,hole.MinZ,top-Slab,top);
                Box(hole.MinX,hole.MaxX,hole.MaxZ,innerZ1,top-Slab,top);
            }

            var house=new VerticalPalazzo(new(),new(),new(),new(),new());
            Deck(Upper,house.LowerStairwell);
            Deck(Roof,house.UpperStairwell);

            var partitions=new List<SpatialBox>();
            void Partition(float x,float z0,float z1,float floor,float top)
            {
                Box(x-.1f,x+.1f,z0,z1,floor,top);
                partitions.Add(boxes[boxes.Count-1]);
            }
            // Kitchen door, then the guard room that opens onto the stair hall.
            Partition(-11.8f,innerZ0,21.4f,0,Upper-Slab);Partition(-11.8f,23f,24.3f,0,Upper-Slab);
            Partition(-6.2f,innerZ0,22.2f,0,Upper-Slab);
            // Studio door and the lord's chamber door on the noble floor; the top of the
            // grand stair stays open to the great hall.
            Partition(-11.8f,innerZ0,19.6f,Upper,Roof-Slab);Partition(-11.8f,21.4f,23.4f,Upper,Roof-Slab);
            Partition(-6.2f,innerZ0,21.4f,Upper,Roof-Slab);Partition(-6.2f,23.8f,24.3f,Upper,Roof-Slab);

            var hidden=new List<int>();
            void Hidden(float x0,float x1,float z0,float z1,float bottom,float top)
            {Box(x0,x1,z0,z1,bottom,top);hidden.Add(boxes.Count-1);}
            var panes=new List<VerticalPalazzoPane>();
            void Glaze(float x,float z,float nx,float nz)
            {
                float half=PaneWidth/2,depth=Wall/2;
                if(nz!=0)Hidden(x-half,x+half,z-nz*depth-depth,z-nz*depth+depth,PaneSill,PaneSill+PaneHeight);
                else Hidden(x-nx*depth-depth,x-nx*depth+depth,z-half,z+half,PaneSill,PaneSill+PaneHeight);
                panes.Add(new VerticalPalazzoPane(x,z,PaneSill,PaneHeight,PaneWidth,nx,nz));
            }
            Glaze(-13.5f,MinZ,0,-1);Glaze(-4.6f,MinZ,0,-1);
            Glaze(-13.2f,MaxZ,0,1);Glaze(-4.6f,MaxZ,0,1);
            Glaze(MinX,24.7f,-1,0);Glaze(MaxX,22.5f,1,0);
            // Solid mass under the pitched tiles; the terrace behind stays open.
            // It stops short of the roof stair, so a climbing head clears the eaves.
            Hidden(-12.1f,-3.4f,19.3f,22.9f,Roof,Roof+.5f);
            Hidden(-12.1f,-4.6f,20.1f,22.1f,Roof+.5f,Roof+1);
            Box(-11.7f,-10.7f,20.5f,21.5f,Roof,Roof+3);
            // Pergola posts on the terrace.
            foreach(float x in new[]{-10f,-5.6f})
                foreach(float z in new[]{24.1f,26.6f})Hidden(x-.08f,x+.08f,z-.08f,z+.08f,Roof,Roof+2.4f);

            var furniture=new List<VerticalFurniture>();
            void Furnish(int surface,string kind,float x,float z,float sx,float sz,float height,int yaw=0)
            {
                float floor=surface==UpperSurface?Upper:0;
                Hidden(x-sx/2,x+sx/2,z-sz/2,z+sz/2,floor,floor+height);
                var box=boxes[boxes.Count-1];
                furniture.Add(new VerticalFurniture(surface,kind,box.Center,box.Size,yaw));
            }
            // Kitchen and storeroom.
            Furnish(Ground,"hearth",-14.4f,22.1f,.8f,1.8f,1.3f,90);
            Furnish(Ground,"kitchen_table",-13.1f,23.3f,1.6f,.9f,.9f);
            Furnish(Ground,"shelves",-12.15f,20.15f,.5f,1.9f,1.9f,90);
            Furnish(Ground,"barrel",-14.4f,19.55f,.7f,.7f,1f);
            Furnish(Ground,"barrel",-14.4f,26.45f,.8f,.8f,1.1f);
            Furnish(Ground,"barrel",-13.45f,26.45f,.8f,.8f,1.1f);
            Furnish(Ground,"sacks",-12.3f,26.5f,.9f,.7f,.7f);
            // Entrance hall, guard room and stair hall.
            Furnish(Ground,"stone_bench",-11.45f,19.9f,.5f,1.4f,.5f,90);
            Furnish(Ground,"statue",CenterX,23.7f,.7f,.7f,2.2f);
            Furnish(Ground,"desk",-4.2f,19.65f,1.4f,.8f,.9f);
            Furnish(Ground,"weapon_rack",-3.45f,21f,.5f,1.4f,1.8f,90);
            Furnish(Ground,"chest",-3.55f,23.6f,.6f,1.2f,.7f,90);
            // Great hall, the lord's chamber and the upper landing.
            Furnish(UpperSurface,"banquet_table",-8.9f,22f,2.2f,1.1f,.9f);
            Furnish(UpperSurface,"fireplace",-6.55f,20.3f,.5f,1.8f,2.3f,90);
            Furnish(UpperSurface,"cassone",-11.45f,22.4f,.5f,1.4f,.65f,90);
            Furnish(UpperSurface,"canopy_bed",-4.2f,23.3f,2f,1.6f,1f);
            Furnish(UpperSurface,"wardrobe",-3.55f,20.9f,.7f,1.3f,2.2f,90);
            Furnish(UpperSurface,"cassone",-6.2f,26.55f,.8f,.6f,.65f);

            // Ordinary walking space, one surface per floor.
            float walkX0=MinX+.55f,walkX1=MaxX-.55f,walkZ1=MaxZ-.45f;
            surfaces.Add(new WalkSurface(Ground,walkX0,walkX1,MinZ+.55f,walkZ1,0));
            surfaces.Add(new WalkSurface(UpperSurface,walkX0,walkX1,MinZ+.55f,walkZ1,Upper));
            surfaces.Add(new WalkSurface(Terrace,walkX0,walkX1,23.95f,26.5f,Roof));

            static SpatialPoint P(float x,float z,float h)=>new SpatialPoint(x,z,h);
            var outside=P(CenterX,18,0);var inside=P(CenterX,20,0);
            links.Add(new TraversalLink(101,1,Ground,TraversalKind.Door,outside,inside,30){DoorApproachReach=1.2f});
            links.Add(new TraversalLink(102,Ground,1,TraversalKind.Door,inside,outside,30){DoorApproachReach=1.2f});
            void Wallway(int id,int from,int to,SpatialPoint entry,SpatialPoint exit,int ticks,float nx,float nz,
                SpatialPoint[] path)
            {
                var up=new TraversalLink(id,from,to,TraversalKind.Climb,entry,exit,ticks,path){Outward=(nx,nz)};
                links.Add(up);
                links.Add(new TraversalLink(id+1,to,from,TraversalKind.Drop,exit,entry,ticks*2/3,path.Reverse().ToArray()));
            }
            // The grand stair from the hall, then the narrow one up to the terrace.
            void Stair(int upId,int from,int to,SpatialPoint foot,SpatialPoint rim,SpatialPoint landing,int ticks)
            {
                links.Add(new TraversalLink(upId-1,to,from,TraversalKind.Drop,landing,foot,ticks,rim){IsStair=true,SolidHalfWidth=1.2f});
                links.Add(new TraversalLink(upId,from,to,TraversalKind.Climb,foot,landing,ticks,rim){IsStair=true,SolidHalfWidth=1.2f});
            }
            Stair(108,Ground,UpperSurface,P(-5.6f,25.7f,0),P(-10.55f,25.7f,Upper),P(-11.6f,25.7f,Upper),110);
            Stair(106,UpperSurface,Terrace,P(-13.5f,20.9f,Upper),P(-13.5f,25.6f,Roof),P(-13.5f,26.5f,Roof),110);

            var balconies=new List<VerticalPalazzoBalcony>();
            int climb=120;
            void Balcony(float x,float z,float nx,float nz,float half,float climbAt)
            {
                int id=windows.Count+1,surface=40000+windows.Count;
                var window=new VerticalWindow(id,block,UpperSurface,surface,x,z,Upper,nx,nz);
                windows.Add(window);
                var slab=window.Box(-half,half,0,BalconyDepth,-.22f,0);
                boxes.Add(slab);
                var c=slab.Center;var s=slab.Size;
                float x0=c.X-s.X/2,x1=c.X+s.X/2,z0=c.Z-s.Z/2,z1=c.Z+s.Z/2;
                balconies.Add(new VerticalPalazzoBalcony(id,surface,x0,x1,z0,z1,Upper,nx,nz));
                surfaces.Add(new WalkSurface(surface,x0+.1f,x1-.1f,z0+.04f,z1-.04f,Upper));
                var within=window.At(0,-1.1f,0);var sillIn=window.At(0,-.8f,Sill+.05f);
                var sillOut=window.At(0,.62f,Sill+.05f);var onto=window.At(0,.62f,0);
                links.Add(new TraversalLink(50000+id*2,UpperSurface,surface,TraversalKind.Door,within,onto,45,
                    sillIn,sillOut){WindowId=id,WindowExit=true});
                links.Add(new TraversalLink(50001+id*2,surface,UpperSurface,TraversalKind.Door,onto,within,45,
                    sillOut,sillIn){WindowId=id});
                // climbAt shifts the climb along the balcony, clear of the guard and other routes.
                var foot=window.At(climbAt,BalconyDepth+.55f,-Upper);
                var lip=window.At(climbAt,BalconyDepth+.55f,0);
                Wallway(climb,1,surface,foot,window.At(climbAt,.62f,0),54,nx,nz,new[]{lip});
                climb+=2;
            }
            Balcony(CenterX,MinZ,0,-1,2f,1.2f);
            Balcony(-13.5f,MinZ,0,-1,1.1f,0);
            Balcony(-4.6f,MinZ,0,-1,1.1f,0);
            Balcony(MaxX,25.7f,1,0,1.2f,0);
            Balcony(MinX,20.2f,-1,0,1.1f,0);
            Balcony(-4.6f,MaxZ,0,1,1.1f,0);
            // From the side and back balconies a second short climb reaches the terrace.
            Wallway(103,balconies[5].Surface,Terrace,P(-4.6f,27.75f,Upper),P(-4.6f,26.4f,Roof),54,0,1,new[]{P(-4.6f,27.75f,Roof)});
            Wallway(140,balconies[3].Surface,Terrace,P(-2.4f,25,Upper),P(-3.8f,25,Roof),54,1,0,new[]{P(-2.4f,25,Roof)});
            // A quick way down to the street behind the house.
            links.Add(new TraversalLink(142,Terrace,1,TraversalKind.Drop,P(-7,26.4f,Roof),P(-7,27.65f,0),48,P(-7,27.65f,Roof)));
            return new VerticalPalazzo(balconies,partitions,furniture,hidden,panes);
        }
    }
}
