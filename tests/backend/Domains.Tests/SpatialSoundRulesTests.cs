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
}
