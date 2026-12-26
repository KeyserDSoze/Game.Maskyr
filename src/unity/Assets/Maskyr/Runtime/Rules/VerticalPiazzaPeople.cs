#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Who lives in the Piazza del Pavone and where their day takes them: 103 indoors, 44 outside.
    internal sealed class PiazzaPeople
    {
        // Indoors by floor; the last figure of a building may be on its roof.
        private static readonly (char Building,int[] Floors)[] Indoors=
        {
            ('A',new[]{5,6,3,1}),('B',new[]{6,5,2,1}),('C',new[]{5,4,3}),('D',new[]{4,4,2}),
            ('E',new[]{8,5,2}),('F',new[]{5,6,1}),('G',new[]{8,4,1}),('H',new[]{5,4,3})
        };
        // Which households of the tenement have somebody at home by day, the likeliest first. The baker
        // is at his oven downstairs; the two thieves come home only with their takings.
        private static readonly HomeTrade[] AtHome={HomeTrade.Weaver,HomeTrade.Washerwoman,HomeTrade.Cobbler,HomeTrade.Spinner,
            HomeTrade.Carpenter,HomeTrade.Dyer,HomeTrade.Porter,HomeTrade.Baker};
        private static bool Tended(RoomUse use)=>use is RoomUse.MoneyChanger or RoomUse.FabricShop or RoomUse.TavernCounter or
            RoomUse.Bakery or RoomUse.Apothecary or RoomUse.Goldsmith or RoomUse.Barber or RoomUse.Bookshop or RoomUse.Cobbler or
            RoomUse.Shop or RoomUse.Tailor;

        private readonly PiazzaPlan plan;
        private readonly List<SpatialBox> boxes;
        private readonly List<WalkSurface> surfaces;
        private readonly List<SpatialPoint> people=new(),taken=new();
        private readonly List<int> levels=new();
        private readonly List<VerticalKeeper> keepers=new();
        private readonly List<VerticalSceneMember> scene=new();
        private readonly List<VerticalRounds> rounds=new();
        private readonly List<VerticalRoleLook> looks=new();
        private readonly List<int[]> groups=new();
        private readonly List<int> sociable=new();
        private readonly List<VerticalThief> thieves=new();
        private readonly List<VerticalDoorman> doormen=new();
        private readonly List<int> sealedIn=new();
        private PiazzaPeople(PiazzaPlan plan,List<SpatialBox> boxes,List<WalkSurface> surfaces)
        {this.plan=plan;this.boxes=boxes;this.surfaces=surfaces;}

        public static VerticalRoster Roster(SpatialSpawn[] spawns,PiazzaPlan plan,List<SpatialBox> boxes,List<WalkSurface> surfaces)
        {
            var town=new PiazzaPeople(plan,boxes,surfaces);
            foreach(var spawn in spawns)town.taken.Add(spawn.Position);
            town.Households();
            town.Streets();
            var patrol=new[]{(-22f,8f),(-4f,3f),(14f,7f),(30f,3f),(30f,-10f),(20f,-26f),(-2f,-22f),(-22f,-14f)}
                .Select(p=>town.Free(1,p.Item1,p.Item2)).ToArray();
            return new VerticalRoster(spawns,town.people.ToArray(),town.groups.ToArray(),patrol,town.keepers.ToArray(),
                town.scene.ToArray(),town.rounds.ToArray(),town.looks.ToArray(),civilianSurfaces:town.levels.ToArray(),
                scenes:town.Scenes(),sociable:town.sociable.ToArray(),thieves:town.thieves.ToArray(),doormen:town.doormen.ToArray(),sealedIn:town.sealedIn.ToArray());
        }

        private float Height(int surface)=>surfaces.First(s=>s.Id==surface).Height;
        private bool Open(int surface,SpatialPoint p)
        {
            var region=surfaces.First(s=>s.Id==surface);
            if(!region.Contains(p))return false;
            foreach(var box in boxes)
                if(SpatialBlockoutWorld.Segment(p,p,box,SpatialBlockoutWorld.Radius+.05f,SpatialBlockoutWorld.Height))return false;
            // Upper floors have openings over stairs and courts.
            return surface==1||SpatialBlockoutWorld.SupportsFootprint(boxes,p);
        }
        private bool Apart(SpatialPoint p)=>taken.All(q=>Math.Abs(q.Height-p.Height)>1||q.Distance(p)>=.85f);
        // The closest free place to stand, spiralling out from the one asked for.
        private SpatialPoint Free(int surface,float x,float z,bool claim=false)
        {
            float height=Height(surface);
            for(int ring=0;ring<60;ring++)
                for(int turn=0;turn<Math.Max(1,ring*6);turn++)
                {
                    double angle=turn*2*Math.PI/Math.Max(1,ring*6);
                    var p=new SpatialPoint(x+(float)(Math.Cos(angle)*ring*.35),z+(float)(Math.Sin(angle)*ring*.35),height);
                    if(!Open(surface,p)||claim&&!Apart(p))continue;
                    if(claim)taken.Add(p);
                    return p;
                }
            throw new InvalidOperationException($"No free ground near {x}, {z} on surface {surface}.");
        }
        private int Add(SpatialPoint at,int surface)
        {
            people.Add(at);levels.Add(surface);return people.Count-1;
        }
        private void Keeper(SpatialPoint at,int surface,float faceX,float faceZ)
        {
            int ordinal=Add(at,surface);
            keepers.Add(new VerticalKeeper(ordinal,0,faceX,faceZ));
            looks.Add(new VerticalRoleLook(ordinal,keepers.Count%2==1?VerticalAvatarCatalog.KeeperLook:VerticalAvatarCatalog.ShopwomanLook));
        }
        // They steal across the counter of a stall of the south row, facing its keeper.
        private void Thief(int ordinal,int stall,HomeTrade trade,bool hoist,char roof)
        {
            var (ax,ay)=PiazzaAtlas.Stalls[stall];
            float x=ax-PiazzaAtlas.Width/2,z=PiazzaAtlas.Depth/2-ay;
            var mark=Free(1,x,z-2);
            var victim=new SpatialPoint(x,z,0);
            var rooms=plan.Rooms.Where(r=>r.Trade==trade).ToArray();
            var home=rooms[0];
            var within=rooms.SelectMany(SpotsIn).ToList();
            var safe=plan.Furniture.First(f=>f.Kind=="safe"&&rooms.Contains(plan.Rooms[f.Room]));
            var at=within.Where(s=>s.Kind==VerticalActivity.Kneel)
                .OrderBy(s=>(s.Stand.X-safe.X)*(s.Stand.X-safe.X)+(s.Stand.Z-safe.Z)*(s.Stand.Z-safe.Z)).First().Stand;
            // Afterwards: a cup over the takings and the rest of the day on a cot.
            var stays=new[]{VerticalActivity.Drink,VerticalActivity.Sleep}
                .SelectMany(kind=>within.Where(s=>s.Kind==kind).Take(1)).Select(s=>s.Stand).ToArray();
            int Top(char id)=>PiazzaBuilder.Surface(Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id==id),
                PiazzaAtlas.Buildings.First(b=>b.Id==id).Floors.Length);
            thieves.Add(new VerticalThief(ordinal,mark,victim,hoist,Top(roof),Top(PiazzaAtlas.Buildings[home.Building].Id),
                home.Surface,at,stays));
        }
        private int Stander(SpatialPoint at,float faceX,float faceZ)
        {
            int ordinal=Add(at,1);
            scene.Add(new VerticalSceneMember(ordinal,1,faceX,faceZ));
            return ordinal;
        }
        // Walks between the stops, starting at the first one nobody else starts from.
        private int Walker(int surface,List<SpatialPoint> stops,int rest,int? look=null,SpatialPoint? from=null)
        {
            var clear=stops.Where(Apart).Take(1).ToList();
            var start=from??(clear.Count>0?clear[0]:Free(surface,stops[0].X,stops[0].Z,true));
            if(from==null&&clear.Count>0)taken.Add(start);
            int ordinal=Add(start,surface);
            var route=stops.ToList();
            rounds.Add(new VerticalRounds(ordinal,rest,new SpatialPoint(start.X,start.Z+1,start.Height),route.ToArray()));
            if(look is int role)looks.Add(new VerticalRoleLook(ordinal,role));
            return ordinal;
        }

        private List<VerticalActivitySpot> SpotsIn(PiazzaRoom room)=>plan.Spots.Where(s=>s.Surface==room.Surface&&
            Math.Abs(s.Stand.Height-room.Height)<.05f&&s.Stand.X>room.MinX&&s.Stand.X<room.MaxX&&
            s.Stand.Z>room.MinZ&&s.Stand.Z<room.MaxZ).ToList();

        private void Households()
        {
            int resident=0,lords=0,benches=0,alone=0,walking=0,bedridden=0,lordsAbed=0;
            var restless=new List<(int Round,int Turn,PiazzaRoom Room,PiazzaRoom? Next,PiazzaRoom[] House)>();
            foreach(var (id,counts) in Indoors)
            {
                int building=Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id==id);
                var floors=PiazzaAtlas.Buildings[building].Floors;
                var rooms=plan.Rooms.Where(r=>r.Building==building&&r.Use!=RoomUse.Stair&&!AwayThieving(r.Trade)).ToArray();
                int ill=0,first=people.Count;
                for(int level=0;level<counts.Length;level++)
                {
                    if(level>=floors.Length){Roof(building,counts[level],ref resident);continue;}
                    // Shops first, then the rooms where the household gathers, then the rest.
                    var here=rooms.Where(r=>r.Floor==level)
                        .OrderBy(r=>Tended(r.Use)?0:r.Use is RoomUse.Kitchen or RoomUse.Tavern or RoomUse.TavernTables or
                            RoomUse.BanquetHall or RoomUse.GreatHall or RoomUse.DyeWorks or RoomUse.Loom or RoomUse.Workroom?1:2)
                        .ThenBy(r=>Array.IndexOf(AtHome,r.Trade)).ThenBy(r=>r.Cell).ToArray();
                    var resting=new HashSet<(int,HomeTrade)>();
                    for(int i=0;i<counts[level];i++,resident++)
                    {
                        var room=here[i%here.Length];
                        // Seats and beds go to the household; keepers and walkers use everything else.
                        var spots=SpotsIn(room).Where(s=>!Rests(s)).ToList();
                        if(i<here.Length&&Tended(room.Use))
                        {
                            var post=spots.Where(s=>Apart(s.Stand)).Select(s=>(VerticalActivitySpot?)s).FirstOrDefault();
                            var at=post?.Stand??Free(room.Surface,room.CentreX,room.CentreZ,true);
                            if(post!=null)taken.Add(at);
                            // With their back to their work, toward whoever comes in.
                            float faceX=post==null?0:-post.Value.FaceX,faceZ=post==null?-1:-post.Value.FaceZ;
                            // At street level that is toward the door.
                            var ways=plan.Openings.Where(o=>level==0&&o.Building==building&&o.Floor==0&&o.Kind=="entrance").ToArray();
                            if(ways.Length>0)
                            {
                                var way=ways.OrderBy(o=>(o.X-at.X)*(o.X-at.X)+(o.Z-at.Z)*(o.Z-at.Z)).First();
                                float dx=way.X-at.X,dz=way.Z-at.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
                                faceX=dx/length;faceZ=dz/length;
                            }
                            Keeper(at,room.Surface,faceX,faceZ);
                            continue;
                        }
                        // Somebody in each room that has a seat free sits down on the widest one.
                        var piece=resting.Contains((room.Cell,room.Trade))?null:Roomiest(room);
                        // Usually with company, so there is talk to join: a settle keeps a third place
                        // free, and every other bench is left with room for one more.
                        bool pair=piece!=null&&piece.Count>1&&i+1<counts[level]&&
                            !(i+1<here.Length&&Tended(here[(i+1)%here.Length].Use))&&(piece.Count>2||benches++%2==0);
                        // Someone resting alone waits for company; only every other time.
                        if(piece!=null&&(pair||alone++%2==0))
                        {
                            resting.Add((room.Cell,room.Trade));
                            for(int place=0;place<(pair?2:1);place++)
                            {
                                if(place==1){i++;resident++;}
                                var seat=piece[place];taken.Add(seat.Stand);
                                int sitter=Add(seat.Stand,room.Surface);
                                scene.Add(new VerticalSceneMember(sitter,room.Surface,seat.FaceX,seat.FaceZ));
                                if((id=='A'||id=='B')&&level==1&&lords<3)
                                {looks.Add(new VerticalRoleLook(sitter,VerticalAvatarCatalog.LordLook));lords++;}
                            }
                            continue;
                        }
                        // A few are ill, or grand enough to keep to their bed all match. They are taken from
                        // upstairs: the city calls on the ground floor, and some top floors hang the washing.
                        if(bedridden<Bedridden&&ill<3&&level>0&&(level<floors.Length-1||id is 'B' or 'D' or 'E')&&
                            FreeBeds(rooms).FirstOrDefault() is {Count:>0} sickbed)
                        {
                            var bed=sickbed[0];taken.Add(bed.Stand);bedridden++;ill++;
                            int patient=Add(bed.Stand,bed.Surface);
                            scene.Add(new VerticalSceneMember(patient,bed.Surface,bed.FaceX,bed.FaceZ));
                            if((id=='A'||id=='B')&&lordsAbed<2)
                            {looks.Add(new VerticalRoleLook(patient,VerticalAvatarCatalog.LordLook));lordsAbed++;}
                            continue;
                        }
                        var stops=new List<SpatialPoint>();
                        for(int k=0;k<Math.Min(3,spots.Count);k++)stops.Add(spots[(resident*2+k*3)%spots.Count].Stand);
                        // Through the door into the next room.
                        var next=room.Trade==HomeTrade.None?Neighbour(rooms,room,resident):
                            rooms.First(r=>r.Trade==room.Trade&&r.Use==(room.Use==RoomUse.Dwelling?RoomUse.Workroom:RoomUse.Dwelling));
                        if(next is PiazzaRoom other)
                        {
                            var there=SpotsIn(other).Where(s=>!Rests(s)).ToList();
                            if(there.Count>0)stops.Add(there[resident%there.Count].Stand);
                        }
                        // Servants also run errands up and down the stairs.
                        if(walking++%3==0)
                        {
                            var away=rooms.Where(r=>r.Floor==(level+1)%floors.Length&&r.Trade==HomeTrade.None&&
                                SpotsIn(r).Any(s=>!Rests(s))).ToArray();
                            if(away.Length>0)stops.Add(SpotsIn(away[resident%away.Length]).First(s=>!Rests(s)).Stand);
                        }
                        var ground=Walkable(room);
                        for(int k=0;stops.Count<2&&k<ground.Count;k++)stops.Add(ground[(resident+k)%ground.Count]);
                        int? look=(id=='A'||id=='B')&&level==1&&lords<3&&i%2==0?VerticalAvatarCatalog.LordLook:(int?)null;
                        if(look!=null)lords++;
                        // Nobody lies down in a neighbour's home, and whoever has one sleeps there.
                        restless.Add((rounds.Count,resident,room,next,rooms.Where(r=>r.Trade==room.Trade).ToArray()));
                        Walker(room.Surface,stops,150+resident*37%240,look);
                    }
                }
                if(plan.Openings.Where(o=>o.Building==building&&o.Floor==0&&o.Kind=="entrance").All(o=>plan.Doors.Any(d=>
                    d.LocksAtNight&&d.Floor<.05f&&Math.Abs(d.X-o.X)<.3f&&Math.Abs(d.Z-o.Z)<.3f)))
                    sealedIn.AddRange(Enumerable.Range(first,people.Count-first));
            }
            // By day they also rest on a free seat, or nap, and get up again: if the townsfolk
            // who sit or lie never rose, whoever did would be a player.
            foreach(var (round,turn,room,next,house) in restless)
            {
                var day=rounds[round];
                var stops=day.Stops.ToList();
                var seats=SpotsIn(room).Concat(next is PiazzaRoom other?SpotsIn(other):Enumerable.Empty<VerticalActivitySpot>())
                    .Where(s=>s.Kind==VerticalActivity.Sit&&Unclaimed(s.Stand)).ToList();
                if(seats.Count>0)stops.Add(seats[turn%seats.Count].Stand);
                // A nap only on their own floor: nobody climbs stairs for it, so the city still finds them.
                var beds=FreeBeds(house).SelectMany(b=>b).Where(b=>b.Surface==room.Surface).ToList();
                if(beds.Count>0)stops.Add(beds[turn%beds.Count].Stand);
                rounds[round]=new VerticalRounds(day.Ordinal,day.Rest,day.Look,stops.ToArray());
            }
            // As the light goes, many of those on their rounds make for a bed of the house. By day
            // these stand empty, so anyone may have napped on them.
            int early=0;
            foreach(var (round,_,_,_,house) in restless)
            {
                if(early>=EarlySleepers)break;
                if(FreeBeds(house).FirstOrDefault() is not {Count:>0} free)continue;
                taken.Add(free[0].Stand);early++;
                var day=rounds[round];
                rounds[round]=new VerticalRounds(day.Ordinal,day.Rest,day.Look,day.Stops,free[0].Stand);
            }
        }
        private const int Bedridden=12,EarlySleepers=28;
        private static bool AwayThieving(HomeTrade trade)=>trade is HomeTrade.Cutpurse or HomeTrade.Burglar;
        private static bool Rests(VerticalActivitySpot s)=>s.Kind is VerticalActivity.Sit or VerticalActivity.Sleep;
        // Side by side on one piece is closer than two people otherwise stand.
        private bool Unclaimed(SpatialPoint p)=>taken.All(q=>Math.Abs(q.Height-p.Height)>1||q.Distance(p)>=.82f);
        // The places to lie that nobody has, room by room of a house.
        private IEnumerable<List<VerticalActivitySpot>> FreeBeds(PiazzaRoom[] house)=>house
            .Select(r=>SpotsIn(r).Where(s=>s.Kind==VerticalActivity.Sleep&&Unclaimed(s.Stand)).ToList())
            .Where(beds=>beds.Count>0);
        // The places of the piece in a room that seats the most and is still empty.
        private List<VerticalActivitySpot>? Roomiest(PiazzaRoom room)
        {
            var pieces=new List<List<VerticalActivitySpot>>();
            foreach(var seat in SpotsIn(room).Where(s=>s.Kind==VerticalActivity.Sit))
            {
                // The places of one piece are listed together, side by side and facing alike.
                var last=pieces.Count>0?pieces[pieces.Count-1]:null;
                if(last!=null&&last[last.Count-1].Stand.Distance(seat.Stand)<1&&
                    last[last.Count-1].FaceX==seat.FaceX&&last[last.Count-1].FaceZ==seat.FaceZ)last.Add(seat);
                else pieces.Add(new List<VerticalActivitySpot>{seat});
            }
            return pieces.Where(p=>p.All(s=>Unclaimed(s.Stand)))
                .OrderByDescending(p=>p.Count).FirstOrDefault();
        }
        private List<SpatialPoint> Walkable(PiazzaRoom room)=>plan.Walkable.Where(w=>w.Surface==room.Surface&&
            Math.Abs(w.Point.Height-room.Height)<.05f&&w.Point.X>room.MinX&&w.Point.X<room.MaxX&&
            w.Point.Z>room.MinZ&&w.Point.Z<room.MaxZ).Select(w=>w.Point).ToList();
        private static PiazzaRoom? Neighbour(PiazzaRoom[] rooms,PiazzaRoom room,int turn)
        {
            var floor=PiazzaAtlas.Buildings[room.Building].Floors[room.Floor];
            var next=floor.Doors.Concat(floor.Open).Where(d=>d.A==room.Cell||d.B==room.Cell)
                .Select(d=>d.A==room.Cell?d.B:d.A)
                .SelectMany(cell=>rooms.Where(r=>r.Floor==room.Floor&&r.Cell==cell&&r.Trade==HomeTrade.None)).ToArray();
            return next.Length==0?(PiazzaRoom?)null:next[turn%next.Length];
        }
        // The washing and the plants up on the roof.
        private void Roof(int building,int count,ref int resident)
        {
            var b=PiazzaAtlas.Buildings[building];
            int surface=PiazzaBuilder.Surface(building,b.Floors.Length);
            var spots=plan.Spots.Where(s=>s.Surface==surface).Select(s=>s.Stand).ToList();
            for(int i=0;i<count;i++,resident++)
            {
                var stops=spots.Where((_,k)=>k%count==i).Take(4).ToList();
                var ground=plan.Walkable.Where(w=>w.Surface==surface).Select(w=>w.Point).ToList();
                for(int k=0;stops.Count<2&&k<ground.Count;k++)stops.Add(ground[(i*3+k)%ground.Count]);
                Walker(surface,stops,200+resident*31%200);
            }
        }

        // Everything the quarter can do during a match and where it can do it. A match draws from these.
        private VerticalCityScene[] Scenes()
        {
            var guards=looks.Where(l=>l.Look==VerticalAvatarCatalog.GuardLook&&doormen.All(d=>d.Ordinal!=l.Ordinal))
                .Select(l=>l.Ordinal).ToArray();
            var walkers=rounds.Select(r=>r.Ordinal).Where(o=>!guards.Contains(o)&&thieves.All(t=>t.Ordinal!=o)).ToArray();
            // Those in the streets and on the ground floors, nearest to a place first.
            int[] Near(SpatialPoint at)=>walkers.Where(o=>levels[o]==1)
                .OrderBy(o=>people[o].Distance(new SpatialPoint(at.X,at.Z,people[o].Height))).ThenBy(o=>o).ToArray();
            static (float X,float Z) Game(float x,float y)=>(x-PiazzaAtlas.Width/2,PiazzaAtlas.Depth/2-y);
            static (float X,float Z) Around(SpatialPoint c,float radius,float degrees)=>
                (c.X+radius*(float)Math.Sin(degrees*Math.PI/180),c.Z+radius*(float)Math.Cos(degrees*Math.PI/180));
            SpatialPoint Ground((float X,float Z) p)=>Free(1,p.X,p.Z);
            // The places of one company, apart from each other and from those who never move.
            SpatialPoint[] Stand(IEnumerable<(float X,float Z)> wanted)
            {
                int mark=taken.Count;
                var points=wanted.Select(p=>Free(1,p.X,p.Z,true)).ToArray();
                taken.RemoveRange(mark,taken.Count-mark);
                return points;
            }
            VerticalScenePlace Place(SpatialPoint at,IEnumerable<(float X,float Z)> wanted,Func<int,SpatialPoint> look,int[]? nearby=null)=>
                new(at,Stand(wanted).Select((p,i)=>new VerticalCitySlot(3000,look(i),p)).ToArray(),nearby??Near(at));
            // A performer or two and rows of listeners on one side of them.
            VerticalScenePlace Audience((float X,float Y,float Side) spot,int most,int performers=1)
            {
                var at=Ground(Game(spot.X,spot.Y));
                var front=Around(at,6,spot.Side);
                return Place(at,Enumerable.Range(0,most).Select(i=>
                {
                    if(i<performers)return Around(at,(i-(performers-1)/2f)*1.4f,spot.Side+90);
                    int k=i-performers,row=k/7;
                    return Around(at,3+row*1.15f,spot.Side+(k%7-3)*22+row%2*11);
                }),i=>i<performers?new SpatialPoint(front.X,front.Z,0):at);
            }
            // Onlookers all round, with those at the heart of it in the middle.
            VerticalScenePlace Ring((float X,float Y,float Side) spot,int most,int middle=0)
            {
                var at=Ground(Game(spot.X,spot.Y));
                return Place(at,Enumerable.Range(0,most).Select(i=>
                {
                    if(i<middle)return Around(at,(i-(middle-1)/2f)*1.3f,90);
                    int k=i-middle,row=k/10;
                    return Around(at,2.4f+row*1.15f,k%10*36+row*18);
                }),_=>at);
            }
            float fx=PiazzaAtlas.FountainX-PiazzaAtlas.Width/2,fz=PiazzaAtlas.Depth/2-PiazzaAtlas.FountainY;
            var fountain=new SpatialPoint(fx,fz,0);
            // Two by two along a route, the first at the head.
            VerticalScenePlace March((float X,float Z)[] route,int most,int[]? who=null)
            {
                var slots=new VerticalCitySlot[most];
                var starts=new List<(float X,float Z)>[most];
                for(int i=0;i<most;i++)
                    starts[i]=route.Select((w,k)=>
                    {
                        var from=route[(k+route.Length-1)%route.Length];
                        float dx=w.X-from.X,dz=w.Z-from.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
                        dx/=length;dz/=length;
                        float back=i/2*1.3f,side=i%2*1.2f-.6f;
                        return (w.X-dx*back-dz*side,w.Z-dz*back+dx*side);
                    }).ToList();
                var stops=Enumerable.Range(0,route.Length).Select(k=>Stand(starts.Select(s=>s[k]))).ToArray();
                for(int i=0;i<most;i++)slots[i]=new VerticalCitySlot(20,fountain,stops.Select(company=>company[i]).ToArray());
                return new VerticalScenePlace(fountain,slots,who??Near(Ground(route[0])));
            }
            // Back and forth with their hands full.
            VerticalScenePlace Haul((float X,float Z) from,(float X,float Z) to,int most)
            {
                var near=Stand(Enumerable.Range(0,most).Select(i=>(from.X+i%3*1.1f,from.Z-i/3*1.2f)));
                var far=Stand(Enumerable.Range(0,most).Select(i=>(to.X+i%3*1.1f,to.Z-i/3*1.2f)));
                var at=Ground(from);
                return new VerticalScenePlace(at,Enumerable.Range(0,most).Select(i=>new VerticalCitySlot(45,at,near[i],far[i])).ToArray(),Near(at));
            }

            // Open places of the quarter in atlas metres, with the side the listeners take.
            var loggia=(75f,56.6f,180f);var south=(88f,74f,180f);var north=(88f,60f,0f);var shrine=(111f,55.5f,225f);
            var well=(108f,84.5f,270f);var market=(85.5f,76.5f,0f);var inn=(114f,103f,270f);var west=(62f,66f,90f);
            var east=(104f,68f,270f);var aironi=(84f,47f,180f);var dyers=(72f,88f,0f);var velluti=(32f,46f,180f);
            var square=new[]{(-17f,9f),(27f,9f),(27f,-12f),(-17f,-12f)};
            var reverse=new[]{(-17f,-12f),(27f,-12f),(27f,9f),(-17f,9f)};
            var upper=new[]{(-20f,16f),(8f,18f),(30f,14f),(8f,6f)};
            var across=new[]{(-24f,4f),(-8f,-14f),(20f,-14f),(32f,6f)};
            var (cartX,cartY)=PiazzaAtlas.Carts[0];
            var cart=Game(cartX+2,cartY);

            var scenes=new List<VerticalCityScene>
            {
                new("crier",10,24,new[]{Audience(loggia,24),Audience(south,24),Audience(west,24)}),
                new("preacher",8,20,new[]{Audience(shrine,20),Audience(loggia,20),Audience(aironi,20)}),
                new("charlatan",7,18,new[]{Audience(market,18),Audience(east,18),Audience(west,18)}),
                new("auction",8,20,new[]{Audience(market,20),Audience(dyers,20),Audience(well,20)}),
                new("edict",9,22,new[]{Audience(loggia,22),Audience(aironi,22),Audience(east,22)}),
                new("musicians",8,18,new[]{Audience(south,18,3),Audience(north,18,3),Audience(east,18,3)}),
                new("jugglers",10,22,new[]{Audience(east,22,2),Audience(west,22,2),Audience(north,22,2)}),
                new("unveiling",8,18,new[]{Audience(aironi,18),Audience(shrine,18)}),
                new("storyteller",6,14,new[]{Audience(well,14),Audience(dyers,14),Audience(shrine,14)}),
                new("astrologer",5,12,new[]{Audience(dyers,12),Audience(west,12),Audience(well,12)}),
                new("quarrel",8,18,new[]{Ring(west,18,2),Ring(market,18,2),Ring(dyers,18,2)}),
                new("dice",5,10,new[]{Ring(well,10,2),Ring(dyers,10,2),Ring(inn,10,2)}),
                new("tavern",6,14,new[]{Ring(inn,14)}),
                new("alms",9,20,new[]{Audience(velluti,20),Audience(aironi,20),Audience((54f,66f,90f),20)}),
                new("patrol",guards.Length,guards.Length,new[]{March(square,guards.Length,guards),March(reverse,guards.Length,guards),
                    March(across,guards.Length,guards)}),
                new("procession",8,16,new[]{March(square,16),March(upper,16)}),
                new("wedding",10,18,new[]{March(across,18),March(reverse,18)}),
                new("funeral",7,14,new[]{March(upper,14),March(across,14)})
            };
            // Hand in hand round the fountain.
            var dancers=Enumerable.Range(0,8).Select(k=>Stand(Enumerable.Range(0,16).Select(i=>Around(fountain,5.6f,i*22.5f+k*45)))).ToArray();
            scenes.Add(new("dance",8,16,new[]{new VerticalScenePlace(fountain,Enumerable.Range(0,16)
                .Select(i=>new VerticalCitySlot(0,fountain,dancers.Select(company=>company[i]).ToArray())).ToArray(),Near(fountain))}));
            scenes.Add(new("merchant",5,10,new[]{Haul(cart,(1f,-13.4f),10),Haul(cart,(24f,-19f),10),Haul((24f,-19f),(-6f,8f),10)}));
            // A chain of buckets from the fountain to the dyers and to the other houses that need water.
            var pool=(fx+4.5f,fz-3f);
            scenes.Add(new("water",8,16,new[]{Haul(pool,(6f,-26f),16),Haul(pool,(-24f,-2f),16),Haul(pool,(34f,-6f),16)}));
            // Washing goes up onto the terraces.
            var servants=new List<int>();var lines=new List<VerticalCitySlot>();
            foreach(var id in new[]{'A','C','F','G','H'})
            {
                int building=Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id==id),floors=PiazzaAtlas.Buildings[building].Floors.Length;
                int top=PiazzaBuilder.Surface(building,floors-1),roof=PiazzaBuilder.Surface(building,floors);
                var hung=plan.Spots.Where(s=>s.Surface==roof&&s.Kind!=VerticalActivity.Sit).Select(s=>s.Stand).ToArray();
                if(hung.Length<2)continue;
                foreach(int servant in walkers.Where(o=>levels[o]==top).Take(3))
                {
                    var near=hung.OrderBy(l=>l.Distance(new SpatialPoint(people[servant].X,people[servant].Z,l.Height))).Take(2).ToArray();
                    servants.Add(servant);
                    lines.Add(new VerticalCitySlot(60,new SpatialPoint(near[0].X,near[0].Z+1,near[0].Height),near));
                }
            }
            scenes.Add(new("laundry",4,10,new[]{new VerticalScenePlace(fountain,lines.ToArray(),servants.ToArray())},bound:true));
            // The cry goes up at the counter and the neighbours come to hear what was taken.
            foreach(var thief in thieves)
                scenes.Add(new("theft",3,6,new[]{Place(thief.Mark,Enumerable.Range(0,6)
                    .Select(i=>Around(thief.Mark,2.6f+i%2,115+i*26)),_=>thief.Mark)}));
            return scenes.ToArray();
        }

        private void Streets()
        {
            float fx=PiazzaAtlas.FountainX-PiazzaAtlas.Width/2,fz=PiazzaAtlas.Depth/2-PiazzaAtlas.FountainY;
            var drinking=plan.Spots.Where(s=>s.Surface==1&&s.Kind!=VerticalActivity.Sit&&Math.Abs(s.Stand.X-fx)<4&&Math.Abs(s.Stand.Z-fz)<4).Select(s=>s.Stand).ToArray();
            var counters=new List<SpatialPoint>();
            // Six stallholders.
            for(int i=0;i<PiazzaAtlas.Stalls.Length;i++)
            {
                var (ax,ay)=PiazzaAtlas.Stalls[i];
                float x=ax-PiazzaAtlas.Width/2,z=PiazzaAtlas.Depth/2-ay,face=i<3?1:-1;
                Keeper(Free(1,x,z+face*.2f,true),1,0,face);
                counters.AddRange(new[]{-2.2f,0f,2.2f}.Select(dx=>Free(1,x+dx,z+face*2f)));
            }
            // Twelve people doing their shopping, who set out in threes.
            var company=new List<int>();
            for(int i=0;i<12;i++)
            {
                var stops=new List<SpatialPoint>{counters[i*5%counters.Count],counters[(i*7+4)%counters.Count],
                    counters[(i*11+9)%counters.Count]};
                if(i%3==0&&drinking.Length>0)stops.Add(drinking[i%drinking.Length]);
                var meet=counters[i/3*5%counters.Count];
                company.Add(Walker(1,stops,120+i*23%180,from:Free(1,meet.X+(i%3-1)*.95f,meet.Z,true)));
                if(company.Count<3)continue;
                groups.Add(company.ToArray());sociable.AddRange(company);company.Clear();
            }
            // Two knots of people talking by the fountain.
            foreach(var (cx,cz) in new[]{(fx-7.5f,fz+6.5f),(fx+7.5f,fz+6.5f)})
            {
                var group=new int[4];
                for(int i=0;i<4;i++)
                {
                    float dx=i<2?-.75f:.75f,dz=i%2==0?-.75f:.75f;
                    group[i]=Add(Free(1,cx+dx,cz+dz,true),1);
                }
                groups.Add(group);
            }
            // The crier before the loggetta and those who stop to hear him.
            float lx=PiazzaAtlas.LoggiaX-PiazzaAtlas.Width/2,lz=PiazzaAtlas.Depth/2-PiazzaAtlas.LoggiaY;
            int crier=Stander(Free(1,lx,lz-3.6f,true),0,-1);
            looks.Add(new VerticalRoleLook(crier,VerticalAvatarCatalog.PreacherLook));
            foreach(var (dx,dz) in new[]{(-2.2f,-5.8f),(-.6f,-6.4f),(1.2f,-5.9f)})
                Stander(Free(1,lx+dx,lz+dz,true),0,1);
            // A guard beside each open palace portal, on the side nearer the middle of the piazza.
            foreach(var door in plan.Doors.Where(d=>d.Kind==DoorKind.Guarded))
            {
                var post=door.At(door.Along(new SpatialPoint(0,0,0))>0?door.Width/2+.6f:-door.Width/2-.6f,.8f);
                int guard=Stander(Free(1,post.X,post.Z,true),door.NormalX,door.NormalZ);
                looks.Add(new VerticalRoleLook(guard,VerticalAvatarCatalog.GuardLook));
                doormen.Add(new VerticalDoorman(guard,door.Id));
            }
            // Four guards on their beats and four neighbours in the alleys.
            var beats=new[]
            {
                new[]{(-68f,50f),(-28f,54f),(-26f,20f),(-68f,18f)},
                new[]{(20f,56f),(36f,52f),(36f,24f),(20f,16f)},
                new[]{(34f,-4f),(70f,-10f),(70f,-44f),(34f,-22f)},
                new[]{(-26f,-6f),(-26f,-24f),(-68f,-24f),(-68f,6f)}
            };
            foreach(var beat in beats)
                Walker(1,beat.Select(p=>Free(1,p.Item1,p.Item2)).ToList(),90,VerticalAvatarCatalog.GuardLook);
            var alleys=new[]
            {
                new[]{(-72f,10f),(-72f,-14f),(-70f,-4f)},
                new[]{(-18f,57f),(-4f,57f),(-24f,34f)},
                new[]{(72f,6f),(72f,-18f),(60f,11f)},
                new[]{(-18f,-56f),(14f,-58f),(-21f,-44f)}
            };
            var neighbours=alleys.Select(alley=>Walker(1,alley.Select(p=>Free(1,p.Item1,p.Item2)).ToList(),240)).ToArray();
            sociable.AddRange(neighbours);
            // Two of them have light fingers and a home over the dyers'. The cutpurse kicks the hoist up
            // to its roof; the burglar climbs the inn and comes back over the scaffolding.
            Thief(neighbours[3],3,HomeTrade.Cutpurse,hoist:true,roof:'F');
            Thief(neighbours[2],5,HomeTrade.Burglar,hoist:false,roof:'E');
            // Four porters and runners who cross the whole quarter.
            var errands=new[]
            {
                new[]{(-72f,24f),(-8f,-10f),(36f,-26f)},
                new[]{(70f,20f),(14f,-24f),(-24f,-2f)},
                new[]{(-4f,56f),(6f,6f),(2f,-55f)},
                new[]{(30f,-55f),(-20f,8f),(36f,44f)}
            };
            foreach(var errand in errands)sociable.Add(Walker(1,errand.Select(p=>Free(1,p.Item1,p.Item2)).ToList(),60));
        }
    }
}
