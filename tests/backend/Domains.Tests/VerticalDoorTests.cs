using Maskyr.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Game.Maskyr.Domains.Tests;

// Doors that keep the weather and the neighbours out until somebody opens them (#344).
public sealed class VerticalDoorTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreatePiazza();
    private readonly ITestOutputHelper output;
    public VerticalDoorTests(ITestOutputHelper output)=>this.output=output;

    private static float Outward(VerticalDoor door,SpatialPoint p)=>(p.X-door.X)*door.NormalX+(p.Z-door.Z)*door.NormalZ;
    private static SpatialPoint At(VerticalDoor door,float along,float outward)=>
        new(door.X-door.NormalZ*along+door.NormalX*outward,door.Z+door.NormalX*along+door.NormalZ*outward,door.Floor);
    private static int Surface(VerticalDoor door)=>door.Floor<.01f?1:District.Surfaces.Single(s=>
        Math.Abs(s.Height-door.Floor)<.01f&&door.X>s.MinX&&door.X<s.MaxX&&door.Z>s.MinZ&&door.Z<s.MaxZ).Id;
    private static VerticalDoor Home=>District.Doors.First(d=>d.Kind==DoorKind.Home);
    private static VerticalDoor House=>District.Doors.First(d=>d.Kind==DoorKind.House);

    // The first player before a door, a second one wherever the test wants them.
    private sealed class Visit
    {
        public readonly VerticalDoor Door;
        private readonly VerticalPracticeArena arena;
        private readonly int[] sequence=new int[2];
        public Visit(VerticalDoor door,float out_=1.6f,float? other=null,float along=0)
        {
            Door=door;int surface=Surface(door);
            var spawns=new[]{new SpatialSpawn(1,At(door,along,out_),surface),
                other is {} o?new SpatialSpawn(2,At(door,0,o),surface):new SpatialSpawn(2,District.Roster.Spawns[2].Position),
                new SpatialSpawn(3,District.Roster.Spawns[4].Position),new SpatialSpawn(4,District.Roster.Spawns[6].Position)};
            arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,3,spawns,Array.Empty<SpatialPoint>());
        }
        public SpatialPoint Position(int slot=1)=>arena.PrivateFor(slot).Position;
        public float Outside(int slot=1)=>Outward(Door,Position(slot));
        public bool Open=>arena.OpenDoors().Contains(Door.Id);
        public int[] OpenIds()=>arena.OpenDoors();
        public bool Winding(int slot)=>arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(slot).EntityId).Windup;
        // Toward 1 walks inward, -1 back out.
        public void Step(int toward=0,VerticalAction action=VerticalAction.None,int slot=1)
        {
            float x=-Door.NormalX*toward,z=-Door.NormalZ*toward;
            Assert.True(arena.Submit(slot,new VerticalIntent(++sequence[slot-1],x,z,false,action,
                action==VerticalAction.Strike&&slot==1?arena.PrivateFor(2).EntityId:0)));
            arena.Step();
        }
        public void Walk(int ticks,int toward=1){for(int i=0;i<ticks;i++)Step(toward);}
    }

    [Fact]
    public void EveryStreetPortalAndEveryHomeHasADoor()
    {
        var openings=District.Piazza!.Openings.Where(o=>o.Kind is "entrance" or "front").ToArray();
        Assert.Equal(openings.Length,District.Doors.Count);
        Assert.Equal(10,District.Doors.Count(d=>d.Kind==DoorKind.Home));
        foreach(var door in District.Doors)
        {
            var opening=openings.Single(o=>Math.Abs(o.X-door.X)<.01f&&Math.Abs(o.Z-door.Z)<.21f&&Math.Abs(o.Height-door.Floor)<.01f||
                Math.Abs(o.X-door.X)<.21f&&Math.Abs(o.Z-door.Z)<.01f&&Math.Abs(o.Height-door.Floor)<.01f);
            Assert.Equal(opening.Width,door.Width,3);
            if(door.Kind!=DoorKind.Home)Assert.True(door.Width>=2.4f,$"portal {door.Id} is {door.Width}");
        }
        Assert.Equal(2,District.Doors.Count(d=>d.Kind==DoorKind.Guarded));
        Assert.Contains(District.Doors,d=>d.Kind==DoorKind.Shop);
        Assert.Contains(District.Doors,d=>d.Kind==DoorKind.House);
        // By day the shops and the guarded portals stand open; every other door is shut.
        var visit=new Visit(House);
        foreach(var door in District.Doors)
            Assert.True(door.StandsOpen==visit.OpenIds().Contains(door.Id),$"door {door.Id} {door.Kind}");
    }
    [Fact]
    public void AShutDoorStopsAWalkerUntilItIsOpened()
    {
        foreach(var door in District.Doors.Where(d=>!d.StandsOpen))
        {
            var visit=new Visit(door);
            visit.Walk(40);
            Assert.True(visit.Outside()>.4f,$"door {door.Id} {door.Kind} walked through to {visit.Outside():0.00}");
            Assert.False(visit.Open);
            visit.Step(0,VerticalAction.Interact);
            Assert.True(visit.Open,$"door {door.Id} did not open from {visit.Outside():0.00}");
            visit.Walk(40);
            Assert.True(visit.Outside()<-.6f,$"door {door.Id} {door.Kind} still outside at {visit.Outside():0.00}");
            Assert.True(visit.Open,"a door somebody leaves open stays open");
        }
    }
    [Fact]
    public void ADoorIsNeverShutOnABody()
    {
        var visit=new Visit(Home);
        visit.Walk(30);visit.Step(0,VerticalAction.Interact);
        // Into the doorway, and there shut it.
        for(int tick=0;tick<60&&visit.Outside()>.1f;tick++)visit.Step(1);
        visit.Step(0,VerticalAction.Interact);
        Assert.True(visit.Open);
        visit.Walk(12);visit.Walk(6,-1);visit.Step(0,VerticalAction.Interact);
        Assert.False(visit.Open,"shut from inside at "+visit.Outside());
    }
    [Theory]
    [InlineData(0f)]
    [InlineData(.5f)]
    public void OneMoveOpensPassesAndShuts(float along)
    {
        foreach(var door in District.Doors.Where(d=>!d.StandsOpen))
        {
            var visit=new Visit(door,1.3f,along:along);
            visit.Walk(2);
            visit.Step(0,VerticalAction.Pass);
            for(int tick=0;tick<90;tick++)visit.Step();
            Assert.True(visit.Outside()<-.7f,$"door {door.Id} {door.Kind} at {visit.Outside():0.00}");
            Assert.False(visit.Open,$"door {door.Id} left open");
        }
    }
    [Fact]
    public void NoBlowPassesAShutDoor()
    {
        var visit=new Visit(Home,.7f,other:-.7f);
        visit.Step(1);visit.Step(0,VerticalAction.Strike);visit.Step();
        Assert.False(visit.Winding(1));
        visit.Step(0,VerticalAction.Interact);
        for(int tick=0;tick<30;tick++)visit.Step();
        visit.Step(0,VerticalAction.Strike);
        Assert.True(visit.Winding(1));
    }
    [Fact]
    public void ShopsAndGuardedPortalsAreNeverShutByHandByDay()
    {
        foreach(var door in District.Doors.Where(d=>d.StandsOpen))
        {
            var visit=new Visit(door,1.2f);
            visit.Walk(2);visit.Step(0,VerticalAction.Interact);
            Assert.True(visit.Open,$"door {door.Id}");
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(23)]
    public void TownsfolkOpenTheirWayAndShutBehindThem(int seed)
    {
        var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,seed,District.Seats(seed),
            District.Roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8);
        var kept=District.Doors.Where(d=>!d.StandsOpen).ToArray();
        var alone=new int[District.Doors.Count+1];var used=new HashSet<int>();var was=new HashSet<int>();
        int openings=0,worst=0;
        for(int tick=0;tick<30*240;tick++)
        {
            arena.Step();
            var open=arena.OpenDoors().ToHashSet();
            var bodies=arena.PublicSnapshot();
            foreach(var door in kept)
            {
                if(!open.Contains(door.Id)){alone[door.Id]=0;continue;}
                if(!was.Contains(door.Id)){openings++;used.Add(door.Id);}
                bool near=bodies.Any(b=>b.Visible&&Math.Abs(b.Position.Height-door.Floor)<1&&
                    Math.Abs(Outward(door,b.Position))<1.6f&&Math.Abs((b.Position.Z-door.Z)*door.NormalX-(b.Position.X-door.X)*door.NormalZ)<door.Width/2+.6f);
                alone[door.Id]=near?0:alone[door.Id]+1;
                worst=Math.Max(worst,alone[door.Id]);
            }
            was=open;
        }
        output.WriteLine($"{openings} openings of {used.Count} doors, longest left open with nobody by {worst} ticks");
        Assert.True(openings>=4&&used.Count>=3,$"{openings} openings of {used.Count} doors");
        Assert.True(worst<=20,"left open "+worst);
    }
}
