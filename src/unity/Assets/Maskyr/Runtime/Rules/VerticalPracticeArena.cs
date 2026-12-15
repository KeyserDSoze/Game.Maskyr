using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public enum VerticalAction {None,Jump,Traverse,Strike,Parry}
    public readonly struct VerticalIntent
    {
        public readonly int Sequence,Target,Link;
        public readonly float X,Z;
        public readonly bool Run;
        public readonly VerticalAction Action;
        public VerticalIntent(int sequence,float x,float z,bool run,VerticalAction action=VerticalAction.None,int target=0,int link=0)
        {Sequence=sequence;X=x;Z=z;Run=run;Action=action;Target=target;Link=link;}
        public bool Valid=>Sequence>0&&X>=-1&&X<=1&&Z>=-1&&Z<=1&&
            Action>=VerticalAction.None&&Action<=VerticalAction.Parry&&
            (Action==VerticalAction.Strike?Target>=0:Target==0)&&
            (Action==VerticalAction.Traverse?Link>0:Link==0);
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
    public readonly struct VerticalPrivateBody
    {
        public readonly int EntityId,Ack,Score,IncomingUntil,StunnedUntil,TargetAppearance,Round;
        public readonly SpatialPoint Position;
        public readonly bool Alive,Hunter;
        public VerticalPrivateBody(int id,int ack,int score,int incoming,int stunned,int target,int round,SpatialPoint p,bool alive,bool hunter)
        {EntityId=id;Ack=ack;Score=score;IncomingUntil=incoming;StunnedUntil=stunned;TargetAppearance=target;Round=round;Position=p;Alive=alive;Hunter=hunter;}
    }

    // Isolated v2 practice study. No ability, XP, persistence, ticket or production room coupling.
    public sealed class VerticalPracticeArena:IContextualCombatWorld
    {
        private sealed class Body
        {
            public readonly int Id,Slot,Appearance;
            public readonly SpatialSpawn Spawn;
            public TraversalBody Motion;
            public float FacingX,FacingZ=1,Speed;
            public bool Visible=true;
            public int CivilianRespawn;
#nullable enable
            public VerticalCivilianRoute? Route;
#nullable restore
            public Body(int id,SpatialSpawn spawn,int appearance,TraversalBody motion)
            {Id=id;Slot=spawn.Slot;Appearance=appearance;Spawn=spawn;Motion=motion;}
        }
        private sealed class Input
        {
            public int Ack,Received,ActionReceived;
            public float X,Z;
            public bool Run;
            public VerticalAction Action;
            public int Target,Link;
            public void Clear(){X=Z=0;Run=false;Action=VerticalAction.None;Target=Link=0;}
        }
        private readonly VerticalDistrict district;
        private readonly ISpatialArenaWorld world;
        private readonly string mode;
        private readonly MatchSession match;
        private readonly ContextualCombat combat;
        private readonly Dictionary<int,Body> bodies=new(),players=new();
        private readonly Dictionary<int,Input> inputs=new();
        public int Tick=>combat.Tick;
        public long RemainingMs=>match.RemainingMs;
        public bool Finished=>match.Finished;
        public VerticalPracticeArena(VerticalDistrict district,ISpatialArenaWorld world,string mode,int seed,
            IEnumerable<SpatialSpawn> spawns,IEnumerable<SpatialPoint> civilians,int seconds=480,bool movingCrowd=false)
        {
            this.district=district??throw new ArgumentNullException(nameof(district));
            this.world=world??throw new ArgumentNullException(nameof(world));this.mode=mode;
            var roster=spawns.OrderBy(s=>s.Slot).ToArray();
            var crowd=civilians.ToArray();
            if(!roster.Select(s=>s.Slot).SequenceEqual(new[]{1,2,3,4})||crowd.Length>300||
                seconds<30||seconds>1800)throw new ArgumentException("Invalid vertical study roster.");
            match=new MatchSession(PracticeModeCatalog.Create(mode),new[]{1,2,3,4},seconds*1000L,seed,true);
            combat=new ContextualCombat(this);
            var ids=Enumerable.Range(1,roster.Length+crowd.Length).ToArray();var random=new Random(seed);
            for(int i=ids.Length-1;i>0;i--){int j=random.Next(i+1);int tmp=ids[i];ids[i]=ids[j];ids[j]=tmp;}
            for(int i=0;i<ids.Length;i++)
            {
                var spawn=i<roster.Length?roster[i]:new SpatialSpawn(0,crowd[i-roster.Length]);
                if(!district.Map.Contains(spawn.Surface,spawn.Position)||!world.Register(ids[i],spawn.Position))
                    throw new InvalidOperationException("Spatial registration blocked.");
                var body=new Body(ids[i],spawn,i%AvatarCatalog.Count,new TraversalBody(ids[i],district.Map,world,spawn.Surface,spawn.Position));
                if(body.Slot==0&&movingCrowd)body.Route=new VerticalCivilianRoute(district,spawn.Position,i-roster.Length);
                bodies.Add(body.Id,body);
                if(body.Slot>0){players.Add(body.Slot,body);inputs.Add(body.Slot,new Input());}
            }
        }
        public bool Submit(int slot,VerticalIntent intent)
        {
            if(Finished||!intent.Valid||!inputs.TryGetValue(slot,out var input)||!players[slot].Visible||
               intent.Sequence<=input.Ack||(long)intent.Sequence-input.Ack>1024)return false;
            input.Ack=intent.Sequence;input.Received=Tick;input.X=intent.X;input.Z=intent.Z;input.Run=intent.Run;
            if((input.Action==VerticalAction.None||intent.Action==VerticalAction.Parry)&&intent.Action!=VerticalAction.None)
            {input.Action=intent.Action;input.Target=intent.Target;input.Link=intent.Link;input.ActionReceived=Tick;}
            return true;
        }
        public void Detach(int slot)
        {
            if(inputs.TryGetValue(slot,out var input)){input.Clear();combat.Detach(players[slot].Id);}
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
            world.SetVisible(b.Id,false);b.Visible=false;b.Speed=0;combat.RemoveBody(b.Id);
            if(b.Slot>0)inputs[b.Slot].Clear();
            else b.CivilianRespawn=Tick+90;
        }
        private void Respawn(Body b)
        {
            if(!world.TryPlace(b.Id,b.Spawn.Position))return;
            if(b.Slot>0&&!match.ConfirmRespawn(b.Slot))throw new InvalidOperationException("Invalid spatial respawn.");
            world.SetVisible(b.Id,true);
            b.Motion=new TraversalBody(b.Id,district.Map,world,b.Spawn.Surface,b.Spawn.Position);
            b.Visible=true;b.FacingX=0;b.FacingZ=1;b.Speed=0;b.Route?.Reset();combat.RemoveBody(b.Id);
        }
        public void Step()
        {
            if(Finished)return;
            int round=match.Round;
            match.AdvanceTo((long)(Tick+1)*1000/AuthoritativeArena.TickRate);
            if(match.Round!=round||match.Finished)
            {
                combat.ResetRound();
                foreach(var input in inputs.Values)input.Clear();
            }
            combat.Step(); // deadline before new parry; no prebuffer or client timestamp
            if(Finished){foreach(var b in bodies.Values)b.Speed=0;return;}
            foreach(var b in bodies.Values)
            {
                if(!b.Visible&&(b.Slot==0?Tick>=b.CivilianRespawn:match.CanRespawn(b.Slot)))Respawn(b);
                if(!Live(b)||combat.IsStunned(b.Id)){b.Speed=0;if(b.Slot>0)inputs[b.Slot].Clear();continue;}
                var before=b.Motion.Position;
                if(b.Motion.State==TraversalState.Interrupted)b.Motion.TryRecoverFall();
                else if(b.Route!=null)b.Route.Step(b.Motion);
                else if(b.Motion.State==TraversalState.Traversing||b.Motion.State==TraversalState.Airborne)
                    b.Motion.Step();
                else if(b.Slot>0&&b.Motion.State==TraversalState.Grounded)
                {
                    var input=inputs[b.Slot];
                    if(Tick-input.Received>8)input.Clear();
                    if(Tick-input.ActionReceived>8){input.Action=VerticalAction.None;input.Target=input.Link=0;}
                    if(!combat.IsWindingUp(b.Id))
                    {
                        if(input.Action==VerticalAction.Jump)b.Motion.TryJump(input.X,input.Z,input.Run);
                        else if(input.Action==VerticalAction.Traverse)b.Motion.TryStart(input.Link);
                        else b.Motion.TryWalk(input.X,input.Z,input.Run);
                    }
                }
                var after=b.Motion.Position;
                float dx=after.X-before.X,dz=after.Z-before.Z;
                b.Speed=before.Distance(after)*AuthoritativeArena.TickRate;
                float length=(float)Math.Sqrt(dx*dx+dz*dz);
                if(length>.00001f){b.FacingX=dx/length;b.FacingZ=dz/length;}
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
                    combat.TryBegin(b.Id,mode,match.IsHunter(slot));
                input.Action=VerticalAction.None;input.Target=input.Link=0;
            }
        }
        private IEnumerable<int> OrderedSlots(){for(int i=0;i<4;i++)yield return 1+(Tick+i)%4;}
        bool IContextualCombatWorld.CanAct(int entity)=>bodies.TryGetValue(entity,out var b)&&Live(b)&&b.Motion.State==TraversalState.Grounded;
        bool IContextualCombatWorld.TrySelect(int entity,ContextAction action,out int target)
        {
            var b=bodies[entity];target=0;
            if(b.Slot==0)return false;
            var id=SpatialContact.Choose(Figure(b),bodies.Values.Select(Figure),world,inputs[b.Slot].Target);
            if(!id.HasValue)return false;target=id.Value;return true;
        }
        bool IContextualCombatWorld.CanResolve(int actor,int victim,ContextAction action)=>
            bodies.TryGetValue(actor,out var a)&&bodies.TryGetValue(victim,out var b)&&
            a.Slot>0&&Live(a)&&Live(b)&&a.Motion.State==TraversalState.Grounded&&b.Motion.State==TraversalState.Grounded&&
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
        public VerticalPublicBody[] PublicSnapshot()=>bodies.Values.OrderBy(b=>b.Id).Select(b=>
            new VerticalPublicBody(b.Id,b.Appearance,b.Motion.Position,b.FacingX,b.FacingZ,b.Speed,b.Visible,
                b.Motion.State,combat.IsWindingUp(b.Id),combat.IsStunned(b.Id))).ToArray();
        public VerticalPrivateBody PrivateFor(int slot)
        {
            var b=players[slot];int target=match.TargetOf(slot);
            return new VerticalPrivateBody(b.Id,inputs[slot].Ack,match.ScoreOf(slot),combat.IncomingUntil(b.Id),combat.StunnedUntil(b.Id),
                target==0?-1:players[target].Appearance,match.Round,b.Motion.Position,Live(b),match.IsHunter(slot));
        }
    }
}
