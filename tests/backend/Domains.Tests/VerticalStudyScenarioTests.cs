using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalStudyScenarioTests
{
    [Fact]
    public void ReferenceScenarioExercisesParryCounterAndJumpWithOneTickOwner()
    {
        var d=VerticalDistrict.Create();var w=new SpatialBlockoutWorld(d);
        int pumps=0;
        var evidence=VerticalStudyScenario.Run(d,w,()=>pumps++);
        Assert.True(evidence.Parried);
        Assert.True(evidence.CounterHit);
        Assert.True(evidence.JumpLanded);
        Assert.Equal(evidence.Ticks,pumps);
        Assert.InRange(evidence.JumpPeak,.9f,1.1f);
    }
}
