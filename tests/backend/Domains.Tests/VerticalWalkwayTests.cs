using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

// Level doorways, passages and bridges are ordinary ground (#269).
public sealed class VerticalWalkwayTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreateV3();

    private static TraversalBody Body(int surface,SpatialPoint at,Func<int,int,bool>? allowSurface=null)
    {
        var world=new SpatialBlockoutWorld(District);
        Assert.True(world.Register(1,at),$"blocked at {at.X},{at.Z},{at.Height}");
        return new TraversalBody(1,District.Map,world,surface,at,allowSurface:allowSurface);
    }

    private static IEnumerable<TraversalLink> Walkways()=>District.Links.Where(l=>l.Kind==TraversalKind.Door&&l.WindowId==0);

    [Fact]
    public void EveryLevelDoorwayIsCrossedAtAnUnbrokenPace()
    {
        var links=Walkways().ToArray();
        Assert.NotEmpty(links);
        foreach(var link in links)
        {
            var body=Body(link.From,link.Entry);
            float length=link.Entry.Distance(link.Exit);
            float x=(link.Exit.X-link.Entry.X)/length,z=(link.Exit.Z-link.Entry.Z)/length;
            float travelled=0,previous=0;
            // The palace screen stands a body's width behind one doorway, so stop just short of the far end.
            for(int tick=0;tick<60&&travelled<length-.1f;tick++)
            {
                Assert.False(body.TryAutoDoor(x,z),$"link {link.Id} pulled the body");
                Assert.True(body.TryDrive(x,z,true),$"link {link.Id} stopped the body after {travelled}");
                var now=body.Position.Distance(link.Entry);
                Assert.True(now-travelled>=previous-.0001f,$"link {link.Id} slowed the body at {now}");
                previous=now-travelled;travelled=now;
            }
            Assert.Equal(TraversalState.Grounded,body.State);
            Assert.True(body.SurfaceId==link.To,$"link {link.Id} left the body on {body.SurfaceId}");
        }
    }

    [Fact]
    public void ADoorwayWithoutAccessKeepsItsSurface()
    {
        var link=District.Links.Single(l=>l.Id==900);
        var body=Body(link.From,link.Entry,(from,to)=>false);
        for(int tick=0;tick<60;tick++)body.TryDrive(1,0,false);
        Assert.Equal(link.From,body.SurfaceId);
        Assert.True(body.Position.X<link.Exit.X);
    }
}
