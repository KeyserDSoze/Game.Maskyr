using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

// Objects the player can pick up, carry, drop, throw and smash. Server-authoritative and enabled only where no hidden role can leak.
public sealed class VerticalMovablesTests
{
    private static readonly SpatialPoint Origin=new(0,0,0);
    private static VerticalMovableSpawn S(MovableKind kind,float x,float z)=>new(kind,x,z);
    private static VerticalMovables Open(params VerticalMovableSpawn[] spawns)=>
        new(spawns,(a,b)=>true,(x,z,h)=>Math.Abs(x)<=20&&Math.Abs(z)<=20?0f:float.NaN);
    private static Func<int,(SpatialPoint Position,float FacingX,float FacingZ)?> Holder(SpatialPoint p,float fx=0,float fz=1)=>_=>(p,fx,fz);
    private static VerticalMovable Single(VerticalMovables m)=>m.Snapshot().Single();

    [Fact]
    public void ANearbyObjectIsPickedUpCarriedAheadAndSlowsTheHolder()
    {
        var m=Open(S(MovableKind.Crate,0,1));
        Assert.Equal(1f,m.SpeedScale(7));
        Assert.True(m.TryPickUp(7,Origin,0,1,0));
        Assert.True(m.Carrying(7));Assert.Equal(MovableState.Carried,Single(m).State);
        m.Step(1,Holder(Origin));
        var c=Single(m);
        Assert.InRange(c.Position.Z,.5f,1f);Assert.InRange(c.Position.Height,.6f,1.4f);Assert.Equal(7,c.Holder);
        Assert.InRange(m.SpeedScale(7),.3f,.7f);
        Assert.False(m.TryPickUp(7,Origin,0,1,2),"one object at a time");
    }
    [Fact]
    public void FarOrUnsupportedObjectsCannotBePickedUp()
    {
        var m=Open(S(MovableKind.Jug,0,4),S(MovableKind.Jug,0,.5f));
        Assert.False(m.TryPickUp(1,new SpatialPoint(0,-3,0),0,1,0),"too far");
        Assert.False(m.TryPickUp(1,new SpatialPoint(0,.5f,3.2f),0,1,0),"another height");
        Assert.True(m.TryPickUp(1,Origin,0,1,0));
        Assert.Equal(.5f,m.Snapshot().Single(s=>s.State==MovableState.Carried).Home.Z,.001f);
    }
    [Fact]
    public void DroppingPutsItInFrontOnTheGroundAndItCanBeTakenAgain()
    {
        var m=Open(S(MovableKind.Barrel,0,1));
        m.TryPickUp(1,Origin,0,1,0);m.Step(1,Holder(Origin));
        Assert.True(m.Drop(1,Origin,0,1));
        var d=Single(m);
        Assert.Equal(MovableState.Resting,d.State);Assert.Equal(0,d.Holder);Assert.Equal(0f,d.Position.Height);
        Assert.InRange(d.Position.Z,.4f,1.4f);Assert.False(m.Carrying(1));
        Assert.False(m.Drop(1,Origin,0,1),"nothing to drop");
        Assert.True(m.TryPickUp(2,Origin,0,1,3));
    }
    [Fact]
    public void ThrownJugsFlyForwardAndShatterWhileBasketsSurvive()
    {
        var m=Open(S(MovableKind.Jug,0,1),S(MovableKind.Basket,6,1));
        m.TryPickUp(1,Origin,0,1,0);m.Step(1,Holder(Origin));
        Assert.True(m.Throw(1,Origin,0,1,1));
        Assert.Equal(MovableState.Flying,m.Snapshot().First(s=>s.Kind==MovableKind.Jug).State);
        for(int t=2;t<120;t++)m.Step(t,Holder(Origin));
        var jug=m.Snapshot().First(s=>s.Kind==MovableKind.Jug);
        Assert.Equal(MovableState.Broken,jug.State);
        var breaks=m.DrainBreaks();
        Assert.Single(breaks);Assert.Equal(MovableKind.Jug,breaks[0].Kind);Assert.InRange(breaks[0].Position.Z,3f,12f);
        Assert.Empty(m.DrainBreaks());
        var b=Open(S(MovableKind.Basket,0,1));
        b.TryPickUp(1,Origin,0,1,0);b.Step(1,Holder(Origin));b.Throw(1,Origin,0,1,1);
        for(int t=2;t<120;t++)b.Step(t,Holder(Origin));
        Assert.Equal(MovableState.Resting,Single(b).State);Assert.Equal(0f,Single(b).Position.Height);
    }
    [Fact]
    public void AThrownCrateStopsAtAWallAndTakesDamageBeforeBreaking()
    {
        var wall=new VerticalMovables(new[]{new VerticalMovableSpawn(MovableKind.Crate,0,1)},
            (a,b)=>!(Math.Min(a.Z,b.Z)<3&&Math.Max(a.Z,b.Z)>=3),(x,z,h)=>0f);
        wall.TryPickUp(1,Origin,0,1,0);wall.Step(1,Holder(Origin));wall.Throw(1,Origin,0,1,1);
        for(int t=2;t<90;t++)wall.Step(t,Holder(Origin));
        var crate=Single(wall);
        Assert.Equal(MovableState.Resting,crate.State);Assert.True(crate.Position.Z<3f);Assert.Empty(wall.DrainBreaks());
        Assert.Equal(1,crate.Health);
    }
    [Fact]
    public void SmashingDamagesObjectsInFrontAndBreaksThemAfterEnoughBlows()
    {
        var m=Open(S(MovableKind.Barrel,0,1.2f),S(MovableKind.Jug,0,-1.2f),S(MovableKind.Basket,1,1));
        Assert.True(m.Smash(Origin,0,1)==2,"barrel and basket in front, jug behind");
        var barrel=m.Snapshot().Single(s=>s.Kind==MovableKind.Barrel);
        Assert.Equal(MovableState.Resting,barrel.State);Assert.Equal(2,barrel.Health);
        m.Smash(Origin,0,1);m.Smash(Origin,0,1);
        Assert.Equal(MovableState.Broken,m.Snapshot().Single(s=>s.Kind==MovableKind.Barrel).State);
        Assert.Equal(MovableState.Resting,m.Snapshot().Single(s=>s.Kind==MovableKind.Jug).State);
        Assert.Equal(MovableState.Resting,m.Snapshot().Single(s=>s.Kind==MovableKind.Basket).State);
        Assert.Single(m.DrainBreaks());
    }
    [Fact]
    public void BrokenObjectsReappearAtTheirHomeAfterTwentySeconds()
    {
        var m=Open(S(MovableKind.Jug,2,2));
        m.Smash(new SpatialPoint(2,1,0),0,1);
        Assert.Equal(MovableState.Broken,Single(m).State);
        for(int t=1;t<VerticalMovables.RespawnTicks-5;t++)m.Step(t,Holder(Origin));
        Assert.Equal(MovableState.Broken,Single(m).State);
        for(int t=VerticalMovables.RespawnTicks-5;t<VerticalMovables.RespawnTicks+5;t++)m.Step(t,Holder(Origin));
        var back=Single(m);
        Assert.Equal(MovableState.Resting,back.State);Assert.Equal(2f,back.Position.X);Assert.Equal(2f,back.Position.Z);Assert.Equal(1,back.Health);
    }
    [Fact]
    public void ALostHolderDropsTheObjectWhereItStood()
    {
        var m=Open(S(MovableKind.Crate,0,1));
        m.TryPickUp(1,Origin,0,1,0);m.Step(1,Holder(new SpatialPoint(3,3,0)));
        m.Step(2,_=>null);
        var s=Single(m);
        Assert.Equal(MovableState.Resting,s.State);Assert.Equal(0,s.Holder);Assert.InRange(s.Position.X,2f,4f);
    }
    [Fact]
    public void BadInputIsRejectedWithoutChangingState()
    {
        var m=Open(S(MovableKind.Crate,0,1));
        Assert.False(m.TryPickUp(0,Origin,0,1,0));
        Assert.False(m.TryPickUp(1,new SpatialPoint(float.NaN,0,0),0,1,0));
        Assert.False(m.TryPickUp(1,Origin,float.NaN,1,0));
        Assert.Equal(0,m.Smash(new SpatialPoint(float.NaN,0,0),0,1));
        Assert.Equal(MovableState.Resting,Single(m).State);
    }

