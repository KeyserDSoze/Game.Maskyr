using System;
using System.Linq;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalShopInteriorTests
{
    [Fact]
    public void RepeatedTradesHaveDifferentWorkingLayouts()
    {
        var district=VerticalDistrict.CreateV3();
        string[] primary={"communal_table","preparation_table","loom","pottery_wheel"};
        foreach(var group in district.Rooms.GroupBy(r=>r.Kind))
        {
            var depths=group.Select(room=>
            {
                var f=district.ShopFixtures.Single(f=>f.Block==room.Block&&f.Kind==primary[room.Kind]);
                return -(f.Center.X-room.DoorX)*room.NormalX-(f.Center.Z-room.DoorZ)*room.NormalZ;
            }).ToArray();
            Assert.True(depths.Max()-depths.Min()>=.4f);
        }
    }

    [Fact]
    public void EveryTradeHasItsOwnFunctionalEquipment()
    {
        var district=VerticalDistrict.CreateV3();
        string[][] required={
            new[]{"communal_table","bench","tavern_barrel"},
            new[]{"apothecary_cabinet","preparation_table"},
            new[]{"loom","cloth_rack","cutting_table"},
            new[]{"pottery_wheel","kiln","drying_rack"}};
        foreach(var room in district.Rooms)
        {
            var fixtures=district.ShopFixtures.Where(f=>f.Block==room.Block).ToArray();
            Assert.All(required[room.Kind],kind=>Assert.Contains(fixtures,f=>f.Kind==kind));
            Assert.All(fixtures,f=>Assert.Contains(district.Boxes,b=>
                b.Center.Distance(f.Center)<.001f&&b.Size.Distance(f.Size)<.001f));
            foreach(var f in fixtures)
            {
                float dx=f.Center.X-room.DoorX,dz=f.Center.Z-room.DoorZ;
                float u=dx*(-room.NormalZ)+dz*room.NormalX;
                float v=-(dx*room.NormalX+dz*room.NormalZ);
                float su=Math.Abs(room.NormalZ)*f.Size.X+Math.Abs(room.NormalX)*f.Size.Z;
                float sv=Math.Abs(room.NormalX)*f.Size.X+Math.Abs(room.NormalZ)*f.Size.Z;
                Assert.InRange(u-su/2,-room.Width/2,room.Width/2);
                Assert.InRange(u+su/2,-room.Width/2,room.Width/2);
                Assert.InRange(v-sv/2,.5f,8.5f);
                Assert.InRange(v+sv/2,.5f,8.5f);
                // The stair runs along the left wall and the doorway stays clear.
                Assert.True(u-su/2>=-room.Width/2+1.6f || v+sv/2<=1.4f || v-sv/2>=6.3f);
                Assert.True(Math.Abs(u)>=1.2f+su/2 || v-sv/2>=2.6f);
            }
        }
    }
}
