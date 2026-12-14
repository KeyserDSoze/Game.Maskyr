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
        public readonly long DisguiseCooldownMs,SmokeCooldownMs;
        public ArenaPrivate(int entityId,int targetAppearance,int score,int ack,float x,float z,bool alive,
            long disguiseCooldownMs=0,long smokeCooldownMs=0)
        { EntityId=entityId; TargetAppearance=targetAppearance; Score=score; AcknowledgedSequence=ack; X=x; Z=z; Alive=alive;
          DisguiseCooldownMs=disguiseCooldownMs;SmokeCooldownMs=smokeCooldownMs; }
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
            public int Id,Appearance,Slot;
            public float X,Z,FacingX,FacingZ=1,Speed,SpawnX,SpawnZ;
            public ArenaPoint Waypoint,Previous;
            public int StuckTicks;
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
        private readonly MatchSession match;
        private readonly IArenaWorld world;
        private readonly CrowdNavigationGrid navigation=new();
        private readonly Random crowdRandom;
        private readonly AbilityRuntime abilities=AbilityRuntime.CreateAlpha();
        private readonly List<ArenaSmoke> smoke=new();
        private int effectId;
        private readonly int[] roster;
        public int Tick {get;private set;}
        public long ElapsedMs=>(long)Tick*1000/TickRate;
        public long RemainingMs=>match.RemainingMs;
        public bool Finished=>match.Finished;

        public AuthoritativeArena(IEnumerable<int> slots,int crowdCount,int seed,int durationSeconds)
            :this(slots,crowdCount,seed,durationSeconds,new FlatArenaWorld()){}
        public AuthoritativeArena(IEnumerable<int> slots,int crowdCount,int seed,int durationSeconds,IArenaWorld world)
        {
            this.world=world??throw new ArgumentNullException(nameof(world));
            roster=slots.OrderBy(x=>x).ToArray();
            if(roster.Length<2||roster.Length>8||roster.Any(x=>x<=0)||roster.Distinct().Count()!=roster.Length)
                throw new ArgumentException("Invalid roster.",nameof(slots));
            if(crowdCount<0||crowdCount>300||durationSeconds<1||durationSeconds>1800)
                throw new ArgumentOutOfRangeException(nameof(crowdCount));
            match=new MatchSession(new DeathmatchRules(),roster,durationSeconds*1000L,seed);
            var random=new Random(seed);
            crowdRandom=new Random(unchecked(seed*397+71));
            var ids=Enumerable.Range(1,roster.Length+crowdCount).ToArray();
            for(int i=ids.Length-1;i>0;i--)
            { int j=random.Next(i+1); (ids[i],ids[j])=(ids[j],ids[i]); }
            entities=new Entity[ids.Length];
            for(int i=0;i<roster.Length;i++)
            {
                double angle=2*Math.PI*i/roster.Length;
                var e=new Entity {Id=ids[i],Appearance=i%AvatarCatalog.Count,Slot=roster[i],
                    X=(float)Math.Sin(angle)*5,Z=(float)Math.Cos(angle)*5};
                e.SpawnX=e.X;e.SpawnZ=e.Z;
                entities[i]=e;players.Add(e.Slot,e);inputs.Add(e.Slot,new InputState());
                world.Register(e.Id,new ArenaPoint(e.X,e.Z));
                abilities.Equip(e.Slot,new[]{"disguise","smoke"},new[]{"disguise","smoke"},2);
            }
            var spawnPoints=navigation.PlanSpawns(crowdCount,seed,players.Values.Select(e=>new ArenaPoint(e.X,e.Z)));
            for(int i=0;i<crowdCount;i++)
            {
                var point=spawnPoints[i];
                var e=new Entity {Id=ids[roster.Length+i],Appearance=AvatarCatalog.CrowdIndex(i),
                    X=point.X,Z=point.Z,Previous=point,Waypoint=navigation.Next(point,point,crowdRandom)};
                entities[roster.Length+i]=e;
                world.Register(e.Id,point);
            }
        }

        public bool Submit(int slot,ArenaInput input)
        {
            if(Finished||!inputs.TryGetValue(slot,out var state)||!match.IsAlive(slot)||!players[slot].Visible||
                input.Ability<0||input.Ability>2||
                input.Sequence<=state.Sequence||(long)input.Sequence-state.Sequence>1024||
                !(input.X>=-1&&input.X<=1)||!(input.Z>=-1&&input.Z<=1)) return false;
            state.Sequence=input.Sequence;state.ReceivedTick=Tick;
            state.X=input.X;state.Z=input.Z;state.Strike|=input.Strike;
            if(input.Ability!=0&&state.Ability==0)state.Ability=input.Ability;
            return true;
        }

        public void Step()
        {
            if(Finished)return;
            Tick++;
            match.AdvanceTo(ElapsedMs);
            if(Finished)return;
            smoke.RemoveAll(s=>s.EndsAtMs<=ElapsedMs);
            foreach(var slot in roster)
            {
                var e=players[slot];var state=inputs[slot];
                if(!match.IsAlive(slot))
                { if(e.Visible)world.SetVisible(e.Id,false);e.Visible=false;e.Speed=0;state.X=state.Z=0;state.Strike=false;state.Ability=0;continue; }
                if(!e.Visible)
                {
                    var spawn=new ArenaPoint(e.SpawnX,e.SpawnZ);
                    if(!world.TryPlace(e.Id,spawn))
                    {
                        bool found=false;
                        foreach(var alternate in ArenaLayout.Spawns)
                            if(world.TryPlace(e.Id,alternate)){spawn=alternate;found=true;break;}
                        if(!found)continue;
                    }
                    world.SetVisible(e.Id,true);
                    e.Visible=true;e.X=spawn.X;e.Z=spawn.Z;e.FacingX=0;e.FacingZ=1;
                    state.X=state.Z=0;state.Strike=false;state.Ability=0;
                }
                bool valid=Tick-state.ReceivedTick<=InputLifetimeTicks;
                Move(e,valid?state.X:0,valid?state.Z:0);
            }
            foreach(var e in entities)
            {
                if(e.Slot!=0)continue;
                TickCrowd(e);
            }
            foreach(var slot in roster)
            {
                var state=inputs[slot];
                int ability=state.Ability;state.Ability=0;
                if(ability!=0&&players[slot].Visible&&match.IsAlive(slot)&&Tick-state.ReceivedTick<=InputLifetimeTicks)
                {
                    string id=ability==1?"disguise":"smoke";
                    if(abilities.Activate(slot,id,ElapsedMs)==ActivationResult.Applied&&ability==2)
                    {
                        var e=players[slot];
                        smoke.Add(new ArenaSmoke(++effectId,e.X,e.Z,3,ElapsedMs+3000));
                    }
                }
            }
            foreach(var slot in roster)
            {
                var state=inputs[slot];
                bool strike=state.Strike&&Tick-state.ReceivedTick<=InputLifetimeTicks;
                state.Strike=false;
                if(strike&&match.IsAlive(slot)&&players[slot].Visible)Strike(players[slot]);
            }
        }

        private void TickCrowd(Entity e)
        {
            float dx=e.Waypoint.X-e.X,dz=e.Waypoint.Z-e.Z;
            float distance=(float)Math.Sqrt(dx*dx+dz*dz);
            if(distance<.08f)
            {
                var arrived=e.Waypoint;
                e.Waypoint=navigation.Next(arrived,e.Previous,crowdRandom);
                e.Previous=arrived;e.StuckTicks=0;
                dx=e.Waypoint.X-e.X;dz=e.Waypoint.Z-e.Z;
                distance=(float)Math.Sqrt(dx*dx+dz*dz);
            }
            if(distance<.00001f){SetMotion(e,0,0);return;}
            float strength=Math.Min(.48f,distance/(SpeedLimit*Dt));
            Move(e,dx/distance*strength,dz/distance*strength);
            e.StuckTicks=e.Speed<.08f?e.StuckTicks+1:0;
            if(e.StuckTicks>=30)
            {
                var nearest=navigation.Nearest(new ArenaPoint(e.X,e.Z));
                e.Waypoint=navigation.Next(nearest,e.Waypoint,crowdRandom);
                e.Previous=nearest;e.StuckTicks=0;
            }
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
            var candidates=new List<StrikeCandidate>();
            int nearby=0;
            foreach(var e in entities)
            {
                if(e==actor||!e.Visible)continue;
                float dx=e.X-actor.X,dz=e.Z-actor.Z;
                float distance=(float)Math.Sqrt(dx*dx+dz*dz);
                if(e.Slot==0&&distance<=2.8f)nearby++;
                if(distance<0.001f||distance>2)continue;
                float alignment=Clamp((dx*actor.FacingX+dz*actor.FacingZ)/distance,-1,1);
                var from=new ArenaPoint(actor.X,actor.Z);var to=new ArenaPoint(e.X,e.Z);
                bool clear=world.ClearLine(actor.Id,e.Id,from,to)&&!smoke.Any(s=>
                    ArenaLayout.SegmentTouchesCircle(from,to,new ArenaPoint(s.X,s.Z),s.Radius));
                candidates.Add(new StrikeCandidate(e.Id,distance,alignment,clear));
            }
            var key=StrikeSelection.Choose(candidates,2,0.5f);
            if(!key.HasValue)return;
            var target=entities.First(e=>e.Id==key.Value);
            var result=match.Strike(actor.Slot,target.Slot,true,nearby>=2&&actor.Speed<=2);
            if(result==StrikeResult.Hit){target.Visible=false;target.Speed=0;world.SetVisible(target.Id,false);}
        }

        public ArenaEntity[] PublicSnapshot()=>entities.OrderBy(e=>e.Id).Select(e=>
            new ArenaEntity(e.Id,e.Slot!=0&&abilities.IsActive(e.Slot,"disguise",ElapsedMs)?(e.Appearance+1)%AvatarCatalog.Count:e.Appearance,e.X,e.Z,e.FacingX,e.FacingZ,e.Speed,e.Visible)).ToArray();

        public ArenaSmoke[] PublicSmoke()=>smoke.ToArray();

        public ArenaPrivate PrivateFor(int slot)
        {
            var e=players[slot];
            return new ArenaPrivate(e.Id,players[match.TargetOf(slot)].Appearance,match.ScoreOf(slot),
                inputs[slot].Sequence,e.X,e.Z,match.IsAlive(slot)&&e.Visible,
                abilities.RemainingCooldown(slot,"disguise",ElapsedMs),abilities.RemainingCooldown(slot,"smoke",ElapsedMs));
        }

        public int[] Winners()=>match.Winners();
    }
}
