using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

// Varied skyline, inhabited upper floors with stairs, covered passages and roof towers.
public sealed class VerticalLoftTests
{
    private static void Run(TraversalBody body,int ticks)
    {for(int i=0;i<ticks&&body.State==TraversalState.Traversing;i++)body.Step();}
    private static TraversalBody Place(VerticalDistrict d,int surface,SpatialPoint p,out SpatialBlockoutWorld w)
    {
        w=new SpatialBlockoutWorld(d);Assert.True(w.Register(1,p),$"register {p.X},{p.Z},{p.Height}");
        return new TraversalBody(1,d.Map,w,surface,p);
    }

    [Fact]
    public void BuildingsHaveAVariedSkylineThatStaysWithinJumpAndBridgeRules()
    {
        var d=VerticalDistrict.CreateV3();
        var heights=d.Buildings.Where(b=>b.Kind=="block").Select(b=>b.Height).Distinct().OrderBy(h=>h).ToArray();
        Assert.True(heights.Length>=6,"distinct heights "+heights.Length);
        Assert.True(heights.First()<=8f&&heights.Last()>=13.5f,$"range {heights.First()}..{heights.Last()}");
        Assert.All(d.Bridges,b=>Assert.Equal(b.Height,d.Surfaces.Single(s=>s.Id==b.From).Height));
    }
    [Fact]
    public void EveryBlockHasAnUpperFloorReachedByInteriorStairs()
    {
        var d=VerticalDistrict.CreateV3();
        Assert.Equal(d.Buildings.Count(b=>b.Kind=="block"),d.Lofts.Count);
        foreach(var loft in d.Lofts)
        {
            Assert.InRange(loft.Floor,3.4f,3.8f);Assert.True(loft.Ceiling-loft.Floor>=2.8f);
            var up=d.Links.Single(l=>l.Kind==TraversalKind.Climb&&l.From==1&&l.To==loft.Surface);
            var down=d.Links.Single(l=>l.Kind==TraversalKind.Drop&&l.From==loft.Surface&&l.To==1);
            Assert.Equal((0f,0f),up.Outward);
            Assert.Equal(loft.Floor,up.Exit.Height);
            var body=Place(d,1,up.Entry,out _);
            Assert.True(body.TryStart(up.Id),"start stairs "+loft.Block);
            Run(body,up.DurationTicks+2);
            Assert.Equal(TraversalState.Grounded,body.State);Assert.Equal(loft.Surface,body.SurfaceId);
            // Walks onto the upper floor and stays on it.
            for(int i=0;i<30;i++)body.TryDrive(0,0,false);
            Assert.Equal(loft.Floor,body.Position.Height);
            Assert.True(body.TryStart(down.Id),"start descent "+loft.Block);
            Run(body,down.DurationTicks+2);
            Assert.Equal(1,body.SurfaceId);Assert.Equal(0f,body.Position.Height);
        }
    }
    [Fact]
    public void StairsCostAWalkingPaceNotAClimbingOne()
    {
        var d=VerticalDistrict.CreateV3();
        foreach(var loft in d.Lofts)
        {
            var up=d.Links.Single(l=>l.Kind==TraversalKind.Climb&&l.From==1&&l.To==loft.Surface);
            float length=up.Entry.Distance(up.Exit);
            Assert.InRange(length/(up.DurationTicks/30f),1.5f,3.6f);
        }
    }
    [Fact]
    public void WholeUpperFloorIsConnectedAndFurnishedWithPartitions()
    {
        var d=VerticalDistrict.CreateV3();
        foreach(var loft in d.Lofts)
        {
            var up=d.Links.Single(l=>l.Kind==TraversalKind.Climb&&l.From==1&&l.To==loft.Surface);
            const float cell=.4f,r=.4f,head=2f;
            int nx=(int)((loft.MaxX-loft.MinX)/cell),nz=(int)((loft.MaxZ-loft.MinZ)/cell);
            bool Blocked(float x,float z)=>
                x-r<loft.MinX-.001f||x+r>loft.MaxX+.001f||z-r<loft.MinZ-.001f||z+r>loft.MaxZ+.001f||
                d.Boxes.Any(b=>b.Center.Height+b.Size.Height/2>loft.Floor+.05f&&b.Center.Height-b.Size.Height/2<loft.Floor+head&&
                    Math.Abs(x-b.Center.X)<b.Size.X/2+r-.001f&&Math.Abs(z-b.Center.Z)<b.Size.Z/2+r-.001f);
            var seen=new HashSet<(int,int)>();var queue=new Queue<(int,int)>();
            (int,int) Cell(float x,float z)=>((int)Math.Round((x-loft.MinX)/cell),(int)Math.Round((z-loft.MinZ)/cell));
            var start=Cell(up.Exit.X,up.Exit.Z);
            Assert.False(Blocked(up.Exit.X,up.Exit.Z),"stair exit blocked in loft "+loft.Block);
            seen.Add(start);queue.Enqueue(start);
            while(queue.Count>0)
            {
                var (cx,cz)=queue.Dequeue();
                foreach(var (dx,dz) in new[]{(1,0),(-1,0),(0,1),(0,-1)})
                {
                    var n=(cx+dx,cz+dz);
                    float x=loft.MinX+n.Item1*cell,z=loft.MinZ+n.Item2*cell;
                    if(n.Item1<0||n.Item2<0||n.Item1>nx||n.Item2>nz||seen.Contains(n)||Blocked(x,z))continue;
                    seen.Add(n);queue.Enqueue(n);
                }
            }
            Assert.True(seen.Count>(nx*nz)/3,$"loft {loft.Block} only {seen.Count} of {nx*nz} cells reachable");
            foreach(var p in d.Passages.Where(p=>p.FromLoft==loft.Surface||p.ToLoft==loft.Surface))
            {
                var door=d.Links.First(l=>l.From==loft.Surface&&l.To==p.Surface);
                Assert.Contains(Cell(door.Entry.X,door.Entry.Z),seen);
            }
        }
    }
    [Fact]
    public void CoveredPassagesJoinUpperFloorsAndAreCrossedByWalkingIntoThem()
    {
        var d=VerticalDistrict.CreateV3();
        Assert.InRange(d.Passages.Count,4,6);
        Assert.True(d.Passages.Count<d.Bridges.Count,"only some locations get a passage");
        foreach(var p in d.Passages)
        {
            var enter=d.Links.Single(l=>l.From==p.FromLoft&&l.To==p.Surface);
            var leave=d.Links.Single(l=>l.From==p.Surface&&l.To==p.ToLoft);
            var body=Place(d,p.FromLoft,enter.Entry,out _);
            float dx=enter.Exit.X-enter.Entry.X,dz=enter.Exit.Z-enter.Entry.Z,len=MathF.Sqrt(dx*dx+dz*dz);
            Assert.False(body.TryAutoDoor(-dx/len,-dz/len),"walking away does not cross");
            Assert.True(body.TryAutoDoor(dx/len,dz/len),"walking into the opening crosses");
            Run(body,enter.DurationTicks+2);
            Assert.Equal(p.Surface,body.SurfaceId);
            for(int i=0;i<10;i++)body.TryAutoDoor(dx/len,dz/len);
            Run(body,leave.DurationTicks+2);
            for(int i=0;i<150&&body.SurfaceId!=p.ToLoft;i++){if(body.State==TraversalState.Grounded&&!body.TryAutoDoor(dx/len,dz/len))body.TryDrive(dx/len,dz/len,false);Run(body,1);}
            Assert.Equal(p.ToLoft,body.SurfaceId);
            Assert.Equal(p.Height,body.Position.Height);
        }
    }
    [Fact]
    public void PassagesAreRoofedWallsAboveTheStreetAndNeverBlockTheStreetBelow()
    {
        var d=VerticalDistrict.CreateV3();
        foreach(var p in d.Passages)
        {
            Assert.Contains(d.Boxes,b=>Math.Abs(b.Center.Height-b.Size.Height/2-(p.Height+2.6f))<.7f&&
                b.Center.X>=p.MinX&&b.Center.X<=p.MaxX&&b.Center.Z>=p.MinZ&&b.Center.Z<=p.MaxZ);
            var mid=new SpatialPoint((p.MinX+p.MaxX)/2,(p.MinZ+p.MaxZ)/2,0);
            var street=Place(d,1,mid,out _);
            Assert.Equal(0f,street.Position.Height);
        }
    }
    [Fact]
    public void TowersRiseAboveSomeRoofsWithoutTouchingChimneysOrEachOther()
    {
        var d=VerticalDistrict.CreateV3();
        Assert.InRange(d.Towers.Count,4,10);
        foreach(var t in d.Towers)
        {
            var b=d.Buildings[t.Block];
            Assert.True(t.X-t.SizeX/2>b.MinX+2&&t.X+t.SizeX/2<b.MaxX-2&&t.Z-t.SizeZ/2>b.MinZ+2&&t.Z+t.SizeZ/2<b.MaxZ-2,"inside the roof");
            Assert.InRange(t.Height,3f,5.5f);
            Assert.Contains(d.Boxes,x=>Math.Abs(x.Center.X-t.X)<.01f&&Math.Abs(x.Center.Z-t.Z)<.01f&&Math.Abs(x.Center.Height-x.Size.Height/2-b.Height)<.01f);
        }
        foreach(var t in d.Towers)foreach(var u in d.Towers.Where(u=>u.Block<t.Block))
            Assert.False(Math.Abs(t.X-u.X)<(t.SizeX+u.SizeX)/2&&Math.Abs(t.Z-u.Z)<(t.SizeZ+u.SizeZ)/2);
    }
}
