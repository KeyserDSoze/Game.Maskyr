using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;
public sealed class CrowdPaletteTests
{
    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public void FillDistinctCapacityAndGuaranteeDoubles(int limit)
    {
        var selection=new[]{1,1,2,3};
        var a=CrowdPalette.Create(selection,12,limit,120,91);
        Assert.Equal(limit,a.Distinct().Count());
        Assert.All(selection,id=>Assert.True(a.Count(x=>x==id)>=2));
        Assert.Equal(a,CrowdPalette.Create(selection,12,limit,120,91));
        Assert.NotEqual(a,CrowdPalette.Create(selection,12,limit,120,92));
    }
    [Fact]
    public void NeverInventUnavailableArt()
    {
        Assert.Equal(4,CrowdPalette.Create(new[]{0,0,0,0},4,6,24,7).Distinct().Count());
        Assert.Throws<ArgumentException>(()=>CrowdPalette.Create(new[]{0,1,2,9},4,6,24,7));
    }
}
