using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalResidentialTests
{
    [Fact]
    public void HomesHaveSupportedBalconiesAndPairedWindowLinks()
    {
        var district=VerticalDistrict.CreateV3();
        Assert.True(district.Windows.Count>=6);
        Assert.True(district.ResidentialPartitionCount>=6);
        Assert.Contains(district.Windows,w=>w.Block==0&&w.Surface==12);
        Assert.Contains(district.Windows,w=>w.Block==1&&w.Surface==22);
        foreach(var window in district.Windows)
        {
            var surface=district.Surfaces.Single(s=>s.Id==window.BalconySurface);
            Assert.Equal(window.Floor,surface.Height);
            var pair=district.Links.Where(l=>l.WindowId==window.Id).ToArray();
            Assert.Equal(2,pair.Length);
            Assert.Contains(pair,l=>l.From==window.Surface&&l.To==window.BalconySurface&&l.WindowExit);
            Assert.Contains(pair,l=>l.From==window.BalconySurface&&l.To==window.Surface&&!l.WindowExit);
        }
    }

    [Fact]
    public void ClosedWindowRejectsTraversalAndOpenWindowCanBeCrossed()
    {
        var d=VerticalDistrict.CreateV3();
        var link=d.Links.First(l=>l.WindowExit);
        var world=new SpatialBlockoutWorld(d);
        Assert.True(world.Register(1,link.Entry));
        bool open=false;
        var body=new TraversalBody(1,d.Map,world,link.From,link.Entry,l=>l.WindowId==0||open);
        Assert.False(body.TryStart(link.Id));
        open=true;
        Assert.True(body.TryStart(link.Id));
        for(int i=0;i<350&&body.State==TraversalState.Traversing;i++)body.Step();
        Assert.Equal(TraversalState.Grounded,body.State);
        Assert.Equal(link.To,body.SurfaceId);
    }
    [Fact]
    public void WindowStateRejectsClosedCrossingsAndOccupiedClosures()
    {
        var d=VerticalDistrict.CreateV3();var w=d.Windows[0];
        var state=new VerticalWindowState(d.Windows);
        var inside=w.At(0,-1.35f,0);var outside=w.At(0,.85f,.85f);
        Assert.False(state.AllowsMove(inside,outside));
        Assert.True(state.TryToggle(inside,w.NormalX,w.NormalZ,Array.Empty<SpatialPoint>()));
        Assert.True(state.AllowsMove(inside,outside));
        Assert.False(state.TryToggle(inside,w.NormalX,w.NormalZ,new[]{w.At(0,0,.85f)}));
        Assert.True(state.TryToggle(inside,w.NormalX,w.NormalZ,Array.Empty<SpatialPoint>()));
        Assert.False(state.AllowsMove(inside,outside));
    }

    [Fact]
    public void WindowExitHoldsUntilJumpOrRelease()
    {
        // Windows with their balcony offset to one side hold the player on the sill.
        var d=VerticalDistrict.CreateV3();var link=d.Links.First(l=>l.WindowExit&&l.WindowHang.HasValue);
        var world=new SpatialBlockoutWorld(d);Assert.True(world.Register(1,link.Entry));
        var body=new TraversalBody(1,d.Map,world,link.From,link.Entry);
        Assert.True(body.TryStart(link.Id));
        for(int i=0;i<100&&!body.HangingAtWindow&&body.State==TraversalState.Traversing;i++)body.Step();
        Assert.True(body.HangingAtWindow);
        Assert.True(body.WaitAtWindow(false));
        Assert.False(body.WaitAtWindow(true));
        for(int i=0;i<100&&body.State==TraversalState.Traversing;i++)body.Step();
        Assert.Equal(link.To,body.SurfaceId);
    }

}
