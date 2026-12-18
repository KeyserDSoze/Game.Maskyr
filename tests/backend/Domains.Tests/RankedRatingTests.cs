using Game.Maskyr.Domains.Progression;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class RankedRatingTests
{
    [Fact]
    public void EqualRatedFourPlayerOrderIsDeterministicAndTiesAreHalfPoints()
    {
        RankedRatingInput[] players=[new(1,1000,100),new(2,1000,50),new(3,1000,0),new(4,1000,-100)];
        var result=RankedRatingRules.Calculate(players);
        Assert.Equal(new[]{1016,1005,995,984},result.Select(r=>r.After));
        Assert.Equal(result,RankedRatingRules.Calculate(players.Reverse().ToArray()));
        Assert.Equal(new[]{1011,1011,989,989},RankedRatingRules.Calculate(
            [new(1,1000,1),new(2,1000,1),new(3,1000,0),new(4,1000,0)]).Select(r=>r.After));
        Assert.All(RankedRatingRules.Calculate(players.Select(p=>p with {Score=0}).ToArray()),r=>Assert.Equal(1000,r.After));
    }

    [Fact]
    public void UpsetsHaveLargerChangesAndBoundsAreEnforced()
    {
        var result=RankedRatingRules.Calculate([new(1,700,10),new(2,1300,0),new(3,1300,0),new(4,1300,0)]);
        Assert.InRange(result[0].After,730,732);
        Assert.All(result.Skip(1),r=>Assert.InRange(r.After,1289,1291));
        var high=RankedRatingRules.Calculate([new(1,3000,10),new(2,3000,0),new(3,3000,0),new(4,3000,0)]);
        Assert.Equal(3000,high[0].After);
        var low=RankedRatingRules.Calculate([new(1,100,10),new(2,100,0),new(3,100,0),new(4,100,0)]);
        Assert.All(low.Skip(1),r=>Assert.Equal(100,r.After));
        Assert.Throws<ArgumentException>(()=>RankedRatingRules.Calculate([new(1,1000,0)]));
        Assert.Throws<ArgumentException>(()=>RankedRatingRules.Calculate([new(1,99,0),new(2,1000,0),new(3,1000,0),new(4,1000,0)]));
        Assert.Throws<ArgumentException>(()=>RankedRatingRules.Calculate([new(1,1000,0),new(1,1000,0),new(3,1000,0),new(4,1000,0)]));
    }

    [Theory]
    [InlineData(1000,0,"provisional")]
    [InlineData(2000,9,"provisional")]
    [InlineData(799,10,"bronze")]
    [InlineData(800,10,"silver")]
    [InlineData(1200,10,"gold")]
    [InlineData(1600,10,"platinum")]
    [InlineData(2000,10,"diamond")]
    public void TierDependsOnRatedMatchesAndRating(int value,long played,string tier)=>
        Assert.Equal(tier,RankedRatingRules.Tier(value,played));
}
