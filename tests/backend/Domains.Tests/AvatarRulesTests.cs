using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class AvatarRulesTests
{
    [Fact]
    public void FourStableArchetypesMatchTheProgressionCatalog()
    {
        Assert.Equal(4, AvatarCatalog.Count);
        Assert.Equal(new[]{"noble","alchemist","mercenary","phantom"},
            Enumerable.Range(0, AvatarCatalog.Count).Select(i=>AvatarCatalog.At(i).Id));
        Assert.Equal(new[]{1,3,6,10}, Enumerable.Range(0,AvatarCatalog.Count).Select(i=>AvatarCatalog.At(i).UnlockLevel));
        Assert.Throws<ArgumentOutOfRangeException>(()=>AvatarCatalog.At(-1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>AvatarCatalog.At(4));
    }

    [Fact]
    public void CrowdAssignmentCyclesThroughAllArchetypes()
    {
        Assert.Equal(new[]{0,1,2,3,0,1,2,3},Enumerable.Range(0,8).Select(AvatarCatalog.CrowdIndex));
        Assert.Throws<ArgumentOutOfRangeException>(()=>AvatarCatalog.CrowdIndex(-1));
    }

    [Fact]
    public void StationaryAvatarHasNeutralLimbs()
    {
        var pose=GaitRules.Sample(0,0.25);
        Assert.Equal(0f,pose.LegDegrees);
        Assert.Equal(0f,pose.ArmDegrees);
        Assert.Equal(0f,pose.Bob);
        Assert.Equal(0d,GaitRules.Advance(0,0,1));
    }

    [Fact]
    public void WalkingSwingsOppositeLimbsAndRunningIsBounded()
    {
        var a=GaitRules.Sample(1.6f,0.25);
        var b=GaitRules.Sample(1.6f,0.75);
        Assert.InRange(a.LegDegrees,1,45);
        Assert.Equal(-a.LegDegrees,b.LegDegrees,3);
        Assert.Equal(-a.LegDegrees*0.65f,a.ArmDegrees,3);
        Assert.InRange(GaitRules.Sample(100,0.25).LegDegrees,0,45);
    }

    [Fact]
    public void PhaseIsDistanceDrivenAndWraps()
    {
        Assert.Equal(GaitRules.Advance(0,1.6f,0.5),GaitRules.Advance(0,3.2f,0.25),8);
        Assert.InRange(GaitRules.Advance(0.9,3.2f,1),0,1);
        Assert.Equal(0d,GaitRules.Advance(0,0,0.5));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-1)]
    public void InvalidSpeedIsRejected(float speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(()=>GaitRules.Sample(speed,0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>GaitRules.Advance(0,speed,1));
    }
}
