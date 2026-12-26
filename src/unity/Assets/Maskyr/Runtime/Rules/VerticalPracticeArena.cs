using System;
using System.Collections.Generic;
using System.Linq;
#nullable enable

namespace Maskyr.Rules
{
    public enum VerticalAction {None,Jump,Traverse,Strike,Parry,Social,Interact,Yield,Release,Pass,Use}
    // What a Use command does, to the thing its target names: a door or hatch, a window, an edge or hold
    // (its place in the district's hang edges, from one), a pulley or a loose thing.
    public enum VerticalUse {None,Door,DoorThrough,Window,WindowThrough,WindowLeap,Rim,Pulley,Thing,Hold}
    public readonly struct VerticalIntent
    {
        public readonly int Sequence,Target,Link;
        public readonly float X,Z;
        public readonly bool Run;
        public readonly VerticalAction Action;
        public VerticalIntent(int sequence,float x,float z,bool run,VerticalAction action=VerticalAction.None,int target=0,int link=0)
        {Sequence=sequence;X=x;Z=z;Run=run;Action=action;Target=target;Link=link;}
        public bool Valid=>Sequence>0&&X>=-1&&X<=1&&Z>=-1&&Z<=1&&
            Action>=VerticalAction.None&&Action<=VerticalAction.Use&&
            (Action==VerticalAction.Use?Target>0&&Link>(int)VerticalUse.None&&Link<=(int)VerticalUse.Hold:
            (Action==VerticalAction.Strike||Action==VerticalAction.Social?Target>=0:Target==0)&&
            (Action==VerticalAction.Traverse?Link>0:Link==0));
    }
    public readonly struct SpatialSpawn
    {
        public readonly int Slot,Surface;
        public readonly SpatialPoint Position;
        public SpatialSpawn(int slot,SpatialPoint position,int surface=1){Slot=slot;Position=position;Surface=surface;}
    }
    public readonly struct VerticalPublicBody
    {
        public readonly int EntityId,Appearance;
        public readonly SpatialPoint Position;
        public readonly float FacingX,FacingZ,Speed;
        public readonly bool Visible;
        public readonly TraversalState Motion;
        public readonly bool Windup,Staggered;
        public VerticalPublicBody(int id,int appearance,SpatialPoint p,float x,float z,float speed,bool visible,TraversalState motion,bool windup,bool staggered)
        {EntityId=id;Appearance=appearance;Position=p;FacingX=x;FacingZ=z;Speed=speed;Visible=visible;Motion=motion;Windup=windup;Staggered=staggered;}
    }
    // Who is on the move on a wall, and from where to where.
    public readonly struct VerticalPublicMove
    {
        public readonly int EntityId;
        public readonly EdgeMoveKind Kind;
        public readonly SpatialPoint From,To;
        public readonly int Tick,Ticks;
        public VerticalPublicMove(int id,EdgeMove move){EntityId=id;Kind=move.Kind;From=move.From;To=move.To;Tick=move.Tick;Ticks=move.Ticks;}
    }
    // A deliberately vague fix on the target: one of twelve directions (none
    // when very close) and how near they are, from 0 far to 3 at hand.
    public readonly struct VerticalRadar
    {
        public readonly int Sector,Band;
        public VerticalRadar(int sector,int band){Sector=sector;Band=band;}
    }
    public readonly struct VerticalPrivateBody
    {
        public readonly int EntityId,Ack,Score,IncomingUntil,StunnedUntil,TargetAppearance,Round,ProtectedUntil;
        public readonly SpatialPoint Position;
        public readonly bool Alive,Hunter,Social;
        public readonly PalaceHint Household;
        public readonly VerticalRadar? Radar;
        public VerticalPrivateBody(int id,int ack,int score,int incoming,int stunned,int target,int round,SpatialPoint p,bool alive,bool hunter,bool social=false,PalaceHint household=PalaceHint.None,int protectedUntil=0,VerticalRadar? radar=null)
        {EntityId=id;Ack=ack;Score=score;IncomingUntil=incoming;StunnedUntil=stunned;TargetAppearance=target;Round=round;Position=p;Alive=alive;Hunter=hunter;Social=social;Household=household;ProtectedUntil=protectedUntil;Radar=radar;}
    }

