using Maskyr.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalPiazzaTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreatePiazza();
    private static PiazzaPlan Plan=>District.Piazza!;
    private readonly ITestOutputHelper output;
    public VerticalPiazzaTests(ITestOutputHelper output)=>this.output=output;

    private static int Surface(int building,int floor)=>floor==0?1:100+building*10+floor;
    private static float FloorHeight(int surface)=>District.Surfaces.Single(s=>s.Id==surface).Height;
    private static bool Stands(int surface,SpatialPoint p)=>District.Map.Contains(surface,p)&&District.ClearForBody(p,p)&&
        SpatialBlockoutWorld.SupportsFootprint(District.Boxes,p);
    // Every place a body can walk to on one floor, from a starting point, inside a rectangle.
    private sealed class Reach
    {
        private readonly HashSet<(int,int)> seen=new();
        private const float Step=.25f;
        private readonly float height;
        public Reach(int surface,SpatialPoint start,float x0,float x1,float z0,float z1)
        {
            height=start.Height;
            var queue=new Queue<(int X,int Z)>();
            var first=((int)Math.Round(start.X/Step),(int)Math.Round(start.Z/Step));
            seen.Add(first);queue.Enqueue(first);
            while(queue.Count>0)
            {
                var c=queue.Dequeue();var from=At(c);
                foreach(var next in new[]{(c.X+1,c.Z),(c.X-1,c.Z),(c.X,c.Z+1),(c.X,c.Z-1)})
                {
                    if(seen.Contains(next))continue;
                    var to=At(next);
                    if(to.X<x0||to.X>x1||to.Z<z0||to.Z>z1||!District.ClearForBody(from,to)||!Stands(surface,to))continue;
                    seen.Add(next);queue.Enqueue(next);
                }
            }
        }
        private SpatialPoint At((int X,int Z) c)=>new(c.X*Step,c.Z*Step,height);
        public int Count=>seen.Count;
        public bool Near(float x,float z,float within=.5f)
        {
            int span=(int)Math.Ceiling(within/Step);
            int cx=(int)Math.Round(x/Step),cz=(int)Math.Round(z/Step);
            for(int i=-span;i<=span;i++)
                for(int j=-span;j<=span;j++)
                    if(seen.Contains((cx+i,cz+j))&&Math.Sqrt(Math.Pow((cx+i)*Step-x,2)+Math.Pow((cz+j)*Step-z,2))<=within)return true;
            return false;
        }
    }
    // The floor of one building: from outside its first entrance on the ground, from a stair landing above.
    private static Reach Floor(int building,int floor)
    {
        var b=PiazzaAtlas.Buildings[building];var mass=District.Buildings[building];
        SpatialPoint start;
        if(floor==b.Floors.Length)
        {
            var mine=District.Links.Concat(District.Pulleys.Select(p=>p.Ride)).First(l=>l.Kind==TraversalKind.Climb&&
                l.To==Surface(building,floor));
            start=mine.Exit;
        }
        else if(floor==0)
        {
            var door=Plan.Openings.First(o=>o.Building==building&&o.Floor==0&&o.Kind=="entrance");
            float cx=(mass.MinX+mass.MaxX)/2,cz=(mass.MinZ+mass.MaxZ)/2;
            start=door.AlongX?new SpatialPoint(door.X,door.Z+Math.Sign(door.Z-cz)*1.2f,0):new SpatialPoint(door.X+Math.Sign(door.X-cx)*1.2f,door.Z,0);
        }
        else
        {
            var flight=Plan.Flights.First(f=>f.Building==building&&f.Floor==floor-1);
            start=flight.Landing;
        }
        return new Reach(Surface(building,floor),start,mass.MinX-2.5f,mass.MaxX+2.5f,mass.MinZ-2.5f,mass.MaxZ+2.5f);
    }

    [Fact]
    public void TheQuarterIsTheAtlasSizeWithItsEightBuildings()
    {
        Assert.Equal(VerticalDistrict.IdPiazza,District.MapId);
        Assert.Equal(160,District.Map.Bounds.MaxX-District.Map.Bounds.MinX);
        Assert.Equal(128,District.Map.Bounds.MaxZ-District.Map.Bounds.MinZ);
        Assert.Equal(8,District.Buildings.Count);
        output.WriteLine($"boxes {District.Boxes.Count} surfaces {District.Surfaces.Count} links {District.Links.Count} edges {District.HangEdges.Count} furniture {Plan.Furniture.Count} spots {District.Activities.Count} movables {District.Movables.Count}");
        // Well within the native world's budget, which also carries the bodies.
        Assert.True(District.Boxes.Count<6500,"boxes "+District.Boxes.Count);
    }
    [Fact]
    public void EveryRoomOfEveryFloorIsReachedThroughItsDoorsAndStairs()
    {
        var closed=new List<string>();
        for(int building=0;building<8;building++)
            for(int floor=0;floor<PiazzaAtlas.Buildings[building].Floors.Length;floor++)
            {
                var reach=Floor(building,floor);
                // A stair room is crossed by its flights; their feet and heads are checked below.
                foreach(var room in Plan.Rooms.Where(r=>r.Building==building&&r.Floor==floor&&r.Use!=RoomUse.Stair))
                    // In a home the middle of the room is where the table and its stools stand.
                    if(!reach.Near(room.CentreX,room.CentreZ,room.Trade==HomeTrade.None?.8f:1.3f))
                        closed.Add($"{PiazzaAtlas.Buildings[building].Id}{floor}:{room.Cell} {room.Use}");
                foreach(var door in Plan.Openings.Where(o=>o.Building==building&&o.Floor==floor&&o.Bottom<=0))
                    if(!reach.Near(door.X,door.Z))closed.Add($"{PiazzaAtlas.Buildings[building].Id}{floor} {door.Kind} {door.X},{door.Z}");
                foreach(var flight in Plan.Flights.Where(f=>f.Building==building))
                {
                    if(flight.Floor==floor&&!reach.Near(flight.Bottom.X,flight.Bottom.Z,.3f))
                        closed.Add($"{PiazzaAtlas.Buildings[building].Id}{floor} foot of stair {flight.Cell}");
                    if(flight.Floor==floor-1&&!reach.Near(flight.Landing.X,flight.Landing.Z,.3f))
                        closed.Add($"{PiazzaAtlas.Buildings[building].Id}{floor} head of stair {flight.Cell}");
                }
            }
        Assert.True(closed.Count==0,string.Join("; ",closed));
    }
    private static TraversalBody Body(int surface,SpatialPoint at)
    {
        var world=new VerticalStairWorld(District,new SpatialBlockoutWorld(District));
        Assert.True(world.Register(1,at),$"cannot stand at {at.X},{at.Z},{at.Height}");
        return new TraversalBody(1,District.Map,world,surface,at,clear:District.ClearForBody);
    }
    private static void Finish(TraversalBody body)
    {
        for(int i=0;i<400&&body.State!=TraversalState.Grounded;i++)body.Step();
        Assert.Equal(TraversalState.Grounded,body.State);
    }
    private static void Take(TraversalLink link)
    {
        var body=Body(link.From,link.Entry);
        Assert.True(body.TryStart(link.Id),$"link {link.Id} {link.Kind} refused at {link.Entry.X},{link.Entry.Z}");
        Finish(body);
        Assert.True(body.SurfaceId==link.To&&body.Position.Distance(link.Exit)<.1f,
            $"link {link.Id} {link.Kind} ended on {body.SurfaceId} at {body.Position.X},{body.Position.Z},{body.Position.Height}");
    }
    [Fact]
    public void EveryStairGoesUpAndComesDown()
    {
        var stairs=District.Links.Where(l=>l.IsStair).ToArray();
        Assert.Equal(PiazzaAtlas.Buildings.Sum(b=>b.Floors.Length*b.Stairs.Length*2),stairs.Length);
        foreach(var link in stairs)Take(link);
    }
    [Fact]
    public void EveryOtherWayUpDownAndAcrossCanBeTaken()
    {
        foreach(var link in District.Links.Where(l=>!l.IsStair&&l.Kind!=TraversalKind.Door))Take(link);
        foreach(var b in District.Buildings)
            Assert.Contains(District.Links.Concat(District.Pulleys.Select(p=>p.Ride)),l=>l.Kind==TraversalKind.Climb&&!l.IsStair&&
                l.Exit.X>b.MinX&&l.Exit.X<b.MaxX&&l.Exit.Z>b.MinZ&&l.Exit.Z<b.MaxZ&&Math.Abs(l.Exit.Height-b.Height)<.01f);
    }
    [Fact]
    public void ThreeHoistsCarryToTheRoofs()
    {
        Assert.Equal(3,District.Pulleys.Count);
        foreach(var pulley in District.Pulleys)
        {
            var body=Body(pulley.Ride.From,pulley.Ride.Entry);
            Assert.True(body.TryRide(pulley.Ride));
            Finish(body);
            Assert.Equal(pulley.Ride.To,body.SurfaceId);
        }
    }
    // Walks straight toward a point, as a player holding a direction does.
    private static void Walk(TraversalBody body,float x,float z,string what)
    {
        for(int i=0;i<900;i++)
        {
            float dx=x-body.Position.X,dz=z-body.Position.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<.2f)return;
            Assert.True(body.TryDrive(dx/length,dz/length,false),$"{what}: stopped at {body.Position.X},{body.Position.Z},{body.Position.Height} on {body.SurfaceId}");
            Assert.Equal(TraversalState.Grounded,body.State);
        }
        Assert.Fail($"{what}: still at {body.Position.X},{body.Position.Z}");
    }
    [Fact]
    public void TheCoveredBridgesAreWalkedFromHouseToHouse()
    {
        foreach(var span in PiazzaAtlas.Bridges)
        {
            int from=Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id==span.From),to=Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id==span.To);
            float x=span.X0-80,north=64-span.Y0,south=64-span.Y1;
            var body=Body(Surface(from,1),new SpatialPoint(x,north+1.1f,span.Z0));
            Walk(body,x,south-1.1f,span.Id);
            Assert.Equal(Surface(to,1),body.SurfaceId);
            Walk(body,x,north+1.1f,span.Id);
            Assert.Equal(Surface(from,1),body.SurfaceId);
        }
    }
    [Fact]
    public void TheRoofLinksCrossFromRoofToRoof()
    {
        int Roof(char id){int i=Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id==id);return Surface(i,PiazzaAtlas.Buildings[i].Floors.Length);}
        void Cross(char from,char to)
        {
            var seen=new HashSet<int>{Roof(from)};var queue=new Queue<int>();queue.Enqueue(Roof(from));
            var roofs=new HashSet<int>(Enumerable.Range(0,8).Select(i=>Roof(PiazzaAtlas.Buildings[i].Id)));
            while(queue.Count>0)
            {
                int at=queue.Dequeue();
                foreach(var link in District.Links.Where(l=>l.From==at&&(l.Kind==TraversalKind.Door||l.Kind==TraversalKind.Jump)))
                    if(link.To!=1&&(link.To==Roof(to)||!roofs.Contains(link.To))&&seen.Add(link.To))queue.Enqueue(link.To);
            }
            Assert.True(seen.Contains(Roof(to)),$"{from} to {to}");
        }
        Cross('A','B');Cross('G','F');Cross('F','E');
        foreach(var jump in District.Links.Where(l=>l.Kind==TraversalKind.Jump))Take(jump);
        foreach(var way in District.Links.Where(l=>l.IsWalkway&&l.From>=400&&l.From<500||l.IsWalkway&&l.To>=400&&l.To<500))
        {
            var body=Body(way.From,way.Entry);
            Walk(body,way.Exit.X,way.Exit.Z,"walkway "+way.Id);
            Assert.Equal(way.To,body.SurfaceId);
        }
    }
    [Fact]
    public void EightSpawnsStandClearAndFarApart()
    {
        var spawns=District.Roster.Spawns;
        Assert.Equal(Enumerable.Range(1,8),spawns.Select(s=>s.Slot));
        foreach(var spawn in spawns)Assert.True(Stands(spawn.Surface,spawn.Position),"spawn "+spawn.Slot);
        foreach(var a in spawns)foreach(var b in spawns.Where(s=>s.Slot>a.Slot))Assert.True(a.Position.Distance(b.Position)>=20);
    }
    [Fact]
    public void RoomsAreFurnishedRatherThanEmpty()
    {
        var bare=new List<string>();
        for(int i=0;i<Plan.Rooms.Count;i++)
        {
            var room=Plan.Rooms[i];
            if(room.Use==RoomUse.Stair)continue;
            int pieces=Plan.Furniture.Count(f=>f.Room==i);
            if(pieces<(room.Use is RoomUse.Loggia or RoomUse.Balcony?2:5))
                bare.Add($"{PiazzaAtlas.Buildings[room.Building].Id}{room.Floor}:{room.Cell} {room.Use}={pieces}");
        }
        output.WriteLine(string.Join("; ",bare));
        Assert.True(bare.Count==0,string.Join("; ",bare));
        Assert.True(Plan.Furniture.Count(f=>f.Room>=0)>=Plan.Rooms.Count*8,"furniture "+Plan.Furniture.Count);
    }
    [Fact]
    public void TheCrowdMatchesTheAtlasCensus()
    {
        var roster=District.Roster;
        Assert.Equal(147,roster.Civilians.Length);
        Assert.Equal(147,roster.CivilianSurfaces.Length);
        var world=new SpatialBlockoutWorld(District);
        for(int i=0;i<147;i++)
        {
            Assert.True(Stands(roster.CivilianSurfaces[i],roster.Civilians[i]),"civilian "+i);
            Assert.True(world.Register(i+1,roster.Civilians[i]),"overlap "+i);
        }
        bool Inside(SpatialPoint p,VerticalBuilding b)=>p.X>b.MinX&&p.X<b.MaxX&&p.Z>b.MinZ&&p.Z<b.MaxZ;
        var indoors=District.Buildings.Select(b=>roster.Civilians.Count(p=>Inside(p,b))).ToArray();
        Assert.Equal(new[]{15,14,12,10,15,12,13,12},indoors);
    }
    [Fact]
    public void EveryStopOfADayCanBeWalkedTo()
    {
        var floors=new Dictionary<(int,int),Reach>();
        var streets=new Reach(1,District.Roster.Spawns[0].Position,-80,80,-64,64);
        var lost=new List<string>();
        foreach(var day in District.Roster.Rounds)
            foreach(var stop in day.Stops)
            {
                int building=-1;
                for(int i=0;i<8;i++)
                {
                    var b=District.Buildings[i];
                    if(stop.X>b.MinX&&stop.X<b.MaxX&&stop.Z>b.MinZ&&stop.Z<b.MaxZ)building=i;
                }
                bool found;
                if(building<0)found=streets.Near(stop.X,stop.Z,.6f);
                else
                {
                    var b=PiazzaAtlas.Buildings[building];
                    int floor=Enumerable.Range(0,b.Floors.Length+1).Single(f=>Math.Abs(FloorHeight(Surface(building,f))-stop.Height)<.05f||f==0&&stop.Height<.05f);
                    if(!floors.TryGetValue((building,floor),out var reach))floors.Add((building,floor),reach=Floor(building,floor));
                    found=reach.Near(stop.X,stop.Z,.6f);
                }
                if(!found)lost.Add($"{day.Ordinal} at {stop.X},{stop.Z},{stop.Height}");
            }
        Assert.True(lost.Count==0,lost.Count+": "+string.Join("; ",lost.Take(20)));
    }
    [Fact]
    public void EverySpawnOpensOntoTheStreets()
    {
        var streets=new Reach(1,District.Roster.Spawns[0].Position,-80,80,-64,64);
        foreach(var spawn in District.Roster.Spawns)Assert.True(streets.Near(spawn.Position.X,spawn.Position.Z),"spawn "+spawn.Slot);
        foreach(var door in Plan.Openings.Where(o=>o.Kind=="entrance"))Assert.True(streets.Near(door.X,door.Z),$"entrance {door.X},{door.Z}");
        foreach(var link in District.Links.Concat(District.Pulleys.Select(p=>p.Ride)).Where(l=>l.From==1&&l.Kind==TraversalKind.Climb&&!l.IsStair&&l.To!=1))
            if(link.Exit.Height>2)
            {
                bool indoor=District.Buildings.Any(b=>link.Entry.X>b.MinX&&link.Entry.X<b.MaxX&&link.Entry.Z>b.MinZ&&link.Entry.Z<b.MaxZ);
                if(!indoor)Assert.True(streets.Near(link.Entry.X,link.Entry.Z),$"foot of climb {link.Entry.X},{link.Entry.Z}");
            }
    }

    // Walls and stalls stand between most places: the computer must walk round them to be any opponent at all.
    [Fact]
    public void ComputerPlayersFindAPlayerWaitingAtTheEdgeOfTheQuarter()
    {
        var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,19,District.Seats(19),
            District.Roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8,soloTraining:true);
        for(int slot=2;slot<=4;slot++)arena.HandToComputer(slot);
        float nearest=float.MaxValue;
        for(int tick=0;tick<7200&&nearest>16;tick++)
        {
            arena.Step();
            var waiting=arena.PrivateFor(1).Position;
            for(int slot=2;slot<=4;slot++)nearest=Math.Min(nearest,waiting.Distance(arena.PrivateFor(slot).Position));
        }
        Assert.True(nearest<=16,$"No computer player came closer than {nearest:0} m.");
    }

    // The flights are narrower than the older ones: two townsfolk meeting on one must still get past.
    [Fact]
    public void NobodyStaysFrozenOnAStair()
    {
        var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,19,District.Seats(19),
            District.Roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8);
        var last=new Dictionary<int,SpatialPoint>();var still=new Dictionary<int,int>();
        for(int tick=1;tick<14400;tick++)
        {
            arena.Step();
            if(tick%30!=0)continue;
            foreach(var body in arena.PublicSnapshot())
            {
                var at=body.Position;
                bool frozen=body.Motion==TraversalState.Traversing&&last.TryGetValue(body.EntityId,out var before)&&
                    before.Distance(at)<.001f&&Math.Abs(before.Height-at.Height)<.001f;
                still[body.EntityId]=frozen?still[body.EntityId]+1:0;last[body.EntityId]=at;
                Assert.True(still[body.EntityId]<10,$"Frozen for ten seconds at {at.X:0.0}, {at.Z:0.0}, {at.Height:0.0} by tick {tick}.");
            }
        }
    }

    // Seat 1 stands at its own start and strikes its target, who is just in front.
    private static (VerticalPracticeArena Arena,int Victim,SpatialPoint Fell) Kill(int seed)
    {
        var at=District.Roster.Spawns[0].Position;
        VerticalPracticeArena Make(int victim)
        {
            var others=new Queue<SpatialPoint>(new[]{District.Roster.Spawns[2].Position,District.Roster.Spawns[4].Position,District.Roster.Spawns[6].Position});
            var spawns=Enumerable.Range(1,4).Select(slot=>new SpatialSpawn(slot,
                slot==1?at:slot==victim?new SpatialPoint(at.X,at.Z+1,0):others.Dequeue())).ToArray();
            return new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,seed,spawns,
                Array.Empty<SpatialPoint>(),soloTraining:true,trainingHumans:4);
        }
        // The appearances are 0 to 3 in seat order, so the target's look names its seat.
        int target=Make(2).PrivateFor(1).TargetAppearance+1;
        var arena=Make(target);
        for(int tick=1;tick<=60&&arena.PrivateFor(target).Alive;tick++)
        {
            arena.Submit(1,new VerticalIntent(tick,0,0,false,tick==2?VerticalAction.Strike:VerticalAction.None));
            arena.Step();
        }
        Assert.False(arena.PrivateFor(target).Alive,$"seed {seed}: the target survived");
        return (arena,target,arena.PrivateFor(target).Position);
    }
    private static SpatialPoint ComesBack(VerticalPracticeArena arena,int slot)
    {
        for(int tick=0;tick<200&&!arena.PrivateFor(slot).Alive;tick++)arena.Step();
        Assert.True(arena.PrivateFor(slot).Alive,"never came back");
        return arena.PrivateFor(slot).Position;
    }
    private static bool Indoors(SpatialPoint p)=>District.Buildings.Any(b=>p.X>b.MinX&&p.X<b.MaxX&&p.Z>b.MinZ&&p.Z<b.MaxZ);

    [Fact]
    public void WhoeverDiesComesBackAnywhereInTheQuarterAwayFromTheOthers()
    {
        var places=new List<SpatialPoint>();
        for(int seed=1;seed<=30;seed++)
        {
            var (arena,victim,fell)=Kill(seed);
            var back=ComesBack(arena,victim);
            Assert.True(back.Distance(fell)>8,$"seed {seed}: came back where they fell");
            foreach(var other in Enumerable.Range(1,4).Where(s=>s!=victim))
                Assert.True(back.Distance(arena.PrivateFor(other).Position)>=15,$"seed {seed}: came back beside seat {other}");
            Assert.True(District.ClearForBody(back,back)&&SpatialBlockoutWorld.SupportsFootprint(District.Boxes,back),$"seed {seed}: no floor at {back.X},{back.Z},{back.Height} clear {District.ClearForBody(back,back)} indoors {Indoors(back)}");
            places.Add(back);
        }
        Assert.True(places.Select(p=>((int)p.X/4,(int)p.Z/4,(int)p.Height)).Distinct().Count()>=20,"always the same places");
        Assert.Contains(places,p=>p.Height>2);
        Assert.Contains(places,Indoors);
        Assert.Contains(places,p=>p.Height<.05f&&!Indoors(p));
        var (again,slot,_)=Kill(7);
        Assert.Equal(places[6],ComesBack(again,slot));
    }

    [Fact]
    public void AComputerOpponentComesBackInTheStreets()
    {
        for(int seed=1;seed<=20;seed++)
        {
            var (arena,victim,fell)=Kill(seed);
            arena.HandToComputer(victim);
            var back=ComesBack(arena,victim);
            Assert.True(back.Distance(fell)>8,$"seed {seed}");
            Assert.True(back.Height<.05f,$"seed {seed}: a computer player cannot find its way down from {back.Height:0.0} m");
        }
    }

    [Fact]
    public void AWalkerComesBackElsewhereInTheStreetsAndAKeeperAtTheirPost()
    {
        var roster=District.Roster;
        var walker=roster.Rounds.First(r=>r.Ordinal%13*17>=60&&roster.CivilianSurfaces[r.Ordinal]==1&&!Indoors(roster.Civilians[r.Ordinal])&&
            !roster.Keepers.Any(k=>k.Ordinal==r.Ordinal)&&Stands(1,new SpatialPoint(roster.Civilians[r.Ordinal].X,roster.Civilians[r.Ordinal].Z-1,0)));
        var keeper=roster.Keepers.First(k=>Stands(1,new SpatialPoint(roster.Civilians[k.Ordinal].X,roster.Civilians[k.Ordinal].Z-1,0))&&
            !roster.Rounds.Any(r=>r.Ordinal==k.Ordinal));
        foreach(var (ordinal,moves) in new[]{(walker.Ordinal,true),(keeper.Ordinal,false)})
        {
            var post=roster.Civilians[ordinal];
            var spawns=new[]{new SpatialSpawn(1,new SpatialPoint(post.X,post.Z-1,0)),new SpatialSpawn(2,roster.Spawns[2].Position),
                new SpatialSpawn(3,roster.Spawns[4].Position),new SpatialSpawn(4,roster.Spawns[6].Position)};
            var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,5,spawns,
                roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8);
            VerticalPublicBody Townsperson(int id)=>arena.PublicSnapshot().Single(b=>b.EntityId==id);
            int id=arena.PublicSnapshot().Single(b=>b.Position.Distance(post)<.01f).EntityId;
            for(int tick=1;tick<=50&&Townsperson(id).Visible;tick++)
            {
                arena.Submit(1,new VerticalIntent(tick,0,0,false,tick==2?VerticalAction.Strike:VerticalAction.None,id));
                arena.Step();
            }
            Assert.False(Townsperson(id).Visible,$"townsperson {ordinal} survived");
            for(int tick=0;tick<200&&!Townsperson(id).Visible;tick++)arena.Step();
            var back=Townsperson(id).Position;
            if(!moves){Assert.True(back.Distance(post)<.05f,"a keeper left the post");continue;}
            Assert.True(back.Distance(post)>8&&back.Height<.05f,$"walker returned at {back.X:0},{back.Z:0},{back.Height:0}");
            float travelled=0;var last=back;
            for(int tick=0;tick<900;tick++)
            {
                arena.Step();
                if(tick%30!=0)continue;
                var p=Townsperson(id).Position;travelled+=p.Distance(last);last=p;
            }
            Assert.True(travelled>8,$"the walker only covered {travelled:0.0} m after coming back");
        }
    }

    [Fact]
    public void TheStairsOfAFloorAreAllJoinedOnFoot()
    {
        var ends=new List<(int Surface,SpatialPoint Point)>();
        foreach(var flight in District.Piazza!.Flights)
        {
            Assert.True(District.Map.TryLink(flight.Link,out var link));
            ends.Add((link!.From,link.Entry));ends.Add((link.To,link.Exit));
        }
        var cut=new List<string>();
        foreach(var floor in ends.Where(e=>e.Surface!=1).GroupBy(e=>e.Surface))
        {
            var grid=VerticalFloorGrid.For(District,floor.Key);
            foreach(var from in floor)foreach(var to in floor)
                if(from.Point.Distance(to.Point)>.1f&&grid.Path(from.Point,to.Point,null).Length==0)
                    cut.Add($"{floor.Key}: {from.Point.X:0.0},{from.Point.Z:0.0} to {to.Point.X:0.0},{to.Point.Z:0.0}");
        }
        output.WriteLine(string.Join("; ",cut));
        Assert.True(cut.Count==0,$"{cut.Count} ways cut: "+string.Join("; ",cut.Take(8)));
    }
    [Fact]
    public void AnyoneWalkingRoundsFindsTheirWayBackFromTheStreet()
    {
        var streets=VerticalGroundGrid.For(District).Streets(3).ToList();
        var random=new Random(1);
        var lost=new List<string>();
        foreach(var rounds in District.Roster.Rounds.Where(r=>!District.Roster.Keepers.Any(k=>k.Ordinal==r.Ordinal)))
        {
            var from=streets[random.Next(streets.Count)];
            var world=new SpatialBlockoutWorld(District);
            Assert.True(world.Register(1,from));
            var body=new TraversalBody(1,District.Map,world,1,from);
            var routine=new VerticalRoundsRoutine(District,rounds);
            bool back=false;
            for(int tick=0;tick<9000&&!back;tick++)
            {
                routine.Step(body);
                back=rounds.Stops.Any(s=>s.Distance(body.Position)<.15f);
            }
            if(!back)lost.Add($"{rounds.Ordinal} stopped at {body.Position.X:0.0},{body.Position.Z:0.0},{body.Position.Height:0.0}");
        }
        Assert.True(lost.Count==0,string.Join("; ",lost));
    }

    private static VerticalActivitySpot[] Seats()=>District.Activities.Where(a=>a.Kind==VerticalActivity.Sit).ToArray();
    private static bool SitsAt(SpatialPoint p,VerticalActivitySpot seat)=>p.Distance(seat.Stand)<.05f;
    private static bool TownsfolkAt(VerticalActivitySpot seat)=>District.Roster.Civilians.Any(p=>SitsAt(p,seat));
    // Those placed to sit for the whole match; a walker may also start on a bench and move on.
    private static bool SitterAt(VerticalActivitySpot seat)=>District.Roster.SceneMembers.Any(m=>SitsAt(District.Roster.Civilians[m.Ordinal],seat));

    [Fact]
    public void TownsfolkSitAboutTheQuarterAndLeaveRoomBesideThem()
    {
        var seats=Seats();
        var taken=seats.Where(SitterAt).ToArray();
        output.WriteLine($"seats {seats.Length} taken {taken.Length}");
        Assert.True(taken.Length>=24,$"only {taken.Length} townsfolk sit");
        // Beside somebody seated there is a free place on the same piece.
        var beside=taken.Where(t=>seats.Any(s=>!TownsfolkAt(s)&&s.Surface==t.Surface&&s.Stand.Distance(t.Stand)<1f)).ToArray();
        Assert.True(beside.Length>=12,$"only {beside.Length} with room beside them");
        Assert.True(beside.Any(t=>t.Surface==1),"nobody to join at street level");
        foreach(var seat in taken)
        {
            int ordinal=Array.FindIndex(District.Roster.Civilians,p=>SitsAt(p,seat));
            var sitter=District.Roster.SceneMembers.Single(m=>m.Ordinal==ordinal);
            Assert.True(sitter.FacingX*seat.FaceX+sitter.FacingZ*seat.FaceZ>.99f,"a sitter faces the wall");
        }
    }

    [Fact]
    public void TownsfolkSitTogetherSoThereIsTalkToJoin()
    {
        var sat=Seats().Where(SitterAt).ToArray();
        // Two on one piece: side by side and looking the same way.
        var pairs=(from a in sat from b in sat
            where a.Surface==b.Surface&&a.Stand.Distance(b.Stand) is >0.1f and <1f&&a.FaceX==b.FaceX&&a.FaceZ==b.FaceZ&&
                (a.Stand.X<b.Stand.X||a.Stand.X==b.Stand.X&&a.Stand.Z<b.Stand.Z)
            select a).ToArray();
        output.WriteLine($"sitting {sat.Length} pairs {pairs.Length}");
        Assert.True(pairs.Length>=14,$"only {pairs.Length} pairs talk");
        Assert.Contains(pairs,p=>p.Surface==1);
        // Most of the household is still up and about.
        Assert.InRange(sat.Length,28,64);
    }

    // Those out in the street going the same way side by side, as anybody can see.
    private static int[] Abreast(VerticalPublicBody[] bodies)
    {
        var afoot=bodies.Where(b=>b.Visible&&b.Position.Height<.05f&&b.Speed>.4f).ToArray();
        return afoot.Where(a=>afoot.Any(b=>b.EntityId!=a.EntityId&&a.Position.Distance(b.Position)<2.4f&&
            a.FacingX*b.FacingX+a.FacingZ*b.FacingZ>.8f)).Select(a=>a.EntityId).ToArray();
    }

    [Fact]
    public void CompaniesFormInTheStreetsWalkTogetherAndPartAgain()
    {
        // One morning alone swings between three and five and a half by the seed: judge several of them.
        var counts=new List<int>();
        foreach(int seed in Enumerable.Range(1,8))
        {
            var arena=Town(District.Roster.Spawns[0].Position,seed);var walked=new HashSet<int>();
            for(int tick=1;tick<=5400;tick++)
            {
                arena.Step();
                if(tick%30!=0)continue;
                var together=Abreast(arena.PublicSnapshot());counts.Add(together.Length);walked.UnionWith(together);
            }
            Assert.True(walked.Count>=24,$"only {walked.Count} ever walked in company");
        }
        output.WriteLine($"abreast {counts.Average():0.0}");
        Assert.True(counts.Average()>=3.6,$"only {counts.Average():0.0} walk in company");
    }

    [Fact]
    public void APlayerFallsInWithATownsmanOnHisRoundAndWalksAlong()
    {
        var roster=District.Roster;
        SpatialPoint Beside(SpatialPoint p)=>new[]{(1.2f,0f),(-1.2f,0f),(0f,1.2f),(0f,-1.2f)}
            .Select(d=>new SpatialPoint(p.X+d.Item1,p.Z+d.Item2,0))
            .FirstOrDefault(q=>Stands(1,q)&&roster.Civilians.All(c=>c.Distance(q)>.9f||Math.Abs(c.Height)>1));
        var shopper=roster.Sociable.First(o=>Beside(roster.Civilians[o]).Distance(roster.Civilians[o])<2);
        var post=roster.Civilians[shopper];var first=Beside(post);
        var arena=Town(first);
        int id=arena.PublicSnapshot().Single(b=>b.Position.Distance(post)<.01f).EntityId;
        int sequence=0;bool joined=false;float farthest=0;
        arena.Submit(1,new VerticalIntent(++sequence,0,0,false,VerticalAction.Social,id));
        for(int tick=0;tick<1500;tick++)
        {
            arena.Step();
            var own=arena.PrivateFor(1);
            if(own.Social){joined=true;farthest=Math.Max(farthest,own.Position.Distance(first));}
            arena.Submit(1,new VerticalIntent(++sequence,0,0,false));
        }
        Assert.True(joined,"the townsman would not have company");
        Assert.True(farthest>2,$"only walked {farthest:0.0} m together");
    }

    private static readonly int Tintori=Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id=='F');
    private static readonly HomeTrade[] Trades=Enum.GetValues<HomeTrade>().Where(t=>t!=HomeTrade.None).ToArray();
    private static bool Thieves(HomeTrade trade)=>trade is HomeTrade.Cutpurse or HomeTrade.Burglar;
    private static bool Within(PiazzaRoom room,float x,float z,float margin=0)=>
        x>room.MinX-margin&&x<room.MaxX+margin&&z>room.MinZ-margin&&z<room.MaxZ+margin;
    // The trade of the home a place lies in, if any.
    private static HomeTrade HomeAt(SpatialPoint p)=>Plan.Rooms.Where(r=>r.Trade!=HomeTrade.None&&
        Math.Abs(r.Height-p.Height)<.1f&&Within(r,p.X,p.Z)).Select(r=>r.Trade).FirstOrDefault();
    private static string[] Kinds(HomeTrade trade)=>Enumerable.Range(0,Plan.Rooms.Count).Where(i=>Plan.Rooms[i].Trade==trade)
        .SelectMany(i=>Plan.Furniture.Where(f=>f.Room==i).Select(f=>f.Kind)).ToArray();

    [Fact]
    public void TheTenementIsDividedIntoSmallHomesOfThreeRoomsOffANarrowCorridor()
    {
        Assert.Equal(10,Trades.Length);
        var doors=Plan.Openings.Where(o=>o.Building==Tintori&&o.Floor==1&&o.Bottom<=0).ToArray();
        var landing=Plan.Rooms.Where(r=>r.Building==Tintori&&r.Floor==1&&r.Use==RoomUse.Landing).ToArray();
        foreach(var trade in Trades)
        {
            var rooms=Plan.Rooms.Where(r=>r.Trade==trade).OrderBy(r=>r.Use).ToArray();
            Assert.Equal(new[]{RoomUse.Dwelling,RoomUse.Chamber,RoomUse.Workroom},rooms.Select(r=>r.Use));
            Assert.All(rooms,r=>Assert.Equal((Tintori,1),(r.Building,r.Floor)));
            Assert.All(rooms,r=>Assert.InRange((r.MaxX-r.MinX)*(r.MaxZ-r.MinZ),10f,32f));
            // One behind the other: the front door gives on the room of the trade, that on the camera, that on
            // the sala, where the household cooks by its balcony.
            int[] Through(PiazzaRoom r)=>Enumerable.Range(0,doors.Length).Where(i=>Within(r,doors[i].X,doors[i].Z,.25f)).ToArray();
            var sala=Through(rooms[0]);var camera=Through(rooms[1]);var work=Through(rooms[2]);
            Assert.True(work.Length==2&&sala.Length==2&&camera.Length==2,$"{trade}: {work.Length}, {sala.Length}, {camera.Length} doorways");
            var balcony=sala.Single(i=>doors[i].Kind=="balcony");
            int last=sala.Single(i=>i!=balcony);
            Assert.Contains(last,camera);
            int between=camera.Single(i=>i!=last);
            Assert.Contains(between,work);
            var front=doors[work.Single(i=>i!=between)];
            // Out of the front door is the common corridor.
            float outZ=front.Z+Math.Sign(front.Z-(rooms[2].MinZ+rooms[2].MaxZ)/2)*.8f;
            Assert.Contains(landing,r=>Within(r,front.X,outZ));
        }
        // The common floor is a narrow corridor, not a hall: the homes take the house.
        float floorSpace(IEnumerable<PiazzaRoom> rooms)=>rooms.Sum(r=>(r.MaxX-r.MinX)*(r.MaxZ-r.MinZ));
        var homes=Plan.Rooms.Where(r=>r.Trade!=HomeTrade.None).ToArray();
        Assert.True(floorSpace(homes)>floorSpace(landing)*3,$"homes {floorSpace(homes):0}, landing {floorSpace(landing):0}");
        // No home shares floor with another, nor with the corridor.
        foreach(var a in homes)foreach(var b in homes.Concat(landing))
            if(a.Trade!=b.Trade)Assert.False(a.MinX<b.MaxX&&b.MinX<a.MaxX&&a.MinZ<b.MaxZ&&b.MinZ<a.MaxZ,$"{a.Trade} {a.Use} overlaps {b.Trade} {b.Use}");
    }

    [Fact]
    public void EveryRoomOfEveryHomeCanBeWalkedInto()
    {
        var reach=Floor(Tintori,1);var grid=VerticalFloorGrid.For(District,Surface(Tintori,1));
        var landing=Plan.Flights.First(f=>f.Building==Tintori&&f.Floor==0).Landing;
        var closed=new List<string>();
        Assert.Equal(30,Plan.Rooms.Count(r=>r.Trade!=HomeTrade.None));
        foreach(var room in Plan.Rooms.Where(r=>r.Trade!=HomeTrade.None))
        {
            var places=Plan.Walkable.Where(w=>w.Surface==room.Surface&&Within(room,w.Point.X,w.Point.Z)).Select(w=>w.Point).ToArray();
            if(places.Length==0||!places.Any(p=>reach.Near(p.X,p.Z))||!places.Any(p=>grid.Path(landing,p,null).Length>0))
                closed.Add($"{room.Trade} {room.Use}");
        }
        Assert.True(closed.Count==0,string.Join("; ",closed));
    }

    [Fact]
    public void EveryHomeIsCrowdedWithTheThingsOfItsTrade()
    {
        // What the room of the trade must hold, and what the rest of the home must.
        var needed=new Dictionary<HomeTrade,(string[] Work,string[] Home)>
        {
            {HomeTrade.Baker,(new[]{"madia","bread_rack","peels","sacks"},new[]{"bed"})},
            {HomeTrade.Weaver,(new[]{"loom","wool_basket","skeins"},new[]{"bed"})},
            {HomeTrade.Spinner,(new[]{"spinning_wheel","wool_basket"},new[]{"prie_dieu","cot"})},
            {HomeTrade.Dyer,(new[]{"cauldron","dye_jars","skeins"},new[]{"bed"})},
            {HomeTrade.Porter,(new[]{"porter_gear","sacks"},new[]{"cradle","cot","bed"})},
            {HomeTrade.Carpenter,(new[]{"workbench","planks"},new[]{"bed"})},
            {HomeTrade.Washerwoman,(new[]{"washtub","linen_basket","lye_jar","drying_rack"},new[]{"cot"})},
            {HomeTrade.Cobbler,(new[]{"cobbler_bench","lasts","hides"},new[]{"bed"})},
            {HomeTrade.Cutpurse,(new[]{"disguises","loot_heap"},new[]{"loot_table","safe","cot"})},
            {HomeTrade.Burglar,(new[]{"rope_coils","loot_heap"},new[]{"loot_table","safe","cot"})}
        };
        Assert.Equal(Trades,needed.Keys.OrderBy(t=>t));
        var short_=new List<string>();
        foreach(var trade in Trades)
        {
            string[] In(RoomUse use)=>Enumerable.Range(0,Plan.Rooms.Count).Where(i=>Plan.Rooms[i].Trade==trade&&Plan.Rooms[i].Use==use)
                .SelectMany(i=>Plan.Furniture.Where(f=>f.Room==i).Select(f=>f.Kind)).ToArray();
            var work=In(RoomUse.Workroom);var sala=In(RoomUse.Dwelling);var camera=In(RoomUse.Chamber);
            output.WriteLine($"{trade}: {string.Join(",",work)} | {string.Join(",",sala)} | {string.Join(",",camera)}");
            var missing=needed[trade].Work.Except(work).Concat(needed[trade].Home.Except(sala.Concat(camera)))
                .Concat(new[]{"cooking_hearth"}.Except(sala)).ToArray();
            if(missing.Length>0)short_.Add($"{trade} lacks {string.Join(",",missing)}");
            foreach(var (use,pieces) in new[]{(RoomUse.Workroom,work),(RoomUse.Dwelling,sala),(RoomUse.Chamber,camera)})
                if(pieces.Length<5)short_.Add($"{trade} {use} holds only {pieces.Length}");
            // A strongbox is where a thief puts the takings; honest neighbours lock a chest.
            var all=work.Concat(sala).Concat(camera).ToArray();
            Assert.Equal(Thieves(trade),all.Contains("safe"));
            Assert.True(Thieves(trade)||!all.Contains("loot_heap"),$"{trade} hoards loot");
        }
        Assert.True(short_.Count==0,string.Join("; ",short_));
    }

    [Fact]
    public void NobodyMakesThemselvesAtHomeInAnotherHouseholdsRooms()
    {
        var roster=District.Roster;
        var thieves=roster.Thieves.Select(t=>t.Ordinal).ToHashSet();
        var lived=new HashSet<HomeTrade>();
        foreach(var day in roster.Rounds.Where(r=>!thieves.Contains(r.Ordinal)))
        {
            var homes=day.Stops.Append(roster.Civilians[day.Ordinal]).Concat(day.Night is SpatialPoint bed?new[]{bed}:Array.Empty<SpatialPoint>())
                .Select(HomeAt).Where(t=>t!=HomeTrade.None).Distinct().ToArray();
            Assert.True(homes.Length<=1,$"{day.Ordinal} goes into the homes of {string.Join(" and ",homes)}");
            Assert.DoesNotContain(homes,Thieves);
            lived.UnionWith(homes);
        }
        foreach(var member in roster.SceneMembers)
        {
            var home=HomeAt(roster.Civilians[member.Ordinal]);
            Assert.False(Thieves(home),$"{member.Ordinal} stays in a thief's home");
            if(home!=HomeTrade.None)lived.Add(home);
        }
        output.WriteLine("lived in: "+string.Join(", ",lived));
        Assert.True(lived.Count>=6,$"only {lived.Count} homes are lived in by day");
    }

    [Fact]
    public void EveryMatchHasItsThefts()
    {
        var thieves=District.Roster.Thieves;
        Assert.Equal(2,thieves.Length);
        for(int seed=1;seed<=12;seed++)
        {
            var thefts=VerticalCityProgram.Draw(District.Roster,seed).Where(e=>e.Kind=="theft").ToArray();
            Assert.Equal(2,thefts.Length);
            Assert.All(thieves,t=>Assert.Contains(thefts,e=>e.At.Distance(t.Mark)<.01f));
            // The cry comes first.
            Assert.All(thefts,e=>Assert.Equal(0,e.Lines[0]));
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(11)]
    public void AThiefRunsOverTheRoofsAndPutsTheTakingsAway(int seed)
    {
        var roster=District.Roster;
        var arena=Town(roster.Spawns[0].Position,seed);
        var start=arena.PublicSnapshot();
        var thefts=VerticalCityProgram.Draw(roster,seed).Where(e=>e.Kind=="theft").ToArray();
        var jobs=roster.Thieves.Select(t=>(Thief:t,Id:start.Single(b=>b.Position.Distance(roster.Civilians[t.Ordinal])<.01f).EntityId,
            Begins:thefts.Single(e=>e.At.Distance(t.Mark)<.01f).Start)).ToArray();
        var fastest=new float[jobs.Length];var highest=new float[jobs.Length];var stowed=new int[jobs.Length];
        var hoisted=new bool[jobs.Length];
        VerticalPublicBody[] last=start;
        for(int tick=1;tick<VerticalCityProgram.EndTick-1;tick++)
        {
            arena.Step();
            last=arena.PublicSnapshot();
            for(int i=0;i<jobs.Length;i++)
            {
                var b=last.Single(o=>o.EntityId==jobs[i].Id);
                if(tick<jobs[i].Begins)continue;
                if(b.Position.Height<.05f)fastest[i]=Math.Max(fastest[i],b.Speed);
                // Part way up, straight under the beam of a hoist.
                hoisted[i]|=b.Position.Height is >1 and <7&&District.Pulleys.Any(p=>
                    Math.Abs(p.Ride.Entry.X-b.Position.X)<.3f&&Math.Abs(p.Ride.Entry.Z-b.Position.Z)<.3f);
                highest[i]=Math.Max(highest[i],b.Position.Height);
                if(stowed[i]==0&&b.Position.Distance(jobs[i].Thief.Safe)<.15f&&Math.Abs(b.Position.Height-jobs[i].Thief.Safe.Height)<.1f)stowed[i]=tick;
            }
        }
        var house=District.Buildings[Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id=='F')];
        for(int i=0;i<jobs.Length;i++)
        {
            var end=last.Single(o=>o.EntityId==jobs[i].Id).Position;
            output.WriteLine($"thief {i}: from {jobs[i].Begins} fastest {fastest[i]:0.0} highest {highest[i]:0.0} stowed {stowed[i]} end {end.X:0.0},{end.Z:0.0},{end.Height:0.0}");
            Assert.True(fastest[i]>4.5f,$"thief {i} only walked, {fastest[i]:0.0} m/s");
            Assert.True(highest[i]>8,$"thief {i} never reached a roof");
            Assert.Equal(jobs[i].Thief.Hoist,hoisted[i]);
            Assert.True(stowed[i]>0&&stowed[i]-jobs[i].Begins<90*30,$"thief {i} did not put the takings away in time: {stowed[i]}");
            Assert.True(end.X>house.MinX&&end.X<house.MaxX&&end.Z>house.MinZ&&end.Z<house.MaxZ&&end.Height>3,$"thief {i} did not stay home");
            Assert.True(Thieves(HomeAt(jobs[i].Thief.Safe)),$"thief {i} keeps the takings in an honest home");
            Assert.Equal(HomeAt(jobs[i].Thief.Safe),HomeAt(end));
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(11)]
    public void TownsfolkFetchAndCarryThingsAsPlayersDo(int seed)
    {
        var roster=District.Roster;
        var spawns=Enumerable.Range(1,4).Select(s=>new SpatialSpawn(s,roster.Spawns[(s-1)*2].Position)).ToArray();
        var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,seed,spawns,
            roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8,soloTraining:true,trainingHumans:4);
        var people=Enumerable.Range(1,4).Select(s=>arena.PrivateFor(s).EntityId).ToHashSet();
        VerticalMovable[] Held()=>arena.PublicMovables().Where(m=>m.State==MovableState.Carried).ToArray();
        Assert.True(Held().Length>=3,$"{Held().Length} things in hand as the match opens.");
        var carriers=new HashSet<int>();
        var carried=new HashSet<int>();
        var walking=new HashSet<int>();
        int fewest=int.MaxValue;
        for(int tick=1;tick<=5400;tick++)
        {
            arena.Step();
            if(tick%30!=0)continue;
            var held=Held();
            fewest=Math.Min(fewest,held.Length);
            var bodies=arena.PublicSnapshot().ToDictionary(b=>b.EntityId);
            foreach(var m in held)
            {
                Assert.DoesNotContain(m.Holder,people);
                carriers.Add(m.Holder);carried.Add(m.Id);
                if(bodies[m.Holder].Speed>.3f)walking.Add(m.Holder);
                // The weight slows them as it slows a player.
                Assert.InRange(bodies[m.Holder].Speed,0,TraversalBody.WalkSpeed*VerticalMovables.CarryScale(m.Kind)+.05f);
            }
        }
        var moved=arena.PublicMovables().Count(m=>m.State==MovableState.Resting&&m.Position.Distance(m.Home)>8);
        Assert.True(carriers.Count>=6,$"{carriers.Count} townsfolk carried something.");
        Assert.True(walking.Count>=5,$"{walking.Count} walked with it.");
        // Between 9 and 16 over matches 1 to 16, as the city calls the carriers away more or less.
        Assert.True(carried.Count>=9,$"{carried.Count} things were carried.");
        Assert.True(moved>=4,$"{moved} things were left somewhere else.");
        Assert.True(fewest>=1,"Nobody was carrying anything for a while.");
    }

    private static VerticalPracticeArena Town(SpatialPoint first,int seed=3,int surface=1)
    {
        var roster=District.Roster;
        var spawns=new[]{new SpatialSpawn(1,first,surface),new SpatialSpawn(2,roster.Spawns[2].Position),
            new SpatialSpawn(3,roster.Spawns[4].Position),new SpatialSpawn(4,roster.Spawns[6].Position)};
        return new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,seed,spawns,
            roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8);
    }
    private static void Run(VerticalPracticeArena arena,int ticks,ref int sequence,float x=0,float z=0,VerticalAction first=VerticalAction.None)
    {
        for(int i=0;i<ticks;i++)
        {
            arena.Submit(1,new VerticalIntent(++sequence,x,z,false,i==0?first:VerticalAction.None));
            arena.Step();
        }
    }
    // A free seat at street level with a clear step in front of it.
    private static IEnumerable<(VerticalActivitySpot Seat,SpatialPoint Before)> FreeSeats(bool besideSomeone)
    {
        var seats=Seats();
        foreach(var seat in seats.Where(s=>s.Surface==1&&!TownsfolkAt(s)))
        {
            if(besideSomeone&&!seats.Any(o=>TownsfolkAt(o)&&o.Surface==1&&o.Stand.Distance(seat.Stand)<1f))continue;
            var before=new SpatialPoint(seat.Stand.X+seat.FaceX*.8f,seat.Stand.Z+seat.FaceZ*.8f,0);
            if(Stands(1,before)&&District.ClearForBody(before,seat.Stand)&&
               District.Roster.Civilians.All(p=>p.Distance(before)>.9f))yield return (seat,before);
        }
    }

    [Fact]
    public void APlayerSitsDownBesideThemAndGetsUpAgain()
    {
        var (seat,before)=FreeSeats(true).First();
        var arena=Town(before);int sequence=0;
        Run(arena,60,ref sequence,first:VerticalAction.Interact);
        var me=arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(1).EntityId);
        Assert.True(SitsAt(me.Position,seat),$"not on the seat: {me.Position.Distance(seat.Stand):0.00} m away");
        Assert.True(me.FacingX*seat.FaceX+me.FacingZ*seat.FaceZ>.99f,"facing the wall");
        Assert.True(me.Speed<.01f);
        // Sitting on, undisturbed, then up with the same key.
        Run(arena,200,ref sequence);
        Assert.True(SitsAt(arena.PrivateFor(1).Position,seat),"did not stay seated");
        Run(arena,45,ref sequence,first:VerticalAction.Interact);
        Assert.True(arena.PrivateFor(1).Position.Distance(seat.Stand)>.3f,"still on the seat");
    }

    [Fact]
    public void ThePlayerLeavesASeatByWalkingOffAndCannotTakeSomebodyElses()
    {
        var (seat,before)=FreeSeats(false).First();
        var arena=Town(before);int sequence=0;
        Run(arena,60,ref sequence,first:VerticalAction.Interact);
        Assert.True(SitsAt(arena.PrivateFor(1).Position,seat));
        Run(arena,30,ref sequence,seat.FaceX,seat.FaceZ);
        Assert.True(arena.PrivateFor(1).Position.Distance(seat.Stand)>.6f,"could not walk off");

        var taken=Seats().Where(s=>s.Surface==1&&TownsfolkAt(s)).First(s=>
        {
            var at=new SpatialPoint(s.Stand.X+s.FaceX*.85f,s.Stand.Z+s.FaceZ*.85f,0);
            return Stands(1,at)&&District.Roster.Civilians.All(p=>p.Distance(at)>.8f)&&
                Seats().Where(o=>!TownsfolkAt(o)).All(o=>o.Stand.Distance(at)>1.5f);
        });
        var front=new SpatialPoint(taken.Stand.X+taken.FaceX*.85f,taken.Stand.Z+taken.FaceZ*.85f,0);
        arena=Town(front);sequence=0;
        Run(arena,60,ref sequence,first:VerticalAction.Interact);
        Assert.True(arena.PrivateFor(1).Position.Distance(front)<.05f,"moved onto an occupied seat");
    }

    [Fact]
    public void SeatedTownsfolkStayPut()
    {
        var arena=Town(District.Roster.Spawns[0].Position);
        var seats=Seats().Where(SitterAt).ToArray();
        for(int tick=0;tick<900;tick++)arena.Step();
        var bodies=arena.PublicSnapshot();
        var left=seats.Count(s=>!bodies.Any(b=>SitsAt(b.Position,s)&&b.FacingX*s.FaceX+b.FacingZ*s.FaceZ>.99f&&b.Speed<.01f));
        Assert.True(left==0,$"{left} of {seats.Length} left their seats");
    }

    [Fact]
    public void TownsfolkOnTheirRoundsSitForAWhileAndGetUpAgain()
    {
        // Otherwise whoever got up from a seat could only be a player.
        var arena=Town(District.Roster.Spawns[0].Position);
        var seats=Seats().Where(s=>!SitterAt(s)).ToArray();
        var sat=new HashSet<int>();var rose=new HashSet<int>();
        for(int tick=0;tick<3600;tick++)
        {
            arena.Step();
            if(tick%15!=0)continue;
            foreach(var b in arena.PublicSnapshot())
            {
                bool sits=b.Speed<.01f&&seats.Any(s=>b.Position.Distance(s.Stand)<=.12f&&
                    Math.Abs(b.Position.Height-s.Stand.Height)<.2f&&b.FacingX*s.FaceX+b.FacingZ*s.FaceZ>.95f);
                if(sits)sat.Add(b.EntityId);
                else if(b.Speed>.1f&&sat.Contains(b.EntityId))rose.Add(b.EntityId);
            }
        }
        output.WriteLine($"sat {sat.Count} rose {rose.Count}");
        Assert.True(rose.Count>=8,$"only {rose.Count} got up from a seat ({sat.Count} sat)");
    }

    private static VerticalActivitySpot[] Beds()=>District.Activities.Where(a=>a.Kind==VerticalActivity.Sleep).ToArray();
    // A body lying down is left standing beside its bed, looking away from it.
    private static bool RestsAt(VerticalPublicBody b,VerticalActivitySpot bed)=>b.Speed<.01f&&b.Position.Distance(bed.Stand)<=.12f&&
        Math.Abs(b.Position.Height-bed.Stand.Height)<.2f&&b.FacingX*bed.FaceX+b.FacingZ*bed.FaceZ>.95f;
    private static int[] InBed(VerticalPracticeArena arena)
    {
        var beds=Beds();
        return arena.PublicSnapshot().Where(b=>beds.Any(bed=>RestsAt(b,bed))).Select(b=>b.EntityId).ToArray();
    }

    [Fact]
    public void BedsHaveRoomToLieAndDoubleBedsTakeTwo()
    {
        var beds=Beds();
        var shared=(from a in beds from b in beds
            let dx=a.LieX-b.LieX let dz=a.LieZ-b.LieZ
            where a.Surface==b.Surface&&a.Stand.Height==b.Stand.Height&&a.HeadX==b.HeadX&&a.HeadZ==b.HeadZ&&
                dx*dx+dz*dz is >.3f and <1f
            select a).Count()/2;
        output.WriteLine($"lying places {beds.Length}, shared beds {shared}");
        Assert.True(beds.Length>=80,$"only {beds.Length} places to lie");
        Assert.True(shared>=16,$"only {shared} beds take two");
        foreach(var bed in beds)
        {
            // Lying along the bed, which is behind whoever stands to take it.
            Assert.Equal(0f,bed.HeadX*bed.FaceX+bed.HeadZ*bed.FaceZ);
            Assert.Equal(1f,bed.HeadX*bed.HeadX+bed.HeadZ*bed.HeadZ);
            Assert.True((bed.LieX-bed.Stand.X)*bed.FaceX+(bed.LieZ-bed.Stand.Z)*bed.FaceZ<-.5f,"the bed is not behind the sleeper");
        }
    }

    [Fact]
    public void SomeTownsfolkStayInBedAllMatch()
    {
        var arena=Town(District.Roster.Spawns[0].Position);
        var first=InBed(arena);
        for(int tick=0;tick<900;tick++)arena.Step();
        var still=InBed(arena).Intersect(first).Count();
        output.WriteLine($"in bed at the start {first.Length}, still there {still}");
        Assert.True(still>=8,$"only {still} stay in bed");
    }

    [Fact]
    public void APlayerLiesDownBesideASleeperAndGetsUpAgain()
    {
        var beds=Beds();
        var (bed,before)=(from b in beds
            where !TownsfolkAt(b)&&beds.Any(o=>o.Stand.Distance(b.Stand)>.1f&&TownsfolkAt(o)&&o.Surface==b.Surface&&
                Math.Abs(o.LieX-b.LieX)+Math.Abs(o.LieZ-b.LieZ)<1.2f)
            let at=new SpatialPoint(b.Stand.X+b.FaceX*.8f,b.Stand.Z+b.FaceZ*.8f,b.Stand.Height)
            where Stands(b.Surface,at)&&District.ClearForBody(at,b.Stand)&&
                District.Roster.Civilians.All(p=>Math.Abs(p.Height-at.Height)>1||p.Distance(at)>.9f)
            select (b,at)).First();
        var arena=Town(before,surface:bed.Surface);int sequence=0;
        Run(arena,60,ref sequence,first:VerticalAction.Interact);
        var me=arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(1).EntityId);
        Assert.True(RestsAt(me,bed),$"not in bed: {me.Position.Distance(bed.Stand):0.00} m away");
        Run(arena,200,ref sequence);
        Assert.True(arena.PrivateFor(1).Position.Distance(bed.Stand)<.05f,"did not stay in bed");
        Run(arena,45,ref sequence,first:VerticalAction.Interact);
        Assert.True(arena.PrivateFor(1).Position.Distance(bed.Stand)>.3f,"still in bed");
    }

    [Fact]
    public void TownsfolkNapAndGetUpAgain()
    {
        // Otherwise whoever got out of a bed could only be a player.
        var arena=Town(District.Roster.Spawns[0].Position);
        var lay=new HashSet<int>();var rose=new HashSet<int>();
        for(int tick=0;tick<3600;tick++)
        {
            arena.Step();
            if(tick%15!=0)continue;
            var now=InBed(arena);
            foreach(var b in arena.PublicSnapshot())
                if(b.Speed>.1f&&lay.Contains(b.EntityId))rose.Add(b.EntityId);
            lay.UnionWith(now);
        }
        output.WriteLine($"lay down {lay.Count} got up {rose.Count}");
        Assert.True(rose.Count>=4,$"only {rose.Count} got up from a bed");
    }

    [Fact]
    public void AtEveningMoreTownsfolkGoToBed()
    {
        var arena=Town(District.Roster.Spawns[0].Position);
        for(int tick=0;tick<VerticalCityProgram.Bedtime-30;tick++)arena.Step();
        var before=InBed(arena);
        for(int tick=0;tick<1800;tick++)arena.Step();
        var after=InBed(arena);
        output.WriteLine($"in bed {before.Length} before, {after.Length} after");
        Assert.True(after.Length>=before.Length+12,$"only {after.Length-before.Length} more went to bed");
    }

    private static string Told(VerticalCityEvent[] program)=>string.Join("|",program.Select(e=>
        $"{e.Kind} {e.Start} {e.End} {e.At.X:0.0},{e.At.Z:0.0} {string.Join(",",e.Errands.Select(x=>x.Ordinal))} {string.Join(",",e.Lines)}"));

    [Fact]
    public void EveryMatchDrawsItsOwnCityEvents()
    {
        var programs=Enumerable.Range(1,60).Select(seed=>VerticalCityProgram.Draw(District.Roster,seed)).ToArray();
        Assert.Equal(Told(programs[0]),Told(VerticalCityProgram.Draw(District.Roster,1)));
        Assert.Equal(programs.Length,programs.Select(Told).Distinct().Count());
        foreach(var program in programs)
        {
            Assert.True(program.Length>=8,$"Only {program.Length} events.");
            Assert.Equal("dusk",program[^1].Kind);
            // Nothing happens twice, but the thieves.
            var told=program.Where(e=>e.Kind!="theft").Select(e=>e.Kind).ToArray();
            Assert.Equal(told.Length,told.Distinct().Count());
            for(int i=1;i<program.Length;i++)Assert.True(program[i].Start>=program[i-1].End,program[i].Kind);
        }
        var all=programs.SelectMany(p=>p).ToArray();
        Assert.True(VerticalCityProgram.Kinds.Length>=20);
        Assert.Equal(VerticalCityProgram.Kinds.OrderBy(k=>k),all.Select(e=>e.Kind).Distinct().OrderBy(k=>k));
        Assert.True(programs.Select(p=>p[0].Kind).Distinct().Count()>=12,"The first event hardly changes.");
        foreach(var kind in all.GroupBy(e=>e.Kind).Where(g=>g.Key is not ("dusk" or "patrol")))
        {
            Assert.True(kind.Select(e=>e.Errands.Length).Distinct().Count()>=3,$"{kind.Key} always draws the same number.");
            // A theft is told in the order it happens.
            if(kind.Key!="theft")Assert.True(kind.Select(e=>string.Join(",",e.Lines)).Distinct().Count()>=3,$"{kind.Key} always says the same.");
            Assert.All(kind,e=>Assert.Equal(VerticalCityProgram.LineCount(e.Kind),e.Lines.Distinct().Count()));
        }
        Assert.All(all,e=>Assert.Equal(e.Errands.Length,e.Errands.Select(x=>x.Ordinal).Distinct().Count()));
    }

    [Theory]
    [InlineData(19)]
    [InlineData(43)]
    [InlineData(91)]
    [InlineData(7)]
    public void PeopleTurnUpWhereTheCityCallsThem(int seed)
    {
        var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,seed,District.Seats(seed),
            District.Roster.Civilians,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8);
        var ids=Enumerable.Range(0,District.Roster.Civilians.Length).ToDictionary(o=>o,
            o=>arena.PublicSnapshot().Single(b=>b.Position.Distance(District.Roster.Civilians[o])<.01f&&
                Math.Abs(b.Position.Height-District.Roster.Civilians[o].Height)<.01f).EntityId);
        var program=VerticalCityProgram.Draw(District.Roster,seed);
        var reached=program.Select(_=>new HashSet<int>()).ToArray();
        var heard=new HashSet<(string,int)>();
        Assert.Null(arena.PublicCityEvent());
        for(int tick=1;tick<12900;tick++)
        {
            arena.Step();
            if(tick%30!=0)continue;
            int now=Array.FindIndex(program,e=>tick>=e.Start&&tick<e.End);
            var news=arena.PublicCityEvent();
            Assert.Equal(now<0?null:program[now].Kind,news?.Kind);
            if(news==null)continue;
            heard.Add((news.Kind,news.Line));
            var at=arena.PublicSnapshot().ToDictionary(b=>b.EntityId,b=>b.Position);
            foreach(var errand in program[now].Errands)
            {
                var p=at[ids[errand.Ordinal]];
                if(errand.Stops.Any(stop=>p.Distance(stop)<=4&&Math.Abs(p.Height-stop.Height)<.5f))reached[now].Add(errand.Ordinal);
            }
        }
        for(int i=0;i<program.Length;i++)
        {
            int called=program[i].Errands.Length;
            Assert.True(reached[i].Count*10>=called*6,$"{program[i].Kind} at {program[i].At.X:0},{program[i].At.Z:0}: {reached[i].Count} of {called} turned up.");
        }
        Assert.True(heard.GroupBy(h=>h.Item1).Count(g=>g.Count()>=3)>=5,"Little is said.");
    }

}
