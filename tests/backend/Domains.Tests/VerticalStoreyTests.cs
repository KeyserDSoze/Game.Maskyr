using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalStoreyTests
{
    [Fact]
    public void TallBlocksHaveConnectedUpperStoreys()
    {
        var d=VerticalDistrict.CreateV3();
        foreach(var loft in d.Lofts)
        {
            float height=d.Buildings[loft.Block].Height;
            var floors=d.Storeys.Where(s=>s.Block==loft.Block).OrderBy(s=>s.Floor).ToArray();
            Assert.Equal(height>=14 ? 2 : height>=11.5f ? 1 : 0,floors.Length);
            int previous=loft.Surface;
            float previousHeight=loft.Floor;
            foreach(var floor in floors)
            {
                Assert.InRange(floor.Floor-previousHeight,3.5f,3.7f);
                Assert.True(floor.Ceiling-floor.Floor>=2.7f);
                var up=Assert.Single(d.Links.Where(l=>l.From==previous&&l.To==floor.Surface));
                var down=Assert.Single(d.Links.Where(l=>l.From==floor.Surface&&l.To==previous));
                Assert.Equal(TraversalKind.Climb,up.Kind);
                Assert.Equal(TraversalKind.Drop,down.Kind);
                var world=new SpatialBlockoutWorld(d);
                Assert.True(world.Register(1,up.Entry));
                var body=new TraversalBody(1,d.Map,world,previous,up.Entry);
                Assert.True(body.TryStart(up.Id));
                for(int i=0;i<up.DurationTicks+2&&body.State==TraversalState.Traversing;i++)body.Step();
                Assert.Equal(floor.Surface,body.SurfaceId);
                Assert.Equal(TraversalState.Grounded,body.State);
                previous=floor.Surface;previousHeight=floor.Floor;
            }
        }
        Assert.Contains(d.Storeys,s=>s.Floor>10);
    }
}