    // Isolated v2 practice study. No ability, XP, persistence, ticket or production room coupling.
    public sealed partial class VerticalPracticeArena:IContextualCombatWorld
    {
        private sealed class Body
        {
            public readonly int Id,Slot,Appearance;
            public readonly SpatialSpawn Spawn;
            public TraversalBody Motion;
            public float FacingX,FacingZ=1,Speed,VelocityX,VelocityZ;
            public int SocialAvoidSide,SocialAvoidUntil,YieldUntil,PushUntil,SqueezeUntil,Stalled;
            public float YieldX,YieldZ,YieldForwardX,YieldForwardZ;
            public bool YieldFast,Immovable,Sociable;
            public VerticalGetaway? Heist;
            public VerticalBearer? Bearer;
            public bool Visible=true;
            public int CivilianRespawn,PlungeVictim;
            public VerticalCivilianRoute? Route;
            public VerticalRoundsRoutine? Rounds;
            // Set while something in the city takes them away from their day.
            public VerticalRoundsRoutine? Errand;
            public SpatialPoint[] SocialPath=Array.Empty<SpatialPoint>();
            public SpatialPoint SocialDestination;
            public int SocialWaypoint,SocialPlannedAt;
            public bool SocialMotion;
            public bool Keeper,Scene,Staff;
            // The seat a person has taken, and the step they get up with.
            public VerticalActivitySpot? Seat;
            // Where this townsperson goes to lie down once the light goes.
            public SpatialPoint? Night;
            public SpatialPoint? Rise;
            public int SeatBlocked;
            // On the way to something looked at from a few steps off.
            public Approach? Approach;
            // The door being passed through, and where that ends.
            public int Passing,PassUntil;
            public SpatialPoint PassTo;
            public VerticalTrade Trade;
            public int GroupedSince=-1;
            public float SpawnFx,SpawnFz=1;
            public Body(int id,SpatialSpawn spawn,int appearance,TraversalBody motion)
            {Id=id;Slot=spawn.Slot;Appearance=appearance;Spawn=spawn;Motion=motion;}
        }
        private readonly Dictionary<(int,StairCueKind),StairCue> stairCues=new();
        private readonly Dictionary<(int,StairCueKind),int> lastStairCue=new();
        public StairCue[] PublicStairCues()=>stairCues.Values.Where(c=>c.Until>Tick&&bodies.TryGetValue(c.Entity,out var b)&&Live(b))
            .OrderBy(c=>c.Entity).ThenBy(c=>c.Kind).ToArray();
        private readonly CrowdPassage crowdPassage=new();
        private void Cue(int id,StairCueKind kind,int side,int duration,int cooldown)
        {
            var key=(id,kind);
            if(cooldown>0&&lastStairCue.TryGetValue(key,out int last)&&Tick-last<cooldown)return;
            stairCues[key]=new StairCue(id,kind,side,Tick+duration);lastStairCue[key]=Tick;
        }
        private void UpdateStairCues(IReadOnlyList<StairTraveler> traffic)
        {
            foreach(var key in stairCues.Where(p=>p.Value.Until<=Tick).Select(p=>p.Key).ToArray())stairCues.Remove(key);
            foreach(var t in traffic)
            {
                if(Math.Abs(t.Offset)>.15f)Cue(t.Id,StairCueKind.Lean,Math.Sign(t.Offset)*t.Direction,2,0);
                if(t.Direction<0)continue;
                foreach(var d in traffic.Where(d=>d.Flight==t.Flight&&d.Direction<0))
                {
                    float distance=d.Progress-t.Progress;
                    if(distance<-.15f||distance>StairTraffic.RequestDistance)continue;
                    if(distance<=StairTraffic.BrushDistance&&t.Running)
                    {
                        int side=Math.Sign(d.Offset-t.Offset)*t.Direction;
                        Cue(t.Id,StairCueKind.Brush,side==0?1:side,30,90);
                        Cue(d.Id,StairCueKind.Complaint,1,55,120);
                    }
                    else if(!t.Yielding&&!t.Running&&Math.Abs(t.Offset)<.4f)
                        Cue(d.Id,StairCueKind.Request,1,55,120);
                }
            }
        }
        // Anyone can shoulder anyone who is not holding a post, residents and
        // players alike, so a shove never reveals who is controlled.
        private const int ShoveTicks=12;
        private void UpdateCrowdPassage()
        {
            // Whoever is landed on or squeezed past steps straight away.
            foreach(var slot in OrderedSlots())
            {
                var player=players[slot];
                if(!Available(player)||player.Motion.State!=TraversalState.Grounded)continue;
                var p=player.Motion.Position;
                foreach(var other in bodies.Values)
                {
                    // Someone steering is never taken over; they walk out of it themselves.
                    if(other==player||other.Immovable||!Available(other)||other.YieldUntil>Tick||
                       other.Slot>0&&Steering(other.Slot)||!VerticalCrowdWorld.Overlap(p,other.Motion.Position))continue;
                    float x=other.Motion.Position.X-p.X,z=other.Motion.Position.Z-p.Z,d=(float)Math.Sqrt(x*x+z*z);
                    if(d<.001f){x=-player.FacingZ;z=player.FacingX;d=1;}
                    other.YieldX=other.YieldForwardX=x/d;other.YieldZ=other.YieldForwardZ=z/d;
                    other.YieldFast=false;other.YieldUntil=Tick+ShoveTicks;
                    Cue(other.Id,StairCueKind.Complaint,1,55,120);
                }
            }
            foreach(var slot in OrderedSlots())
            {
                var player=players[slot];var input=inputs[slot];
                if(!Available(player)||player.YieldUntil>Tick||Tick-input.Received>8||input.X*input.X+input.Z*input.Z<.01f)continue;
                var p=player.Motion.Position;
                foreach(var other in bodies.Values)
                {
                    if(other==player||other.Immovable||!Available(other)||other.Motion.SurfaceId!=player.Motion.SurfaceId)continue;
                    var q=other.Motion.Position;
                    if(Math.Abs(q.Height-p.Height)>.1f)continue;
                    int side=crowdPassage.Observe(player.Id,other.Id,Tick,input.X,input.Z,q.X-p.X,q.Z-p.Z,input.Run);
                    if(side==0)continue;
                    if(other.YieldUntil<=Tick)
                    {
                        float length=(float)Math.Sqrt(input.X*input.X+input.Z*input.Z);
                        float x=input.X/length,z=input.Z/length;
                        // Step along the open side with a small forward component.
                        other.YieldX=-z*side+.25f*x;other.YieldZ=x*side+.25f*z;
                        other.YieldForwardX=x;other.YieldForwardZ=z;
                        other.YieldFast=input.Run;other.YieldUntil=Tick+ShoveTicks;
                        player.PushUntil=Tick+ShoveTicks/2;
                    }
                    Cue(player.Id,StairCueKind.Brush,side,20,45);
                    Cue(other.Id,StairCueKind.Complaint,-side,55,120);
                }
            }
            crowdPassage.Prune(Tick);
        }
        private bool Steering(int slot)
        {var input=inputs[slot];return Tick-input.Received<=8&&input.X*input.X+input.Z*input.Z>=.01f;}
        private static bool StepAside(Body b)
        {
            float pace=b.YieldFast?.55f:.75f;
            bool Try(float x,float z)
            {
                float length=(float)Math.Sqrt(x*x+z*z);
                return b.Motion.TryWalk(x/length*pace,z/length*pace,b.YieldFast);
            }
            // A wall or another person may block the preferred side.
            return Try(b.YieldX,b.YieldZ)||
                Try(2*b.YieldForwardX*.25f-b.YieldX,2*b.YieldForwardZ*.25f-b.YieldZ)||
                Try(b.YieldForwardX,b.YieldForwardZ);
        }
        // Side-effect free probe used to choose a way around a narrow obstacle.
        private bool ClearPath(int entity,SpatialPoint from,SpatialPoint to)
        {
            const float radius=SpatialBlockoutWorld.Radius,height=SpatialBlockoutWorld.Height;
            if(!ClearOfScene(from,to))return false;
            foreach(var other in bodies.Values)
            {
                if(other.Id==entity||!Live(other))continue;
                var p=other.Motion.Position;
                var body=new SpatialBox(new SpatialPoint(p.X,p.Z,p.Height+height/2),new SpatialPoint(radius*2,radius*2,height));
                if(SpatialBlockoutWorld.Segment(from,to,body,radius,height))return false;
            }
            return true;
        }
        private bool ClearOfScene(SpatialPoint from,SpatialPoint to)=>district.ClearForBody(from,to)&&
            doors.Blocking(from,to,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height)==0&&
            !windows.Shuttered(from,to,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height);
        private TraversalBody NewBody(int id,int surface,SpatialPoint position,bool player)=>
            new TraversalBody(id,district.Map,world,surface,position,l=>windows.Allows(l)&&palaces.CanTraverse(id,l,Tick),
                (from,to)=>palaces.CanLand(id,from,to,Tick),(from,to)=>windows.AllowsMove(from,to)&&palaces.CanMove(id,from,to,Tick)&&GuardAllows(id,from,to),
                player?(Func<SpatialPoint,SpatialPoint,bool>)ClearOfScene:null,
                player?(Func<SpatialPoint,SpatialPoint,bool>)((from,to)=>ClearPath(id,from,to)):null);
        // Off the ground nothing in the crowd stops a body; on it only a player
        // squeezing past, and never through somebody holding a post.
        private bool Passes(int entity,int other)
        {
            if(!bodies.TryGetValue(entity,out var b))return false;
            if(b.Motion.State!=TraversalState.Grounded&&!b.Motion.OnStair)return true;
            return b.SqueezeUntil>Tick&&bodies.TryGetValue(other,out var o)&&!o.Immovable;
        }
        // A player held back by people, not by walls, slips through them.
        private const int SqueezeTicks=8,WalkPatience=10,RunPatience=2,StairPatience=60,StairSqueeze=30,JamSqueeze=90;
        private void Squeeze(Body b,Input input,SpatialPoint before)
        {
            float length=(float)Math.Sqrt(input.X*input.X+input.Z*input.Z);
            if(length<.3f||b.Motion.State!=TraversalState.Grounded){b.Stalled=0;return;}
            var p=b.Motion.Position;
            float expected=(input.Run?TraversalBody.RunSpeed:TraversalBody.WalkSpeed)*Math.Min(1,length)/AuthoritativeArena.TickRate;
            bool held=false,inside=false;
            foreach(var other in bodies.Values)
            {
                if(other==b||other.Immovable||!Live(other))continue;
                var q=other.Motion.Position;
                if(Math.Abs(q.Height-p.Height)>=1)continue;
                float dx=q.X-p.X,dz=q.Z-p.Z,distance=(float)Math.Sqrt(dx*dx+dz*dz);
                inside|=VerticalCrowdWorld.Overlap(p,q);
                held|=distance<1.3f&&dx*input.X+dz*input.Z>.3f*distance*length;
            }
            b.Stalled=held&&before.Distance(p)<expected*.5f?b.Stalled+1:0;
            if(b.Stalled>=(input.Run?RunPatience:WalkPatience)||b.SqueezeUntil>Tick&&inside)b.SqueezeUntil=Tick+SqueezeTicks;
        }
        private SocialNeighbor[] walkingNeighbors=Array.Empty<SocialNeighbor>();
        private IReadOnlyDictionary<int,SocialPresence> socialPresence=new Dictionary<int,SocialPresence>();
        private readonly Dictionary<int,int> nextInitiative=new();
        private sealed class Input
        {
            public int Ack,Received,ActionReceived;
            public float X,Z;
            public bool Run,Yield;
            public VerticalAction Action;
            public int Target,Link;
            // A press late in the air or late in a move is used once, on the next grounded tick.
            public int BufferedJumpUntil=-1;
            // Ticks the movement heading has stayed put; a turning runner never commits to a wall.
            public int Steady;
            private float headingX,headingZ;
            public void Hold()
            {
                float length=(float)Math.Sqrt(X*X+Z*Z);
                if(length<.7f){Steady=0;return;}
                float x=X/length,z=Z/length;
                if(Steady>0&&x*headingX+z*headingZ>=.978f){Steady++;return;}
                Steady=1;headingX=x;headingZ=z;
            }
            public void Clear(){X=Z=0;Run=Yield=false;Action=VerticalAction.None;Target=Link=0;BufferedJumpUntil=-1;Steady=0;}
        }
        private readonly VerticalDistrict district;
        private readonly ISpatialArenaWorld world;
        private readonly VerticalFurnishingWorld? furnishings;
        private readonly string mode;
        private readonly MatchSession match;
        private readonly ContextualCombat combat;
        private readonly SocialGroups social;
        private readonly VerticalPalaceHouseholds palaces;
        private readonly VerticalWindowState windows;
        public int[] OpenWindows()=>windows.OpenIds();
        private int nextSocialTick;
        private readonly Random socialRandom;
        private readonly bool movingCrowd,canonicalRoster;
        private readonly List<Body> civilianBodies=new();
        private readonly Dictionary<int,Body> bodies=new(),players=new();
        private readonly Dictionary<int,Input> inputs=new();
        private readonly Dictionary<int,TrainingBot> trainingBots=new();
        private readonly bool training;
        private readonly int trainingSeed;
        private readonly TrainingDifficulty trainingLevel;
        // Loose objects exist only in solo training and friend rooms, where some townsfolk carry them as players do.
        private readonly VerticalMovables? movables;
        public int Tick=>combat.Tick;
        public string MapId=>district.MapId;
        public long RemainingMs=>match.RemainingMs;
        public bool Finished=>match.Finished;
        public VerticalPracticeArena(VerticalDistrict district,ISpatialArenaWorld world,string mode,int seed,
            IEnumerable<SpatialSpawn> spawns,IEnumerable<SpatialPoint> civilians,int seconds=480,bool movingCrowd=false,int[]? selectedAppearances=null,int appearanceLimit=6,int catalogSize=4,bool soloTraining=false,TrainingDifficulty trainingDifficulty=TrainingDifficulty.Standard,int trainingHumans=1)
        {
            this.district=district??throw new ArgumentNullException(nameof(district));
            if(world==null)throw new ArgumentNullException(nameof(world));
            var stairs=new VerticalStairWorld(district,world);
            furnishings=district.Rooms.Count>0?new VerticalFurnishingWorld(district,stairs):null;
            doors=new VerticalDoorState(district);
            leaves=new VerticalDoorWorld((ISpatialArenaWorld?)furnishings??stairs,doors){Pushed=DoorPushed};
            this.world=new VerticalCrowdWorld(leaves){Passes=Passes};this.mode=mode;
            var roster=spawns.OrderBy(s=>s.Slot).ToArray();
            var crowd=civilians.ToArray();
            canonicalRoster=crowd.SequenceEqual(district.Roster.Civilians);
            palaces=new VerticalPalaceHouseholds(district,movingCrowd&&canonicalRoster);
            windows=new VerticalWindowState(district.Windows);
            leaves.Shuttered=windows.Shuttered;FindSills();
            if(!roster.Select(s=>s.Slot).SequenceEqual(new[]{1,2,3,4})||crowd.Length>300||
                seconds<30||seconds>1800)throw new ArgumentException("Invalid vertical study roster.");
            match=new MatchSession(PracticeModeCatalog.Create(mode),new[]{1,2,3,4},seconds*1000L,seed,true);
            combat=new ContextualCombat(this);
            cityProgram=VerticalCityProgram.Draw(district.Roster,seed);
            this.movingCrowd=movingCrowd;returnRandom=new Random(unchecked(seed^0x4D3A11));socialRandom=new Random(unchecked(seed^0x5A217D));radarRandom=new Random(unchecked(seed^0x71C3A9));social=new SocialGroups(seed,district);nextSocialTick=120;
            // Legacy offline fixtures preserve their original selections. Live admissions supply trusted choices.
            var selected=selectedAppearances??Enumerable.Range(0,4).ToArray();
            if(!VerticalAvatarCatalog.ValidSize(catalogSize)||selected.Length!=4||selected.Any(i=>!VerticalAvatarCatalog.ValidIndex(i,catalogSize)))throw new ArgumentException("Four selected appearances required.");
            // Only those who walk the city wear the players' looks; fixed roles show what they are.
            var roles=movingCrowd&&canonicalRoster?district.Roster.RoleLooks.ToDictionary(r=>r.Ordinal,r=>r.Look):new Dictionary<int,int>();
            var walkers=Enumerable.Range(0,crowd.Length).Where(i=>!roles.ContainsKey(i)).ToArray();
            var worn=!movingCrowd&&selectedAppearances==null&&walkers.Length<selected.Distinct().Count()
                ?Enumerable.Range(0,walkers.Length).Select(i=>i%catalogSize).ToArray()
                :CrowdPalette.Create(selected,catalogSize,appearanceLimit,walkers.Length,unchecked(seed^0x317A));
            if(movingCrowd&&canonicalRoster)
                CrowdPalette.ArrangeFormations(worn,district.Roster.Groups
                    .Select(g=>g.Where(i=>!roles.ContainsKey(i)).Select(i=>Array.IndexOf(walkers,i)).ToArray())
                    .Where(g=>g.Length>=2).ToArray(),unchecked(seed^0x73251));
            var palette=new int[crowd.Length];
            foreach(var role in roles)palette[role.Key]=role.Value;
            for(int i=0;i<walkers.Length;i++)palette[walkers[i]]=worn[i];
            var ids=Enumerable.Range(1,roster.Length+crowd.Length).ToArray();var random=new Random(seed);
            for(int i=ids.Length-1;i>0;i--){int j=random.Next(i+1);int tmp=ids[i];ids[i]=ids[j];ids[j]=tmp;}
            for(int i=0;i<ids.Length;i++)
            {
                int ordinal=i-roster.Length;
                var scene=canonicalRoster&&ordinal>=0?district.Roster.SceneMembers.FirstOrDefault(m=>m.Ordinal==ordinal):default;
                int level=canonicalRoster&&ordinal>=0&&ordinal<district.Roster.CivilianSurfaces.Length?district.Roster.CivilianSurfaces[ordinal]:
                    scene.Surface>0?scene.Surface:1;
                var spawn=i<roster.Length?roster[i]:new SpatialSpawn(0,crowd[ordinal],level);
                if(!district.Map.Contains(spawn.Surface,spawn.Position)||!this.world.Register(ids[i],spawn.Position))
                    throw new InvalidOperationException("Spatial registration blocked.");
                int id=ids[i];
                if(spawn.Slot>0)palaces.RegisterPlayer(id);
                var body=new Body(id,spawn,i<4?selected[i]:palette[i-4],NewBody(id,spawn.Surface,spawn.Position,spawn.Slot>0));
                if(body.Slot==0&&scene.Surface>0)
                {
                    body.Scene=true;
                    body.SpawnFx=body.FacingX=scene.FacingX;
                    body.SpawnFz=body.FacingZ=scene.FacingZ;
                    // Nobody is shoved off a seat.
                    body.Immovable=district.Activities.Any(a=>Rests(a.Kind)&&
                        a.Stand.Distance(spawn.Position)<.05f&&Math.Abs(a.Stand.Height-spawn.Position.Height)<.05f);
                }
                if(body.Slot==0&&movingCrowd)
                {
                    foreach(var keeper in district.Roster.Keepers)
                        if(keeper.Ordinal==ordinal&&canonicalRoster){body.Keeper=body.Immovable=true;body.SpawnFx=keeper.FacingX;body.SpawnFz=keeper.FacingZ;body.FacingX=keeper.FacingX;body.FacingZ=keeper.FacingZ;}
                    var home=palaces.Palaces.FirstOrDefault(p=>p.StewardOrdinal==ordinal||p.NobleOrdinal==ordinal);
                    var rounds=district.Roster.Rounds.FirstOrDefault(r=>r.Ordinal==ordinal);
                    // In the piazza each has their own day, keeps a post, or stands talking.
                    if(district.Piazza!=null&&canonicalRoster)
                    {
                        if(rounds.Ordinal==ordinal&&rounds.Stops!=null)
                        {
                            body.Rounds=new VerticalRoundsRoutine(district,rounds,delay:ordinal%13*17);body.Night=rounds.Night;
                            body.Sociable=district.Roster.Sociable.Contains(ordinal);
                            body.Scene=!body.Sociable;
                        }
                        else body.Route=new VerticalCivilianRoute(district,spawn.Position,ordinal,true);
                    }
                    else if(home.Id>0)
                    {
                        bool noble=home.NobleOrdinal==ordinal;
                        body.Rounds=new VerticalRoundsRoutine(district,home,noble);
                        body.Scene=body.Staff=true;
                        if(!noble)
                        {
                            palaces.RegisterSteward(home.Id,id);
                            body.Immovable=true;
                            body.SpawnFx=body.FacingX=0;body.SpawnFz=body.FacingZ=-1;
                        }
                    }
                    else if(palaces.Palaces.Count>0&&rounds.Stops!=null)
                    {
                        body.Rounds=VerticalRoundsRoutine.Servant(district,rounds,spawn.Surface,spawn.Position);
                        body.Scene=body.Staff=true;
                    }
                    else if(body.Keeper&&VerticalRoundsRoutine.Shop(district,ordinal,spawn.Position,body.SpawnFx,body.SpawnFz) is {} shop)
                        body.Rounds=shop;
                    else
                    {
                        body.Trade=canonicalRoster?district.Roster.Trades.FirstOrDefault(t=>t.Ordinal==ordinal).Trade:default;
                        body.Route=new VerticalCivilianRoute(district,spawn.Position,ordinal,body.Keeper||scene.Surface>0,body.Trade);
                    }
                }
                foreach(var post in district.Roster.Doormen)
                    if(body.Slot==0&&canonicalRoster&&post.Ordinal==ordinal){doormen[post.Door]=body.Id;body.Keeper=body.Immovable=true;}
                bodies.Add(body.Id,body);
                if(body.Slot==0)civilianBodies.Add(body);
                if(body.Slot>0){players.Add(body.Slot,body);inputs.Add(body.Slot,new Input());}
            }
            if(movingCrowd)SeedGroups();
            training=soloTraining;trainingSeed=seed;trainingLevel=trainingDifficulty;
            if(trainingHumans is <1 or >4)throw new ArgumentOutOfRangeException(nameof(trainingHumans));
            // The people take the first seats; the computer plays the rest.
            if(soloTraining)for(int slot=trainingHumans+1;slot<=4;slot++)HandToComputer(slot);
            if(soloTraining&&district.Movables.Count>0)movables=new VerticalMovables(district.Movables,SegmentClear,SupportBelow);
            if(movables!=null&&movingCrowd&&canonicalRoster)Porterage(seed);
        }
        private const int Bearers=8;
        // Some of those who walk the streets fetch and carry, half of them already loaded as the match opens.
        private void Porterage(int seed)
        {
            var random=new Random(seed^0x5eed);
            var walkers=district.Roster.Sociable.Except(district.Roster.Thieves.Select(t=>t.Ordinal))
                .OrderBy(_=>random.Next()).Take(Bearers).ToArray();
            var things=movables!.Snapshot().OrderBy(_=>random.Next()).ToArray();
            for(int i=0;i<walkers.Length;i++)
            {
                var b=civilianBodies[walkers[i]];
                b.Bearer=new VerticalBearer(district,movables,b.Motion.Position,walkers[i],random.Next());
                if(i%2==0&&i<things.Length)movables.Give(things[i].Id,b.Id,b.Motion.Position,b.FacingX,b.FacingZ);
            }
        }
        private void SeedGroups()
        {
            if(!canonicalRoster)return;
            int group=0;
            foreach(var ordinals in district.Roster.Groups)
            {
                var members=ordinals.Select(i=>civilianBodies[i]).Where(b=>b.Rounds==null||b.Sociable).ToArray();
                if(members.Length>=2&&members.All(b=>Available(b)&&b.Motion.SurfaceId==1))
                {
                    var center=new SpatialPoint(members.Average(b=>b.Motion.Position.X),members.Average(b=>b.Motion.Position.Z),0);
                    if(members.All(b=>b.Motion.Position.Distance(center)<4))
                        social.Create(members.Select(b=>b.Id).ToArray(),center,1,group%2==0,Tick,SocialBodies());
                }
                group++;
            }
        }
        private static TraversalState Posture(Body b)=>b.Motion.CrossingWalkway?TraversalState.Grounded:b.Motion.State;
        private bool Available(Body b)=>Live(b)&&b.Motion.State==TraversalState.Grounded&&!combat.IsStunned(b.Id)&&!combat.IsWindingUp(b.Id);
        private Dictionary<int,SocialPresence> SocialBodies()=>bodies.Values.ToDictionary(b=>b.Id,b=>new SocialPresence(b.Id,b.Motion.Position,b.Motion.SurfaceId,Available(b)&&!b.Keeper&&(b.Rounds==null||b.Sociable)&&b.Errand==null&&b.Heist==null));
        private bool SocialLine(int actor,int target)
        {
            var a=bodies[actor].Motion.Position;var b=bodies[target].Motion.Position;
            return world.ClearLine(actor,target,new SpatialPoint(a.X,a.Z,a.Height+1.2f),new SpatialPoint(b.X,b.Z,b.Height+1.2f));
        }
        // Nobody stops to chat at the head or foot of a flight.
        private bool OnLanding(Body b)=>district.Map.LinksFrom(b.Motion.SurfaceId)
            .Any(l=>l.IsStair&&b.Motion.Position.Distance(l.Entry)<1.6f);
        private int cityEvent=-1;
        // What is happening in the city, the same for every player.
        private readonly VerticalCityEvent[] cityProgram;
        public VerticalCityNews? PublicCityEvent()
        {
            if(cityEvent<0)return null;
            var e=cityProgram[cityEvent];
            int line=e.Lines.Length==0?-1:e.Lines[(Tick-e.Start)/VerticalCityProgram.LineTicks%e.Lines.Length];
            return new VerticalCityNews(e.Kind,e.Start,line,e.At);
        }
        // A thief sets out for the counter well before the cry, and runs for it just after.
        private const int HeistLead=1800,BoltAfter=30;
        private void HeistStep()
        {
            if(!movingCrowd||!canonicalRoster)return;
            foreach(var theft in cityProgram)
            {
                if(theft.Kind!="theft"||Tick!=Math.Max(1,theft.Start-HeistLead)&&Tick!=theft.Start+BoltAfter)continue;
                foreach(var thief in district.Roster.Thieves)
                {
                    if(thief.Mark.Distance(theft.At)>.01f)continue;
                    var b=civilianBodies[thief.Ordinal];
                    if(Tick==theft.Start+BoltAfter)b.Heist?.Bolt();
                    else if(Live(b)){social.Remove(b.Id,Tick);b.Errand=null;b.Heist=new VerticalGetaway(district,thief);}
                }
            }
        }
        private void StepHeist(Body b)
        {
            var heist=b.Heist!;
            var before=b.Motion.Position;
            heist.Step(b.Motion,walkingNeighbors,link=>district.Pulleys.Any(p=>p.Ride==link)?TryPulley(b):b.Motion.TryStart(link.Id));
            // A running thief slips between people, as a player does.
            if(heist.Bolted&&b.Motion.State==TraversalState.Grounded&&before.Distance(b.Motion.Position)<.02f)b.SqueezeUntil=Tick+SqueezeTicks;
            if(!heist.Arrived)return;
            b.Heist=null;
            var thief=district.Roster.Thieves.First(t=>civilianBodies[t.Ordinal]==b);
            // The takings go into the strongbox, and they keep indoors from then on.
            b.Rounds=new VerticalRoundsRoutine(district,
                new VerticalRounds(thief.Ordinal,600,thief.Safe,thief.Stays.Prepend(thief.Safe).ToArray())){Evening=Evening};
            b.Sociable=false;b.Scene=true;
        }
        private void EveningStep()
        {
            if(Tick==VerticalCityProgram.EveningTick)
            {
                CloseForTheNight();
                foreach(var b in civilianBodies){if(b.Rounds!=null)b.Rounds.Evening=true;if(b.Errand!=null)b.Errand.Evening=true;}
            }
        }
        // As the light goes, those who keep early hours give up their rounds for their bed.
        private void NightStep()
        {
            if(!movingCrowd||Tick!=VerticalCityProgram.Bedtime)return;
            for(int ordinal=0;ordinal<civilianBodies.Count;ordinal++)
            {
                var b=civilianBodies[ordinal];
                if(b.Night is {} bed)
                    b.Rounds=new VerticalRoundsRoutine(district,
                        new VerticalRounds(ordinal,VerticalCityProgram.EndTick,bed,bed),delay:ordinal%17*9){Evening=Evening};
            }
        }
        private void CityStep()
        {
            if(!movingCrowd||!canonicalRoster)return;
            int now=Array.FindIndex(cityProgram,e=>Tick>=e.Start&&Tick<e.End);
            if(now==cityEvent)return;
            foreach(var b in civilianBodies.Where(b=>b.Errand!=null))
            {b.Errand=null;b.Rounds?.Reset();b.Route?.Interrupt(b.Motion);b.Bearer?.Way.Interrupt();}
            cityEvent=now;
            if(now<0)return;
            int turn=0;
            foreach(var errand in cityProgram[now].Errands)
            {
                var b=civilianBodies[errand.Ordinal];
                if(!Live(b)||b.Heist!=null)continue;
                social.Remove(b.Id,Tick);
                // They set off one after another, not as one body.
                b.Errand=new VerticalRoundsRoutine(district,
                    new VerticalRounds(errand.Ordinal,errand.Rest,errand.Look,errand.Stops),delay:turn++*5,settle:3.5f)
                    {Hurries=cityProgram[now].Kind=="patrol",Evening=Evening};
            }
        }
        private void SocialStep()
        {
            if(!movingCrowd)return;
            var presence=SocialBodies();socialPresence=presence;social.Advance(Tick,presence);
            foreach(int slot in OrderedSlots())
            {
                var input=inputs[slot];var b=players[slot];
                if(input.Action==VerticalAction.Social&&Tick-input.ActionReceived<=8&&Available(b))
                {
                    if(!(bodies.TryGetValue(input.Target,out var target)&&target.Slot==0&&
                         social.TrySubstitute(b.Id,target.Id,presence,SocialLine,Tick)))
                        social.Toggle(b.Id,input.Target,presence,SocialLine,Tick);
                    input.Action=VerticalAction.None;input.Target=0;
                }
            }
            // Someone with an errand does not stay long, whoever else is in the conversation.
            foreach(var b in civilianBodies)
            {
                bool errand=b.Sociable||b.Trade!=VerticalTrade.None&&b.Trade!=VerticalTrade.Idler;
                if(!errand||!social.Contains(b.Id))b.GroupedSince=-1;
                else if(b.GroupedSince<0)b.GroupedSince=Tick;
                else if(Tick-b.GroupedSince>=(b.Sociable?1200+b.Id%5*150:600+b.Id%5*90))
                {social.Disengage(b.Id,Tick,presence);nextInitiative[b.Id]=Tick+(b.Sociable?450:900);b.GroupedSince=-1;}
            }
            if(Tick<nextSocialTick)return;
            // Local initiatives have independent cooldowns. Bound attempts per
            // pulse so a busy square cannot create a burst of simultaneous groups.
            nextSocialTick=Tick+socialRandom.Next(45,91);
            // Those on rounds keep the company for their own time, set above.
            var leaving=civilianBodies.Where(b=>Available(b)&&!b.Scene&&!b.Sociable&&!b.Keeper&&b.Errand==null&&
                social.TryDescribe(b.Id,out _,out _,out var phase)&&
                (phase==SocialPhase.Talking||phase==SocialPhase.Browsing)).OrderBy(b=>b.Id).ToArray();
            if(leaving.Length>0&&socialRandom.Next(6)==0)
            {
                var member=leaving[socialRandom.Next(leaving.Length)];
                social.Disengage(member.Id,Tick);nextInitiative[member.Id]=Tick+600;
                return;
            }
            var actors=civilianBodies.Where(b=>Available(b)&&!b.Scene&&!b.Keeper&&b.Errand==null&&!social.Contains(b.Id)&&!OnLanding(b)&&
                (!nextInitiative.TryGetValue(b.Id,out int ready)||Tick>=ready)).OrderBy(b=>b.Id).ToArray();
            if(actors.Length==0)return;
            int first=socialRandom.Next(actors.Length),success=0;
            for(int i=0;i<Math.Min(6,actors.Length)&&success<2;i++)
            {
                var actor=actors[(first+i)%actors.Length];
                nextInitiative[actor.Id]=Tick+socialRandom.Next(120,361);
                var candidates=bodies.Values.Where(b=>b.Id!=actor.Id&&Available(b)&&!b.Scene&&!b.Keeper&&b.Errand==null&&
                    // Residents may join a player's existing group, but must
                    // never opt an unjoined player into automatic movement.
                    (b.Slot==0||social.Contains(b.Id))&&(b.Slot>0||!OnLanding(b))&&
                    // Someone who has just left for an errand is not called back.
                    (!b.Sociable&&(b.Trade==VerticalTrade.None||b.Trade==VerticalTrade.Idler)||
                     !nextInitiative.TryGetValue(b.Id,out int free)||Tick>=free)&&
                    b.Motion.SurfaceId==actor.Motion.SurfaceId&&
                    (b.Motion.Position.Distance(actor.Motion.Position)<=SocialGroups.InteractionRange||Hails(actor,b)))
                    .OrderBy(b=>b.Id).Select(b=>
                    {
                        bool grouped=social.TryDescribe(b.Id,out _,out int size,out var phase);
                        float penalty=grouped?(phase==SocialPhase.Walking ? .9f : .35f)+.12f*size:0;
                        return (Body:b,Score:actor.Motion.Position.Distance(b.Motion.Position)+penalty+socialRandom.NextDouble()*1.8);
                    }).OrderBy(c=>c.Score).ThenBy(c=>c.Body.Id);
                foreach(var candidate in candidates)
                    if(Hails(actor,candidate.Body)?SocialLine(actor.Id,candidate.Body.Id)&&social.Create(new[]{actor.Id,candidate.Body.Id},
                        actor.Motion.Position.Toward(candidate.Body.Motion.Position,.5f),actor.Motion.SurfaceId,true,Tick,presence):
                        social.Toggle(actor.Id,candidate.Body.Id,presence,SocialLine,Tick))
                    {
                        nextInitiative[actor.Id]=Tick+socialRandom.Next(360,721);
                        success++;break;
                    }
            }
        }
        // Those on their rounds call out to each other from a few steps away.
        private bool Hails(Body a,Body b)
        {
            if(!a.Sociable||!b.Sociable||a.Heist!=null||b.Heist!=null||social.Contains(b.Id))return false;
            float distance=a.Motion.Position.Distance(b.Motion.Position);
            return distance>SocialGroups.InteractionRange&&distance<=HailRange;
        }
        private const float HailRange=10f;
        private static void TurnSocial(Body b,float x,float z)
        {
            var facing=SocialLocomotion.Turn(b.FacingX,b.FacingZ,x,z,1f/AuthoritativeArena.TickRate);
            b.FacingX=facing.X;b.FacingZ=facing.Z;
        }
        private bool FollowGroup(Body b)
        {
            if(!social.TryGoal(b.Id,Tick,out var goal))
            {
                if(b.SocialMotion)
                {
                    b.Motion.Halt();b.SocialMotion=false;b.SocialPath=Array.Empty<SpatialPoint>();
                    b.Route?.Interrupt(b.Motion);b.Rounds?.Interrupt();b.Bearer?.Way.Interrupt();
                }
                return false;
            }
            if(Math.Abs(goal.Height-b.Motion.Position.Height)>.01f){social.Remove(b.Id,Tick);return false;}
            // Joining opts into the same physical social locomotion as a resident.
            // Fresh movement input takes over immediately. Releasing it resumes
            // following while membership lasts. Other actions disengage first.
            if(b.Slot>0)
            {
                var input=inputs[b.Slot];
                bool fresh=Tick-input.Received<=8;
                bool action=fresh&&input.Action!=VerticalAction.None&&input.Action!=VerticalAction.Social;
                if(action||fresh&&input.X*input.X+input.Z*input.Z>.01f)
                {
                    if(action)social.Disengage(b.Id,Tick,socialPresence);
                    b.SocialMotion=false;b.SocialPath=Array.Empty<SpatialPoint>();
                    return false;
                }
                b.Motion.SpeedScale=movables?.SpeedScale(b.Id)??1f;
            }
            b.SocialMotion=true;
            var profile=SocialLocomotion.Profile(b.Id);
            float distance=b.Motion.Position.Distance(goal);
            var target=goal;
            if(b.Motion.SurfaceId==1&&distance>.5f)
            {
                var grid=VerticalGroundGrid.For(district);
                if(!grid.Clear(b.Motion.Position,goal))
                {
                    if(b.SocialPath.Length==0||
                       (b.SocialDestination.Distance(goal)>.75f&&Tick-b.SocialPlannedAt>=30))
                    {
                        b.SocialPath=grid.Path(b.Motion.Position,goal);b.SocialWaypoint=0;
                        b.SocialDestination=goal;b.SocialPlannedAt=Tick;
                    }
                    while(b.SocialWaypoint<b.SocialPath.Length-1&&
                          b.Motion.Position.Distance(b.SocialPath[b.SocialWaypoint])<=.1f)b.SocialWaypoint++;
                    if(b.SocialPath.Length>0)target=b.SocialPath[b.SocialWaypoint];
                }
                else b.SocialPath=Array.Empty<SpatialPoint>();
            }
            float vx=0,vz=0;
            if(target.Equals(goal)&&social.TryVelocity(b.Id,out vx,out vz)&&
               social.TryCohesion(b.Id,socialPresence,out float cx,out float cz))
            {vx+=cx;vz+=cz;}
            float dx=target.X-b.Motion.Position.X,dz=target.Z-b.Motion.Position.Z;
            // Small stationary errors should settle without repeated steps.
            if(dx*dx+dz*dz<.04f*.04f&&vx*vx+vz*vz<.01f){dx=dz=vx=vz=0;}
            var desired=SocialLocomotion.Desired(dx,dz,vx,vz,profile.Speed);
            var adjusted=SocialAvoidance.Choose(b.Id,b.Motion.Position,b.Motion.SurfaceId,desired.X,desired.Z,
                profile.Speed,walkingNeighbors,Tick<b.SocialAvoidUntil?b.SocialAvoidSide:0);
            if(adjusted.Side!=0){b.SocialAvoidSide=adjusted.Side;b.SocialAvoidUntil=Tick+18;}
            if(adjusted.X*adjusted.X+adjusted.Z*adjusted.Z<.000001f)
            {
                b.Motion.TryStroll(0,0,profile.Speed,profile.Acceleration,profile.Deceleration);
                social.ReportSteering(b.Id,Tick,false);
                if(!social.TryVelocity(b.Id,out _,out _)&&social.TryFace(b.Id,Tick,out var center))
                    TurnSocial(b,center.X-b.Motion.Position.X,center.Z-b.Motion.Position.Z);
            }
            else
            {
                bool moving=SocialSteering.TryVelocity(adjusted.X,adjusted.Z,b.Id,
                    (x,z)=>b.Motion.TryStroll(x,z,profile.Speed,profile.Acceleration,profile.Deceleration));
                social.ReportSteering(b.Id,Tick,!moving);
            }
            return true;
        }
        public bool Submit(int slot,VerticalIntent intent)=>!trainingBots.ContainsKey(slot)&&SubmitCore(slot,intent);
        private bool SubmitCore(int slot,VerticalIntent intent)
        {
            if(Finished||!intent.Valid||!inputs.TryGetValue(slot,out var input)||!players[slot].Visible||
               intent.Sequence<=input.Ack||(long)intent.Sequence-input.Ack>1024)return false;
            input.Ack=intent.Sequence;input.Received=Tick;input.X=intent.X;input.Z=intent.Z;input.Run=intent.Run;input.Yield=intent.Action==VerticalAction.Yield;
            if((input.Action==VerticalAction.None||intent.Action==VerticalAction.Parry)&&
               intent.Action!=VerticalAction.None&&intent.Action!=VerticalAction.Yield)
            {
                input.Action=intent.Action;input.Target=intent.Target;input.Link=intent.Link;input.ActionReceived=Tick;
                input.BufferedJumpUntil=intent.Action==VerticalAction.Jump?JumpRemembered(players[slot].Motion):-1;
            }
            return true;
        }
        private const int ChainTicks=12;
        private int JumpRemembered(TraversalBody motion)
        {
            if(motion.State==TraversalState.Airborne)return Tick+4;
            int left=motion.MoveTicksLeft;
            return left>0&&left<=ChainTicks?Tick+left+1:-1;
        }
        public void Detach(int slot)
        {
            if(inputs.TryGetValue(slot,out var input)){input.Clear();players[slot].Passing=0;players[slot].Approach=null;combat.Detach(players[slot].Id);social.Remove(players[slot].Id,Tick);}
        }
        private bool Live(Body b)=>b.Visible&&(b.Slot==0||match.IsAlive(b.Slot));
        private SpatialFigure Figure(Body b)=>new SpatialFigure(b.Id,b.Motion.Position,b.FacingX,b.FacingZ,Live(b));
        private void Face(Body b,SpatialPoint toward)
        {
            float x=toward.X-b.Motion.Position.X,z=toward.Z-b.Motion.Position.Z;
            float d=(float)Math.Sqrt(x*x+z*z);
            if(d>.00001f){b.FacingX=x/d;b.FacingZ=z/d;}
        }
        private void Hide(Body b)
        {
            social.Remove(b.Id,Tick);
            if(b.Slot>0)LeaveSeat(b);
            world.SetVisible(b.Id,false);b.Visible=false;b.Speed=0;combat.RemoveBody(b.Id);
            if(b.Slot>0)inputs[b.Slot].Clear();
            else b.CivilianRespawn=Tick+90;
        }
        // How far from anyone else in the match a body comes back.
        private const float ReturnDistance=15;
        private readonly Random returnRandom;
        private (int Surface,SpatialPoint Point)[]? streetPlaces,quarterPlaces;
        // In the piazza nobody knows where the dead will turn up: anywhere that can be walked to,
        // streets only for those who cannot take stairs down. Those who keep a post return to it.
        private SpatialSpawn? ReturnPlace(Body b)
        {
            if(district.Piazza==null||b.Slot==0&&(b.Rounds==null||b.Keeper))return b.Spawn;
            streetPlaces??=VerticalGroundGrid.For(district).Streets(3).Select(p=>(1,p)).ToArray();
            // Some roof places of the plan hang over the edge; those are no place to appear.
            quarterPlaces??=streetPlaces.Concat(district.Piazza.Walkable.Where(w=>SpatialBlockoutWorld.SupportsFootprint(district.Boxes,w.Point))).ToArray();
            var places=b.Slot==0||trainingBots.ContainsKey(b.Slot)?streetPlaces:quarterPlaces;
            var place=places[returnRandom.Next(places.Length)];
            // Too close to somebody: stay away this tick and draw again on the next.
            if(players.Values.Any(other=>other!=b&&Live(other)&&other.Motion.Position.Distance(place.Point)<ReturnDistance))return null;
            return new SpatialSpawn(b.Slot,place.Point,place.Surface);
        }
        private void Respawn(Body b)
        {
            if(ReturnPlace(b) is not {} at||!world.TryPlace(b.Id,at.Position))return;
            if(b.Slot>0&&!match.ConfirmRespawn(b.Slot))throw new InvalidOperationException("Invalid spatial respawn.");
            world.SetVisible(b.Id,true);
            b.Motion=NewBody(b.Id,at.Surface,at.Position,b.Slot>0);
            if(b.Slot>0)palaces.Revoke(b.Id);
            ForgetGrants(b.Id);
            b.Visible=true;b.Passing=0;b.Approach=null;b.PlungeVictim=0;b.YieldUntil=b.PushUntil=0;b.FacingX=b.SpawnFx;b.FacingZ=b.SpawnFz;b.Speed=0;b.Heist=null;b.Route?.Reset();b.Rounds?.Reset();b.Errand?.Reset();b.Bearer?.Reset();combat.RemoveBody(b.Id);
        }
        private void StepTrainingBots()
        {
            if(trainingBots.Count==0)return;
            var snapshot=PublicSnapshot();
            foreach(var entry in trainingBots)
            {
                var own=PrivateFor(entry.Key);
                var perceived=snapshot.Where(b=>b.EntityId==own.EntityId||b.Visible&&own.Alive&&
                    own.Position.Distance(b.Position)<=16f&&SocialLine(own.EntityId,b.EntityId)).ToArray();
                var intent=entry.Value.Decide(Tick,own,perceived);
                if(own.Alive&&own.Household==PalaceHint.Request)
                    intent=new VerticalIntent(intent.Sequence,0,0,false,VerticalAction.Interact);
                SubmitCore(entry.Key,intent);
            }
        }
        public void Step()
        {
            if(Finished)return;
            StepTrainingBots();
            int round=match.Round;
            match.AdvanceTo((long)(Tick+1)*1000/AuthoritativeArena.TickRate);
            if(match.Round!=round||match.Finished)
            {
                combat.ResetRound();pulleyReady.Clear();
                social.Reset();palaces.Reset();crowdPassage.Clear();nextInitiative.Clear();
                doors.Reset();shutting.Clear();closing.Clear();hatchPasses.Clear();
                windows.ShutFacades();windowPasses.Clear();shuttingWindows.Clear();granted.Clear();asking.Clear();turned.Clear();foreach(var b in bodies.Values){b.Passing=0;b.Approach=null;}
                if(Evening)CloseForTheNight();
                if(movingCrowd&&!match.Finished)SeedGroups();
                foreach(var input in inputs.Values)input.Clear();
            }
            combat.Step(); // deadline before new parry; no prebuffer or client timestamp
            if(Finished){foreach(var b in bodies.Values)b.Speed=0;return;}
            EveningStep();
            NightStep();
            CityStep();
            HeistStep();
            SocialStep();
            // Freeze observations for this tick so avoidance is independent of update order.
            walkingNeighbors=bodies.Values.Where(b=>Live(b)&&b.Motion.State==TraversalState.Grounded)
                .OrderBy(b=>b.Id).Select(b=>new SocialNeighbor(b.Id,b.Motion.SurfaceId,b.Motion.Position,b.VelocityX,b.VelocityZ)).ToArray();
            // Freeze flight traffic before moving anyone. The same side movement
            // and speed limit apply to residents and players.
            var stairTraffic=new List<StairTraveler>();
            foreach(var b in bodies.Values.Where(Live))
            {
                // CPU opponents send nothing on a flight: they take it like the townsfolk.
                bool player=b.Slot>0&&!trainingBots.ContainsKey(b.Slot);
                bool fresh=player&&Tick-inputs[b.Slot].Received<=8;
                if(b.Motion.TryStairTraveler(player,fresh&&inputs[b.Slot].Run,fresh&&inputs[b.Slot].Yield,out var traveler))
                    stairTraffic.Add(traveler);
            }
            UpdateStairCues(stairTraffic);
            UpdateCrowdPassage();
            var stairDecisions=stairTraffic.ToDictionary(t=>t.Id,t=>StairTraffic.Decide(t,stairTraffic));
            // Shoved bodies move first so they clear the way within the same tick.
            foreach(var b in bodies.Values.OrderByDescending(v=>v.YieldUntil>Tick).ToArray())
            {
                if(!b.Visible&&(b.Slot==0?Tick>=b.CivilianRespawn:match.CanRespawn(b.Slot)))Respawn(b);
                // A parried attacker keeps falling and is staggered where it lands.
                bool falling=b.Motion.Plunging||b.Motion.State==TraversalState.Interrupted;
                if(!Live(b)||combat.IsStunned(b.Id)&&!falling){social.Remove(b.Id,Tick);b.Motion.Halt();b.Speed=b.VelocityX=b.VelocityZ=0;b.Passing=0;b.Approach=null;if(b.Slot>0)inputs[b.Slot].Clear();continue;}
                if(!Available(b))social.Remove(b.Id,Tick);
                if(b.Bearer!=null)b.Motion.SpeedScale=movables!.SpeedScale(b.Id);
                var before=b.Motion.Position;int beforeSurface=b.Motion.SurfaceId;
                if(stairDecisions.TryGetValue(b.Id,out var stairDecision))
                    b.Motion.TryShiftStair(stairDecision.Offset);
                if(b.YieldUntil>Tick&&b.Motion.State==TraversalState.Grounded)
                {
                    social.Remove(b.Id,Tick);
                    b.Motion.Halt();
                    if(!StepAside(b))b.YieldUntil=0;
                }
                else if(b.Motion.State==TraversalState.Interrupted)
                {
                    // A falling player holding toward a wall catches the next edge down.
                    if(!(b.Slot>0&&!combat.IsStunned(b.Id)&&movables?.Carrying(b.Id)!=true&&Tick-inputs[b.Slot].Received<=8&&
                         b.Motion.TryCatchEdge(inputs[b.Slot].X,inputs[b.Slot].Z)))b.Motion.TryRecoverFall();
                }
                else if(b.Motion.State==TraversalState.Grounded&&FollowGroup(b)){}
                else if(b.Slot>0&&b.Motion.State==TraversalState.Hanging)StepOnEdge(b,inputs[b.Slot]);
                else if(b.Heist!=null)StepHeist(b);
                else if(b.Errand!=null)b.Errand.Step(b.Motion,walkingNeighbors);
                else if(b.Bearer!=null&&b.Motion.SurfaceId==1)b.Bearer.Step(b.Motion,b.Id,b.FacingX,b.FacingZ,Tick,walkingNeighbors);
                else if(b.Rounds!=null)b.Rounds.Step(b.Motion,walkingNeighbors);
                else if(b.Route!=null)b.Route.Step(b.Motion,walkingNeighbors);
                else if(b.Motion.State==TraversalState.Traversing||b.Motion.State==TraversalState.Airborne)
                {
                    bool stairWalk=false;
                    if(b.Slot>0&&!trainingBots.ContainsKey(b.Slot)&&b.Motion.State==TraversalState.Traversing)
                    {
                        var stairInput=inputs[b.Slot];
                        if(Tick-stairInput.Received>8)stairInput.Clear();
                        // A hatch overhead is worked without leaving the stair.
                        if(stairInput.Action is VerticalAction.Interact or VerticalAction.Pass&&Tick-stairInput.ActionReceived<=8)
                        {TryHatch(b,stairInput.Action==VerticalAction.Pass);stairInput.Action=VerticalAction.None;}
                        if(stairInput.Action==VerticalAction.Jump&&Tick-stairInput.ActionReceived<=8&&
                           movables?.Carrying(b.Id)!=true)
                            stairWalk=b.Motion.TryJump(stairInput.X,stairInput.Z,stairInput.Run);
                        else stairWalk=b.Motion.TryDriveStair(stairInput.X,stairInput.Z,stairInput.Run);
                    }
                    // Only an explicit release command lets go of a wall.
                    if(b.Slot>0&&inputs[b.Slot].Action==VerticalAction.Release&&Tick-inputs[b.Slot].ActionReceived<=8)
                        b.Motion.TryReleaseGrip();
                    if(b.Slot>0&&b.Motion.WaitAtWindow(inputs[b.Slot].Action==VerticalAction.Jump&&Tick-inputs[b.Slot].ActionReceived<=8)){}
                    else if(stairWalk){}
                    else if(b.Slot>0&&b.Motion.State==TraversalState.Airborne)
                    {
                        var input=inputs[b.Slot];
                        if(Tick-input.Received>8)input.Clear();
                        b.Motion.StepAirborne(input.X,input.Z,input.Run,movables?.Carrying(b.Id)!=true);
                    }
                    else {b.Motion.Step();if(b.Slot>0)CarryOn(b,inputs[b.Slot]);}
                }
                else if(b.Slot>0&&b.Motion.State==TraversalState.Grounded)
                {
                    var input=inputs[b.Slot];
                    if(Tick-input.Received>8)input.Clear();
                    if(Tick-input.ActionReceived>8){input.Action=VerticalAction.None;input.Target=input.Link=0;}
                    if(!combat.IsWindingUp(b.Id))
                    {
                        if(input.Action==VerticalAction.None&&input.BufferedJumpUntil>=Tick)
                        {
                            input.Action=VerticalAction.Jump;input.ActionReceived=Tick;
                            input.BufferedJumpUntil=-1;
                        }
                        bool carrying=movables?.Carrying(b.Id)==true;
                        // People climb facades by their holds; computer opponents keep to the fixed routes.
                        b.Motion.Freehand=!trainingBots.ContainsKey(b.Slot);
                        b.Motion.SpeedScale=(movables?.SpeedScale(b.Id)??1f)*(b.PushUntil>Tick||b.SqueezeUntil>Tick?.7f:1f);
                        input.Hold();
                        if(b.Approach!=null&&StepUse(b,input)){}
                        else if(b.Passing!=0&&StepPass(b,input)){}
                        else if(b.Seat!=null||b.Rise!=null)
                        {
                            if(StepSeat(b,input,carrying)){}
                            else b.Motion.TryDrive(input.X,input.Z,input.Run);
                        }
                        else if(input.Action==VerticalAction.Jump)
                        {
                            // An open window, then a hold overhead, an authored route and a plain jump.
                            if(!carrying&&TryWindowJump(b)){}
                            else if(carrying||!(b.Motion.Freehand&&b.Motion.TryReachUp(input.X,input.Z)||b.Motion.TryGrab(input.X,input.Z,input.Run)))
                                b.Motion.TryJump(input.X,input.Z,input.Run);
                        }
                        else if(input.Action==VerticalAction.Traverse)
                        {
                            // A heavy load never goes up a wall.
                            if(!(carrying&&district.Map.TryLink(input.Link,out var wanted)&&wanted!=null&&wanted.Kind==TraversalKind.Climb))b.Motion.TryStart(input.Link);
                        }
                        else if(input.Action==VerticalAction.Interact)
                        {
                            // Whatever else is within reach answers first; a seat comes last.
                            if(!(!carrying&&TryPulley(b))&&
                               !windows.TryToggle(b.Motion.Position,b.FacingX,b.FacingZ,bodies.Values.Where(Live).Select(v=>v.Motion.Position))&&
                               !TryWindowToggle(b)&&!TryDoorToggle(b)&&!TryAskGuard(b)&&!TryPalaceInvite(b)&&!(movables!=null&&(carrying?movables.Drop(b.Id,b.Motion.Position,b.FacingX,b.FacingZ):
                                movables.TryPickUp(b.Id,b.Motion.Position,b.FacingX,b.FacingZ,Tick)))&&!carrying)TrySit(b);
                            input.Action=VerticalAction.None;
                            b.Motion.TryDrive(input.X,input.Z,input.Run);
                        }
                        else if(input.Action==VerticalAction.Pass)
                        {
                            if(carrying||!TryWindowPass(b))TryPass(b);
                            input.Action=VerticalAction.None;
                            if(b.Passing==0)b.Motion.TryDrive(input.X,input.Z,input.Run);
                        }
                        else if(input.Action==VerticalAction.Use)
                        {
                            // A load in the hands stays out of windows and up no wall.
                            if(carrying&&(VerticalUse)input.Link is VerticalUse.WindowThrough or VerticalUse.WindowLeap or VerticalUse.Rim or VerticalUse.Hold)
                                input.Action=VerticalAction.None;
                            else StartUse(b,input);
                        }
                        else if(input.Action==VerticalAction.Release)
                        {
                            if(carrying||!b.Motion.TryHangDown(input.X,input.Z,b.FacingX,b.FacingZ))b.Motion.TryDrive(input.X,input.Z,input.Run);
                        }
                        // Opponents never drift onto a flight they would have to walk off.
                        else if(!trainingBots.ContainsKey(b.Slot)&&b.Motion.TryDriveStair(input.X,input.Z,input.Run)){}
                        else if(!(!carrying&&input.Steady>=5&&(input.Run&&b.Motion.Freehand&&b.Motion.TryReachUp(input.X,input.Z)||
                                b.Motion.TryAutoClimb(input.X,input.Z,input.Run)))&&
                            !b.Motion.TryStepDown(input.X,input.Z)&&!b.Motion.TryAutoDoor(input.X,input.Z))b.Motion.TryDrive(input.X,input.Z,input.Run);
                    }
                    else b.Motion.TryDrive(0,0,false);
                    Squeeze(b,input,before);
                }
                var after=b.Motion.Position;
                // Someone waiting at a landing can hold up whoever is on the flight for ever.
                if(b.Slot==0&&b.Motion.OnStair)
                {
                    b.Stalled=before.Distance(after)<.001f?b.Stalled+1:0;
                    if(b.Stalled>=StairPatience){b.Stalled=0;b.SqueezeUntil=Tick+StairSqueeze;}
                }
                // The piazza's doorways and passages are where two can meet head on and stay there.
                if(district.Piazza!=null&&b.Slot==0&&(b.Errand??b.Bearer?.Way??b.Rounds) is {Jammed:true} held){held.Jammed=false;b.SqueezeUntil=Tick+JamSqueeze;}
                float dx=after.X-before.X,dz=after.Z-before.Z;
                b.Speed=before.Distance(after)*AuthoritativeArena.TickRate;
                if(b.Motion.OnStair)
                {
                    var forward=b.Motion.StairFacing;
                    b.Speed=Math.Abs(dx*forward.X+dz*forward.Z)*AuthoritativeArena.TickRate;
                    b.FacingX=forward.X;b.FacingZ=forward.Z;
                }
                float length=(float)Math.Sqrt(dx*dx+dz*dz);
                bool continuous=b.Motion.State==TraversalState.Grounded&&b.Motion.SurfaceId==beforeSurface&&
                    length*AuthoritativeArena.TickRate<=TraversalBody.RunSpeed+.5f;
                b.VelocityX=continuous?dx*AuthoritativeArena.TickRate:0;
                b.VelocityZ=continuous?dz*AuthoritativeArena.TickRate:0;
                if(length<=.00001f&&b.Heist?.Watching is SpatialPoint mark)Face(b,mark);
                else if(length<=.00001f&&!social.Contains(b.Id)&&(b.Errand??(b.Bearer==null?b.Rounds:null)) is {} routine)
                {
                    var look=routine.Attention(b.Motion);
                    float lx=look.X-after.X,lz=look.Z-after.Z,ll=(float)Math.Sqrt(lx*lx+lz*lz);
                    if(ll>.01f){b.FacingX=lx/ll;b.FacingZ=lz/ll;}
                }
                if(length<=.00001f&&!social.Contains(b.Id)&&b.Route?.Attention is SpatialPoint piece)Face(b,piece);
                if(length>.00001f&&!b.Motion.OnStair)
                {
                    // A step around an obstacle keeps the body looking where it is going.
                    if(b.Motion.Rounding&&b.Motion.State==TraversalState.Grounded)(b.FacingX,b.FacingZ)=b.Motion.Heading;
                    else if(social.Contains(b.Id))TurnSocial(b,dx,dz);
                    else {b.FacingX=dx/length;b.FacingZ=dz/length;}
                }
                if(b.Seat is {} taken&&b.Motion.Position.Distance(taken.Stand)<=.02f)
                {b.FacingX=taken.FaceX;b.FacingZ=taken.FaceZ;b.Immovable=true;}
                // Nobody is shoved out of bed either; an errand may still get them up.
                if(b.Night is {} place&&Tick>=VerticalCityProgram.Bedtime)
                    b.Immovable=b.Errand==null&&b.Motion.Position.Distance(place)<=.1f&&
                        Math.Abs(b.Motion.Position.Height-place.Height)<.1f;
                // On an edge the body faces the wall; dropping on someone, it faces them.
                if(b.Motion.State==TraversalState.Hanging)(b.FacingX,b.FacingZ)=b.Motion.EdgeFacing;
                if(b.PlungeVictim!=0)
                {
                    if(combat.IsWindingUp(b.Id)&&bodies.TryGetValue(b.PlungeVictim,out var target))Face(b,target.Motion.Position);
                    else b.PlungeVictim=0;
                }
            }
            // Defense first; attack selection then runs on current authoritative geometry.
            foreach(int slot in OrderedSlots())
            {
                var b=players[slot];var input=inputs[slot];
                if(input.Action==VerticalAction.Parry&&Tick-input.ActionReceived<=8&&
                   combat.TryParry(b.Id,out int attacker)&&bodies.TryGetValue(attacker,out var other))Face(b,other.Motion.Position);
            }
            foreach(int slot in OrderedSlots())
            {
                var b=players[slot];var input=inputs[slot];
                if(input.Action==VerticalAction.Strike&&Tick-input.ActionReceived<=8)
                {
                    LeaveSeat(b);
                    // A carried object is thrown instead of a blow; otherwise the swing also hits loose objects within reach.
                    if(movables!=null&&movables.Carrying(b.Id))movables.Throw(b.Id,b.Motion.Position,b.FacingX,b.FacingZ,Tick);
                    else
                    {
                        movables?.Smash(b.Motion.Position,b.FacingX,b.FacingZ);
                        if(!combat.TryBegin(b.Id,mode,match.IsHunter(slot)))TryDropAttack(b,slot,input.Target);
                    }
                }
                input.Action=VerticalAction.None;input.Target=input.Link=0;
            }
            DoorStep();WindowStep();GuardStep();
            movables?.Step(Tick,id=>bodies.TryGetValue(id,out var holder)&&Live(holder)?(holder.Motion.Position,holder.FacingX,holder.FacingZ):null);
            UpdateRadar();
        }
        private static bool Rests(VerticalActivity use)=>use==VerticalActivity.Sit||use==VerticalActivity.Sleep;
        // A free seat or bed within reach is taken by walking the last step to it.
        private bool TrySit(Body b)
        {
            var from=b.Motion.Position;
            foreach(var seat in district.Activities.Where(a=>Rests(a.Kind)&&Math.Abs(a.Stand.Height-from.Height)<.2f&&
                        a.Stand.Distance(from)<=SeatReach).OrderBy(a=>a.Stand.Distance(from)))
            {
                if(bodies.Values.Any(o=>o!=b&&Live(o)&&o.Motion.Position.Distance(seat.Stand)<.8f)||
                   !district.ClearForBody(from,seat.Stand))continue;
                b.Seat=seat;b.Rise=null;b.SeatBlocked=0;return true;
            }
            return false;
        }
        private const float SeatReach=2.4f,RiseStep=.45f;
        // Returns false once the seat is left, so the rest of the command moves the body.
        private bool StepSeat(Body b,Input input,bool carrying)
        {
            bool moving=input.X*input.X+input.Z*input.Z>.04f;
            if(moving||carrying||input.Action==VerticalAction.Jump||input.Action==VerticalAction.Traverse||input.Action==VerticalAction.Release||
               input.Action==VerticalAction.Use)
            {LeaveSeat(b);return false;}
            if(b.Seat is {} seat&&input.Action==VerticalAction.Interact)
            {
                // Getting up is a step forward, off the seat.
                LeaveSeat(b);
                b.Rise=new SpatialPoint(seat.Stand.X+seat.FaceX*RiseStep,seat.Stand.Z+seat.FaceZ*RiseStep,seat.Stand.Height);
            }
            input.Action=VerticalAction.None;
            if((b.Seat?.Stand??b.Rise) is not {} goal)return false;
            float dx=goal.X-b.Motion.Position.X,dz=goal.Z-b.Motion.Position.Z;
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<=.01f){b.Rise=null;return true;}
            float scale=Math.Min(1,length/(TraversalBody.WalkSpeed/AuthoritativeArena.TickRate))/length;
            if(b.Motion.TryWalk(dx*scale,dz*scale,false))b.SeatBlocked=0;
            else if(++b.SeatBlocked>=30)LeaveSeat(b);
            return true;
        }
        private static void LeaveSeat(Body b){b.Seat=null;b.Rise=null;b.SeatBlocked=0;b.Immovable=false;}
        private readonly Dictionary<int,int> pulleyReady=new();
        private bool TryPulley(Body b)
        {
            foreach(var pulley in district.Pulleys)
            {
                if(pulleyReady.TryGetValue(pulley.Id,out int ready)&&ready>Tick||!b.Motion.TryRide(pulley.Ride))continue;
                pulleyReady[pulley.Id]=Tick+pulley.Ride.DurationTicks+VerticalPulleys.RecoveryTicks;
                b.FacingX=-pulley.OutwardX;b.FacingZ=-pulley.OutwardZ;
                return true;
            }
            return false;
        }
        private void StepOnEdge(Body b,Input input)
        {
            if(Tick-input.Received>8)input.Clear();
            bool fresh=Tick-input.ActionReceived<=8;
            if(fresh&&input.Action==VerticalAction.Release&&b.Motion.TryReleaseGrip())return;
            // Walking up to something starts from the ground.
            if(input.Action==VerticalAction.Use)input.Action=VerticalAction.None;
            if(b.Motion.Hanging&&movables?.Carrying(b.Id)!=true&&TryWindowFromSill(b,input,fresh))return;
            // Jump leaps where the stick points; pressed while the hands are still on their way, it waits.
            bool jump=fresh&&input.Action==VerticalAction.Jump;
            if(jump&&!b.Motion.Hanging)input.BufferedJumpUntil=Tick+b.Motion.HoldTicksLeft+2;
            if(b.Motion.Hanging&&(jump||input.BufferedJumpUntil>=Tick)){input.BufferedJumpUntil=-1;b.Motion.TryHop(input.X,input.Z);}
            b.Motion.StepHanging(input.X,input.Z,input.Run);
            CarryOn(b,input);
        }
        private void CarryOn(Body b,Input input)
        {
            if(Tick-input.Received<=8)b.Motion.KeepMomentum(input.X,input.Z,input.Run);
        }
        private const float DropReach=4.5f,DropLimit=9f,DropAlignment=.4f,DropLandingGap=.9f;
        // Somebody marked can be picked out from any roof of the district.
        private const float LockedDropReach=7f,LockedDropLimit=14.5f;
        private static readonly float[] DropAngles={0,.87f,-.87f,1.75f,-1.75f,(float)Math.PI};
        // A strike with nobody within reach, from above: drop onto a visible body below.
        // Selection reads public geometry only, exactly as for a strike on the ground.
        private bool TryDropAttack(Body b,int slot,int locked)
        {
            if(!Live(b)||!(b.Motion.State==TraversalState.Grounded||b.Motion.State==TraversalState.Airborne||b.Motion.Hanging))return false;
            var from=b.Motion.Position;
            // A hanging body faces the wall: what it can drop on lies the other way.
            float aheadX=b.Motion.Hanging?-b.FacingX:b.FacingX,aheadZ=b.Motion.Hanging?-b.FacingZ:b.FacingZ;
            var below=new List<(Body Body,float Distance)>();
            foreach(var other in bodies.Values)
            {
                if(other==b||!Live(other)||Posture(other)!=TraversalState.Grounded||combat.IsProtected(other.Id)||
                   locked!=0&&other.Id!=locked)continue;
                var p=other.Motion.Position;
                float drop=from.Height-p.Height,dx=p.X-from.X,dz=p.Z-from.Z,distance=(float)Math.Sqrt(dx*dx+dz*dz);
                if(drop<TraversalBody.PlungeMinimumDrop||drop>(locked!=0?LockedDropLimit:DropLimit)||
                   distance>(locked!=0?LockedDropReach:DropReach)||
                   locked==0&&distance>.8f&&(dx*aheadX+dz*aheadZ)/distance<DropAlignment)continue;
                below.Add((other,distance));
            }
            foreach(var (victim,_) in below.OrderBy(v=>v.Distance).ThenBy(v=>v.Body.Id))
            {
                var p=victim.Motion.Position;
                float dx=from.X-p.X,dz=from.Z-p.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
                if(length<.05f){dx=-b.FacingX;dz=-b.FacingZ;length=1;}
                dx/=length;dz/=length;
                foreach(float angle in DropAngles)
                {
                    float cos=(float)Math.Cos(angle),sin=(float)Math.Sin(angle);
                    var landing=new SpatialPoint(p.X+(dx*cos-dz*sin)*DropLandingGap,p.Z+(dx*sin+dz*cos)*DropLandingGap,p.Height);
                    if(!world.ClearLine(b.Id,victim.Id,new SpatialPoint(landing.X,landing.Z,landing.Height+1.2f),
                           new SpatialPoint(p.X,p.Z,p.Height+1.2f)))continue;
                    int surface=victim.Motion.SurfaceId;
                    if(!combat.TryBeginAerial(b.Id,victim.Id,mode,match.IsHunter(slot),TraversalBody.PlungeTicks(from,landing),
                           ()=>b.Motion.TryPlunge(landing,surface)))continue;
                    b.PlungeVictim=victim.Id;Face(b,p);return true;
                }
            }
            return false;
        }
        private IEnumerable<int> OrderedSlots(){for(int i=0;i<4;i++)yield return 1+(Tick+i)%4;}
        bool IContextualCombatWorld.CanAct(int entity)=>bodies.TryGetValue(entity,out var b)&&Live(b)&&Posture(b)==TraversalState.Grounded;
        bool IContextualCombatWorld.Notices(int victim,int actor)=>
            bodies.TryGetValue(victim,out var v)&&bodies.TryGetValue(actor,out var a)&&SpatialContact.Sees(Figure(v),Figure(a));
        bool IContextualCombatWorld.TrySelect(int entity,ContextAction action,out int target)
        {
            var b=bodies[entity];target=0;
            if(b.Slot==0)return false;
            var id=SpatialContact.Choose(Figure(b),bodies.Values.Select(Figure),world,inputs[b.Slot].Target);
            if(!id.HasValue)return false;target=id.Value;return true;
        }
        bool IContextualCombatWorld.CanResolve(int actor,int victim,ContextAction action)=>
            bodies.TryGetValue(actor,out var a)&&bodies.TryGetValue(victim,out var b)&&
            a.Slot>0&&Live(a)&&Live(b)&&Posture(a)==TraversalState.Grounded&&Posture(b)==TraversalState.Grounded&&
            ContextualActionPolicy.ForMode(mode,match.IsHunter(a.Slot))==action&&
            SpatialContact.Choose(Figure(a),new[]{Figure(b)},world,victim)==victim;
        bool IContextualCombatWorld.Resolve(int actor,int victim,ContextAction action)
        {
            var a=bodies[actor];var b=bodies[victim];
            // Stun has no score award in the study; reject friendly-player stun at resolution.
            if(action==ContextAction.Stun)return !combat.IsStunned(b.Id)&&(b.Slot==0||match.TeamOf(a.Slot)!=match.TeamOf(b.Slot));
            var result=match.Strike(a.Slot,b.Slot,true,false);
            if(result==StrikeResult.Hit||result==StrikeResult.Civilian)Hide(b);
            return result!=StrikeResult.Rejected;
        }
        public VerticalMovable[] PublicMovables()
        {
            var loose=movables?.Snapshot()??Array.Empty<VerticalMovable>();
            return furnishings!=null?loose.Concat(furnishings.Snapshot()).ToArray():loose.ToArray();
        }
        public MovableBreak[] DrainMovableBreaks()=>movables?.DrainBreaks()??Array.Empty<MovableBreak>();
        // A loose object is a point against the authoritative boxes; the ground slab is a box too, so it counts as support.
        private bool SegmentClear(SpatialPoint a,SpatialPoint b)
        {
            if(doors.Blocking(a,b,0,0)!=0)return false;
            foreach(var box in district.Boxes)
            {
                var c=box.Center;var s=box.Size;
                if(c.Height+s.Height/2<=.001f)continue;
                double lo=0,hi=1;
                bool Axis(double start,double end,double min,double max)
                {
                    double d=end-start;
                    if(Math.Abs(d)<1e-9)return start>min&&start<max;
                    double t=(min-start)/d,u=(max-start)/d;
                    if(t>u){double swap=t;t=u;u=swap;}
                    lo=Math.Max(lo,t);hi=Math.Min(hi,u);return lo<=hi;
                }
                if(Axis(a.X,b.X,c.X-s.X/2,c.X+s.X/2)&&Axis(a.Z,b.Z,c.Z-s.Z/2,c.Z+s.Z/2)&&Axis(a.Height,b.Height,c.Height-s.Height/2,c.Height+s.Height/2))return false;
            }
            return true;
        }
        private float SupportBelow(float x,float z,float maxHeight)
        {
            float best=doors.LidBelow(x,z,maxHeight);
            foreach(var box in district.Boxes)
            {
                var c=box.Center;var s=box.Size;float top=c.Height+s.Height/2;
                if(top<=maxHeight+.001f&&Math.Abs(x-c.X)<=s.X/2&&Math.Abs(z-c.Z)<=s.Z/2&&(float.IsNaN(best)||top>best))best=top;
            }
            return best;
        }
        // Told only of bodies that are seen; it says no more than watching them would.
        public VerticalPublicMove[] PublicMoves()=>bodies.Values.Where(b=>b.Visible&&b.Motion.Moving!=null&&Posture(b)==TraversalState.Hanging)
            .OrderBy(b=>b.Id).Select(b=>new VerticalPublicMove(b.Id,b.Motion.Moving!.Value)).ToArray();
        public VerticalPublicBody[] PublicSnapshot()=>bodies.Values.OrderBy(b=>b.Id).Select(b=>
            new VerticalPublicBody(b.Id,b.Appearance,b.Motion.Position,b.FacingX,b.FacingZ,b.Speed,b.Visible,
                Posture(b),combat.IsWindingUp(b.Id),combat.IsStunned(b.Id))).ToArray();
        private IEnumerable<(int id,int surface,SpatialPoint position)> PalaceStaff(Body visitor)
        {
            var p=visitor.Motion.Position;
            foreach(var staff in civilianBodies.Where(b=>b.Staff&&Available(b)))
            {
                var q=staff.Motion.Position;
                if(p.Distance(q)>VerticalPalaceHouseholds.RequestRange)continue;
                if(world.ClearLine(visitor.Id,staff.Id,new SpatialPoint(p.X,p.Z,p.Height+1.4f),
                    new SpatialPoint(q.X,q.Z,q.Height+1.4f)))
                    yield return (staff.Id,staff.Motion.SurfaceId,q);
            }
        }
        private bool TryPalaceInvite(Body visitor)
        {
            foreach(var staff in PalaceStaff(visitor))
                if(palaces.TryInvite(visitor.Id,staff.id,visitor.Motion.SurfaceId,visitor.Motion.Position,
                    staff.surface,staff.position,Tick))return true;
            return false;
        }
        public MatchTally TallyFor(int slot)=>match.TallyOf(slot);
        public int[] Winners()=>match.Winners();
        // Fills an empty seat, or takes over from someone who left a match with friends.
        public void HandToComputer(int slot)
        {
            if(!training||!players.ContainsKey(slot)||trainingBots.ContainsKey(slot))return;
            // The piazza's buildings and stalls stand between most places; older maps are open streets.
            trainingBots.Add(slot,new TrainingBot(trainingSeed,slot,trainingLevel,district.Links,district.Roster.Patrol,
                district.MapId==VerticalDistrict.IdPiazza?(from,goal)=>VerticalGroundGrid.For(district).Path(from,goal):null));
        }
        public VerticalPrivateBody PrivateFor(int slot)
        {
            var b=players[slot];int target=match.TargetOf(slot);
            return new VerticalPrivateBody(b.Id,inputs[slot].Ack,match.ScoreOf(slot),combat.IncomingUntil(b.Id),combat.StunnedUntil(b.Id),
                target==0?-1:players[target].Appearance,match.Round,b.Motion.Position,Live(b),match.IsHunter(slot),social.Contains(b.Id),
                Live(b)?doormen.Count>0?GuardHint(b):palaces.Hint(b.Id,b.Motion.SurfaceId,b.Motion.Position,Tick,PalaceStaff(b)):PalaceHint.None,combat.ProtectedUntil(b.Id),
                Live(b)&&radar.TryGetValue(slot,out var fix)&&fix.Quarry==Quarry(slot)?fix.Reading:(VerticalRadar?)null);
        }
        private const int RadarTicks=15,RadarDriftTicks=90;
        private const double RadarDrift=.35;
        private readonly Dictionary<int,(int Quarry,VerticalRadar Reading)> radar=new();
        // A slowly wandering error of up to 20 degrees, so the reading cannot be
        // matched against the public positions to pick a target out of its lookalikes.
        private readonly Random radarRandom;
        private readonly double[] radarError=new double[5];
        // Whose direction a player is given: the assigned target, or the nearest runner for a hunter.
        private int Quarry(int slot)
        {
            var from=players[slot];
            if(match.TeamOf(slot)==0)
            {
                int target=match.TargetOf(slot);
                return target!=0&&Live(players[target])?target:0;
            }
            if(!match.IsHunter(slot))return 0;
            return players.Where(p=>match.TeamOf(p.Key)!=match.TeamOf(slot)&&Live(p.Value))
                .OrderBy(p=>from.Motion.Position.Distance(p.Value.Motion.Position)).ThenBy(p=>p.Key)
                .Select(p=>p.Key).FirstOrDefault();
        }
        private void UpdateRadar()
        {
            foreach(int slot in players.Keys)
            {
                if(Tick%RadarDriftTicks==1)radarError[slot]=(radarRandom.NextDouble()*2-1)*RadarDrift;
                int quarry=Quarry(slot);
                if(quarry==0){radar.Remove(slot);continue;}
                if(Tick%RadarTicks!=0&&radar.TryGetValue(slot,out var fix)&&fix.Quarry==quarry)continue;
                SpatialPoint from=players[slot].Motion.Position,to=players[quarry].Motion.Position;
                float distance=from.Distance(to);
                int band=distance>32?0:distance>16?1:distance>7?2:3;
                int sector=band==3?-1:((int)Math.Round((Math.Atan2(to.Z-from.Z,to.X-from.X)+radarError[slot])/(Math.PI/6))+24)%12;
                radar[slot]=(quarry,new VerticalRadar(sector,band));
            }
        }
    }
}