    [Fact]
    public void DistrictPlacesMovablesOnFreeGroundAwayFromEverythingSolid()
    {
        var d=VerticalDistrict.CreateV3();
        Assert.InRange(d.Movables.Count,14,40);
        Assert.True(d.Movables.Select(m=>m.Kind).Distinct().Count()==4,"every kind appears");
        foreach(var s in d.Movables)
        {
            var w=new SpatialBlockoutWorld(d);
            Assert.True(w.Register(1,new SpatialPoint(s.X,s.Z,0)),$"standing room at {s.X},{s.Z}");
        }
        for(int i=0;i<d.Movables.Count;i++)for(int j=i+1;j<d.Movables.Count;j++)
            Assert.True(Math.Abs(d.Movables[i].X-d.Movables[j].X)+Math.Abs(d.Movables[i].Z-d.Movables[j].Z)>=.9f);
    }
    [Fact]
    public void SoloTrainingLetsThePlayerPickUpThrowAndSmashButOtherModesDoNot()
    {
        VerticalPracticeArena Make(bool solo)
        {
            var d=VerticalDistrict.CreateV3();
            return new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",5,d.Roster.Spawns,d.Roster.Civilians,seconds:60,movingCrowd:true,
                selectedAppearances:new[]{0,1,2,3},catalogSize:8,soloTraining:solo);
        }
        var ranked=Make(false);
        // Contact-pushed furnishings (ids from 10000) exist in every mode; only training adds carriable objects.
        Assert.DoesNotContain(ranked.PublicMovables(),m=>m.Id<10000);
        var arena=Make(true);
        Assert.NotEmpty(arena.PublicMovables());
        var me=arena.PrivateFor(1);
        // Teleport-free: walk to the nearest object using the public snapshot and the player's own input.
        var target=arena.PublicMovables().Where(m=>m.Id<10000).OrderBy(m=>m.Position.Distance(me.Position)).First();
        int seq=1;
        for(int i=0;i<900&&arena.PublicMovables().First(m=>m.Id==target.Id).State==MovableState.Resting;i++)
        {
            var p=arena.PrivateFor(1).Position;
            float dx=target.Position.X-p.X,dz=target.Position.Z-p.Z,len=MathF.Sqrt(dx*dx+dz*dz);
            if(len<1.2f){arena.Submit(1,new VerticalIntent(seq++,0,0,false,VerticalAction.Interact));}
            else arena.Submit(1,new VerticalIntent(seq++,Math.Clamp(dx/len,-1,1),Math.Clamp(dz/len,-1,1),true));
            arena.Step();
        }
        Assert.Equal(MovableState.Carried,arena.PublicMovables().First(m=>m.Id==target.Id).State);
        Assert.Equal(arena.PrivateFor(1).EntityId,arena.PublicMovables().First(m=>m.Id==target.Id).Holder);
        // Carrying slows the walk, then a strike throws it instead of drawing the knife.
        var before=arena.PrivateFor(1).Position;
        for(int i=0;i<30;i++){arena.Submit(1,new VerticalIntent(seq++,0,1,true));arena.Step();}
        Assert.True(arena.PrivateFor(1).Position.Distance(before)<30/30f*5f*.7f,"slower than a free run");
        arena.Submit(1,new VerticalIntent(seq++,0,0,false,VerticalAction.Strike));arena.Step();
        Assert.Equal(MovableState.Flying,arena.PublicMovables().First(m=>m.Id==target.Id).State);
        for(int i=0;i<150&&arena.PublicMovables().First(m=>m.Id==target.Id).State==MovableState.Flying;i++)arena.Step();
        Assert.NotEqual(MovableState.Flying,arena.PublicMovables().First(m=>m.Id==target.Id).State);
        Assert.Equal(0,arena.PublicMovables().First(m=>m.Id==target.Id).Holder);
    }
}
