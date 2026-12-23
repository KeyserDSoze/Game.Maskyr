using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

// Natural climbing, bridges and enterable rooms of the piazza district.
public sealed class VerticalDistrictCityTests
{
    private static int[] RoofIds(VerticalDistrict d)=>d.Surfaces.Where(s=>s.Id>=40&&s.Id<70).Select(s=>s.Id).ToArray();
    private static float Rise(TraversalLink l)=>l.Exit.Height-l.Entry.Height;

    [Fact]
    public void NoBlockRoofIsReachedByASingleLongClimbFromTheStreet()
    {
        var d=VerticalDistrict.CreateV3();var roofs=RoofIds(d);
        Assert.True(roofs.Length>=15);
        Assert.DoesNotContain(d.Links,l=>l.Kind==TraversalKind.Climb&&l.From==1&&roofs.Contains(l.To));
    }
    [Fact]
    public void EveryWallClimbIsShortAndFacesAWall()
    {
        var d=VerticalDistrict.CreateV3();
        var wall=d.Links.Where(l=>l.Outward!=(0f,0f)).ToArray();
        Assert.True(wall.Length>=150,"wall links: "+wall.Length);
        foreach(var l in wall.Where(l=>l.Kind==TraversalKind.Climb))Assert.InRange(Rise(l),2.4f,3.7f);
        foreach(var l in wall)Assert.InRange(Math.Abs(l.Outward.X)+Math.Abs(l.Outward.Z),.99f,1.01f);
    }
    [Fact]
    public void EveryRoofIsReachableWithOnlyShortClimbs()
    {
        var d=VerticalDistrict.CreateV3();
        var seen=new HashSet<int>{1};var queue=new Queue<int>(new[]{1});
        bool Natural(TraversalLink l)=>l.Kind!=TraversalKind.Climb||Rise(l)<=3.7f||l.Outward==(0f,0f)&&l.From!=1;
        while(queue.Count>0)
        {
            int from=queue.Dequeue();
            foreach(var l in d.Links.Where(l=>l.From==from&&Natural(l)))if(seen.Add(l.To))queue.Enqueue(l.To);
        }
        foreach(int roof in RoofIds(d))Assert.True(seen.Contains(roof),"roof "+roof);
    }
    [Fact]
    public void EveryRoofHasAQuickWayDownToTheStreet()
    {
        var d=VerticalDistrict.CreateV3();
        foreach(int roof in RoofIds(d))
        {
            var drops=d.Links.Where(l=>l.Kind==TraversalKind.Drop&&l.From==roof&&l.To==1).ToArray();
            Assert.True(drops.Length>0,"roof "+roof+" h="+d.Surfaces.Single(s=>s.Id==roof).Height);
            Assert.All(drops,l=>Assert.InRange(l.DurationTicks,20,70));
        }
    }
    [Fact]
    public void LedgesAreRealBoxesWithWalkableTops()
    {
        var d=VerticalDistrict.CreateV3();
        Assert.True(d.Ledges.Count>=60,"ledges: "+d.Ledges.Count);
        foreach(var ledge in d.Ledges)
        {
            var top=d.Surfaces.Single(s=>s.Id==ledge.Surface);
            Assert.Equal(ledge.Height,top.Height);
            Assert.Contains(d.Boxes,b=>Math.Abs(b.Center.Height+b.Size.Height/2-ledge.Height)<.001f&&top.MinX>=b.Center.X-b.Size.X/2-.01f&&top.MaxX<=b.Center.X+b.Size.X/2+.01f&&
                top.MinZ>=b.Center.Z-b.Size.Z/2-.01f&&top.MaxZ<=b.Center.Z+b.Size.Z/2+.01f);
        }
    }
    [Fact]
    public void BridgesJoinEqualHeightRoofsAndCanBeWalked()
    {
        var d=VerticalDistrict.CreateV3();
        // A few landmarks to cross by, never a lattice over every street.
        Assert.Equal(2,d.Bridges.Count);
        Assert.All(d.Bridges,b=>Assert.DoesNotContain(d.Passages,p=>p.MinX<b.MaxX&&p.MaxX>b.MinX&&p.MinZ<b.MaxZ&&p.MaxZ>b.MinZ));
        foreach(var b in d.Bridges)
        {
            var from=d.Surfaces.Single(s=>s.Id==b.From);var to=d.Surfaces.Single(s=>s.Id==b.To);
            Assert.Equal(from.Height,b.Height);Assert.Equal(to.Height,b.Height);
            var enter=d.Links.Single(l=>l.From==b.From&&l.To==b.Surface);
            Assert.Contains(d.Links,l=>l.From==b.Surface&&l.To==b.To);
            var w=new SpatialBlockoutWorld(d);Assert.True(w.Register(1,enter.Entry));
            var body=new TraversalBody(1,d.Map,w,b.From,enter.Entry);
            float dx=b.AlongX?1:0,dz=b.AlongX?0:1;
            bool crossed=false;
            for(int i=0;i<200&&body.SurfaceId!=b.To;i++)
            {
                Assert.True(body.TryDrive(dx,dz,false),$"bridge {b.Id} stopped the walker");
                Assert.Equal(TraversalState.Grounded,body.State);
                Assert.Equal(b.Height,body.Position.Height);
                crossed|=body.SurfaceId==b.Surface;
            }
            Assert.True(crossed);
            Assert.Equal(b.To,body.SurfaceId);
        }
    }
    [Fact]
    public void EveryBlockHasAnOpenFurnishedRoomYouCanWalkInto()
    {
        var d=VerticalDistrict.CreateV3();
        int blocks=d.Buildings.Count(x=>x.Kind=="block");
        Assert.Equal(blocks,d.Rooms.Count);
        foreach(var r in d.Rooms)
        {
            var start=new SpatialPoint(r.DoorX+r.NormalX*1.6f,r.DoorZ+r.NormalZ*1.6f,0);
            var w=new SpatialBlockoutWorld(d);Assert.True(w.Register(1,start),"start "+r.Block);
            // Holding forward steps around the furnishings, as it does in a match.
            var body=new TraversalBody(1,d.Map,w,1,start,clear:d.ClearForBody);
            for(int i=0;i<150;i++)body.TryDrive(-r.NormalX,-r.NormalZ,true);
            float inside=(r.DoorX-body.Position.X)*r.NormalX+(r.DoorZ-body.Position.Z)*r.NormalZ;
            Assert.True(inside>=5f,$"room {r.Block} reached only {inside} m inside");
            Assert.True(body.Position.X>=r.MinX&&body.Position.X<=r.MaxX&&body.Position.Z>=r.MinZ&&body.Position.Z<=r.MaxZ);
            int furniture=d.Boxes.Count(b=>b.Center.X>=r.MinX&&b.Center.X<=r.MaxX&&b.Center.Z>=r.MinZ&&b.Center.Z<=r.MaxZ&&b.Center.Height-b.Size.Height/2<.05f&&b.Size.Height<2.7f);
            Assert.True(furniture>=3,"furniture "+furniture);
            Assert.InRange(r.Height,3f,4f);
        }
    }
}
