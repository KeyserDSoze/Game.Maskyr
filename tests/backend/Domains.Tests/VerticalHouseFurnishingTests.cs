using System;
using System.Linq;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalHouseFurnishingTests
{
    [Fact]
    public void HousesHaveDifferentWorkspacesAndUpperStorage()
    {
        var district=VerticalDistrict.CreateV3();
        var houses=district.Buildings.Where(b=>b.Kind=="house").OrderBy(b=>b.MinX).ToArray();
        var boxes=district.HouseFurnitureBoxes.Select(i=>district.Boxes[i]).ToArray();
        var offsets=houses.Select(h=>
        {
            float x=(h.MinX+h.MaxX)/2,z=(h.MinZ+h.MaxZ)/2;
            var table=Assert.Single(boxes,b=>Math.Abs(b.Center.X-x)<3.3f&&Math.Abs(b.Center.Z-z-2.4f)<.1f&&
                Math.Abs(b.Center.Height-.43f)<.01f);
            return table.Center.X-x;
        }).ToArray();
        Assert.True(offsets[0]*offsets[1]<0);
        float secondX=(houses[1].MinX+houses[1].MaxX)/2;
        Assert.Contains(boxes,b=>Math.Abs(b.Center.X-(secondX-2.7f))<.01f&&
            Math.Abs(b.Center.Height+b.Size.Height/2-5.15f)<.01f);
    }
}
