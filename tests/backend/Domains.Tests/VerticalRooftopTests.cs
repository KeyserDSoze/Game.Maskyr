using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;
// House 1 of the study district: a roof at six metres whose east wall face is at x=-5.9.
public sealed class VerticalRooftopTests
{
    private static readonly SpatialPoint OnRoof=new(-6.6f,0,6),Below=new(-3.6f,0,0);
    private sealed class Match
    {
        public readonly VerticalPracticeArena Arena;
        private readonly int[] sequence=new int[5];
        public Match(SpatialPoint second,int secondSurface=1,string mode="deathmatch",int firstSlot=1,SpatialPoint? first=null,int firstSurface=13)
        {
            var district=VerticalDistrict.Create();
            var spawns=new List<SpatialSpawn>{new(firstSlot,first??OnRoof,firstSurface),new(firstSlot==1?2:1,second,secondSurface)};
            float x=5;
            foreach(int slot in new[]{1,2,3,4})
                if(spawns.All(s=>s.Slot!=slot))spawns.Add(new SpatialSpawn(slot,new SpatialPoint(x+=3,-12,0)));
            Arena=new VerticalPracticeArena(district,new SpatialBlockoutWorld(district),mode,17,spawns,Array.Empty<SpatialPoint>());
        }
        public VerticalPublicBody Body(int slot)
        {int id=Arena.PrivateFor(slot).EntityId;return Arena.PublicSnapshot().Single(b=>b.EntityId==id);}
        public void Send(int slot,float x=0,float z=0,VerticalAction action=VerticalAction.None,int target=0)
        {Assert.True(Arena.Submit(slot,new VerticalIntent(++sequence[slot],x,z,false,action,target)));Arena.Step();}
        public void Hold(int slot,int ticks,float x=0,float z=0){for(int i=0;i<ticks;i++)Send(slot,x,z);}
        public void Wait(int ticks){for(int i=0;i<ticks;i++)Arena.Step();}
        public void Strike(int slot,int victim)=>Send(slot,action:VerticalAction.Strike,target:Arena.PrivateFor(victim).EntityId);
    }

