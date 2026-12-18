using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Transport supplies the authenticated slot separately; a command cannot select an actor.
    public readonly struct ArenaInput
    {
        public readonly int Sequence;
        public readonly float X,Z;
        public readonly bool Strike;
        public readonly int Ability;
        public ArenaInput(int sequence,float x,float z,bool strike,int ability=0)
        { Sequence=sequence; X=x; Z=z; Strike=strike; Ability=ability; }
    }

    public readonly struct ArenaEntity
    {
        public readonly int EntityId,Appearance;
        public readonly float X,Z,FacingX,FacingZ,Speed;
        public readonly bool Visible;
        public ArenaEntity(int entityId,int appearance,float x,float z,float facingX,float facingZ,float speed,bool visible)
        { EntityId=entityId; Appearance=appearance; X=x; Z=z; FacingX=facingX; FacingZ=facingZ; Speed=speed; Visible=visible; }
    }

    public readonly struct ArenaPrivate
    {
        public readonly int EntityId,TargetAppearance,Score,AcknowledgedSequence;
        public readonly float X,Z;
        public readonly bool Alive;
        public readonly long DisguiseCooldownMs,SmokeCooldownMs,ContractRemainingMs;
        public readonly ArenaSkillView Skills;
        public readonly int Team,Round,TeamScore,EquippedMask;
        public readonly bool Hunter;
        public readonly long RoundRemainingMs;
        public ArenaPrivate(int entityId,int targetAppearance,int score,int ack,float x,float z,bool alive,
            long disguiseCooldownMs=0,long smokeCooldownMs=0,ArenaSkillView skills=default,long contractRemainingMs=0,int team=0,int round=0,bool hunter=false,int teamScore=0,long roundRemainingMs=0,int equippedMask=255)
        { EntityId=entityId; TargetAppearance=targetAppearance; Score=score; AcknowledgedSequence=ack; X=x; Z=z; Alive=alive;
          DisguiseCooldownMs=disguiseCooldownMs;SmokeCooldownMs=smokeCooldownMs;Skills=skills;ContractRemainingMs=contractRemainingMs;
          Team=team;Round=round;Hunter=hunter;TeamScore=teamScore;RoundRemainingMs=roundRemainingMs;EquippedMask=equippedMask; }
    }

    // Flat bounded test arena, not the Unity physics scene.
    // All mutation belongs to one simulation thread. No DB, HTTP, Unity or transport dependencies.
    public sealed class AuthoritativeArena
    {
        public const int TickRate=30;
        private const float SpeedLimit=3.2f, Dt=1f/TickRate;
        private const int InputLifetimeTicks=8;
        private sealed class Entity
        {
            public int Id,Appearance,Slot,AssignedTarget;
            public float X,Z,FacingX,FacingZ=1,Speed,SpawnX,SpawnZ;
            public ArenaPoint Waypoint,Previous;
            public int StuckTicks,PauseUntilTick,NextRespawnTick;
            #nullable enable
            public CrowdRoutine? Routine;
            public CrowdSocialVisit? Visit;
            public int VisitMember;
            #nullable restore
            public int AppearanceOverride=-1;
            public long AppearanceUntil,DecoyUntil;
            public bool Visible=true;
        }
        private sealed class InputState
        {
            public int Sequence,ReceivedTick;
            public float X,Z;
            public bool Strike;
            public int Ability;
        }
        private readonly Entity[] entities;
        private readonly Dictionary<int,Entity> players=new();
        private readonly Dictionary<int,InputState> inputs=new();
        private readonly Dictionary<int,int> equipped=new();
        private readonly MatchSession match;
        private readonly IArenaWorld world;
        private readonly CrowdNavigationGrid navigation=new();
        private readonly CrowdCongestion congestion=new();
        private readonly ArenaPoint[] respawnAlternatives=ArenaLayout.Spawns;
        private const int RespawnRetryTicks=6;
        private readonly AbilityRuntime abilities=ArenaSkillCatalog.CreatePractice();
        private readonly Dictionary<int,Entity> decoys=new();
        private readonly Dictionary<int,(int VictimEntity,int AssignedAtCast,long Due)> poisons=new();
        private readonly Dictionary<int,int> decoyIds=new();
        private readonly List<ArenaSmoke> smoke=new();
        private int effectId;
        private readonly int[] roster;
        private readonly int matchSeed;
        public int Tick {get;private set;}
        public long ElapsedMs=>(long)Tick*1000/TickRate;
        public long RemainingMs=>match.RemainingMs;
        public bool Finished=>match.Finished;

        public AuthoritativeArena(IEnumerable<int> slots,int crowdCount,int seed,int durationSeconds)
            :this(slots,crowdCount,seed,durationSeconds,new FlatArenaWorld()){}
#nullable enable
        public AuthoritativeArena(IEnumerable<int> slots,int crowdCount,int seed,int durationSeconds,IArenaWorld world,string mode=PracticeModeCatalog.Deathmatch,IEnumerable<ArenaLoadout>? loadouts=null)
        {
            var pins=ArenaLoadout.Validate(loadouts??Array.Empty<ArenaLoadout>(),mode);
            this.world=world??throw new ArgumentNullException(nameof(world));
            matchSeed=seed;
            roster=slots.OrderBy(x=>x).ToArray();
            if(roster.Length<2||roster.Length>8||roster.Any(x=>x<=0)||roster.Distinct().Count()!=roster.Length)
                throw new ArgumentException("Invalid roster.",nameof(slots));
            if(crowdCount<0||crowdCount>300||durationSeconds<1||durationSeconds>1800)
                throw new ArgumentOutOfRangeException(nameof(crowdCount));
            if(pins.Length>0&&!roster.SequenceEqual(new[]{1,2,3,4}))throw new ArgumentException("Restricted roster mismatch.");
            match=new MatchSession(PracticeModeCatalog.Create(mode),roster,durationSeconds*1000L,seed,requireRespawnConfirmation:true);
            var random=new Random(seed);
            var ids=Enumerable.Range(1,roster.Length*2+crowdCount).ToArray();
            for(int i=ids.Length-1;i>0;i--)
            { int j=random.Next(i+1); (ids[i],ids[j])=(ids[j],ids[i]); }
            entities=new Entity[roster.Length+crowdCount];
            for(int i=0;i<roster.Length;i++)
            {
                double angle=2*Math.PI*i/roster.Length;
                var e=new Entity {Id=ids[i],Appearance=pins.Length==0?i%AvatarCatalog.Count:pins[i].Appearance,Slot=roster[i],
                    X=(float)Math.Sin(angle)*5,Z=(float)Math.Cos(angle)*5};
                e.SpawnX=e.X;e.SpawnZ=e.Z;e.AssignedTarget=match.TargetOf(e.Slot);
                entities[i]=e;players.Add(e.Slot,e);inputs.Add(e.Slot,new InputState());
                world.Register(e.Id,new ArenaPoint(e.X,e.Z));
                int mask=pins.Length==0?255:pins[i].EquippedMask;
                equipped.Add(e.Slot,mask);
                var skillIds=Enumerable.Range(1,ArenaSkillCatalog.Count).Where(code=>ArenaLoadout.Allows(mask,code)).Select(ArenaSkillCatalog.Id).ToArray();
                abilities.Equip(e.Slot,skillIds,skillIds,ArenaSkillCatalog.Count);
                decoyIds.Add(e.Slot,ids[roster.Length+crowdCount+i]);
            }
            var spawnPoints=navigation.PlanSpawns(crowdCount,seed,players.Values.Select(e=>new ArenaPoint(e.X,e.Z)));
            var visits=new CrowdSocialVisit?[crowdCount];
            var members=new int[crowdCount];
            foreach(var pair in CrowdSocialPlanner.Plan(navigation,spawnPoints,seed))
            {
                var visit=new CrowdSocialVisit(pair.Landmark);
                visits[pair.First]=visits[pair.Second]=visit;members[pair.Second]=1;
            }
            for(int i=0;i<crowdCount;i++)
            {
                var point=spawnPoints[i];
                var routine=new CrowdRoutine(seed,i);
                var e=new Entity {Id=ids[roster.Length+i],Appearance=AvatarCatalog.CrowdIndex(i),
                    X=point.X,Z=point.Z,Previous=point,Waypoint=visits[i]!=null?point:routine.NextWaypoint(navigation,point,point),
                    Routine=routine,Visit=visits[i],VisitMember=members[i]};
                entities[roster.Length+i]=e;
                world.Register(e.Id,point);
            }
        }

#nullable restore
        public bool Submit(int slot,ArenaInput input)
        {
            if(Finished||!inputs.TryGetValue(slot,out var state)||!match.IsAlive(slot)||!players[slot].Visible||
                !ArenaSkillCatalog.IsValid(input.Ability)||
                input.Sequence<=state.Sequence||(long)input.Sequence-state.Sequence>1024||
                !(input.X>=-1&&input.X<=1)||!(input.Z>=-1&&input.Z<=1)) return false;
            state.Sequence=input.Sequence;state.ReceivedTick=Tick;
            state.X=input.X;state.Z=input.Z;state.Strike|=input.Strike;
            if(input.Ability!=0&&state.Ability==0)state.Ability=input.Ability;
            return true;
        }

        // Trusted simulation host only: discard intent, not the last accepted sequence.
        // Previously resolved effects, life and scoring are not rolled back.
        public void DiscardInput(int slot)
        {
            if(Finished||!inputs.TryGetValue(slot,out var state))return;
            state.X=state.Z=0;state.Strike=false;state.Ability=0;
        }

        public void Step()
        {
            if(Finished)return;
            Tick++;
            int previousRound=match.Round;
            match.AdvanceTo(ElapsedMs);
            if(match.Round!=previousRound)
            {
                poisons.Clear();
                foreach(var slot in roster)
                {
                    ClearPersonalEffects(players[slot]);
                    var input=inputs[slot];input.Strike=false;input.Ability=0;
                }
            }
            ExpirePublicEffects();
            if(Finished){FreezeTerminal();return;}
            foreach(var slot in roster)SyncContract(players[slot]);
            int first=ArenaInitiative.FirstIndex(matchSeed,Tick,roster.Length);
            for(int i=0;i<roster.Length;i++)
            {
                int slot=roster[(first+i)%roster.Length];
                var e=players[slot];
                if(!match.IsAlive(slot)&&e.Visible)Hide(e);
                if(!e.Visible&&match.CanRespawn(slot)&&Tick>=e.NextRespawnTick)TryRespawn(e);
            }
            foreach(var slot in roster)
            {
                var e=players[slot];var state=inputs[slot];
                if(!match.IsAlive(slot)||!e.Visible)
                {
                    e.Speed=0;state.X=state.Z=0;state.Strike=false;state.Ability=0;
                    continue;
                }
                bool valid=Tick-state.ReceivedTick<=InputLifetimeTicks;
                Move(e,valid?state.X:0,valid?state.Z:0);
            }
            // Snapshot occupancy before moving any civilian, so later agents
            // do not observe a partially updated crowd. Players and decoys use
            // the same visible-position contribution as every other body.
            congestion.Clear();
            foreach(var e in entities)congestion.Add(Point(e),e.Visible);
            foreach(var e in decoys.Values)congestion.Add(Point(e),e.Visible);
            foreach(var e in entities)
            {
                if(e.Slot!=0)continue;
                TickCrowd(e);
            }
            // Decoys use the same motion and public environmental inputs as
            // ordinary pedestrians, without adding any role to the public wire.
            foreach(var decoy in decoys.Values)
                if(decoy.Visible)TickCrowd(decoy);
            // Defensive effects are established before targeted casts. Within
            // each phase rotate priority instead of always favoring slot one.
            for(int phase=0;phase<2;phase++)
            for(int i=0;i<roster.Length;i++)
            {
                int slot=roster[(first+i)%roster.Length];
                var state=inputs[slot];
                int ability=state.Ability;
                if(ability==0||(phase==0)!=(ability==2||ability==7))continue;
                state.Ability=0;
                if(players[slot].Visible&&match.IsAlive(slot)&&Tick-state.ReceivedTick<=InputLifetimeTicks)
                    ActivateSkill(players[slot],ability);
            }
            ResolvePoisons(first);
            for(int i=0;i<roster.Length;i++)
            {
                int slot=roster[(first+i)%roster.Length];
                var state=inputs[slot];
                bool strike=state.Strike&&Tick-state.ReceivedTick<=InputLifetimeTicks;
                state.Strike=false;
                if(strike&&match.IsAlive(slot)&&players[slot].Visible)Strike(players[slot]);
            }
        }

        private void ExpirePublicEffects()
        {
            smoke.RemoveAll(s=>s.EndsAtMs<=ElapsedMs);
            foreach(var decoy in decoys.Values)
                if(decoy.Visible&&decoy.DecoyUntil<=ElapsedMs)Hide(decoy);
        }

        // Terminal frames are inert observations. Do not execute movement,
        // placement or pending commands at/after the completed match clock.
        private void FreezeTerminal()
        {
            poisons.Clear();
            foreach(var slot in roster)
            {
                ClearPersonalEffects(players[slot]);
                var state=inputs[slot];
                state.X=state.Z=0;state.Strike=false;state.Ability=0;
            }
            foreach(var entity in entities)entity.Speed=0;
            foreach(var decoy in decoys.Values)decoy.Speed=0;
        }

        private void TryRespawn(Entity actor)
        {
            var preferred=new ArenaPoint(actor.SpawnX,actor.SpawnZ);
            foreach(var point in RespawnOrder.Rank(preferred,respawnAlternatives,PublicSnapshot(),smoke,ElapsedMs))
            {
                if(!world.TryPlace(actor.Id,point))continue;
                if(!match.ConfirmRespawn(actor.Slot))throw new InvalidOperationException("Respawn confirmation lost.");
                world.SetVisible(actor.Id,true);
                actor.Visible=true;actor.X=point.X;actor.Z=point.Z;
                actor.FacingX=0;actor.FacingZ=1;actor.Speed=0;actor.NextRespawnTick=0;
                var state=inputs[actor.Slot];
                state.X=state.Z=0;state.Strike=false;state.Ability=0;
                return;
            }
            actor.NextRespawnTick=Tick+RespawnRetryTicks;
        }

        private static ArenaPoint Point(Entity e)=>new ArenaPoint(e.X,e.Z);
        private static float DistanceSquared(Entity a,Entity b)
        {float dx=a.X-b.X,dz=a.Z-b.Z;return dx*dx+dz*dz;}
        private int Appearance(Entity e)=>e.AppearanceOverride>=0&&ElapsedMs<e.AppearanceUntil?e.AppearanceOverride:e.Appearance;
        private bool Clear(Entity actor,Entity target)
        {
            var from=Point(actor);var to=Point(target);
            return world.ClearLine(actor.Id,target.Id,from,to)&&!ArenaSmokeRules.Blocks(from,to,smoke,ElapsedMs);
        }
        #nullable enable
        private Entity? SelectStrikeCandidate(Entity actor)
        {
            Entity? selected=null;
            StrikeCandidate? best=null;
            foreach(var e in entities)ConsiderStrikeCandidate(actor,e,ref selected,ref best);
            foreach(var e in decoys.Values)ConsiderStrikeCandidate(actor,e,ref selected,ref best);
            return selected;
        }

        private void ConsiderStrikeCandidate(Entity actor,Entity candidate,ref Entity? selected,ref StrikeCandidate? best)
        {
            if(candidate==actor||!candidate.Visible)return;
            float dx=candidate.X-actor.X,dz=candidate.Z-actor.Z;
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            if(!(distance>=.001f&&distance<=2))return;
            float alignment=Clamp((dx*actor.FacingX+dz*actor.FacingZ)/distance,-1,1);
            var observation=new StrikeCandidate(candidate.Id,distance,alignment,true);
            // Occlusion is required only when this observation could replace
            // the best already clear body. A blocked contender never wins.
            if(!StrikeSelection.IsEligible(observation,2,.5f)||!StrikeSelection.IsBetter(observation,best)||
                !Clear(actor,candidate))return;
            selected=candidate;best=observation;
        }
        #nullable restore
        private void ActivateSkill(Entity actor,int code)
        {
            if(!ArenaLoadout.Allows(equipped[actor.Slot],code))return;
            string id=ArenaSkillCatalog.Id(code);
            if(abilities.RemainingCooldown(actor.Slot,id,ElapsedMs)>0)return;
            switch(code)
            {
                case 1:
                    if(abilities.Activate(actor.Slot,id,ElapsedMs)==ActivationResult.Applied)
                    {actor.AppearanceOverride=(actor.Appearance+1)%AvatarCatalog.Count;actor.AppearanceUntil=ElapsedMs+5000;}
                    break;
                case 2:
                    if(abilities.Activate(actor.Slot,id,ElapsedMs)==ActivationResult.Applied)
                        smoke.Add(new ArenaSmoke(++effectId,actor.X,actor.Z,3,ElapsedMs+3000));
                    break;
                case 3:
                    PlaceDecoy(actor,id);
                    break;
                case 4:
                    // Hidden classification must not decide whether a visible
                    // body is eligible for appearance copying.
                    var body=entities.Concat(decoys.Values).Where(e=>e!=actor&&e.Visible&&DistanceSquared(actor,e)<=9&&Clear(actor,e))
                        .OrderBy(e=>DistanceSquared(actor,e)).ThenBy(e=>e.Id).FirstOrDefault();
                    if(body!=null&&abilities.Activate(actor.Slot,id,ElapsedMs)==ActivationResult.Applied)
                    {actor.AppearanceOverride=Appearance(body);actor.AppearanceUntil=ElapsedMs+6000;}
                    break;
                case 5:
                case 7:
                    abilities.Activate(actor.Slot,id,ElapsedMs);
                    break;
                case 6:
                    if(!match.CanStrike(actor.Slot))return;
                    var victim=SelectStrikeCandidate(actor);
                    if(victim!=null&&abilities.Activate(actor.Slot,id,ElapsedMs)==ActivationResult.Applied)
                        poisons[actor.Slot]=(victim.Id,match.TargetOf(actor.Slot),ElapsedMs+2000);
                    break;
                case 8:
                    var from=Point(actor);
                    var desired=new ArenaPoint(Clamp(actor.X+actor.FacingX*2,-11.5f,11.5f),
                        Clamp(actor.Z+actor.FacingZ*2,-9.5f,9.5f));
                    if(!world.ClearLine(actor.Id,actor.Id,from,desired))return;
                    var actual=world.Move(actor.Id,from,desired);
                    float dx=actual.X-from.X,dz=actual.Z-from.Z;
                    actor.X=actual.X;actor.Z=actual.Z;actor.Speed=0;
                    if(dx*dx+dz*dz>=.0025f)abilities.Activate(actor.Slot,id,ElapsedMs);
                    break;
            }
        }
        private void PlaceDecoy(Entity actor,string skill)
        {
            var point=new ArenaPoint(Clamp(actor.X+actor.FacingX*1.25f,-11.5f,11.5f),
                Clamp(actor.Z+actor.FacingZ*1.25f,-9.5f,9.5f));
            float dx=point.X-actor.X,dz=point.Z-actor.Z;
            if(dx*dx+dz*dz<1||!world.ClearLine(actor.Id,actor.Id,Point(actor),point))return;
            if(!decoys.TryGetValue(actor.Slot,out var decoy))
            {
                decoy=new Entity {Id=decoyIds[actor.Slot],Visible=false};
                world.Register(decoy.Id,point);world.SetVisible(decoy.Id,false);
                decoys.Add(actor.Slot,decoy);
            }
            if(!world.TryPlace(decoy.Id,point))return;
            if(abilities.Activate(actor.Slot,skill,ElapsedMs)!=ActivationResult.Applied)return;
            decoy.Appearance=Appearance(actor);decoy.X=point.X;decoy.Z=point.Z;
            decoy.FacingX=actor.FacingX;decoy.FacingZ=actor.FacingZ;decoy.Speed=0;
            decoy.StuckTicks=0;decoy.PauseUntilTick=0;
            decoy.Routine=new CrowdRoutine(unchecked(matchSeed^Tick*7919),decoy.Id);
            // Placement is world-validated above; approach the closest graph
            // cell by normal world movement, never snap to a navigation node.
            decoy.Previous=navigation.Nearest(point);decoy.Waypoint=decoy.Previous;
            decoy.Visible=true;decoy.DecoyUntil=ElapsedMs+6000;
            world.SetVisible(decoy.Id,true);
        }
        private void ResolvePoisons(int first)
        {
            for(int i=0;i<roster.Length;i++)
            {
                int slot=roster[(first+i)%roster.Length];
                if(!poisons.TryGetValue(slot,out var pending)||pending.Due>ElapsedMs)continue;
                poisons.Remove(slot);
                var actor=players[slot];
                var target=entities.Concat(decoys.Values).FirstOrDefault(e=>e.Id==pending.VictimEntity);
                if(target==null||!actor.Visible||!target.Visible||!match.IsAlive(actor.Slot)||
                    match.TargetOf(actor.Slot)!=pending.AssignedAtCast||(target.Slot!=0&&!match.IsAlive(target.Slot)))
                    continue;
                var result=match.Strike(actor.Slot,target.Slot,true,false);
                if(result==StrikeResult.Hit||(result==StrikeResult.Civilian&&target.DecoyUntil>0))Hide(target);
                SyncContract(actor);
            }
        }
        private void SyncContract(Entity actor)
        {
            int target=match.TargetOf(actor.Slot);
            if(target==actor.AssignedTarget)return;
            actor.AssignedTarget=target;
            abilities.CancelActive(actor.Slot,"reveal",ElapsedMs);
            poisons.Remove(actor.Slot);
        }

        private void ClearPersonalEffects(Entity actor)
        {
            actor.AppearanceOverride=-1;actor.AppearanceUntil=0;
            abilities.CancelActive(actor.Slot,ElapsedMs);
            poisons.Remove(actor.Slot);
        }

        private void Hide(Entity target)
        {
            target.Visible=false;target.Speed=0;target.AppearanceOverride=-1;
            world.SetVisible(target.Id,false);
            if(target.Slot!=0)ClearPersonalEffects(target);
            // Elimination or decoy expiry invalidates marks on that body.
            foreach(int slot in roster)
                if(poisons.TryGetValue(slot,out var pending)&&pending.VictimEntity==target.Id)poisons.Remove(slot);
        }
        private ArenaSkillView SkillView(int slot)
        {
            var actor=players[slot];
            bool silenced=actor.Visible&&match.IsAlive(slot)&&abilities.IsActive(slot,"silence",ElapsedMs);
            int reveal=0;
            if(actor.Visible&&match.IsAlive(slot)&&abilities.IsActive(slot,"reveal",ElapsedMs))
            {
                var target=players.Values.Where(e=>match.IsOpponent(slot,e.Slot)&&e.Visible&&
                    !abilities.IsActive(e.Slot,"silence",ElapsedMs)&&DistanceSquared(actor,e)<=144&&Clear(actor,e))
                    .OrderBy(e=>DistanceSquared(actor,e)).ThenBy(e=>e.Id).FirstOrDefault();
                if(target!=null)reveal=target.Id;
            }
            bool poisoned=poisons.Values.Any(p=>p.VictimEntity==actor.Id);
            return new ArenaSkillView(abilities.RemainingCooldown(slot,"decoy",ElapsedMs),
                abilities.RemainingCooldown(slot,"morph",ElapsedMs),abilities.RemainingCooldown(slot,"reveal",ElapsedMs),
                abilities.RemainingCooldown(slot,"poison",ElapsedMs),abilities.RemainingCooldown(slot,"silence",ElapsedMs),
                abilities.RemainingCooldown(slot,"blink",ElapsedMs),reveal,silenced,poisoned);
        }

        private void TickCrowd(Entity e)
        {
            var routine=e.Routine??throw new InvalidOperationException("Missing civilian routine.");
            bool insideSmoke=InSmoke(Point(e));
            var visit=e.Visit;
            if(visit!=null)
            {
                if(insideSmoke){visit.Cancel();e.Visit=visit=null;}
                else if(!visit.Active(Tick))e.Visit=visit=null;
                else if(visit.HasArrived(e.VisitMember)){FaceVisit(e,visit);return;}
            }
            if(CrowdRoutine.KeepDwell(Tick,e.PauseUntilTick,insideSmoke)){SetMotion(e,0,0);return;}
            if(insideSmoke)e.PauseUntilTick=0;
            float dx=e.Waypoint.X-e.X,dz=e.Waypoint.Z-e.Z;
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            if(distance<.08f)
            {
                var arrived=e.Waypoint;
                if(visit!=null&&navigation.DistanceToSocialAnchor(arrived,visit.Landmark,e.VisitMember)<=0)
                {
                    if(!insideSmoke&&navigation.DistanceToSocialAnchor(arrived,visit.Landmark,e.VisitMember)==0&&visit.Arrive(e.VisitMember,Tick))
                    {FaceVisit(e,visit);return;}
                    visit.Cancel();e.Visit=visit=null;
                }
                var preferred=visit!=null?routine.NextVisitWaypoint(navigation,arrived,visit.Landmark,e.VisitMember,congestion):
                    routine.NextWaypoint(navigation,arrived,e.Previous,congestion);
                e.Waypoint=routine.DetourSmoke(navigation,arrived,preferred,e.Previous,smoke,ElapsedMs);
                if(visit!=null&&!e.Waypoint.Equals(preferred)){visit.Cancel();e.Visit=null;}
                e.Previous=arrived;e.StuckTicks=0;
                int pause=visit!=null?0:routine.ArrivalPauseTicks(arrived,insideSmoke);
                if(pause>0){e.PauseUntilTick=Tick+pause;SetMotion(e,0,0);return;}
                dx=e.Waypoint.X-e.X;dz=e.Waypoint.Z-e.Z;
                distance=(float)Math.Sqrt(dx*dx+dz*dz);
            }
            if(distance<.00001f){SetMotion(e,0,0);return;}
            float strength=Math.Min(routine.PaceForDensity(congestion.Ahead(Point(e),e.Waypoint)),distance/(SpeedLimit*Dt));
            Move(e,dx/distance*strength,dz/distance*strength);
            e.StuckTicks=e.Speed<.08f?e.StuckTicks+1:0;
            if(e.StuckTicks>=30)
            {
                e.Visit?.Cancel();e.Visit=null;
                var nearest=navigation.Nearest(new ArenaPoint(e.X,e.Z));
                e.Waypoint=routine.RecoverWaypoint(navigation,nearest,e.Waypoint);
                e.Previous=nearest;e.StuckTicks=0;
            }
        }

        private bool InSmoke(ArenaPoint point)=>ArenaSmokeRules.Contains(point,smoke,ElapsedMs);

        private void FaceVisit(Entity e,CrowdSocialVisit visit)
        {
            var other=navigation.SocialAnchor(visit.Landmark,1-e.VisitMember);
            float dx=other.X-e.X,dz=other.Z-e.Z;
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            SetMotion(e,0,0);
            if(distance>.001f){e.FacingX=dx/distance;e.FacingZ=dz/distance;}
        }

        private void Move(Entity e,float x,float z)
        {
            float magnitude=(float)Math.Sqrt(x*x+z*z);
            if(magnitude>1){x/=magnitude;z/=magnitude;}
            float nextX=Clamp(e.X+x*SpeedLimit*Dt,-12,12);
            float nextZ=Clamp(e.Z+z*SpeedLimit*Dt,-10,10);
            var next=world.Move(e.Id,new ArenaPoint(e.X,e.Z),new ArenaPoint(nextX,nextZ));
            SetMotion(e,next.X-e.X,next.Z-e.Z);e.X=next.X;e.Z=next.Z;
        }

        private static float Clamp(float x,float min,float max)=>Math.Max(min,Math.Min(max,x));
        private static void SetMotion(Entity e,float dx,float dz)
        {
            float d=(float)Math.Sqrt(dx*dx+dz*dz);
            e.Speed=d/Dt;
            if(d>0.00001f){e.FacingX=dx/d;e.FacingZ=dz/d;}
        }

        private void Strike(Entity actor)
        {
            if(!match.CanStrike(actor.Slot))return;
            var target=SelectStrikeCandidate(actor);
            if(target==null)return;
            var result=match.Strike(actor.Slot,target.Slot,true,HasSocialBlend(actor));
            if(result==StrikeResult.Hit||(result==StrikeResult.Civilian&&target.DecoyUntil>0))Hide(target);
            SyncContract(actor);
        }

        private ArenaEntity PublicBody(Entity e)=>new ArenaEntity(e.Id,Appearance(e),e.X,e.Z,e.FacingX,e.FacingZ,e.Speed,e.Visible);

        private bool HasSocialBlend(Entity actor)
        {
            var own=PublicBody(actor);
            if(!own.Visible||own.Speed>SocialBlendRules.MaximumPace)return false;
            int matches=0;
            foreach(var e in entities)
                if(SocialBlendRules.Matches(own,PublicBody(e))&&++matches>=SocialBlendRules.RequiredFigures)return true;
            foreach(var e in decoys.Values)
                if(SocialBlendRules.Matches(own,PublicBody(e))&&++matches>=SocialBlendRules.RequiredFigures)return true;
            return false;
        }

        public ArenaEntity[] PublicSnapshot()=>entities.Concat(decoys.Values.Where(e=>e.Visible)).OrderBy(e=>e.Id).Select(PublicBody).ToArray();

        public ArenaSmoke[] PublicSmoke()=>smoke.ToArray();

        public ArenaPrivate PrivateFor(int slot)
        {
            var e=players[slot];
            return new ArenaPrivate(e.Id,match.TargetOf(slot)==0?-1:players[match.TargetOf(slot)].Appearance,match.ScoreOf(slot),
                inputs[slot].Sequence,e.X,e.Z,match.IsAlive(slot)&&e.Visible,
                abilities.RemainingCooldown(slot,"disguise",ElapsedMs),abilities.RemainingCooldown(slot,"smoke",ElapsedMs),SkillView(slot),match.ContractRemainingMs,
                match.TeamOf(slot),match.Round,match.IsHunter(slot),match.TeamScoreOf(slot),match.RoundRemainingMs,equipped[slot]);
        }

        public int[] Winners()=>match.Winners();
    }
}
