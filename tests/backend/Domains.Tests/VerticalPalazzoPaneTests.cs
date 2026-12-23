using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

// The ground floor lets light in through real openings that are as solid as the wall was (#271).
public sealed class VerticalPalazzoPaneTests
{
    [Fact]
    public void TheGroundFloorHasWindowsOnEveryWallThatStayClosedToBodies()
    {
        var district=VerticalDistrict.CreateV3();
        var house=district.Palazzo!;
        Assert.True(house.Panes.Count>=6);
        Assert.Equal(4,house.Panes.Select(p=>(p.NormalX,p.NormalZ)).Distinct().Count());
        foreach(var pane in house.Panes)
        {
            float x=pane.X-pane.NormalX*.1f,z=pane.Z-pane.NormalZ*.1f,h=pane.Sill+pane.Height/2;
            var filling=Assert.Single(Enumerable.Range(0,district.Boxes.Count),i=>
            {
                var box=district.Boxes[i];
                return Math.Abs(x-box.Center.X)<=box.Size.X/2&&Math.Abs(z-box.Center.Z)<=box.Size.Z/2&&
                    Math.Abs(h-box.Center.Height)<=box.Size.Height/2;
            });
            Assert.Contains(filling,house.HiddenBoxes);
            Assert.Equal(pane.Width,Math.Max(district.Boxes[filling].Size.X,district.Boxes[filling].Size.Z),3);
            Assert.Equal(pane.Height,district.Boxes[filling].Size.Height,3);
        }
    }
}