    [Fact]
    public void APlayerClimbsDownHangsShimmiesAndPullsUp()
    {
        var m=new Match(Below);
        m.Send(1,1,0,VerticalAction.Release);
        Assert.Equal(TraversalState.Hanging,m.Body(1).Motion);
        m.Wait(30);
        var hang=m.Body(1);
        Assert.Equal(-5.9f+HangEdge.Out,hang.Position.X,2);
        Assert.Equal(6-HangEdge.Drop,hang.Position.Height,2);
        Assert.Equal((-1f,0f),(hang.FacingX,hang.FacingZ));
        m.Hold(1,15,z:1);
        Assert.True(m.Body(1).Position.Z>hang.Position.Z+.4f);
        Assert.Equal((-1f,0f),(m.Body(1).FacingX,m.Body(1).FacingZ));
        m.Send(1,action:VerticalAction.Jump);
        m.Wait(30);
        Assert.Equal(TraversalState.Grounded,m.Body(1).Motion);
        Assert.Equal(6,m.Body(1).Position.Height,2);
    }
    [Fact]
    public void LettingGoOfTheEdgeFallsToTheStreet()
    {
        var m=new Match(new SpatialPoint(0,-12,0));
        m.Send(1,1,0,VerticalAction.Release);
        m.Wait(30);
        m.Send(1,action:VerticalAction.Release);
        m.Wait(60);
        Assert.Equal(TraversalState.Grounded,m.Body(1).Motion);
        Assert.Equal(0,m.Body(1).Position.Height,2);
    }
    [Fact]
    public void StrikingFromARoofDropsOntoTheTargetBelow()
    {
        var m=new Match(Below,mode:"assassinate");
        m.Strike(1,2);
        var diver=m.Body(1);
        Assert.Equal(TraversalState.Airborne,diver.Motion);
        Assert.True(diver.Windup);
        Assert.Equal(0,m.Arena.PrivateFor(2).IncomingUntil);
        bool warned=false;
        for(int i=0;i<40&&m.Arena.PrivateFor(2).Alive;i++)
        {
            m.Arena.Step();
            int until=m.Arena.PrivateFor(2).IncomingUntil;
            if(until>0){warned=true;Assert.InRange(until-m.Arena.Tick,1,ContextualCombat.WindupTicks);}
        }
        Assert.True(warned);
        Assert.False(m.Arena.PrivateFor(2).Alive);
        Assert.True(m.Arena.PrivateFor(1).Score>0);
        Assert.Equal(TraversalState.Grounded,m.Body(1).Motion);
        Assert.Equal(0,m.Body(1).Position.Height,2);
        Assert.InRange(m.Body(1).Position.Distance(Below),.7f,1.4f);
    }
    [Fact]
    public void TheTargetCanParryTheDropAndTheAttackerStillLands()
    {
        var m=new Match(Below,mode:"assassinate");
        m.Strike(1,2);
        while(m.Arena.PrivateFor(2).IncomingUntil==0)m.Arena.Step();
        m.Arena.Step();
        m.Send(2,action:VerticalAction.Parry);
        Assert.True(m.Arena.PrivateFor(1).StunnedUntil>m.Arena.Tick);
        Assert.Equal(TraversalState.Airborne,m.Body(1).Motion);
        m.Wait(40);
        Assert.True(m.Arena.PrivateFor(2).Alive);
        Assert.Equal(TraversalState.Grounded,m.Body(1).Motion);
        Assert.Equal(0,m.Body(1).Position.Height,2);
    }
    [Fact]
    public void AHangingPlayerCanDropOntoATargetBelow()
    {
        var m=new Match(Below,mode:"assassinate");
        m.Send(1,1,0,VerticalAction.Release);
        m.Wait(30);
        m.Strike(1,2);
        m.Wait(40);
        Assert.False(m.Arena.PrivateFor(2).Alive);
        Assert.Equal(0,m.Body(1).Position.Height,2);
    }
    [Fact]
    public void AHangingPlayerLooksBackOverTheShoulderWithoutALock()
    {
        // Hands on the edge the body faces the wall, so "ahead" for a drop is the street behind it.
        var m=new Match(Below,mode:"assassinate");
        m.Send(1,1,0,VerticalAction.Release);
        m.Wait(30);
        m.Send(1,action:VerticalAction.Strike);
        Assert.True(m.Body(1).Windup);
    }
    [Fact]
    public void WithoutALockTheTargetMustBeAhead()
    {
        var m=new Match(Below,mode:"assassinate");
        m.Send(1,action:VerticalAction.Strike);
        Assert.False(m.Body(1).Windup);
        // A step toward the street turns the body that way.
        m.Send(1,1,0);
        m.Send(1,action:VerticalAction.Strike);
        Assert.True(m.Body(1).Windup);
        Assert.Equal(TraversalState.Airborne,m.Body(1).Motion);
    }
    [Fact]
    public void NobodyDropsThroughARoofOrFloor()
    {
        var m=new Match(new SpatialPoint(-7.6f,0,0),11,"assassinate");
        m.Strike(1,2);
        Assert.False(m.Body(1).Windup);
        Assert.Equal(TraversalState.Grounded,m.Body(1).Motion);
    }
    [Fact]
    public void ARunnerCannotStunFromAbove()
    {
        var m=new Match(Below,mode:"manhunt",firstSlot:3);
        m.Strike(3,1);
        Assert.False(m.Body(3).Windup);
        Assert.Equal(TraversalState.Grounded,m.Body(3).Motion);
    }
    [Fact]
    public void ATargetOnTheSameRoofIsStruckWhereTheAttackerStands()
    {
        var m=new Match(new SpatialPoint(-6.6f,1.2f,6),13,"assassinate");
        m.Strike(1,2);
        Assert.True(m.Body(1).Windup);
        Assert.Equal(TraversalState.Grounded,m.Body(1).Motion);
        m.Wait(ContextualCombat.WindupTicks);
        Assert.False(m.Arena.PrivateFor(2).Alive);
        Assert.Equal(6,m.Body(1).Position.Height,2);
    }
}
