using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class PresentationRulesTests
{
    [Fact]
    public void SmokeSpriteHasSoftBoundedEdgesAndOpaqueCore()
    {
        Assert.Equal(0d,SmokePuffShape.Alpha(1,1,7));
        Assert.Equal(0d,SmokePuffShape.Alpha(0,.5,7));
        Assert.InRange(SmokePuffShape.Alpha(.5,.5,7),.7,1);
        for(int y=0;y<32;y++)
        for(int x=0;x<32;x++)
            Assert.InRange(SmokePuffShape.Alpha(x/31d,y/31d,7),0,1);
        Assert.Equal(SmokePuffShape.Alpha(.3,.4,7),SmokePuffShape.Alpha(.3,.4,7));
    }

    [Theory]
    [InlineData(0,0,0,0,0,false,0,0,true)]
    [InlineData(3,1,1,1,4,true,2,4,true)]
    [InlineData(3,1,1,1,3,true,2,4,false)]
    [InlineData(3,1,1,0,3,true,2,4,false)]
    [InlineData(1,1,0,0,3,false,0,4,false)]
    [InlineData(1,1,0,0,3,true,5,4,false)]
    [InlineData(0,0,0,0,0,true,1,4,false)]
    [InlineData(0,0,0,0,0,false,0,4,true)]
    [InlineData(-1,0,0,0,0,false,0,0,false)]
    public void StandingCountsAndRankAreConsistent(long played,long victories,long defeats,long draws,long points,
        bool hasPosition,long position,long participants,bool expected)
    {
        Assert.Equal(expected,RankedStandingRules.ValidTotals(played,victories,defeats,draws,points,hasPosition,position,participants));
    }

    [Fact]
    public void StandingValidationRejectsOverflowAndUnsafeSeasonKeys()
    {
        Assert.False(RankedStandingRules.ValidTotals(long.MaxValue,long.MaxValue,0,0,0,true,1,4));
        Assert.False(RankedStandingRules.ValidTotals(long.MaxValue,long.MaxValue,1,0,0,true,1,4));
        Assert.True(RankedStandingRules.ValidKey("alpha-1"));
        Assert.False(RankedStandingRules.ValidKey("<b>"));
        Assert.False(RankedStandingRules.ValidKey("Alpha"));
    }

    [Fact]
    public void SettingsNormalizeCorruptValuesAndSupportedLanguages()
    {
        var settings=new PresentationSettings("IT",float.NaN,-1,2,8,true);
        Assert.Equal("it",settings.Locale);
        Assert.Equal(1,settings.Master);
        Assert.Equal(0,settings.Ambience);
        Assert.Equal(1,settings.Footsteps);
        Assert.Equal(1.3f,settings.UiScale);
        Assert.True(settings.HighContrast);
        Assert.Equal("en",new PresentationSettings("fr",1,1,1,1,false).Locale);
        Assert.Equal(.8f,new PresentationSettings("en",1,1,1,.1f,false).UiScale);
    }

    private static ArenaEntity Body(int id,int appearance,float x,float z,float speed,bool visible=true)=>
        new(id,appearance,x,z,0,1,speed,visible);

    [Fact]
    public void SocialFeedbackUsesOnlyPublicAppearanceProximityAndPace()
    {
        var own=Body(1,2,0,0,1);
        var a=Body(2,2,2.8f,0,1.5f);
        var b=Body(3,2,0,2,1.2f);
        Assert.Equal(SocialBlendHint.Similar,SocialBlendRules.Observe(1,new[]{own,a,b}));
        Assert.Equal(SocialBlendHint.Similar,SocialBlendRules.Observe(1,new[]{b,own,a}));
        Assert.Equal(SocialBlendHint.Mixed,SocialBlendRules.Observe(1,new[]{own,a,Body(3,1,0,2,1.2f)}));
        Assert.Equal(SocialBlendHint.Mixed,SocialBlendRules.Observe(1,new[]{own,a,Body(3,2,0,2,2.1f)}));
        Assert.Equal(SocialBlendHint.Sparse,SocialBlendRules.Observe(1,new[]{own,a,Body(3,2,0,2.81f,1)}));
        Assert.Equal(SocialBlendHint.Sparse,SocialBlendRules.Observe(1,new[]{own,a,Body(3,2,0,2,1,false)}));
        Assert.Equal(SocialBlendHint.Fast,SocialBlendRules.Observe(1,new[]{Body(1,2,0,0,2.01f),a,b}));
        Assert.Equal(SocialBlendHint.Unavailable,SocialBlendRules.Observe(1,new[]{Body(1,2,0,0,1,false),a,b}));
        Assert.Equal(SocialBlendHint.Unavailable,SocialBlendRules.Observe(1,new[]{a,b}));
    }

    [Fact]
    public void SocialFeedbackRejectsDuplicateOrInvalidPublicMeasurements()
    {
        var own=Body(1,0,0,0,0);
        var near=Body(2,0,1,0,0);
        Assert.Equal(SocialBlendHint.Unavailable,SocialBlendRules.Observe(1,new[]{own,near,near}));
        Assert.Equal(SocialBlendHint.Unavailable,SocialBlendRules.Observe(1,new[]{Body(1,0,float.NaN,0,0),near}));
        Assert.Equal(SocialBlendHint.Unavailable,SocialBlendRules.Observe(1,new[]{own,Body(2,4,1,0,0)}));
        Assert.Equal(SocialBlendHint.Unavailable,SocialBlendRules.Observe(1,new[]{Body(1,0,0,0,float.PositiveInfinity),near}));
    }


    [Fact]
    public void SharedBlendPredicateUsesCurrentVisibleAppearanceAndComparablePace()
    {
        var own=Body(1,2,0,0,1);
        Assert.True(SocialBlendRules.Matches(own,Body(2,2,2.8f,0,1.5f)));
        Assert.False(SocialBlendRules.Matches(own,own));
        Assert.False(SocialBlendRules.Matches(own,Body(2,1,0,0,1)));
        Assert.False(SocialBlendRules.Matches(own,Body(2,2,2.81f,0,1)));
        Assert.False(SocialBlendRules.Matches(own,Body(2,2,0,0,1.66f)));
        Assert.False(SocialBlendRules.Matches(own,Body(2,2,0,0,1,false)));
        Assert.False(SocialBlendRules.Matches(Body(1,2,0,0,2.01f),Body(2,2,0,0,2)));
        Assert.False(SocialBlendRules.Matches(own,Body(2,2,float.NaN,0,1)));
    }

}
