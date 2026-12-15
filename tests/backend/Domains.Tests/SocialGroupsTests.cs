using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;
public sealed class SocialGroupsTests
{
    private static SocialPresence P(int id,float x,float z,bool available=true)=>new(id,new SpatialPoint(x,z,0),1,available);
    [Fact]
    public void ExchangeKeepsIdentityAndVacancyUntilActualReturn()
    {
        var groups=new SocialGroups();
        groups.Create(new[]{1,2},new SpatialPoint(0,0,0),1,false);
        var bodies=new[]{P(1,-.8f,0),P(2,.8f,0),P(3,-.8f,-1),P(4,8,0)}.ToDictionary(x=>x.Id);
        Assert.True(groups.Toggle(3,1,bodies,(_,_)=>true,0));
        Assert.False(groups.Contains(1));
        Assert.True(groups.Contains(3));
        Assert.False(groups.Toggle(4,3,bodies,(_,_)=>true,0));
        Assert.True(groups.Toggle(3,0,bodies,(_,_)=>true,1));
        Assert.False(groups.Contains(3));
        Assert.False(groups.Contains(1));
        Assert.True(groups.TryGoal(1,1,out _));
        bodies[1]=P(1,-.8f,0);
        groups.Advance(2,bodies);
        Assert.True(groups.Contains(1));
    }
    [Fact]
    public void FormPairAndRejectOcclusionOrUnavailableBody()
    {
        var groups=new SocialGroups();
        var bodies=new[]{P(1,0,0),P(2,1.5f,0),P(3,1.5f,1,false)}.ToDictionary(x=>x.Id);
        Assert.False(groups.Toggle(1,2,bodies,(_,_)=>false,0));
        Assert.False(groups.Toggle(1,3,bodies,(_,_)=>true,0));
        Assert.True(groups.Toggle(1,2,bodies,(_,_)=>true,0));
        Assert.True(groups.Contains(1));Assert.True(groups.Contains(2));
        Assert.True(groups.Toggle(1,0,bodies,(_,_)=>true,1));
        Assert.False(groups.Contains(2));
    }
}
