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

    [Fact]
    public void InvalidPresenceCannotCreateOrReplaceAGroup()
    {
        var groups=new SocialGroups();
        var bodies=new[]{P(1,0,0),P(2,float.NaN,0),P(3,1,0)}.ToDictionary(x=>x.Id);
        Assert.False(groups.Toggle(1,2,bodies,(_,_)=>true,0));
        bodies[2]=new SocialPresence(99,new SpatialPoint(1,0,0),1,true);
        Assert.False(groups.Toggle(1,2,bodies,(_,_)=>true,1));
        bodies[2]=new SocialPresence(2,new SpatialPoint(1,0,0),0,true);
        Assert.False(groups.Toggle(1,2,bodies,(_,_)=>true,2));
        Assert.True(groups.Toggle(1,3,bodies,(_,_)=>true,3));
    }

    [Fact]
    public void StalledBorrowerReleasesSeatAndOriginalReturnsOnlyOnArrival()
    {
        var groups=new SocialGroups();
        Assert.True(groups.Create(new[]{1,2,3,4},new SpatialPoint(0,0,0),1,false));
        var bodies=new[]{P(1,-.8f,-.8f),P(2,.8f,-.8f),P(3,-.8f,.8f),P(4,.8f,.8f),P(5,-.8f,-2)}.ToDictionary(x=>x.Id);
        Assert.True(groups.Toggle(5,1,bodies,(_,_)=>true,0));
        bodies[1]=P(1,-3,0);
        for(int t=1;t<=SocialGroups.StallTicks+1;t++) groups.ReportSteering(5,t,true);
        Assert.False(groups.Contains(5));
        Assert.True(groups.Returning(1));
        groups.Advance(100,bodies);
        Assert.False(groups.Contains(1));
        Assert.True(groups.TryGoal(1,100,out var goal));
        bodies[1]=new SocialPresence(1,goal,1,true);
        groups.Advance(101,bodies);
        Assert.True(groups.Contains(1));
        Assert.False(groups.Returning(1));
        Assert.True(groups.Contains(2));
    }

    [Fact]
    public void ProgressResetsStallAndWrongSurfaceReleasesMember()
    {
        var groups=new SocialGroups();
        Assert.True(groups.Create(new[]{1,2,3,4},new SpatialPoint(0,0,0),1,false));
        var bodies=new[]{P(1,-.8f,-.8f),P(2,.8f,-.8f),P(3,-.8f,.8f),P(4,.8f,.8f)}.ToDictionary(x=>x.Id);
        for(int t=1;t<SocialGroups.StallTicks;t++) groups.ReportSteering(1,t,true);
        groups.ReportSteering(1,SocialGroups.StallTicks,false);
        groups.ReportSteering(1,SocialGroups.StallTicks+1,true);
        Assert.True(groups.Contains(1));
        bodies[1]=new SocialPresence(1,new SpatialPoint(0,0,3),2,true);
        groups.Advance(SocialGroups.StallTicks+2,bodies);
        Assert.False(groups.Contains(1));
        Assert.True(groups.Contains(2));
        Assert.False(groups.TryGoal(1,SocialGroups.StallTicks+2,out _));
    }

    [Fact]
    public void ExpiredReservationDoesNotTeleportOrReclaimOccupiedSeat()
    {
        var groups=new SocialGroups();
        Assert.True(groups.Create(new[]{1,2},new SpatialPoint(0,0,0),1,false));
        var bodies=new[]{P(1,-.8f,0),P(2,.8f,0),P(3,-.8f,-1)}.ToDictionary(x=>x.Id);
        Assert.True(groups.Toggle(3,1,bodies,(_,_)=>true,0));
        bodies[1]=P(1,8,0);
        Assert.True(groups.Toggle(3,0,bodies,(_,_)=>true,1));
        groups.Advance(2,bodies);
        groups.Advance(602,bodies);
        Assert.False(groups.Returning(1));
        Assert.False(groups.TryGoal(1,602,out _));
        Assert.False(groups.Contains(2));
    }
}
