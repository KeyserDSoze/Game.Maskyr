using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalPalaceHouseholdTests
{
    [Fact]
    public void OnlyNearbyRegisteredStewardsCanInvitePlayersToTheirOwnPalace()
    {
        var district=VerticalDistrict.CreateV3();
        var homes=new VerticalPalaceHouseholds(district);
        homes.RegisterPlayer(50);
        homes.RegisterSteward(1,60);
        var visitor=new SpatialPoint(-9,17,0);
        var steward=new SpatialPoint(-8,17,0);
        Assert.False(homes.TryInvite(50,61,1,visitor,1,steward,10));
        Assert.False(homes.TryInvite(50,60,1,visitor,22,steward,10));
        Assert.False(homes.TryInvite(50,60,1,new SpatialPoint(-15,17,0),1,steward,10));
        Assert.True(homes.TryInvite(50,60,1,visitor,1,steward,10));
        var first=district.Links.Single(l=>l.Id==101);
        var second=district.Links.Single(l=>l.Id==201);
        Assert.True(homes.CanTraverse(50,first,10));
        Assert.False(homes.CanTraverse(50,second,10));
        Assert.False(homes.CanTraverse(50,first,10+VerticalPalaceHouseholds.InvitationTicks));
    }

    [Fact]
    public void DepartureAndInternalMovementRemainPossibleAfterInvitationExpires()
    {
        var d=VerticalDistrict.CreateV3();
        var homes=new VerticalPalaceHouseholds(d);
        homes.RegisterPlayer(50);
        Assert.True(homes.CanTraverse(50,d.Links.Single(l=>l.Id==108),0));
        Assert.True(homes.CanTraverse(50,d.Links.Single(l=>l.Id==107),0));
        Assert.True(homes.CanTraverse(50,d.Links.Single(l=>l.Id==106),0));
        Assert.True(homes.CanTraverse(60,d.Links.Single(l=>l.Id==108),0));
        Assert.False(homes.CanTraverse(50,d.Links.Single(l=>l.Id==101),0));
    }

    [Fact]
    public void TraversalCannotBypassTheGateThroughExplicitOrAutomaticStarts()
    {
        var d=VerticalDistrict.CreateV3();
        var link=d.Links.Single(l=>l.Id==108);
        var w=new SpatialBlockoutWorld(d);
        Assert.True(w.Register(50,link.Entry));
        bool allowed=false;
        var body=new TraversalBody(50,d.Map,w,link.From,link.Entry,l=>allowed);
        Assert.False(body.TryStart(link.Id));
        Assert.False(body.TryDriveStair(-1,0,false));
        allowed=true;
        Assert.True(body.TryStart(link.Id));
    }

    [Fact]
    public void EntranceBlocksOrdinaryWalkingUntilTheStewardInvitesTheVisitor()
    {
        var d=VerticalDistrict.CreateV3();
        var homes=new VerticalPalaceHouseholds(d);
        homes.RegisterPlayer(50);homes.RegisterSteward(1,60);
        var world=new SpatialBlockoutWorld(d);
        var start=new SpatialPoint(-9,18.3f,0);
        Assert.True(world.Register(50,start));
        var body=new TraversalBody(50,d.Map,world,1,start,
            l=>homes.CanTraverse(50,l,0),(a,b)=>homes.CanLand(50,a,b,0),
            (a,b)=>homes.CanMove(50,a,b,0));
        for(int i=0;i<60;i++)body.TryWalk(0,1,false);
        Assert.InRange(body.Position.Z,18.3f,18.6f);
        Assert.True(homes.TryInvite(50,60,1,body.Position,1,new SpatialPoint(-8,17,0),0));
        Assert.True(body.TryAutoDoor(0,1));
        for(int i=0;i<120&&body.State==TraversalState.Traversing;i++)body.Step();
        Assert.Equal(11,body.SurfaceId);
    }

    [Theory]
    [InlineData(-.7f)]
    [InlineData(.7f)]
    public void OffCenterEntranceTransfersTheVisitorToTheHallForStairWalking(float offset)
    {
        var d=VerticalDistrict.CreateV3();
        var homes=new VerticalPalaceHouseholds(d);
        homes.RegisterPlayer(50);homes.RegisterSteward(1,60);
        var start=new SpatialPoint(-9+offset,17.7f,0);
        Assert.True(homes.TryInvite(50,60,1,start,1,new SpatialPoint(-8,17,0),0));
        var world=new SpatialBlockoutWorld(d);
        Assert.True(world.Register(50,start));
        var body=new TraversalBody(50,d.Map,world,1,start,
            l=>homes.CanTraverse(50,l,0),(a,b)=>homes.CanLand(50,a,b,0),
            (a,b)=>homes.CanMove(50,a,b,0));
        for(int tick=0;tick<150&&body.SurfaceId==1;tick++)
        {
            if(body.State==TraversalState.Traversing)body.Step();
            else if(!body.TryAutoDoor(0,1))body.TryDrive(0,1,false);
        }
        Assert.Equal(11,body.SurfaceId);
        Assert.Equal(TraversalState.Grounded,body.State);
    }

    private sealed class OpenTraversalWorld:ISpatialTraversalWorld
    {
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)=>true;
        public bool HasSupport(int entity,SpatialPoint point)=>true;
    }

    [Theory]
    [InlineData(103)]
    [InlineData(108)]
    public void TraversalRechecksAccessBeforeLanding(int linkId)
    {
        var district=VerticalDistrict.CreateV3();
        var link=district.Links.Single(l=>l.Id==linkId);
        bool allowed=true;
        var body=new TraversalBody(50,district.Map,new OpenTraversalWorld(),link.From,link.Entry,
            _=>allowed,(_,_)=>allowed);
        Assert.True(body.TryStart(linkId));
        body.Step();
        allowed=false;
        for(int tick=0;tick<1000&&body.State==TraversalState.Traversing;tick++)body.Step();
        Assert.Equal(TraversalState.Interrupted,body.State);
        Assert.NotEqual(link.To,body.SurfaceId);
        Assert.False(body.TryRecover(link.To));
    }

    [Fact]
    public void LandingOnPrivateFloorsRequiresAnInvitationOrAnExistingPrivatePosition()
    {
        var homes=new VerticalPalaceHouseholds(VerticalDistrict.CreateV3());
        homes.RegisterPlayer(50);
        Assert.False(homes.CanLand(50,1,13,0));
        Assert.True(homes.CanLand(50,11,12,0));
        Assert.True(homes.CanLand(50,12,13,0));
        Assert.True(homes.CanLand(50,12,1,0));
        Assert.True(homes.CanLand(60,1,13,0));
    }

    [Fact]
    public void GuardKeepsHisPostBesideTheDoorAndGrantsEntryOnRequest()
    {
        var d=VerticalDistrict.CreateV3();
        var home=new VerticalPalaceHouseholds(d).Palaces[0];
        Assert.Equal(home.Post,d.Roster.Civilians[home.StewardOrdinal]);
        var spawns=d.Roster.Spawns.ToArray();
        // The visitor stands before the door and then runs straight at the guard.
        spawns[0]=new SpatialSpawn(1,new SpatialPoint(home.X-.3f,home.Post.Z,0));
        var arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,
            spawns,d.Roster.Civilians,movingCrowd:true);
        VerticalPublicBody Guard()=>arena.PublicSnapshot().Single(b=>b.Position.Distance(home.Post)<.01f);
        int guard=Guard().EntityId;
        Assert.Equal(PalaceHint.Request,arena.PrivateFor(1).Household);
        for(int tick=1;tick<=60;tick++){arena.Submit(1,new VerticalIntent(tick,1,0,true));arena.Step();}
        for(int i=0;i<900;i++)arena.Step();
        Assert.Equal(guard,Guard().EntityId);
        Assert.Equal((0f,-1f),(Guard().FacingX,Guard().FacingZ));
    }

    [Fact]
    public void ResidentWalksOnTheNobleFloorAndVisitorCanRequestAnInvitation()
    {
        var d=VerticalDistrict.CreateV3();
        var homes=new VerticalPalaceHouseholds(d);
        var home=homes.Palaces[0];
        var start=d.Roster.Civilians[home.NobleOrdinal];
        var world=new SpatialBlockoutWorld(d);
        Assert.True(world.Register(1,start));
        var body=new TraversalBody(1,d.Map,world,home.Upper,start);
        var routine=new VerticalPalaceRoutine(d,home,true);
        bool moved=false;
        for(int i=0;i<600;i++)
        {
            routine.Step(body);
            Assert.Equal(home.Upper,body.SurfaceId);
            moved|=body.Position.Distance(start)>.5f;
        }
        Assert.True(moved);
        var spawns=d.Roster.Spawns.ToArray();
        spawns[0]=new SpatialSpawn(1,new SpatialPoint(-7.3f,17.1f,0));
        var arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,
            spawns,d.Roster.Civilians,movingCrowd:true);
        Assert.Equal(PalaceHint.Request,arena.PrivateFor(1).Household);
        Assert.True(arena.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Interact)));
        arena.Step();
        Assert.Equal(PalaceHint.Invited,arena.PrivateFor(1).Household);
        Assert.Equal(PalaceHint.None,arena.PrivateFor(2).Household);
    }

    [Fact]
    public void PalaceRosterSpawnsResidentsOnTheirAssignedFloors()
    {
        var d=VerticalDistrict.CreateV3();
        var homes=new VerticalPalaceHouseholds(d);
        foreach(var home in homes.Palaces)
        {
            var p=d.Roster.Civilians[home.NobleOrdinal];
            Assert.True(d.Map.Contains(home.Upper,p));
            Assert.Contains(d.Roster.SceneMembers,s=>s.Ordinal==home.NobleOrdinal&&s.Surface==home.Upper);
        }
        Assert.All(VerticalDistrict.Create().Roster.Civilians,p=>Assert.Equal(0f,p.Height));
    }

    [Fact]
    public void ReferenceDistrictHasNoPalaceRestrictions()
    {
        var homes=new VerticalPalaceHouseholds(VerticalDistrict.Create());
        Assert.Empty(homes.Palaces);
    }
}
