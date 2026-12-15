using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalCivilianTests
{
    [Fact]
    public void OneCivilianUsesDoorAndUpperLevelWithoutTeleport()
    {
        var d=VerticalDistrict.Create();var w=new SpatialBlockoutWorld(d);
        var p=new SpatialPoint(-10,-6,0);
        Assert.True(w.Register(1,p));
        var body=new TraversalBody(1,d.Map,w,1,p);
        var route=new VerticalCivilianRoute(d,p,0);
        bool interior=false,upper=false,roof=false;
        for(int i=0;i<1800;i++)
        {
            var before=body.Position;
            route.Step(body);
            Assert.InRange(before.Distance(body.Position),0f,.35f);
            interior|=body.SurfaceId==11;upper|=body.SurfaceId==12;roof|=body.SurfaceId==13;
        }
        Assert.True(interior);Assert.True(upper);Assert.True(roof);
    }
    [Fact]
    public void InterruptedTraversalFallsOnlyThroughClearSpaceToActualSupport()
    {
        var d=VerticalDistrict.Create();var w=new SpatialBlockoutWorld(d);
        var climb=d.Links.Single(l=>l.Id==103);
        Assert.True(w.Register(1,climb.Entry));
        var body=new TraversalBody(1,d.Map,w,1,climb.Entry);
        Assert.True(body.TryStart(103));
        for(int i=0;i<30;i++)body.Step();
        // A body on the route blocks the later roof approach, not the current pose.
        Assert.True(w.Register(2,climb.Exit));
        for(int i=0;i<120&&body.State==TraversalState.Traversing;i++)body.Step();
        Assert.Equal(TraversalState.Interrupted,body.State);
        var before=body.Position;
        body.TryRecoverFall();
        Assert.InRange(before.Distance(body.Position),0f,.4f);
    }
}
