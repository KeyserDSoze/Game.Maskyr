using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// Explicit offline study exports only; no live v2 admission endpoint.
internal static class VerticalStudyExport
{
    private static float[] Point(SpatialPoint p)=>new[]{p.X,p.Z,p.Height};
    internal static object Move(int entity,EdgeMoveKind kind,SpatialPoint from,SpatialPoint to,int tick,int ticks)=>
        new{entityId=entity,kind=kind.ToString().ToLowerInvariant(),from=new{x=from.X,z=from.Z,height=from.Height},
            to=new{x=to.X,z=to.Z,height=to.Height},tick,ticks};
    internal static byte[] Layout()=>Layout(VerticalDistrict.Create());
    internal static byte[] LayoutV3()=>Layout(VerticalDistrict.CreateV3());
    internal static byte[] LayoutV3Baseline()=>Layout(VerticalDistrict.CreateV3(false));
    internal static byte[] LayoutPiazza()=>Layout(LiveDistrict.Current);
    private static byte[] Layout(VerticalDistrict d)
    {
        var b=d.Map.Bounds;
        var original=JsonSerializer.SerializeToUtf8Bytes(new
        {
            version=d.MapId==VerticalDistrict.Id?2:d.Piazza!=null?4:3,map=d.MapId,
            bounds=new[]{b.MinX,b.MaxX,b.MinZ,b.MaxZ,b.MinHeight,b.MaxHeight},
            boxes=d.Boxes.Select(box=>new{center=Point(box.Center),size=Point(box.Size)}),
            surfaces=d.Surfaces.Select(s=>new{id=s.Id,minX=s.MinX,maxX=s.MaxX,minZ=s.MinZ,maxZ=s.MaxZ,height=s.Height}),
            links=d.Links.Select(l=>new{id=l.Id,from=l.From,to=l.To,kind=l.Kind.ToString().ToLowerInvariant(),
                durationTicks=l.DurationTicks,entry=Point(l.Entry),exit=Point(l.Exit),
                path=l.PathFrom(l.Entry).Skip(1).Select(Point),outward=new[]{l.Outward.X,l.Outward.Z},walkway=l.IsWalkway}),
            // A bed also says where its sleeper lies and which way the head goes.
            activities=d.Activities.Select(a=>a.Kind==VerticalActivity.Sleep?
                (object)new{x=a.Stand.X,z=a.Stand.Z,height=a.Stand.Height,face=new[]{a.FaceX,a.FaceZ},
                    kind=a.Kind.ToString().ToLowerInvariant(),lie=new[]{a.LieX,a.LieZ},head=new[]{a.HeadX,a.HeadZ}}:
                new{x=a.Stand.X,z=a.Stand.Z,height=a.Stand.Height,face=new[]{a.FaceX,a.FaceZ},kind=a.Kind.ToString().ToLowerInvariant()}),
            buildings=d.Buildings.Select(x=>new{kind=x.Kind,street=x.Street,min=new[]{x.MinX,x.MinZ},max=new[]{x.MaxX,x.MaxZ},height=x.Height}),
            ledges=d.Ledges.Select(l=>new{id=l.Id,surface=l.Surface,block=l.Block,height=l.Height,x=l.X,z=l.Z,normal=new[]{l.NormalX,l.NormalZ}}),
            bridges=d.Bridges.Select(b=>new{id=b.Id,surface=b.Surface,from=b.From,to=b.To,alongX=b.AlongX,height=b.Height,min=new[]{b.MinX,b.MinZ},max=new[]{b.MaxX,b.MaxZ}}),
            rooms=d.Rooms.Select(r=>new{block=r.Block,kind=r.Kind,min=new[]{r.MinX,r.MinZ},max=new[]{r.MaxX,r.MaxZ},height=r.Height,door=new[]{r.DoorX,r.DoorZ},normal=new[]{r.NormalX,r.NormalZ},doorU=r.DoorU,width=r.Width}),
            pulleys=d.Pulleys.Select(p=>new{id=p.Id,x=p.Ride.Entry.X,z=p.Ride.Entry.Z,height=p.Ride.Exit.Height,
                outward=new[]{p.OutwardX,p.OutwardZ}}),
            handholds=d.Handholds.Select(h=>new{x=h.X,z=h.Z,height=h.Height,normal=new[]{h.NormalX,h.NormalZ}}),
            // Only holds say so: the other maps' layouts, and their committed fixtures, are unchanged.
            hangEdges=d.HangEdges.Select(e=>e.Surface==0?(object)new{a=Point(e.A),b=Point(e.B),outward=new[]{e.OutwardX,e.OutwardZ},wall=e.Wall,hold=true}:
                new{a=Point(e.A),b=Point(e.B),outward=new[]{e.OutwardX,e.OutwardZ},wall=e.Wall}),
            lofts=d.Lofts.Select(l=>new{block=l.Block,surface=l.Surface,kind=l.Kind,min=new[]{l.MinX,l.MinZ},max=new[]{l.MaxX,l.MaxZ},floor=l.Floor,ceiling=l.Ceiling,
                stairFrom=new[]{l.StairX0,l.StairZ0},stairTo=new[]{l.StairX1,l.StairZ1},normal=new[]{l.NormalX,l.NormalZ}}),
            storeys=d.Storeys.Select(s=>new{block=s.Block,surface=s.Surface,min=new[]{s.MinX,s.MinZ},max=new[]{s.MaxX,s.MaxZ},
                floor=s.Floor,ceiling=s.Ceiling,stairFrom=new[]{s.StairFrom.X,s.StairFrom.Z},
                stairTo=new[]{s.StairTo.X,s.StairTo.Z},normal=new[]{s.NormalX,s.NormalZ}}),
            houseFurnitureBoxes=d.HouseFurnitureBoxes,
            shopFixtures=d.ShopFixtures.Select(f=>new{block=f.Block,kind=f.Kind,center=Point(f.Center),size=Point(f.Size),yaw=f.Yaw}),
            storeyFurniture=d.StoreyFurniture.Select(f=>new{surface=f.Surface,kind=f.Kind,center=Point(f.Center),size=Point(f.Size),yaw=f.Yaw}),
            passages=d.Passages.Select(p=>new{id=p.Id,surface=p.Surface,from=p.FromLoft,to=p.ToLoft,alongX=p.AlongX,height=p.Height,min=new[]{p.MinX,p.MinZ},max=new[]{p.MaxX,p.MaxZ}}),
            towers=d.Towers.Select(t=>new{block=t.Block,style=t.Style,x=t.X,z=t.Z,size=new[]{t.SizeX,t.SizeZ},baseHeight=t.BaseHeight,height=t.Height}),
            props=d.Props.Select(p=>new{id=p.Id,kind=p.Kind,surface=p.SurfaceId,x=p.X,z=p.Z,height=p.Height,size=new[]{p.SizeX,p.SizeZ},face=new[]{p.FaceX,p.FaceZ}}),
            keepers=d.Roster.Keepers.Select(k=>new{ordinal=k.Ordinal,stall=k.StallId,x=d.Roster.Civilians[k.Ordinal].X,z=d.Roster.Civilians[k.Ordinal].Z,facing=new[]{k.FacingX,k.FacingZ}})
        });
        if(d.Windows.Count==0&&d.Palazzo==null&&d.Piazza==null)return original;
        using var doc=JsonDocument.Parse(original);
        using var stream=new MemoryStream();
        using(var writer=new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach(var property in doc.RootElement.EnumerateObject())property.WriteTo(writer);
            writer.WritePropertyName("windows");
            // Only a facade's windows are ever locked, so only they say so.
            JsonSerializer.Serialize(writer,d.Windows.Select(w=>w.Facade?(object)new{id=w.Id,block=w.Block,surface=w.Surface,
                    balcony=w.BalconySurface,offset=w.BalconyOffset,x=w.X,z=w.Z,floor=w.Floor,normal=new[]{w.NormalX,w.NormalZ},night=w.LocksAtNight}:
                new{id=w.Id,block=w.Block,surface=w.Surface,
                    balcony=w.BalconySurface,offset=w.BalconyOffset,x=w.X,z=w.Z,floor=w.Floor,normal=new[]{w.NormalX,w.NormalZ}}));
            if(d.Palazzo is { } house)
            {
                (float x0,float x1,float z0,float z1) lower=house.LowerStairwell,upper=house.UpperStairwell;
                writer.WritePropertyName("palazzo");
                JsonSerializer.Serialize(writer,new
                {
                    min=new[]{VerticalPalazzo.MinX,VerticalPalazzo.MinZ},max=new[]{VerticalPalazzo.MaxX,VerticalPalazzo.MaxZ},
                    upper=VerticalPalazzo.Upper,roof=VerticalPalazzo.Roof,
                    door=new[]{VerticalPalazzo.CenterX,VerticalPalazzo.DoorHalfWidth,VerticalPalazzo.DoorHeight},
                    lowerStairwell=new[]{lower.x0,lower.x1,lower.z0,lower.z1},
                    upperStairwell=new[]{upper.x0,upper.x1,upper.z0,upper.z1},
                    panes=house.Panes.Select(p=>new{x=p.X,z=p.Z,sill=p.Sill,height=p.Height,width=p.Width,normal=new[]{p.NormalX,p.NormalZ}}),
                    balconies=house.Balconies.Select(b=>new{window=b.Window,min=new[]{b.MinX,b.MinZ},max=new[]{b.MaxX,b.MaxZ},floor=b.Floor,normal=new[]{b.NormalX,b.NormalZ}}),
                    partitions=house.Partitions.Select(p=>new{center=Point(p.Center),size=Point(p.Size)}),
                    furniture=house.Furniture.Select(f=>new{surface=f.Surface,kind=f.Kind,center=Point(f.Center),size=Point(f.Size),yaw=f.Yaw}),
                    hiddenBoxes=house.HiddenBoxes
                });
            }
            if(d.Piazza is { } plan)
            {
                writer.WritePropertyName("piazza");
                JsonSerializer.Serialize(writer,Piazza(plan));
            }
            writer.WriteEndObject();
        }
        return stream.ToArray();
    }
    // Atlas metres run from the north-west corner; the game's origin is the middle of the quarter.
    private static float[] Place(float x,float y)=>new[]{x-PiazzaAtlas.Width/2,PiazzaAtlas.Depth/2-y};
    private static object Piazza(PiazzaPlan plan)=>new
    {
        buildings=PiazzaAtlas.Buildings.Select(b=>new{id=b.Id.ToString(),name=b.Name,min=Place(b.X,b.Y+b.Depth),max=Place(b.X+b.Width,b.Y),
            heights=Enumerable.Range(0,b.Heights.Length).Select(level=>PiazzaBuilder.Height(b,level)),stairs=b.Stairs,roof=b.Roof.Select(r=>r.ToString()),
            cells=Enumerable.Range(0,9).Select(cell=>PiazzaBuilder.Cell(b,cell)).Select(c=>new[]{c.X0,c.X1,c.Z0,c.Z1})}),
        rooms=plan.Rooms.Select(r=>new{building=r.Building,floor=r.Floor,cell=r.Cell,surface=r.Surface,use=r.Use.ToString(),trade=r.Trade.ToString(),
            min=new[]{r.MinX,r.MinZ},max=new[]{r.MaxX,r.MaxZ},height=r.Height,ceiling=r.Ceiling}),
        eveningTick=VerticalCityProgram.EveningTick,
        doors=plan.Doors.Select(d=>new{id=d.Id,kind=d.Kind.ToString().ToLowerInvariant(),x=d.X,z=d.Z,floor=d.Floor,
            width=d.Width,height=d.Height,depth=d.Depth,normal=new[]{d.NormalX,d.NormalZ},night=d.LocksAtNight}),
        openings=plan.Openings.Select(o=>new{building=o.Building,floor=o.Floor,kind=o.Kind,x=o.X,z=o.Z,height=o.Height,
            width=o.Width,bottom=o.Bottom,top=o.Top,alongX=o.AlongX}),
        furniture=plan.Furniture.Select(f=>new{kind=f.Kind,surface=f.Surface,x=f.X,z=f.Z,height=f.Height,
            size=new[]{f.SizeX,f.SizeZ,f.SizeY},face=new[]{f.FaceX,f.FaceZ},room=f.Room,box=f.Box}),
        flights=plan.Flights.Select(f=>new{building=f.Building,cell=f.Cell,floor=f.Floor,link=f.Link,bottom=Point(f.Bottom),
            rim=Point(f.Rim),landing=Point(f.Landing),halfWidth=f.HalfWidth,outward=new[]{f.OutwardX,f.OutwardZ}}),
        fountain=Place(PiazzaAtlas.FountainX,PiazzaAtlas.FountainY),loggetta=Place(PiazzaAtlas.LoggiaX,PiazzaAtlas.LoggiaY),
        well=Place(PiazzaAtlas.WellX,PiazzaAtlas.WellY),shrine=Place(PiazzaAtlas.ShrineX,PiazzaAtlas.ShrineY),
        stalls=PiazzaAtlas.Stalls.Select(s=>Place(s.X,s.Y)),carts=PiazzaAtlas.Carts.Select(c=>Place(c.X,c.Y)),
        spawns=PiazzaAtlas.Spawns.Take(8).Select(s=>Place(s.X,s.Y)),
        roles=plan.Roles
    };
    internal static byte[] Snapshot(VerticalPracticeArena arena,int slot,string mode)
    {
        var own=arena.PrivateFor(slot);
        var self=new Dictionary<string,object>
        {
            ["entityId"]=own.EntityId,["ack"]=own.Ack,["score"]=own.Score,["x"]=own.Position.X,["z"]=own.Position.Z,
            ["height"]=own.Position.Height,["alive"]=own.Alive,["incomingUntilTick"]=own.IncomingUntil,
            ["stunnedUntilTick"]=own.StunnedUntil,["targetAppearance"]=own.TargetAppearance,["round"]=own.Round,
            ["hunter"]=own.Hunter,["social"]=own.Social
        };
        if(own.Household!=PalaceHint.None)self["household"]=own.Household.ToString().ToLowerInvariant();
        if(own.ProtectedUntil>0)self["protectedUntilTick"]=own.ProtectedUntil;
        if(own.Radar is { } fix)self["radar"]=new{sector=fix.Sector,band=fix.Band};
        var frame=new Dictionary<string,object>
        {
            ["version"]=2,["map"]=arena.MapId,["mode"]=mode,["tick"]=arena.Tick,["remainingMs"]=arena.RemainingMs,
            ["state"]=arena.Finished?"finished":"running",
            ["entities"]=arena.PublicSnapshot().Select(b=>new{entityId=b.EntityId,appearance=b.Appearance,
                x=b.Position.X,z=b.Position.Z,height=b.Position.Height,facingX=b.FacingX,facingZ=b.FacingZ,
                speed=b.Speed,visible=b.Visible,motion=b.Motion.ToString().ToLowerInvariant(),windup=b.Windup,staggered=b.Staggered}).ToArray(),
            ["self"]=self
        };
        // Omit empty optional collections to keep ordinary frames compact.
        var cues=arena.PublicStairCues();
        if(cues.Length>0)
            frame["stairCues"]=cues.Select(c=>new{entityId=c.Entity,kind=c.Kind.ToString().ToLowerInvariant(),side=c.Side,until=c.Until});
        var loose=arena.PublicMovables();
        if(loose.Length>0)
            frame["movables"]=loose.Select(m=>new{id=m.Id,kind=m.Kind.ToString().ToLowerInvariant(),state=m.State.ToString().ToLowerInvariant(),
                x=m.Position.X,z=m.Position.Z,height=m.Position.Height,holder=m.Holder}).ToArray();
        var moves=arena.PublicMoves();
        if(moves.Length>0)frame["moves"]=moves.Select(m=>Move(m.EntityId,m.Kind,m.From,m.To,m.Tick,m.Ticks)).ToArray();
        var openWindows=arena.OpenWindows();
        if(openWindows.Length>0)frame["openWindows"]=openWindows;
        var openDoors=arena.OpenDoors();
        if(openDoors.Length>0)frame["openDoors"]=openDoors;
        if(arena.PublicCityEvent() is { } city)frame["city"]=new{kind=city.Kind,since=city.Since,line=city.Line,x=city.At.X,z=city.At.Z};
        return JsonSerializer.SerializeToUtf8Bytes(frame);
    }
    internal static byte[] Fixtures()
    {
        var cases=new List<object>();
        foreach(string mode in new[]{"assassinate","manhunt"})
        {
            var d=VerticalDistrict.Create();bool teams=mode=="manhunt";
            var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),mode,17,
                teams?new[]{new SpatialSpawn(1,new(0,-10.5f,0)),new SpatialSpawn(2,new(8,-12,0)),
                    new SpatialSpawn(3,new(0,-12,0)),new SpatialSpawn(4,new(5,-12,0))}:
                    new[]{new SpatialSpawn(1,new(0,-12,0)),new SpatialSpawn(2,new(0,-10.5f,0)),
                    new SpatialSpawn(3,new(5,-12,0)),new SpatialSpawn(4,new(8,-12,0))},Array.Empty<SpatialPoint>());
            var frames=Enumerable.Range(0,4).Select(_=>new List<object>()).ToArray();
            void Capture()
            {
                for(int slot=1;slot<=4;slot++)
                    frames[slot-1].Add(new{highestSent=a.PrivateFor(slot).Ack,json=System.Text.Encoding.UTF8.GetString(Snapshot(a,slot,mode))});
            }
            void Submit(int slot,VerticalIntent intent)
            {if(!a.Submit(slot,intent))throw new InvalidOperationException("Fixture intent rejected.");}
            Capture();
            int attacker=teams?3:1,victim=teams?1:2;
            Submit(attacker,new VerticalIntent(1,0,0,false,VerticalAction.Strike,a.PrivateFor(victim).EntityId));a.Step();Capture();
            if(!teams)
            {
                Submit(2,new VerticalIntent(1,0,0,false,VerticalAction.Parry));a.Step();Capture();
                Submit(2,new VerticalIntent(2,0,0,false,VerticalAction.Strike,a.PrivateFor(1).EntityId));a.Step();Capture();
            }
            for(int i=0;i<9;i++)a.Step();
            Capture();
            int jumper=teams?4:3;
            Submit(jumper,new VerticalIntent(1,0,1,true,VerticalAction.Jump));a.Step();
            for(int i=0;i<12;i++)a.Step();
            Capture();
            for(int i=0;i<30;i++)a.Step();
            Capture();
            for(int i=0;i<4;i++)cases.Add(new{mode,slot=i+1,frames=frames[i]});
        }
        return JsonSerializer.SerializeToUtf8Bytes(cases);
    }
    internal static void WriteFixtures(string path)=>File.WriteAllBytes(Path.GetFullPath(path),Fixtures());
    internal static void WriteLayout(string path)=>File.WriteAllBytes(Path.GetFullPath(path),Layout());
    internal static void WriteLayoutV3(string path)=>File.WriteAllBytes(Path.GetFullPath(path),LayoutV3());
    internal static void WriteLayoutV3Baseline(string path)=>File.WriteAllBytes(Path.GetFullPath(path),LayoutV3Baseline());
    internal static void WriteLayoutPiazza(string path)=>File.WriteAllBytes(Path.GetFullPath(path),LayoutPiazza());
    internal static void Probe()
    {
        var d=VerticalDistrict.Create();var evidence=VerticalStudyScenario.Run(d,new SpatialBlockoutWorld(d),()=>{});
        Console.WriteLine(JsonSerializer.Serialize(new{map=VerticalDistrict.Id,ticks=evidence.Ticks,parried=evidence.Parried,
            counterHit=evidence.CounterHit,jumpLanded=evidence.JumpLanded,jumpPeak=evidence.JumpPeak,world="managed-reference"}));
    }
}

