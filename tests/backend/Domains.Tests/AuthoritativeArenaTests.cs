using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class AuthoritativeArenaTests
{
    private static AuthoritativeArena Arena()=>new(new[]{1,2,3,4},24,19,480);
    [Fact]
    public void InputIsBoundedSequencedAndNeverContainsPosition()
    {
        var a=Arena();
        var before=a.PrivateFor(1);
        Assert.False(a.Submit(1,new ArenaInput(1,float.NaN,0,false)));
        Assert.False(a.Submit(99,new ArenaInput(1,1,1,false)));
        Assert.True(a.Submit(1,new ArenaInput(1,1,1,false)));
        Assert.False(a.Submit(1,new ArenaInput(1,0,0,false)));
        Assert.False(a.Submit(1,new ArenaInput(5000,0,0,false)));
        a.Step();
        var after=a.PrivateFor(1);
        var distance=Math.Sqrt(Math.Pow(after.X-before.X,2)+Math.Pow(after.Z-before.Z,2));
        Assert.InRange(distance,0.10,0.107);
        Assert.Equal(1,after.AcknowledgedSequence);
    }

    [Fact]
    public void InputExpiresAndDoesNotAdvanceActorForever()
    {
        var a=Arena();
        a.Submit(1,new ArenaInput(1,1,0,false));
        for(int i=0;i<30;i++)a.Step();
        var before=a.PrivateFor(1);
        for(int i=0;i<30;i++)a.Step();
        var after=a.PrivateFor(1);
        Assert.Equal(before.X,after.X);
        Assert.Equal(before.Z,after.Z);
        Assert.Equal(60,a.Tick);
    }

    [Fact]
    public void PublicProjectionIsUniformAndContainsNoPlayerIdsOrTargets()
    {
        var a=Arena();
        var snapshot=a.PublicSnapshot();
        Assert.Equal(28,snapshot.Length);
        Assert.Equal(28,snapshot.Select(x=>x.EntityId).Distinct().Count());
        Assert.All(snapshot,x=>Assert.InRange(x.Appearance,0,3));
        Assert.DoesNotContain(typeof(ArenaEntity).GetFields(),f=>
            f.Name.Contains("player",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("target",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("role",StringComparison.OrdinalIgnoreCase));
        Assert.Contains(snapshot,x=>x.EntityId==a.PrivateFor(1).EntityId);
        Assert.NotEqual(a.PrivateFor(1).EntityId,a.PrivateFor(2).EntityId);
        Assert.InRange(a.PrivateFor(1).TargetAppearance,0,3);
    }

    [Fact]
    public void SeededCrowdAndFixedTickAreReproducible()
    {
        var a=Arena();var b=Arena();
        for(int i=0;i<60;i++){a.Step();b.Step();}
        Assert.Equal(a.PublicSnapshot(),b.PublicSnapshot());
        Assert.Equal(2000,a.ElapsedMs);
    }

    [Fact]
    public void MovementStaysInsideArenaAndFinishedSessionRejectsCommands()
    {
        var a=new AuthoritativeArena(new[]{1,2},0,3,5);
        for(int i=0;i<150;i++){a.Submit(1,new ArenaInput(i+1,1,1,false));a.Step();}
        Assert.True(a.Finished);
        Assert.InRange(a.PrivateFor(1).X,-12,12);
        Assert.InRange(a.PrivateFor(1).Z,-10,10);
        Assert.False(a.Submit(1,new ArenaInput(151,1,0,false)));
        a.Step();Assert.Equal(150,a.Tick);
    }

    [Fact]
    public void AttackCommandIsAnIntentAndNeverSuppliesTargetOrScore()
    {
        var a=Arena();
        Assert.DoesNotContain(typeof(ArenaInput).GetFields(),f=>
            f.Name.Contains("target",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("score",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("position",StringComparison.OrdinalIgnoreCase));
        a.Submit(1,new ArenaInput(1,0,0,true));
        a.Step();
        var score=a.PrivateFor(1).Score;
        for(int i=0;i<30;i++)a.Step();
        Assert.Equal(score,a.PrivateFor(1).Score);
    }
}
