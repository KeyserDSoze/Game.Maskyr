using System;
using System.Linq;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalStairTrafficTests
{
    [Fact]
    public void AdjacentFloorSlabsSupportAResidentAcrossTheirSeam()
    {
        var district=VerticalDistrict.CreateV3();
        var loft=district.Lofts.Single(l=>l.Block==9);
        var world=new SpatialBlockoutWorld(district);
        var start=new SpatialPoint(-23.6f,5.2f,loft.Floor);
        Assert.True(world.Register(1,start));
        var body=new TraversalBody(1,district.Map,world,loft.Surface,start);
        for(int i=0;i<30;i++)Assert.True(body.TryWalk(0,1,false));
        Assert.True(body.Position.Z>6f);
    }

    [Fact]
    public void ResidentsCanReachEveryUpperStoreyUsingStairs()
    {
        var district=VerticalDistrict.CreateV3();
        foreach(var floor in district.Storeys)
        {
            var outward=VerticalResidentPaths.Find(district,1,floor.Surface);
            var homeward=VerticalResidentPaths.Find(district,floor.Surface,1);
            Assert.NotEmpty(outward);Assert.NotEmpty(homeward);
            Assert.Contains(outward,id=>district.Links.Any(l=>l.Id==id&&l.IsStair&&l.Exit.Height>l.Entry.Height));
            Assert.Contains(homeward,id=>district.Links.Any(l=>l.Id==id&&l.IsStair&&l.Exit.Height<l.Entry.Height));
        }
    }

    [Fact]
    public void ResidentRoutineVisitsAnUpperStoreyOnFoot()
    {
        var district=VerticalDistrict.CreateV3();
        int roomCount=district.Rooms.Count+district.Buildings.Count(b=>b.Kind=="house");
        int ordinal=Enumerable.Range(1,1000).First(i=>i%3!=0&&i%4==1&&
            (i*7)%roomCount<district.Rooms.Count&&
            district.Storeys.Any(s=>s.Block==district.Rooms[(i*7)%roomCount].Block));
        var room=district.Rooms[(ordinal*7)%roomCount];
        var top=district.Storeys.Where(s=>s.Block==room.Block).Max(s=>s.Floor);
        var start=new SpatialPoint(room.DoorX+room.NormalX*1.8f,room.DoorZ+room.NormalZ*1.8f,0);
        var world=new VerticalFurnishingWorld(district,new SpatialBlockoutWorld(district));
        Assert.True(world.Register(1,start));
        var body=new TraversalBody(1,district.Map,world,1,start);
        var route=new VerticalCivilianRoute(district,start,ordinal);
        bool reached=false;float highest=0;
        var trace=new System.Text.StringBuilder();
        for(int i=0;i<6000&&!reached;i++)
        {
            var before=body.Position;route.Step(body);
            Assert.InRange(before.Distance(body.Position),0f,.2f);
            highest=Math.Max(highest,body.Position.Height);
            if(i%300==0)trace.Append($" {i}:{body.SurfaceId}/{body.Position.X:F1},{body.Position.Z:F1},{body.Position.Height:F1}");
            reached=body.State==TraversalState.Grounded&&body.Position.Height>=top-.01f;
        }
        Assert.True(reached,$"Block {room.Block}, ordinal {ordinal}, state {body.State}, surface {body.SurfaceId}, height {highest}, trace {trace}");
    }

    [Fact]
    public void DescendersKeepTheCentreWhileResidentsYieldBeforeMeeting()
    {
        var up=new StairTraveler(1,10,2,1,0,false,false,false);
        var down=new StairTraveler(2,10,5,-1,0,false,false,false);
        var decision=StairTraffic.Decide(up,new[]{down});
        Assert.True(Math.Abs(decision.Offset)>=.8f);
        Assert.Equal(0,StairTraffic.Decide(down,new[]{up}).Offset);
        Assert.Equal(0,StairTraffic.Decide(up,new[]{new StairTraveler(3,11,5,-1,0,false,false,false)}).Offset);
    }

    [Fact]
    public void WalkingPlayerCanYieldEarlyAndRunningAscenderBrushesPast()
    {
        var player=new StairTraveler(1,10,2,1,0,true,false,false);
        var down=new StairTraveler(2,10,5,-1,0,false,false,false);
        var request=StairTraffic.Decide(player,new[]{down});
        Assert.True(request.Request);
        Assert.Equal(0,request.Offset);
        var leaning=StairTraffic.Decide(new StairTraveler(1,10,1,1,0,true,false,true),new[]{down});
        Assert.True(Math.Abs(leaning.Offset)>=.8f);
        var running=StairTraffic.Decide(new StairTraveler(1,10,4,1,0,true,true,false),new[]{down});
        Assert.True(running.Brush);
        Assert.True(Math.Abs(running.Offset)>=.8f);
    }

    [Fact]
    public void BothDirectionsUseSweptLateralMovementAtTheSameRate()
    {
        var district=VerticalDistrict.CreateV3();
        var up=district.Links.First(l=>l.IsStair&&l.Exit.Height>l.Entry.Height);
        var world=new SpatialBlockoutWorld(district);
        Assert.True(world.Register(1,up.Entry));
        var body=new TraversalBody(1,district.Map,world,up.From,up.Entry);
        Assert.True(body.TryStart(up.Id));
        Assert.True(body.TryShiftStair(.8f));
        Assert.InRange(Math.Abs(body.StairOffset),.001f,StairTraffic.YieldSpeed/30+.001f);
        for(int i=0;i<30;i++)body.TryShiftStair(.8f);
        Assert.InRange(body.StairOffset,.79f,.801f);
        for(int i=0;i<300&&body.State==TraversalState.Traversing;i++)body.Step();
        Assert.Equal(TraversalState.Grounded,body.State);
        Assert.Equal(up.To,body.SurfaceId);
    }
    [Fact]
    public void OpposingResidentsPassOnTheSameFlightWithoutOverlap()
    {
        var district=VerticalDistrict.CreateV3();
        foreach(var up in district.Links.Where(l=>l.IsStair&&l.Exit.Height>l.Entry.Height))
        {
            var down=district.Links.Single(l=>l.IsStair&&l.StairId==up.Id&&l.Exit.Height<l.Entry.Height);
            var world=new SpatialBlockoutWorld(district);
            Assert.True(world.Register(1,up.Entry));
            Assert.True(world.Register(2,down.Entry));
            var a=new TraversalBody(1,district.Map,world,up.From,up.Entry);
            var b=new TraversalBody(2,district.Map,world,down.From,down.Entry);
            Assert.True(a.TryStart(up.Id));Assert.True(b.TryStart(down.Id));
            for(int tick=0;tick<600&&(a.OnStair||b.OnStair);tick++)
            {
                var traffic=new System.Collections.Generic.List<StairTraveler>();
                if(a.TryStairTraveler(false,false,false,out var ta))traffic.Add(ta);
                if(b.TryStairTraveler(false,false,false,out var tb))traffic.Add(tb);
                if(traffic.Any(t=>t.Id==1))a.TryShiftStair(StairTraffic.Decide(traffic.Single(t=>t.Id==1),traffic).Offset);
                if(traffic.Any(t=>t.Id==2))b.TryShiftStair(StairTraffic.Decide(traffic.Single(t=>t.Id==2),traffic).Offset);
                a.Step();b.Step();
            }
            Assert.Equal(up.To,a.SurfaceId);Assert.Equal(down.To,b.SurfaceId);
        }
    }

    [Fact]
    public void DirectionalInputAloneWalksAndCanStopAndReverse()
    {
        var district=VerticalDistrict.CreateV3();
        var up=district.Links.First(l=>l.IsStair&&l.Exit.Height>l.Entry.Height);
        var world=new SpatialBlockoutWorld(district);
        Assert.True(world.Register(1,up.Entry));
        var body=new TraversalBody(1,district.Map,world,up.From,up.Entry);
        float dx=up.Exit.X-up.Entry.X,dz=up.Exit.Z-up.Entry.Z;
        float len=MathF.Sqrt(dx*dx+dz*dz);dx/=len;dz/=len;
        for(int i=0;i<30;i++)Assert.True(body.TryDriveStair(dx,dz,false));
        for(int i=0;i<30;i++)body.TryDriveStair(0,0,false);
        var stopped=body.Position;
        for(int i=0;i<30;i++)body.TryDriveStair(0,0,false);
        Assert.Equal(stopped,body.Position);
        for(int i=0;i<90&&body.OnStair;i++)body.TryDriveStair(-dx,-dz,false);
        Assert.Equal(up.From,body.SurfaceId);
    }

    [Fact]
    public void PlayerReceivesRequestAndCanYieldBeforeMeeting()
    {
        var district=VerticalDistrict.CreateV3();
        var up=district.Links.First(l=>l.IsStair&&l.Exit.Height>l.Entry.Height);
        var down=district.Links.Single(l=>l.IsStair&&l.StairId==up.Id&&l.Exit.Height<l.Entry.Height);
        var spawns=new[]{new SpatialSpawn(1,up.Entry,up.From),new SpatialSpawn(2,down.Entry,down.From),
            new SpatialSpawn(3,district.Roster.Spawns[0].Position,district.Roster.Spawns[0].Surface),
            new SpatialSpawn(4,district.Roster.Spawns[1].Position,district.Roster.Spawns[1].Surface)};
        var arena=new VerticalPracticeArena(district,new SpatialBlockoutWorld(district),"deathmatch",19,spawns,Array.Empty<SpatialPoint>());
        float dx=up.Exit.X-up.Entry.X,dz=up.Exit.Z-up.Entry.Z;
        float len=MathF.Sqrt(dx*dx+dz*dz);dx/=len;dz/=len;
        bool asked=false,leaned=false;
        for(int tick=1;tick<=210;tick++)
        {
            arena.Submit(1,new VerticalIntent(tick,dx,dz,false,asked?VerticalAction.Yield:VerticalAction.None));
            arena.Submit(2,new VerticalIntent(tick,-dx,-dz,false));
            arena.Step();
            var cues=arena.PublicStairCues();
            asked|=cues.Any(c=>c.Entity==arena.PrivateFor(2).EntityId&&c.Kind==StairCueKind.Request);
            leaned|=cues.Any(c=>c.Entity==arena.PrivateFor(1).EntityId&&c.Kind==StairCueKind.Lean);
        }
        Assert.True(asked);Assert.True(leaned);
        Assert.InRange(arena.PrivateFor(1).Position.Height,up.Exit.Height-.01f,up.Exit.Height+.01f);
        Assert.InRange(arena.PrivateFor(2).Position.Height,down.Exit.Height-.01f,down.Exit.Height+.01f);
    }

}
