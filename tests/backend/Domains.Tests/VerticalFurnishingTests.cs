using System.Linq;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalFurnishingTests
{
    [Fact]
    public void FurnishedRoomHasSolidTableAndClimbableTop()
    {
        var district=VerticalDistrict.CreateV3();
        var room=district.Rooms.First(r=>r.Kind==0);
        var table=district.ShopFixtures.Single(f=>f.Block==room.Block&&f.Kind=="communal_table");
        var center=new SpatialPoint(table.Center.X,table.Center.Z,0);
        var world=new SpatialBlockoutWorld(district);
        Assert.False(world.Register(1,center));
        Assert.Contains(district.Links,l=>l.From==1&&l.Kind==TraversalKind.Climb&&
            l.Exit.Height>.8f&&l.Exit.Distance(new SpatialPoint(center.X,center.Z,.86f))<.1f);
    }

    [Fact]
    public void BasketMovesOnlyWhenItsSweepIsClear()
    {
        var district=VerticalDistrict.Create();
        var inner=new SpatialBlockoutWorld(district);
        var world=new VerticalFurnishingWorld(district,inner,new[]{new SpatialPoint(0,-8,0)});
        var start=new SpatialPoint(0,-8.8f,0);
        Assert.True(world.Register(1,start));
        Assert.True(world.TrySweep(1,start,new SpatialPoint(0,-8.6f,0)));
        Assert.True(world.Snapshot().Single().Position.Z> -8);
        var basket=world.Snapshot().Single().Position;
        Assert.True(world.Register(2,new SpatialPoint(0,basket.Z+.75f,0)));
        Assert.False(world.TrySweep(1,new SpatialPoint(0,-8.6f,0),new SpatialPoint(0,-8.45f,0)));
        Assert.Equal(basket,world.Snapshot().Single().Position);
    }

    [Fact]
    public void ResidentVisitsRoomAndReturnsOnFoot()
    {
        var district=VerticalDistrict.CreateV3();
        var room=district.Rooms[0];
        var home=new SpatialPoint(room.DoorX+room.NormalX*1.8f,room.DoorZ+room.NormalZ*1.8f,0);
        var world=new VerticalFurnishingWorld(district,new SpatialBlockoutWorld(district));
        Assert.True(world.Register(1,home));
        var body=new TraversalBody(1,district.Map,world,1,home);
        var route=new VerticalCivilianRoute(district,home,0);
        bool visited=false,returned=false;
        for(int i=0;i<1000;i++)
        {
            var before=body.Position;route.Step(body);
            Assert.InRange(before.Distance(body.Position),0f,.1f);
            float inward=(body.Position.X-room.DoorX)*room.NormalX+(body.Position.Z-room.DoorZ)*room.NormalZ;
            visited|=inward< -1.5f;
            if(visited&&body.Position.Distance(home)<.12f)returned=true;
        }
        Assert.True(visited);Assert.True(returned);
    }

    [Fact]
    public void ResidentsCanPlanAcrossEveryCoveredPassage()
    {
        var district=VerticalDistrict.CreateV3();
        foreach(var passage in district.Passages)
        {
            var path=VerticalResidentPaths.Find(district,1,passage.Surface);
            Assert.NotEmpty(path);
            int surface=1;
            foreach(int id in path)
            {
                var link=district.Links.Single(l=>l.Id==id);
                Assert.Equal(surface,link.From);
                surface=link.To;
            }
            Assert.Equal(passage.Surface,surface);
            Assert.NotEmpty(VerticalResidentPaths.Find(district,surface,1));
        }
    }
}
