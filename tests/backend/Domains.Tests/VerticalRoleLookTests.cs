using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalRoleLookTests
{
    private static VerticalPracticeArena Arena(VerticalDistrict d,int seed,int limit)=>
        new(d,new SpatialBlockoutWorld(d),PracticeModeCatalog.Deathmatch,seed,d.Roster.Spawns,d.Roster.Civilians,
            movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8,appearanceLimit:limit,soloTraining:true);

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public void OnlyThoseWithAFixedRoleLookTheirPart(int limit)
    {
        var d=VerticalDistrict.CreateV3();
        for(int seed=1;seed<=8;seed++)
        {
            var a=Arena(d,seed,limit);
            var bodies=a.PublicSnapshot();
            var roles=d.Roster.RoleLooks.ToDictionary(r=>r.Ordinal,r=>r.Look);
            var cast=roles.Keys.Select(i=>bodies.Single(b=>b.Position.Distance(d.Roster.Civilians[i])<.01f).EntityId)
                .Zip(roles.Values).ToDictionary(p=>p.First,p=>p.Second);
            Assert.All(bodies.Where(b=>cast.ContainsKey(b.EntityId)),b=>Assert.Equal(cast[b.EntityId],b.Appearance));
            var others=bodies.Where(b=>!cast.ContainsKey(b.EntityId)).ToArray();
            Assert.All(others,b=>Assert.InRange(b.Appearance,0,7));
            Assert.Equal(limit,others.Select(b=>b.Appearance).Distinct().Count());
            Assert.All(Enumerable.Range(1,4),s=>Assert.InRange(a.PrivateFor(s).TargetAppearance,-1,7));
        }
    }

    [Fact]
    public void ShopsPalacesAndThePulpitAreCast()
    {
        var roster=VerticalDistrict.CreateV3().Roster;
        var roles=roster.RoleLooks.ToDictionary(r=>r.Ordinal,r=>r.Look);
        Assert.Equal(VerticalAvatarCatalog.PreacherLook,roles[1]);
        Assert.Equal(VerticalAvatarCatalog.GuardLook,roles[0]);
        Assert.Equal(VerticalAvatarCatalog.GuardLook,roles[12]);
        Assert.Equal(VerticalAvatarCatalog.LordLook,roles[11]);
        Assert.Equal(VerticalAvatarCatalog.LordLook,roles[19]);
        Assert.NotEmpty(roster.Keepers);
        Assert.All(roster.Keepers,k=>Assert.Contains(roles[k.Ordinal],
            new[]{VerticalAvatarCatalog.KeeperLook,VerticalAvatarCatalog.ShopwomanLook}));
        Assert.Contains(VerticalAvatarCatalog.KeeperLook,roles.Values);
        Assert.Contains(VerticalAvatarCatalog.ShopwomanLook,roles.Values);
        Assert.Equal(5+roster.Keepers.Length,roles.Count);
    }

    [Theory]
    [InlineData(VerticalAvatarCatalog.KeeperLook)]
    [InlineData(VerticalAvatarCatalog.ShopwomanLook)]
    [InlineData(VerticalAvatarCatalog.LordLook)]
    [InlineData(VerticalAvatarCatalog.GuardLook)]
    [InlineData(VerticalAvatarCatalog.PreacherLook)]
    public void CpuOpponentsNeverGoAfterSomeoneWhoseRoleShows(int look)
    {
        var own=new VerticalPrivateBody(1,0,0,0,0,-1,0,new SpatialPoint(0,-12,0),true,false);
        var self=new VerticalPublicBody(1,0,new SpatialPoint(0,-12,0),0,1,0,true,TraversalState.Grounded,false,false);
        var running=new VerticalPublicBody(4,look,new SpatialPoint(0,-6,0),0,1,5,true,TraversalState.Grounded,false,false);
        var close=new VerticalPublicBody(4,look,new SpatialPoint(0,-10.5f,0),0,1,0,true,TraversalState.Grounded,false,false);
        for(int seed=0;seed<16;seed++)
        {
            var bot=new TrainingBot(seed,2,TrainingDifficulty.Expert);
            bot.Decide(0,own,new[]{self,running});
            Assert.NotEqual(VerticalAction.Strike,bot.Decide(30,own,new[]{self,close}).Action);
        }
    }
}
