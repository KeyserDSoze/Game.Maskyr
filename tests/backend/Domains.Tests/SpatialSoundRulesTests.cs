using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class SpatialSoundRulesTests
{
    [Fact]
    public void CadenceTriggersOnlyAfterTravelAndResetsOnHiddenOrDiscontinuousMovement()
    {
        var cadence=new StepCadence();
        Assert.False(cadence.Advance(.4f,true));
        Assert.False(cadence.Advance(.39f,true));
        Assert.True(cadence.Advance(.02f,true));
        Assert.False(cadence.Advance(3f,true));
        Assert.False(cadence.Advance(.7f,true));
        Assert.False(cadence.Advance(.5f,false));
        Assert.False(cadence.Advance(.7f,true));
        Assert.True(cadence.Advance(.11f,true));
        cadence.Reset();
        Assert.False(cadence.Advance(.79f,true));
    }

    [Fact]
    public void FootstepSamplesAreBoundedRepeatableAndSeedVaried()
    {
        var a=FootstepSound.Generate(24000,17);
        Assert.Equal(4320,a.Length);
        Assert.Equal(a,FootstepSound.Generate(24000,17));
        Assert.NotEqual(a,FootstepSound.Generate(24000,18));
        Assert.Equal(0,a[0]);Assert.Equal(0,a[^1]);
        Assert.All(a,v=>Assert.InRange(v,-1,1));
        Assert.Contains(a,v=>Math.Abs(v)>.04f);
    }

    [Theory]
    [InlineData(SoundscapeKind.Water)]
    [InlineData(SoundscapeKind.Wind)]
    [InlineData(SoundscapeKind.Market)]
    public void SoundscapeLoopsHaveSeamSafeEndpointsAndFiniteSamples(SoundscapeKind kind)
    {
        var samples=SoundscapeSound.Generate(kind,8000,2,23);
        Assert.Equal(16000,samples.Length);
        Assert.Equal(0,samples[0]);Assert.Equal(0,samples[^1]);
        Assert.All(samples,v=>Assert.InRange(v,-1,1));
        Assert.Contains(samples,v=>Math.Abs(v)>.001f);
        Assert.Equal(samples,SoundscapeSound.Generate(kind,8000,2,23));
    }

    [Fact]
    public void InvalidInputCannotAllocateUnboundedSound()
    {
        Assert.Throws<ArgumentOutOfRangeException>(()=>FootstepSound.Generate(999999,0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>SoundscapeSound.Generate(SoundscapeKind.Wind,24000,3600,0));
        var cadence=new StepCadence();
        Assert.False(cadence.Advance(float.NaN,true));
    }

    [Fact]
    public void NearestVoiceBudgetIsIndependentOfRequestOrderAndBounded()
    {
        var a=new FootstepBudget(12);var b=new FootstepBudget(12);
        var requests=Enumerable.Range(1,300).Select(id=>new FootstepRequest(id,new ArenaPoint(id%13,0),id%13,1.5f)).ToArray();
        foreach(var request in requests)a.Add(request);
        foreach(var request in requests.Reverse())b.Add(request);
        Assert.Equal(12,a.Count);Assert.Equal(12,b.Count);
        var expected=requests.OrderBy(r=>r.DistanceSquared).ThenBy(r=>r.EntityId).Take(12).ToArray();
        Assert.Equal(expected,Enumerable.Range(0,a.Count).Select(i=>a.At(i)));
        Assert.Equal(expected,Enumerable.Range(0,b.Count).Select(i=>b.At(i)));
        a.Clear();Assert.Equal(0,a.Count);
        Assert.Throws<ArgumentOutOfRangeException>(()=>a.At(0));
    }

    [Fact]
    public void FootstepBudgetRejectsInvalidAndOutOfRangeRequests()
    {
        var budget=new FootstepBudget(2);
        Assert.False(budget.Add(new FootstepRequest(1,new ArenaPoint(float.NaN,0),1,1)));
        Assert.False(budget.Add(new FootstepRequest(1,new ArenaPoint(0,0),197,1)));
        Assert.False(budget.Add(new FootstepRequest(1,new ArenaPoint(0,0),float.NaN,1)));
        Assert.False(budget.Add(new FootstepRequest(1,new ArenaPoint(0,0),1,0)));
        Assert.True(budget.Add(new FootstepRequest(3,new ArenaPoint(0,0),4,1)));
        Assert.True(budget.Add(new FootstepRequest(2,new ArenaPoint(0,0),4,1)));
        Assert.True(budget.Add(new FootstepRequest(1,new ArenaPoint(0,0),4,1)));
        Assert.Equal(1,budget.At(0).EntityId);Assert.Equal(2,budget.At(1).EntityId);
        Assert.False(budget.Add(new FootstepRequest(4,new ArenaPoint(0,0),5,1)));
    }


    [Theory]
    [InlineData(0,.35f)]
    [InlineData(10,.675f)]
    [InlineData(20,1f)]
    [InlineData(300,1f)]
    public void MarketAmbienceGainIsBoundedByVisibleCrowdDensity(int count,float expected)
    {
        Assert.Equal(expected,MarketAmbienceRules.Gain(count),5);
    }

    [Fact]
    public void MarketCountsOnlyFiniteVisiblePositionsWithinSixMetres()
    {
        var anchor=new ArenaPoint(4,7);
        Assert.True(MarketAmbienceRules.Near(anchor,new ArenaPoint(10,7),true));
        Assert.False(MarketAmbienceRules.Near(anchor,new ArenaPoint(10.01f,7),true));
        Assert.False(MarketAmbienceRules.Near(anchor,new ArenaPoint(4,7),false));
        Assert.False(MarketAmbienceRules.Near(anchor,new ArenaPoint(float.NaN,7),true));
        float a=1,b=1;
        for(int j=0;j<30;j++)a=MarketAmbienceRules.Approach(a,.35f,1d/30);
        for(int j=0;j<120;j++)b=MarketAmbienceRules.Approach(b,.35f,1d/120);
        Assert.Equal(a,b,4);
        Assert.InRange(a,.35f,.7f);
        Assert.Equal(1f,MarketAmbienceRules.Approach(1,.35f,0));
    }

}
