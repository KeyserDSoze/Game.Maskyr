using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class StrikeSelectionTests
{
    [Fact]
    public void SelectsFacingCandidateRatherThanCloserPeripheralCandidate()
    {
        Assert.Equal(2, StrikeSelection.Choose(new[]
        {
            new StrikeCandidate(1, 0.8f, 0.6f, true),
            new StrikeCandidate(2, 1.8f, 0.99f, true)
        }, 2, 0.5f));
    }

    [Fact]
    public void OccludedOutOfRangeAndBehindCandidatesAreExcluded()
    {
        Assert.Null(StrikeSelection.Choose(new[]
        {
            new StrikeCandidate(1, 1, 1, false),
            new StrikeCandidate(2, 2.01f, 1, true),
            new StrikeCandidate(3, 1, -0.5f, true)
        }, 2, 0.5f));
    }

    [Fact]
    public void ExactBoundaryAndDeterministicTieBreakAreSupported()
    {
        Assert.Equal(2, StrikeSelection.Choose(new[]
        {
            new StrikeCandidate(3, 2, 0.5f, true),
            new StrikeCandidate(2, 2, 0.5f, true)
        }, 2, 0.5f));
    }

    [Fact]
    public void InvalidMeasurementsNeverBecomeCandidates()
    {
        Assert.Null(StrikeSelection.Choose(new[]
        {
            new StrikeCandidate(1, float.NaN, 1, true),
            new StrikeCandidate(2, -1, 1, true),
            new StrikeCandidate(3, 1, float.PositiveInfinity, true),
            new StrikeCandidate(4, 1, 1.01f, true)
        }, 2, 0.5f));
    }

    [Fact]
    public void InvalidSelectionParametersAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StrikeSelection.Choose(Array.Empty<StrikeCandidate>(), 0, 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => StrikeSelection.Choose(Array.Empty<StrikeCandidate>(), 2, float.NaN));
    }

    [Fact]
    public void StreamingComparisonMatchesReferenceIncludingNegativeOfflineKeys()
    {
        var random=new Random(42);
        var candidates=Enumerable.Range(-150,301).Select(key=>new StrikeCandidate(key,
            random.Next(0,31)/10f,random.Next(-10,11)/10f,random.Next(0,4)!=0)).ToArray();
        var eligible=candidates.Where(c=>c.Visible&&c.Distance>=0&&c.Distance<=2&&c.Alignment>=.5f&&c.Alignment<=1)
            .OrderByDescending(c=>c.Alignment).ThenBy(c=>c.Distance).ThenBy(c=>c.Key).ToArray();
        StrikeCandidate? best=null;
        foreach(var c in candidates.Reverse())
            if(StrikeSelection.IsEligible(c,2,.5f)&&StrikeSelection.IsBetter(c,best))best=c;
        Assert.NotEmpty(eligible);
        Assert.Equal(eligible[0].Key,best!.Value.Key);
        Assert.Equal(eligible[0].Key,StrikeSelection.Choose(candidates,2,.5f));
        Assert.True(StrikeSelection.IsBetter(new StrikeCandidate(-2,1,1,true),new StrikeCandidate(-1,1,1,true)));
        Assert.False(StrikeSelection.IsEligible(new StrikeCandidate(1,1,float.NaN,true),2,.5f));
    }

}
