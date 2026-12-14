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
}
