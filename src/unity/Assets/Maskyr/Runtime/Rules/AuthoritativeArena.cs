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
        public ArenaInput(int sequence,float x,float z,bool strike)
        { Sequence=sequence; X=x; Z=z; Strike=strike; }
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
        public ArenaPrivate(int entityId,int targetAppearance,int score,int ack,float x,float z,bool alive)
        { EntityId=entityId; TargetAppearance=targetAppearance; Score=score; AcknowledgedSequence=ack; X=x; Z=z; Alive=alive; }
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
            public float X,Z,FacingX,FacingZ=1,Speed,SpawnX,SpawnZ,Phase;
            public bool Visible=true;
        }
        private sealed class InputState
        {
            public int Sequence,ReceivedTick;
            public float X,Z;
            public bool Strike;
        }
        private readonly Entity[] entities;
        private readonly Dictionary<int,Entity> players=new();
        private readonly Dictionary<int,InputState> inputs=new();
        private readonly MatchSession match;
        private readonly int[] roster;
        public int Tick {get;private set;}
        public long ElapsedMs=>(long)Tick*1000/TickRate;
        public long RemainingMs=>match.RemainingMs;
        public bool Finished=>match.Finished;

        public AuthoritativeArena(IEnumerable<int> slots,int crowdCount,int seed,int durationSeconds)
        {
            roster=slots.OrderBy(x=>x).ToArray();
            if(roster.Length<2||roster.Length>8||roster.Any(x=>x<=0)||roster.Distinct().Count()!=roster.Length)
                throw new ArgumentException("Invalid roster.",nameof(slots));
            if(crowdCount<0||crowdCount>1000||durationSeconds<1||durationSeconds>1800)
                throw new ArgumentOutOfRangeException(nameof(crowdCount));
            match=new MatchSession(new DeathmatchRules(),roster,durationSeconds*1000L,seed);
            var random=new Random(seed);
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
            }
            for(int i=0;i<crowdCount;i++)
            {
                float phase=(float)(random.NextDouble()*2*Math.PI);
                var e=new Entity {Id=ids[roster.Length+i],Appearance=AvatarCatalog.CrowdIndex(i),Phase=phase,
                    X=8*(float)Math.Cos(phase),Z=7*(float)Math.Sin(phase)};
                entities[roster.Length+i]=e;
            }
        }

        public bool Submit(int slot,ArenaInput input)
        {
            if(Finished||!inputs.TryGetValue(slot,out var state)||!match.IsAlive(slot)||
                input.Sequence<=state.Sequence||(long)input.Sequence-state.Sequence>1024||
                !(input.X>=-1&&input.X<=1)||!(input.Z>=-1&&input.Z<=1)) return false;
            state.Sequence=input.Sequence;state.ReceivedTick=Tick;
            state.X=input.X;state.Z=input.Z;state.Strike|=input.Strike;
            return true;
        }

        public void Step()
        {
            if(Finished)return;
            Tick++;
            match.AdvanceTo(ElapsedMs);
            if(Finished)return;
            foreach(var slot in roster)
            {
                var e=players[slot];var state=inputs[slot];
                if(!match.IsAlive(slot))
                { e.Visible=false;e.Speed=0;state.X=state.Z=0;state.Strike=false;continue; }
                if(!e.Visible)
                { e.Visible=true;e.X=e.SpawnX;e.Z=e.SpawnZ;e.FacingX=0;e.FacingZ=1;state.X=state.Z=0;state.Strike=false; }
                bool valid=Tick-state.ReceivedTick<=InputLifetimeTicks;
                Move(e,valid?state.X:0,valid?state.Z:0);
            }
            foreach(var e in entities)
            {
                if(e.Slot!=0)continue;
                e.Phase+=Dt*.19f;
                float x=8*(float)Math.Cos(e.Phase),z=7*(float)Math.Sin(e.Phase);
                float dx=x-e.X,dz=z-e.Z;
                SetMotion(e,dx,dz);
                e.X=x;e.Z=z;
            }
            foreach(var slot in roster)
            {
                var state=inputs[slot];
                bool strike=state.Strike&&Tick-state.ReceivedTick<=InputLifetimeTicks;
                state.Strike=false;
                if(strike&&match.IsAlive(slot))Strike(players[slot]);
            }
        }

        private static void Move(Entity e,float x,float z)
        {
            float magnitude=(float)Math.Sqrt(x*x+z*z);
            if(magnitude>1){x/=magnitude;z/=magnitude;}
            float nextX=Clamp(e.X+x*SpeedLimit*Dt,-12,12);
            float nextZ=Clamp(e.Z+z*SpeedLimit*Dt,-10,10);
            SetMotion(e,nextX-e.X,nextZ-e.Z);e.X=nextX;e.Z=nextZ;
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
                // No occluding world geometry in this flat test arena.
                candidates.Add(new StrikeCandidate(e.Id,distance,alignment,true));
            }
            var key=StrikeSelection.Choose(candidates,2,0.5f);
            if(!key.HasValue)return;
            var target=entities.First(e=>e.Id==key.Value);
            var result=match.Strike(actor.Slot,target.Slot,true,nearby>=2&&actor.Speed<=2);
            if(result==StrikeResult.Hit){target.Visible=false;target.Speed=0;}
        }

        public ArenaEntity[] PublicSnapshot()=>entities.OrderBy(e=>e.Id).Select(e=>
            new ArenaEntity(e.Id,e.Appearance,e.X,e.Z,e.FacingX,e.FacingZ,e.Speed,e.Visible)).ToArray();

        public ArenaPrivate PrivateFor(int slot)
        {
            var e=players[slot];
            return new ArenaPrivate(e.Id,players[match.TargetOf(slot)].Appearance,match.ScoreOf(slot),
                inputs[slot].Sequence,e.X,e.Z,match.IsAlive(slot));
        }

        public int[] Winners()=>match.Winners();
    }
}
