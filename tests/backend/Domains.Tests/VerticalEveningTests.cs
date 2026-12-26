using Maskyr.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Game.Maskyr.Domains.Tests;

// At the fifth minute the shops and some palaces shut for the night (#345).
public sealed class VerticalEveningTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreatePiazza();
    private readonly ITestOutputHelper output;
    public VerticalEveningTests(ITestOutputHelper output)=>this.output=output;

    private static IEnumerable<VerticalDoor> Locked=>District.Doors.Where(d=>d.LocksAtNight&&d.Floor<.05f);
    private static int Surface(VerticalDoor door)=>door.Floor<.01f?1:District.Surfaces.Single(s=>
        Math.Abs(s.Height-door.Floor)<.01f&&door.X>s.MinX&&door.X<s.MaxX&&door.Z>s.MinZ&&door.Z<s.MaxZ).Id;

    // The first player alone before a door, from the fifth minute on unless asked otherwise.
    private sealed class Visit
    {
        public readonly VerticalDoor Door;
        public readonly VerticalPracticeArena Arena;
        private int sequence;
        public Visit(VerticalDoor door,float outward,bool evening=true)
        {
            Door=door;
            var spawns=new[]{new SpatialSpawn(1,door.At(0,outward),Surface(door)),new SpatialSpawn(2,District.Roster.Spawns[2].Position),
                new SpatialSpawn(3,District.Roster.Spawns[4].Position),new SpatialSpawn(4,District.Roster.Spawns[6].Position)};
            Arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,3,spawns,Array.Empty<SpatialPoint>());
            if(evening)while(Arena.Tick<=VerticalCityProgram.EveningTick)Arena.Step();
        }
        public float Outside=>Door.Outward(Arena.PrivateFor(1).Position);
        public bool Open=>Arena.OpenDoors().Contains(Door.Id);
        // Toward 1 walks inward, -1 back out.
        public void Step(int toward=0,VerticalAction action=VerticalAction.None)
        {
            Assert.True(Arena.Submit(1,new VerticalIntent(++sequence,-Door.NormalX*toward,-Door.NormalZ*toward,false,action)));
            Arena.Step();
        }
        public void Walk(int ticks,int toward=1){for(int i=0;i<ticks;i++)Step(toward);}
    }

    [Fact]
    public void ShopsAndSomePalacesLockButGuardedPortalsNever()
    {
        Assert.All(District.Doors.Where(d=>d.Kind==DoorKind.Shop),d=>Assert.True(d.LocksAtNight));
        Assert.All(District.Doors.Where(d=>d.Kind is DoorKind.Guarded or DoorKind.Home or DoorKind.Hatch),d=>Assert.False(d.LocksAtNight));
        Assert.Contains(District.Doors,d=>d.Kind==DoorKind.House&&d.LocksAtNight);
        Assert.Contains(District.Doors,d=>d.Kind==DoorKind.House&&!d.LocksAtNight);
    }
    [Fact]
    public void ShopsStandOpenUntilTheFifthMinuteAndThenShut()
    {
        var shop=District.Doors.First(d=>d.Kind==DoorKind.Shop);
        var visit=new Visit(shop,2.5f,evening:false);
        while(visit.Arena.Tick<VerticalCityProgram.EveningTick-1)visit.Arena.Step();
        Assert.All(District.Doors.Where(d=>d.StandsOpen),d=>Assert.Contains(d.Id,visit.Arena.OpenDoors()));
        visit.Arena.Step();visit.Arena.Step();
        Assert.All(District.Doors.Where(d=>d.Kind==DoorKind.Shop),d=>Assert.DoesNotContain(d.Id,visit.Arena.OpenDoors()));
        Assert.All(District.Doors.Where(d=>d.Kind==DoorKind.Guarded),d=>Assert.Contains(d.Id,visit.Arena.OpenDoors()));
    }
    [Fact]
    public void ALockedDoorDoesNotOpenFromTheStreet()
    {
        foreach(var door in Locked)
        {
            var visit=new Visit(door,1.3f);
            visit.Walk(20);
            visit.Step(0,VerticalAction.Interact);visit.Step(0,VerticalAction.Pass);
            visit.Walk(30);
            Assert.False(visit.Open,$"door {door.Id} {door.Kind} opened");
            Assert.True(visit.Outside>.4f,$"door {door.Id} at {visit.Outside:0.00}");
        }
    }
    [Fact]
    public void FromInsideItOpensAndWhatIsLeftOpenLetsAnyoneIn()
    {
        foreach(var door in Locked)
        {
            var visit=new Visit(door,-1.2f);
            visit.Walk(2,-1);visit.Step(0,VerticalAction.Interact);
            Assert.True(visit.Open,$"door {door.Id} {door.Kind} did not open from inside at {visit.Outside:0.00}");
            visit.Walk(50,-1);
            Assert.True(visit.Outside>.8f,$"door {door.Id} at {visit.Outside:0.00}");
            Assert.True(visit.Open);
            visit.Walk(60);
            Assert.True(visit.Outside<-.5f,$"door {door.Id} could not walk back in: {visit.Outside:0.00}");
        }
    }
    [Fact]
    public void GoingThroughFromInsideShutsAndLocksBehind()
    {
        foreach(var door in Locked)
        {
            var visit=new Visit(door,-1.2f);
            visit.Walk(2,-1);visit.Step(0,VerticalAction.Pass);
            for(int tick=0;tick<90;tick++)visit.Step();
            Assert.True(visit.Outside>.7f,$"door {door.Id} at {visit.Outside:0.00}");
            Assert.False(visit.Open,$"door {door.Id} left open");
            visit.Step(1,VerticalAction.Interact);
            Assert.False(visit.Open);
        }
    }

    [Fact]
    public void NoCallLeadsSomebodyOutWhoCouldNotGetBackIn()
    {
        var roster=District.Roster;
        Assert.NotEmpty(roster.Sealed);
        int House(SpatialPoint p)=>Enumerable.Range(0,District.Buildings.Count).Where(i=>p.X>District.Buildings[i].MinX&&p.X<District.Buildings[i].MaxX&&
            p.Z>District.Buildings[i].MinZ&&p.Z<District.Buildings[i].MaxZ).DefaultIfEmpty(-1).First();
        for(int seed=1;seed<=200;seed++)
            foreach(var happening in VerticalCityProgram.Draw(roster,seed).Where(e=>e.End>VerticalCityProgram.EveningTick-VerticalCityProgram.HomeLead))
                foreach(var errand in happening.Errands.Where(e=>roster.Sealed.Contains(e.Ordinal)))
                    Assert.All(errand.Stops,stop=>Assert.Equal(House(roster.Civilians[errand.Ordinal]),House(stop)));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(23)]
    public void NoTownsfolkOpenALockedDoorFromTheStreetAndTheLockedHousesFillUp(int seed)
    {
        var roster=District.Roster;
        var spawns=new[]{new SpatialSpawn(1,roster.Spawns[0].Position),new SpatialSpawn(2,roster.Spawns[2].Position),
            new SpatialSpawn(3,roster.Spawns[4].Position),new SpatialSpawn(4,roster.Spawns[6].Position)};
        var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,seed,spawns,
            roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8);
        int House(SpatialPoint p)=>Enumerable.Range(0,District.Buildings.Count).Where(i=>p.X>District.Buildings[i].MinX&&p.X<District.Buildings[i].MaxX&&
            p.Z>District.Buildings[i].MinZ&&p.Z<District.Buildings[i].MaxZ).DefaultIfEmpty(-1).First();
        var sealed_=Enumerable.Range(0,District.Buildings.Count).Where(i=>District.Doors.Where(d=>!d.IsHatch&&d.Floor<.05f&&
            House(d.At(0,-1))==i).ToArray() is {Length:>0} ways&&ways.All(d=>d.LocksAtNight)).ToHashSet();
        Assert.NotEmpty(sealed_);
        var bodies=arena.PublicSnapshot();
        var residents=roster.Rounds.Select(r=>roster.Civilians[r.Ordinal]).Where(p=>sealed_.Contains(House(p)))
            .Select(p=>(Id:bodies.Single(b=>b.Position.Distance(p)<.01f).EntityId,Home:House(p))).ToArray();
        var open=arena.OpenDoors().ToHashSet();var forced=new List<string>();
        while(!arena.Finished&&arena.Tick<14350)
        {
            arena.Step();
            var now=arena.OpenDoors().ToHashSet();
            if(arena.Tick>VerticalCityProgram.EveningTick+2)
                foreach(int id in now.Except(open))
                {
                    var door=District.Doors[id-1];
                    if(door.IsHatch||!door.LocksAtNight)continue;
                    // Somebody within reach on the inside opened it, however close another waits outside.
                    var near=arena.PublicSnapshot().Where(b=>b.Visible&&Math.Abs(b.Position.Height-door.Floor)<1&&
                        b.Position.Distance(new SpatialPoint(door.X,door.Z,door.Floor))<2).ToArray();
                    if(!near.Any(b=>door.Outward(b.Position)<0))
                        forced.Add($"{id}@{arena.Tick} from {near.Select(b=>door.Outward(b.Position)).DefaultIfEmpty(9).Max():0.00}");
                }
            open=now;
        }
        Assert.True(forced.Count==0,string.Join("; ",forced.Take(8)));
        var ended=arena.PublicSnapshot().ToDictionary(b=>b.EntityId);
        int home=residents.Count(r=>House(ended[r.Id].Position)==r.Home);
        output.WriteLine($"{home} of {residents.Length} behind locked doors are home");
        Assert.True(home>=residents.Length*9/10,$"only {home} of {residents.Length} got home");
    }
}
