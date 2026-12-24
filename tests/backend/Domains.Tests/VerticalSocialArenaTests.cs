using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalSocialArenaTests
{
    private static VerticalPracticeArena FollowArena(out int target)
    {
        var d=VerticalDistrict.Create();
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,
            new[]{new SpatialSpawn(1,new(0,-12,0)),new SpatialSpawn(2,new(8,-12,0)),
                  new SpatialSpawn(3,new(12,-12,0)),new SpatialSpawn(4,new(16,-12,0))},
            new[]{new SpatialPoint(1.6f,-12,0),new SpatialPoint(-18,-16,0),new SpatialPoint(-20,-16,0),new SpatialPoint(-22,-16,0)},
            movingCrowd:true,selectedAppearances:new[]{0,0,1,1});
        target=a.PublicSnapshot().Single(b=>b.Position.Equals(new SpatialPoint(1.6f,-12,0))).EntityId;
        return a;
    }

    [Fact]
    public void JoinedPlayerWalksWithTheGroupWithoutMovementInput()
    {
        var a=FollowArena(out int target);
        var start=a.PrivateFor(1).Position;
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Social,target)));
        for(int i=0;i<60;i++)a.Step();
        Assert.True(a.PrivateFor(1).Social);
        Assert.True(start.Distance(a.PrivateFor(1).Position)>.15f);
        var gathered=a.PrivateFor(1).Position;
        float furthest=0;
        for(int i=0;i<400;i++)
        {
            a.Step();Assert.True(a.PrivateFor(1).Social);
            furthest=Math.Max(furthest,gathered.Distance(a.PrivateFor(1).Position));
        }
        Assert.True(furthest>1f);
    }

    [Fact]
    public void ManualMovementOverridesFollowingAndReleaseResumesIt()
    {
        var a=FollowArena(out int target);
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Social,target)));
        for(int i=0;i<30;i++)a.Step();
        var start=a.PrivateFor(1).Position;
        for(int i=0;i<12;i++)
        {
            Assert.True(a.Submit(1,new VerticalIntent(i+2,0,1,false)));
            a.Step();
        }
        var driven=a.PrivateFor(1).Position;
        Assert.True(driven.Z-start.Z>.35f);
        Assert.True(a.PrivateFor(1).Social);
        Assert.True(a.Submit(1,new VerticalIntent(14,0,0,false)));
        for(int i=0;i<45;i++)a.Step();
        Assert.True(a.PrivateFor(1).Social);
        Assert.True(driven.Distance(a.PrivateFor(1).Position)>.1f);
        Assert.True(a.Submit(1,new VerticalIntent(15,0,0,false,VerticalAction.Social)));
        a.Step();Assert.False(a.PrivateFor(1).Social);
    }

    [Fact]
    public void ResidentsRespectTheFirstInitiativeInterval()
    {
        var a=FollowArena(out int target);
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Social,target)));
        for(int tick=1;tick<120;tick++)
        {
            a.Step();
            Assert.True(a.PrivateFor(1).Social,$"Membership ended before the first NPC initiative at tick {tick}");
        }
    }

    [Fact]
    public void DeliberateInteractionLeavesTheGroup()
    {
        var a=FollowArena(out int target);
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Social,target)));
        a.Step();Assert.True(a.PrivateFor(1).Social);
        Assert.True(a.Submit(1,new VerticalIntent(2,0,0,false,VerticalAction.Interact)));
        a.Step();Assert.False(a.PrivateFor(1).Social);
        var released=a.PrivateFor(1).Position;
        for(int i=0;i<30;i++)a.Step();
        Assert.Equal(released,a.PrivateFor(1).Position);
    }

    [Fact]
    public void NearbyResidentsCannotEnrollAnUnjoinedPlayer()
    {
        var a=FollowArena(out _);
        var start=a.PrivateFor(1).Position;
        for(int i=0;i<900;i++)
        {
            a.Step();
            Assert.False(a.PrivateFor(1).Social);
        }
        Assert.Equal(start,a.PrivateFor(1).Position);
    }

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
            a.Step();
            var state=a.PrivateFor(1);
            Assert.True(state.Social,$"Lost membership at tick {a.Tick}, step {i}; player {state.Position.X},{state.Position.Z}; target {a.PublicSnapshot().Single(b=>b.EntityId==target).Motion}");
            var next=state.Position;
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
        Assert.Contains(groups,g=>g.Select(Appearance).Distinct().Count()==1);
        Assert.Contains(groups,g=>g.Select(Appearance).Distinct().Count()>1);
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
    [Fact]
    public void ThePreacherStaysOnHisCrateWhileHisAudienceComesAndGoes()
    {
        var d=VerticalDistrict.CreateV3();
        var speaker=d.Roster.SceneMembers.Single(m=>m.Ordinal==1);
        var prop=d.Props.Single(p=>p.Id==4);
        Assert.Equal(prop.SurfaceId,speaker.Surface);
        var origin=d.Roster.Civilians[1];
        Assert.True(d.Map.Contains(speaker.Surface,origin));
        for(int listener=2;listener<=4;listener++)
        {
            var p=d.Roster.Civilians[listener];
            Assert.True(d.Map.Contains(1,p));
            Assert.InRange(p.Distance(origin),1.5f,6f);
        }
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,
            d.Roster.Spawns,d.Roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,0,1,1});
        int At(SpatialPoint p)=>a.PublicSnapshot().Single(b=>b.Position.Equals(p)).EntityId;
        int preacher=At(origin),listening=At(d.Roster.Civilians[2]);
        for(int i=0;i<60;i++)a.Step();
        var body=a.PublicSnapshot().Single(b=>b.EntityId==listening);
        Assert.True((origin.X-body.Position.X)*body.FacingX+(origin.Z-body.Position.Z)*body.FacingZ>1.5f);
        float wandered=0;
        for(int i=0;i<30*90;i++)
        {
            a.Step();
            wandered=Math.Max(wandered,a.PublicSnapshot().Single(b=>b.EntityId==listening).Position.Distance(d.Roster.Civilians[2]));
        }
        Assert.Equal(origin,a.PublicSnapshot().Single(b=>b.EntityId==preacher).Position);
        Assert.True(wandered>3f,$"listener wandered only {wandered:0.0} m");
    }

}
