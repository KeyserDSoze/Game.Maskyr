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
}
