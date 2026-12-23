using System;
using System.Linq;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalHouseFurnishingTests
{
    [Fact]
    public void TheSecondHouseKeepsItsWorkshopPlanAndUpperStorage()
    {
        var district=VerticalDistrict.CreateV3();
        var house=district.Buildings.Single(b=>b.Kind=="house");
        var boxes=district.HouseFurnitureBoxes.Select(i=>district.Boxes[i]).ToArray();
        float x=(house.MinX+house.MaxX)/2,z=(house.MinZ+house.MaxZ)/2;
        var table=Assert.Single(boxes,b=>Math.Abs(b.Center.X-x)<3.3f&&Math.Abs(b.Center.Z-z-2.4f)<.1f&&
            Math.Abs(b.Center.Height-.43f)<.01f);
        Assert.True(table.Center.X>x);
        Assert.Contains(boxes,b=>Math.Abs(b.Center.X-(x-2.7f))<.01f&&
            Math.Abs(b.Center.Height+b.Size.Height/2-5.15f)<.01f);
    }

    [Fact]
    public void TheNobleHouseFurnishesEveryRoomWithItsOwnPieces()
    {
        var district=VerticalDistrict.CreateV3();
        var house=district.Palazzo!;
        var kinds=house.Furniture.Select(f=>f.Kind).ToHashSet();
        foreach(string kind in new[]{"hearth","kitchen_table","desk","weapon_rack","statue",
            "banquet_table","fireplace","canopy_bed","wardrobe","cassone"})Assert.Contains(kind,kinds);
        // Every piece is solid and stands on its own floor.
        foreach(var piece in house.Furniture)
        {
            var floor=district.Surfaces.Single(s=>s.Id==piece.Surface).Height;
            Assert.Equal(floor,piece.Center.Height-piece.Size.Height/2,3);
            Assert.Contains(district.Boxes,b=>b.Center.Equals(piece.Center)&&b.Size.Equals(piece.Size));
            // Nothing hangs over a stair opening.
            foreach(float sx in new[]{-.5f,.5f})
                foreach(float sz in new[]{-.5f,.5f})
                {
                    float x=piece.Center.X+sx*piece.Size.X*.98f,z=piece.Center.Z+sz*piece.Size.Z*.98f;
                    Assert.Contains(district.Boxes,b=>Math.Abs(b.Center.Height+b.Size.Height/2-floor)<.001f&&
                        Math.Abs(b.Center.X-x)<=b.Size.X/2&&Math.Abs(b.Center.Z-z)<=b.Size.Z/2);
                }
        }
    }
}
