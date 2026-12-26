using Maskyr.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Game.Maskyr.Domains.Tests;

// A guard keeps each open palace portal and lets in whoever asks (#264).
public sealed class VerticalGuardTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreatePiazza();
    private readonly ITestOutputHelper output;
    public VerticalGuardTests(ITestOutputHelper output)=>this.output=output;

    private static IEnumerable<VerticalDoor> Kept=>District.Doors.Where(d=>d.Kind==DoorKind.Guarded);
    private static SpatialPoint Post(VerticalDoor door)=>District.Roster.Civilians[District.Roster.Doormen.Single(d=>d.Door==door.Id).Ordinal];
    private static VerticalPracticeArena Match(int seed,params SpatialPoint[] first)
    {
        var roster=District.Roster;
        var spawns=new SpatialSpawn[4];
        for(int i=0;i<4;i++)spawns[i]=new SpatialSpawn(i+1,i<first.Length?first[i]:roster.Spawns[i*2].Position);
        return new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,seed,spawns,
            roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8);
    }
    // The first player before a kept portal, the townsfolk about.
    private sealed class Visit
    {
        public readonly VerticalPracticeArena Arena;
        public readonly VerticalDoor Door;
        private int sequence;
        public Visit(VerticalDoor door,float outward=1.6f){Door=door;Arena=Match(3,door.At(0,outward));}
        public float Outside=>Door.Outward(Arena.PrivateFor(1).Position);
        public PalaceHint Hint=>Arena.PrivateFor(1).Household;
        // Toward 1 walks inward, -1 back out.
        public void Step(int toward=0,VerticalAction action=VerticalAction.None,int target=0)
        {
            Assert.True(Arena.Submit(1,new VerticalIntent(++sequence,-Door.NormalX*toward,-Door.NormalZ*toward,false,action,target)));
            Arena.Step();
        }
        public void Walk(int ticks,int toward=1){for(int i=0;i<ticks;i++)Step(toward);}
    }

    [Fact]
    public void AGuardStandsBesideEachOpenPortalFacingTheStreet()
    {
        var arena=Match(3);
        foreach(var door in Kept)
        {
            var post=Post(door);
            Assert.True(door.Outward(post)>.5f&&Math.Abs(door.Along(post))>door.Width/2,$"guard of {door.Id} at {door.Along(post):0.00},{door.Outward(post):0.00}");
            var guard=arena.PublicSnapshot().Single(b=>b.Position.Distance(post)<.01f);
            Assert.Equal(VerticalAvatarCatalog.GuardLook,guard.Appearance);
            Assert.True(guard.FacingX*door.NormalX+guard.FacingZ*door.NormalZ>.99f);
        }
    }
    [Fact]
    public void EveryShopOnTheStreetHasAKeeperFacingItsDoor()
    {
        var roster=District.Roster;var arena=Match(3);
        var shops=District.Piazza!.Rooms.Where(r=>r.Height<.05f&&r.Use is RoomUse.MoneyChanger or RoomUse.FabricShop or RoomUse.TavernCounter or
            RoomUse.Bakery or RoomUse.Apothecary or RoomUse.Goldsmith or RoomUse.Barber or RoomUse.Bookshop or RoomUse.Cobbler or
            RoomUse.Shop or RoomUse.Tailor).ToArray();
        Assert.NotEmpty(shops);
        foreach(var room in shops)
        {
            var keeper=roster.Keepers.First(k=>{var p=roster.Civilians[k.Ordinal];return p.Height<.05f&&p.X>room.MinX&&p.X<room.MaxX&&p.Z>room.MinZ&&p.Z<room.MaxZ;});
            var post=roster.Civilians[keeper.Ordinal];
            var way=District.Piazza!.Openings.Where(o=>o.Building==room.Building&&o.Floor==0&&o.Kind=="entrance")
                .OrderBy(o=>(o.X-post.X)*(o.X-post.X)+(o.Z-post.Z)*(o.Z-post.Z)).First();
            float dx=way.X-post.X,dz=way.Z-post.Z;
            Assert.True((keeper.FacingX*dx+keeper.FacingZ*dz)/MathF.Sqrt(dx*dx+dz*dz)>.99f,$"the {room.Use} keeper looks away from the door");
            var body=arena.PublicSnapshot().Single(b=>b.Position.Distance(post)<.01f);
            Assert.True(body.FacingX*keeper.FacingX+body.FacingZ*keeper.FacingZ>.99f);
        }
    }
    [Fact]
    public void NoCityEventCallsAGuardFromHisPost()
    {
        var guards=District.Roster.Doormen.Select(d=>d.Ordinal).ToHashSet();
        Assert.DoesNotContain(District.Roster.Scenes.SelectMany(s=>s.Places).SelectMany(p=>p.Nearby),guards.Contains);
        Assert.DoesNotContain(District.Roster.Rounds,r=>guards.Contains(r.Ordinal));
    }
    [Fact]
    public void NobodyWalksInWithoutAskingAndWhoAsksAlwaysPasses()
    {
        foreach(var door in Kept)
        {
            var visit=new Visit(door);
            Assert.Equal(PalaceHint.Request,visit.Hint);
            visit.Walk(60);
            Assert.True(visit.Outside>.29f,$"door {door.Id} walked in to {visit.Outside:0.00}");
            visit.Walk(10,0);
            visit.Step(0,VerticalAction.Interact);
            Assert.Equal(PalaceHint.Invited,visit.Hint);
            visit.Walk(60);
            Assert.True(visit.Outside<-.7f,$"door {door.Id} still at {visit.Outside:0.00}");
        }
    }
    [Fact]
    public void GoingOutNeedsNoLeave()
    {
        foreach(var door in Kept)
        {
            var visit=new Visit(door,-1.2f);
            visit.Walk(60,-1);
            Assert.True(visit.Outside>1,$"door {door.Id} still inside at {visit.Outside:0.00}");
        }
    }
    [Fact]
    public void VAsksAndWalksStraightIn()
    {
        foreach(var door in Kept)
        {
            var visit=new Visit(door,1.3f);
            visit.Walk(2);visit.Step(0,VerticalAction.Pass);
            for(int tick=0;tick<90;tick++)visit.Step();
            Assert.True(visit.Outside<-.7f,$"door {door.Id} at {visit.Outside:0.00}");
        }
    }
    [Fact]
    public void LeaveRunsOutAfterAWhile()
    {
        var door=Kept.First();
        var visit=new Visit(door);
        visit.Step(0,VerticalAction.Interact);
        for(int tick=0;tick<VerticalPracticeArena.GrantTicks;tick++)visit.Step();
        visit.Walk(60);
        Assert.True(visit.Outside>.29f,$"walked in to {visit.Outside:0.00}");
    }

    [Theory]
    [InlineData(5)]
    [InlineData(23)]
    public void TheGuardsKeepTheirPostsAndTheTownComesAndGoesByThem(int seed)
    {
        var arena=Match(seed);
        var guards=Kept.Select(d=>arena.PublicSnapshot().Single(b=>b.Position.Distance(Post(d))<.01f).EntityId).ToArray();
        var last=arena.PublicSnapshot().ToDictionary(b=>b.EntityId,b=>b.Position);
        var waited=new Dictionary<(int,int),int>();
        var crossed=new List<string>();
        int inward=0,outward=0;
        for(int tick=1;tick<=12000&&!arena.Finished;tick++)
        {
            arena.Step();
            foreach(var body in arena.PublicSnapshot())
            {
                foreach(var door in Kept)
                {
                    float before=door.Outward(last[body.EntityId]),after=door.Outward(body.Position);
                    bool inside=Math.Abs(door.Along(body.Position))<door.Width/2&&Math.Abs(body.Position.Height)<.5f;
                    var key=(body.EntityId,door.Id);
                    if(inside&&after>.3f&&after<.7f)waited[key]=waited.GetValueOrDefault(key)+1;
                    if(!inside||!body.Visible||Math.Abs(before-after)>.5f)continue;
                    if(before>.3f&&after<=.3f){inward++;crossed.Add($"{body.EntityId}@{tick} waited {waited.GetValueOrDefault(key)}");waited.Remove(key);}
                    if(before<=.3f&&after>.3f)outward++;
                }
                last[body.EntityId]=body.Position;
            }
        }
        foreach(var (door,guard) in Kept.Zip(guards))
            Assert.True(arena.PublicSnapshot().Single(b=>b.EntityId==guard).Position.Distance(Post(door))<.01f,"a guard left his post");
        output.WriteLine($"in {inward} out {outward}: {string.Join(", ",crossed.Take(20))}");
    }
}
