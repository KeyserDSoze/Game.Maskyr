using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalSocialArenaTests
{
    [Fact]
    public void PlayerCanFormPairAndReleaseWithoutChangingBodyIdentity()
    {
        var d=VerticalDistrict.Create();
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,
            new[]{new SpatialSpawn(1,new(0,-12,0)),new SpatialSpawn(2,new(8,-12,0)),
                  new SpatialSpawn(3,new(12,-12,0)),new SpatialSpawn(4,new(16,-12,0))},
            new[]{new SpatialPoint(1.6f,-12,0),new SpatialPoint(-18,-16,0),new SpatialPoint(-20,-16,0),new SpatialPoint(-22,-16,0)},
            movingCrowd:true,selectedAppearances:new[]{0,0,1,1});
        var own=a.PrivateFor(1).EntityId;
        int target=a.PublicSnapshot().Single(b=>b.Position.Equals(new SpatialPoint(1.6f,-12,0))).EntityId;
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Social,target)));
        a.Step();Assert.True(a.PrivateFor(1).Social);
        var previous=a.PrivateFor(1).Position;
        for(int i=0;i<60;i++)
        {
            a.Step();var next=a.PrivateFor(1).Position;
            Assert.InRange(previous.Distance(next),0f,TraversalBody.WalkSpeed/30f+.001f);previous=next;
        }
        Assert.True(a.Submit(1,new VerticalIntent(2,0,0,false,VerticalAction.Social)));
        a.Step();Assert.False(a.PrivateFor(1).Social);
        Assert.Equal(own,a.PrivateFor(1).EntityId);
        Assert.Contains(a.PublicSnapshot(),b=>b.EntityId==target);
    }
    [Fact]
    public void CanonicalRosterHasSameAndMixedFormationsAndSelectedDoubles()
    {
        var d=VerticalDistrict.Create();
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,
            VerticalStudyRoster.Spawns(),VerticalStudyRoster.Civilians(),movingCrowd:true,selectedAppearances:new[]{2,2,2,2});
        var own=Enumerable.Range(1,4).Select(s=>a.PrivateFor(s).EntityId).ToHashSet();
        var before=a.PublicSnapshot();
        Assert.All(before.Where(b=>own.Contains(b.EntityId)),b=>Assert.Equal(2,b.Appearance));
        Assert.Equal(4,before.Select(b=>b.Appearance).Distinct().Count());
        Assert.Contains(before,b=>!own.Contains(b.EntityId)&&b.Appearance==2);
        var spawn=VerticalStudyRoster.Civilians();var groups=VerticalStudyRoster.GroupOrdinals();
        int Appearance(int index)=>before.Single(b=>b.Position.Equals(spawn[index])).Appearance;
        Assert.Single(groups[0].Select(Appearance).Distinct());
        Assert.True(groups[1].Select(Appearance).Distinct().Count()>1);
        for(int i=0;i<240;i++)
        {
            a.Step();
            var now=a.PublicSnapshot();
            Assert.Equal(before.Select(b=>(b.EntityId,b.Appearance)),now.Select(b=>(b.EntityId,b.Appearance)));
            Assert.All(now,b=>Assert.InRange(b.Position.Distance(before.Single(p=>p.EntityId==b.EntityId).Position),0f,.36f));
            before=now;
        }
    }

    [Fact]
    public void DisplacedCivilianResumesItsIndependentPatrolWhileSeatIsBorrowed()
    {
        var d=VerticalDistrict.Create();
        var spawns=VerticalStudyRoster.Spawns();
        var civilians=VerticalStudyRoster.Civilians();
        var original=civilians[1];
        spawns[0]=new SpatialSpawn(1,new SpatialPoint(original.X-1.6f,original.Z,0));
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,
            spawns,civilians,movingCrowd:true,selectedAppearances:new[]{0,0,1,1});
        int target=a.PublicSnapshot().Single(b=>b.Position.Equals(original)).EntityId;
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Social,target)));
        a.Step();
        Assert.True(a.PrivateFor(1).Social);
        for(int i=0;i<10;i++)a.Step();
        var body=a.PublicSnapshot().Single(b=>b.EntityId==target);
        Assert.InRange(Math.Abs(body.Position.X-original.X),0f,.01f);
        Assert.True(body.Position.Z<original.Z-.2f);
    }
}
