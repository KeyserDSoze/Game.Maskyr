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

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public void RemainderCopiesAreNotAlwaysAssignedToPlayerAppearances(int limit)
    {
        bool extraReceivesRemainder=false;
        for(int seed=0;seed<64;seed++)
        {
            var a=CrowdPalette.Create(new[]{0,0,0,0},12,limit,limit*2+1,seed);
            Assert.Equal(limit,a.Distinct().Count());
            Assert.Equal(1,a.GroupBy(x=>x).Count(g=>g.Count()==3));
            Assert.All(a.GroupBy(x=>x),g=>Assert.InRange(g.Count(),2,3));
            extraReceivesRemainder|=a.GroupBy(x=>x).Any(g=>g.Key!=0&&g.Count()==3);
        }
        Assert.True(extraReceivesRemainder);
    }

    [Fact]
    public void ChoiceOrderAndMultiplicityDoNotAlterCivilianPalette()
    {
        Assert.Equal(CrowdPalette.Create(new[]{1,2,1,2},12,8,83,99),
                     CrowdPalette.Create(new[]{2,1,2,2},12,8,83,99));
    }
}
