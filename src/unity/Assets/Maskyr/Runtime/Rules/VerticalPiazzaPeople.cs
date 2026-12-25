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
            ('E',new[]{8,5,2}),('F',new[]{7,4,1}),('G',new[]{8,4,1}),('H',new[]{5,4,3})
        };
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
                events:town.Events());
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
        private int Stander(SpatialPoint at,float faceX,float faceZ)
        {
            int ordinal=Add(at,1);
            scene.Add(new VerticalSceneMember(ordinal,1,faceX,faceZ));
            return ordinal;
        }
        // Walks between the stops, starting at the first one nobody else starts from.
        private int Walker(int surface,List<SpatialPoint> stops,int rest,int? look=null)
        {
            var clear=stops.Where(Apart).Take(1).ToList();
            var start=clear.Count>0?clear[0]:Free(surface,stops[0].X,stops[0].Z,true);
            if(clear.Count>0)taken.Add(start);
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
            int resident=0,lords=0;
            foreach(var (id,counts) in Indoors)
            {
                int building=Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id==id);
                var floors=PiazzaAtlas.Buildings[building].Floors;
                var rooms=plan.Rooms.Where(r=>r.Building==building&&r.Use!=RoomUse.Stair).ToArray();
                for(int level=0;level<counts.Length;level++)
                {
                    if(level>=floors.Length){Roof(building,counts[level],ref resident);continue;}
                    // Shops first, then the rooms where the household gathers, then the rest.
                    var here=rooms.Where(r=>r.Floor==level)
                        .OrderBy(r=>Tended(r.Use)?0:r.Use is RoomUse.Kitchen or RoomUse.Tavern or RoomUse.TavernTables or
                            RoomUse.BanquetHall or RoomUse.GreatHall or RoomUse.DyeWorks or RoomUse.Loom?1:2).ThenBy(r=>r.Cell).ToArray();
                    for(int i=0;i<counts[level];i++,resident++)
                    {
                        var room=here[i%here.Length];
                        var spots=SpotsIn(room);
                        if(i<here.Length&&Tended(room.Use))
                        {
                            var post=spots.Where(s=>Apart(s.Stand)).Select(s=>(VerticalActivitySpot?)s).FirstOrDefault();
                            var at=post?.Stand??Free(room.Surface,room.CentreX,room.CentreZ,true);
                            if(post!=null)taken.Add(at);
                            // With their back to their work, toward whoever comes in.
                            Keeper(at,room.Surface,post==null?0:-post.Value.FaceX,post==null?-1:-post.Value.FaceZ);
                            continue;
                        }
                        var stops=new List<SpatialPoint>();
                        for(int k=0;k<Math.Min(3,spots.Count);k++)stops.Add(spots[(resident*2+k*3)%spots.Count].Stand);
                        // Through the door into the next room.
                        var next=Neighbour(rooms,room,resident);
                        if(next is PiazzaRoom other)
                        {
                            var there=SpotsIn(other);
                            if(there.Count>0)stops.Add(there[resident%there.Count].Stand);
                        }
                        // Servants also run errands up and down the stairs.
                        if(resident%4==1)
                        {
                            var away=rooms.Where(r=>r.Floor==(level+1)%floors.Length&&SpotsIn(r).Count>0).ToArray();
                            if(away.Length>0)stops.Add(SpotsIn(away[resident%away.Length])[0].Stand);
                        }
                        var ground=Walkable(room);
                        for(int k=0;stops.Count<2&&k<ground.Count;k++)stops.Add(ground[(resident+k)%ground.Count]);
                        int? look=(id=='A'||id=='B')&&level==1&&lords<3&&i%2==0?VerticalAvatarCatalog.LordLook:(int?)null;
                        if(look!=null)lords++;
                        Walker(room.Surface,stops,150+resident*37%240,look);
                    }
                }
            }
        }
        private List<SpatialPoint> Walkable(PiazzaRoom room)=>plan.Walkable.Where(w=>w.Surface==room.Surface&&
            Math.Abs(w.Point.Height-room.Height)<.05f&&w.Point.X>room.MinX&&w.Point.X<room.MaxX&&
            w.Point.Z>room.MinZ&&w.Point.Z<room.MaxZ).Select(w=>w.Point).ToList();
        private static PiazzaRoom? Neighbour(PiazzaRoom[] rooms,PiazzaRoom room,int turn)
        {
            var floor=PiazzaAtlas.Buildings[room.Building].Floors[room.Floor];
            var next=floor.Doors.Concat(floor.Open).Where(d=>d.A==room.Cell||d.B==room.Cell)
                .Select(d=>d.A==room.Cell?d.B:d.A)
                .SelectMany(cell=>rooms.Where(r=>r.Floor==room.Floor&&r.Cell==cell)).ToArray();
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

        // The eight minutes of the quarter. Times are ticks at thirty to the second.
        private VerticalCityEvent[] Events()
        {
            var guards=looks.Where(l=>l.Look==VerticalAvatarCatalog.GuardLook).Select(l=>l.Ordinal).ToArray();
            var walkers=rounds.Select(r=>r.Ordinal).Where(o=>!guards.Contains(o)).ToArray();
            // Those on a floor with a day of their own who are nearest to a place.
            int[] Near(float x,float z,int count,Func<int,bool>? who=null)=>walkers
                .Where(o=>who?.Invoke(o)??levels[o]==1)
                .OrderBy(o=>people[o].Distance(new SpatialPoint(x,z,people[o].Height))).ThenBy(o=>o).Take(count).ToArray();
            // Places for a company, kept apart from each other and from those who never move.
            VerticalErrand[] Send(int[] who,int rest,SpatialPoint look,Func<int,(float X,float Z)[]> stops)
            {
                int mark=taken.Count;
                var errands=who.Select((o,i)=>new VerticalErrand(o,rest,look,stops(i).Select(p=>Free(1,p.X,p.Z,true)).ToArray())).ToArray();
                taken.RemoveRange(mark,taken.Count-mark);
                return errands;
            }
            float fx=PiazzaAtlas.FountainX-PiazzaAtlas.Width/2,fz=PiazzaAtlas.Depth/2-PiazzaAtlas.FountainY;
            float lx=PiazzaAtlas.LoggiaX-PiazzaAtlas.Width/2,lz=PiazzaAtlas.Depth/2-PiazzaAtlas.LoggiaY;
            (float X,float Z) Around(float x,float z,float radius,float degrees)=>
                (x+radius*(float)Math.Sin(degrees*Math.PI/180),z+radius*(float)Math.Cos(degrees*Math.PI/180));

            // The crier calls and the square gathers before the loggetta.
            var crier=new SpatialPoint(lx,lz-3.6f,0);
            var listeners=Send(Near(crier.X,crier.Z-4,16),3000,crier,
                i=>new[]{Around(crier.X,crier.Z,3.4f+i%3*1.25f,180-62+i*124f/15)});
            // A merchant and his porters carry goods between the carts, the market and the well.
            var (cx,cy)=PiazzaAtlas.Carts[0];
            float gx=cx-PiazzaAtlas.Width/2+2,gz=PiazzaAtlas.Depth/2-cy;
            var porters=Send(Near(gx,gz,7),45,new SpatialPoint(fx,fz,0),
                i=>new[]{(gx+i%3*1.1f,gz-i/3*1.2f),(1f+i*1.6f,-13.4f),(24f+i%3*1.1f,-19f-i/3*1.2f),(1f+i*1.6f,-13.4f)});
            // The watch leaves its beats and marches round the square together.
            var march=Send(guards,20,new SpatialPoint(fx,fz,0),
                i=>new[]{(-17f+i*1.2f,9f),(27f,9f-i*1.2f),(27f-i*1.2f,-12f),(-17f,-12f+i*1.2f)});
            // The Locanda del Gallo empties into the street.
            var inn=PiazzaAtlas.Buildings.First(b=>b.Id=='E');
            float ix=inn.X-PiazzaAtlas.Width/2-3.5f,iz=PiazzaAtlas.Depth/2-inn.Y-inn.Depth/2;
            var drinkers=Send(Near(ix+6,iz,12),3000,new SpatialPoint(ix,iz,0),
                i=>new[]{Around(ix,iz,i<5?1.7f:3.1f,i<5?i*72f:(i-5)*51f)});
            // Three players by the fountain and those who stop to listen.
            var stage=new SpatialPoint(fx,fz-4.2f,0);
            var company=Near(fx,fz,14);
            var band=Send(company.Take(3).ToArray(),3000,new SpatialPoint(fx,fz-9,0),
                i=>new[]{(fx-1.4f+i*1.4f,fz-4.2f)});
            var audience=Send(company.Skip(3).ToArray(),3000,stage,
                i=>new[]{Around(stage.X,stage.Z,3.6f+i%2*1.3f,180-70+i*14f)});
            // Washing goes up onto the terraces.
            var washing=new List<VerticalErrand>();
            foreach(var id in new[]{'A','C','F','G','H'})
            {
                int building=Array.FindIndex(PiazzaAtlas.Buildings,b=>b.Id==id),floors=PiazzaAtlas.Buildings[building].Floors.Length;
                int top=PiazzaBuilder.Surface(building,floors-1),roof=PiazzaBuilder.Surface(building,floors);
                var lines=plan.Spots.Where(s=>s.Surface==roof).Select(s=>s.Stand).ToArray();
                if(lines.Length<2)continue;
                foreach(int servant in walkers.Where(o=>levels[o]==top).Take(2))
                {
                    var near=lines.OrderBy(l=>l.Distance(new SpatialPoint(people[servant].X,people[servant].Z,l.Height))).Take(2).ToArray();
                    washing.Add(new VerticalErrand(servant,60,new SpatialPoint(near[0].X,near[0].Z+1,near[0].Height),near));
                }
            }
            return new[]
            {
                new VerticalCityEvent("crier",600,2400,listeners),
                new VerticalCityEvent("merchant",2850,4650,porters),
                new VerticalCityEvent("patrol",5100,6600,march),
                new VerticalCityEvent("tavern",7350,9000,drinkers),
                new VerticalCityEvent("musicians",9300,10800,band.Concat(audience).ToArray()),
                new VerticalCityEvent("laundry",10950,12600,washing.ToArray()),
                // The lanterns take over from the sun until the match ends.
                new VerticalCityEvent("dusk",12600,14401,Array.Empty<VerticalErrand>())
            };
        }

        private void Streets()
        {
            float fx=PiazzaAtlas.FountainX-PiazzaAtlas.Width/2,fz=PiazzaAtlas.Depth/2-PiazzaAtlas.FountainY;
            var drinking=plan.Spots.Where(s=>s.Surface==1&&Math.Abs(s.Stand.X-fx)<4&&Math.Abs(s.Stand.Z-fz)<4).Select(s=>s.Stand).ToArray();
            var counters=new List<SpatialPoint>();
            // Six stallholders.
            for(int i=0;i<PiazzaAtlas.Stalls.Length;i++)
            {
                var (ax,ay)=PiazzaAtlas.Stalls[i];
                float x=ax-PiazzaAtlas.Width/2,z=PiazzaAtlas.Depth/2-ay,face=i<3?1:-1;
                Keeper(Free(1,x,z+face*.2f,true),1,0,face);
                counters.AddRange(new[]{-2.2f,0f,2.2f}.Select(dx=>Free(1,x+dx,z+face*2f)));
            }
            // Twelve people doing their shopping.
            for(int i=0;i<12;i++)
            {
                var stops=new List<SpatialPoint>{counters[i*5%counters.Count],counters[(i*7+4)%counters.Count],
                    counters[(i*11+9)%counters.Count]};
                if(i%3==0&&drinking.Length>0)stops.Add(drinking[i%drinking.Length]);
                Walker(1,stops,120+i*23%180);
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
            foreach(var (dx,dz) in new[]{(-2.2f,-5.8f),(-.6f,-6.4f),(1.2f,-5.9f),(-1.5f,-7.5f),(.6f,-7.6f)})
                Stander(Free(1,lx+dx,lz+dz,true),0,1);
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
            foreach(var alley in alleys)Walker(1,alley.Select(p=>Free(1,p.Item1,p.Item2)).ToList(),240);
            // Four porters and runners who cross the whole quarter.
            var errands=new[]
            {
                new[]{(-72f,24f),(-8f,-10f),(36f,-26f)},
                new[]{(70f,20f),(14f,-24f),(-24f,-2f)},
                new[]{(-4f,56f),(6f,6f),(2f,-55f)},
                new[]{(30f,-55f),(-20f,8f),(36f,44f)}
            };
            foreach(var errand in errands)Walker(1,errand.Select(p=>Free(1,p.Item1,p.Item2)).ToList(),60);
        }
    }
}
