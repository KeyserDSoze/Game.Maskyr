using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public enum TrainingDifficulty { Standard, Beginner, Expert }

    // Policy changes skill/timing, not information access, damage or movement authority.
    public readonly struct TrainingBotPolicy
    {
        public readonly int ParryChance,ReactionMin,ReactionMax,StrikeMin,StrikeMax,RunPeriod;
        public readonly float EvidenceWeight;
        // How long a bot takes to strike back after raising its guard.
        public readonly int CounterMin,CounterMax;
        // The chance of guessing at someone with nothing against them, and how long
        // someone may stand alone and motionless before that counts against them.
        public readonly int Hunch,Patience;
        private TrainingBotPolicy(int chance,int reactionMin,int reactionMax,int strikeMin,int strikeMax,int runPeriod,float weight,
            int counterMin,int counterMax,int hunch,int patience)
        {ParryChance=chance;ReactionMin=reactionMin;ReactionMax=reactionMax;StrikeMin=strikeMin;StrikeMax=strikeMax;RunPeriod=runPeriod;EvidenceWeight=weight;
         CounterMin=counterMin;CounterMax=counterMax;Hunch=hunch;Patience=patience;}
        public static TrainingBotPolicy For(TrainingDifficulty difficulty)=>difficulty switch
        {
            TrainingDifficulty.Beginner=>new TrainingBotPolicy(15,7,8,95,151,3,1.5f,24,37,20,1800),
            TrainingDifficulty.Standard=>new TrainingBotPolicy(30,6,8,65,121,6,2.5f,15,25,10,1350),
            TrainingDifficulty.Expert=>new TrainingBotPolicy(50,5,8,45,91,0,3.5f,9,16,4,900),
            _=>throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
        public static string Id(TrainingDifficulty difficulty)=>difficulty switch
        {
            TrainingDifficulty.Beginner=>"beginner", TrainingDifficulty.Standard=>"standard", TrainingDifficulty.Expert=>"expert",
            _=>throw new ArgumentOutOfRangeException(nameof(difficulty))
        };
        public static bool TryParse(string? id,out TrainingDifficulty difficulty)
        {
            switch(id)
            {
                case "beginner": difficulty=TrainingDifficulty.Beginner; return true;
                case "standard": difficulty=TrainingDifficulty.Standard; return true;
                case "expert": difficulty=TrainingDifficulty.Expert; return true;
                default: difficulty=TrainingDifficulty.Standard; return false;
            }
        }
    }

    // A bot is a participant controller, not a civilian or a privileged match observer.
    // The adapter supplies the same own observation and locally visible public bodies.
    public sealed class TrainingBot
    {
        private readonly Random random;
        private readonly TrainingBotPolicy policy;
        private readonly TraversalLink[] explorationLinks;
        private TraversalLink? exploration;
        private int explorationDeadline,nextExplore,nextGroundExcursion;
        private readonly int slot;
        private int sequence,nextStrike,nextSocial,leaveSocial,parryAt,incomingSeen;
        private int lastProgress=-1,blockedUntil,patrol=-1,retreatUntil,pendingTarget,pendingScore,pendingUntil;
        private readonly int patrolDirection;
        private readonly Dictionary<int,(int Until,int Weight)> suspicion=new();
        private readonly Dictionary<int,int> avoidUntil=new();
        // People already sized up and let be, and how long others have stood alone.
        private readonly Dictionary<int,int> cleared=new();
        private readonly Dictionary<int,(SpatialPoint Where,int Seen,int Since)> alone=new();
        // Where those crossing something were last seen.
        private readonly Dictionary<int,(SpatialPoint Where,int Seen)> crossing=new();
        private int pauseUntil;
        private const int ClearedTicks=2700,StillMemory=600;
        private SpatialPoint lastPosition;
        private float detourSign=1;
        private static readonly SpatialPoint[] StudyStreet=
        {
            new SpatialPoint(-22,-12,0),new SpatialPoint(-12,-12,0),new SpatialPoint(0,-12,0),
            new SpatialPoint(12,-12,0),new SpatialPoint(22,-12,0),new SpatialPoint(22,12,0),
            new SpatialPoint(12,12,0),new SpatialPoint(0,12,0),new SpatialPoint(-12,12,0),new SpatialPoint(-22,12,0)
        };
        private readonly SpatialPoint[] Street;
        // The way round walls and stalls, from the public street map; without it a bot walks straight.
        private readonly Func<SpatialPoint,SpatialPoint,SpatialPoint[]>? route;
        private SpatialPoint[] path=Array.Empty<SpatialPoint>();
        private SpatialPoint pathGoal;
        private int pathWaypoint,pathTick;
        public TrainingBot(int seed,int slot,TrainingDifficulty difficulty=TrainingDifficulty.Standard,IReadOnlyList<TraversalLink>? publicLinks=null,IReadOnlyList<SpatialPoint>? patrolRoute=null,
            Func<SpatialPoint,SpatialPoint,SpatialPoint[]>? streetRoute=null)
        {
            route=streetRoute;
            if(slot<2||slot>4)throw new ArgumentOutOfRangeException(nameof(slot));
            Street=patrolRoute!=null&&patrolRoute.Count>=2?patrolRoute.ToArray():StudyStreet;
            policy=TrainingBotPolicy.For(difficulty);
            explorationLinks=difficulty==TrainingDifficulty.Expert&&publicLinks!=null?publicLinks.Take(64).OrderBy(l=>l.Id).ToArray():Array.Empty<TraversalLink>();
            this.slot=slot;random=new Random(unchecked(seed*397^slot*7919));patrolDirection=random.Next(2)==0?1:-1;
        }
        // Stairs and doorways are part of anyone's day; going up or down more steeply
        // than any flight, or leaping, is not.
        private bool OffTheStreets(int tick,VerticalPublicBody b)
        {
            if(b.Motion!=TraversalState.Traversing)return b.Motion!=TraversalState.Grounded;
            bool steep=crossing.TryGetValue(b.EntityId,out var last)&&tick-last.Seen<=3&&
                Math.Abs(b.Position.Height-last.Where.Height)>.01f+1.2f*(float)Math.Sqrt(
                    (b.Position.X-last.Where.X)*(b.Position.X-last.Where.X)+(b.Position.Z-last.Where.Z)*(b.Position.Z-last.Where.Z));
            crossing[b.EntityId]=(b.Position,tick);
            return steep;
        }
        public VerticalIntent Decide(int tick,VerticalPrivateBody own,IReadOnlyList<VerticalPublicBody> perceived)
        {
            sequence=own.Ack+1;
            VerticalIntent Command(float x=0,float z=0,bool run=false,VerticalAction action=VerticalAction.None,int target=0)
                =>new VerticalIntent(sequence,x,z,run,action,target);
            var me=perceived.FirstOrDefault(b=>b.EntityId==own.EntityId);
            // Bots never aim to hang; one that caught an edge pulls itself back up.
            if(own.Alive&&me.Motion==TraversalState.Hanging)return Command(action:VerticalAction.Jump);
            if(!own.Alive||own.StunnedUntil>tick||me.EntityId<=0||!me.Visible||me.Motion!=TraversalState.Grounded)
            {
                lastProgress=-1;patrol=-1;incomingSeen=parryAt=0;leaveSocial=0;exploration=null;
                if(me.Motion!=TraversalState.Grounded)nextExplore=Math.Max(nextExplore,tick+30);
                return Command();
            }
            if(pendingTarget>0&&(own.Score!=pendingScore||tick>=pendingUntil))
            {
                // Own score is legitimate feedback; never query the actual victim role.
                avoidUntil[pendingTarget]=tick+(own.Score<pendingScore?450:150);
                pendingTarget=0;
            }
            foreach(var b in perceived)
            {
                if(b.EntityId<=0||b.EntityId==own.EntityId||!b.Visible||!b.Position.Finite)continue;
                bool climbing=OffTheStreets(tick,b);
                int weight=b.Windup?8:b.Staggered?4:b.Speed>3.5f?3:climbing?2:0;
                // Townsfolk stop at a counter or to talk; nobody stays alone and still for long.
                // Someone walking past is not company, and a glance away does not restart the count.
                if(weight!=0||b.Speed>=.1f||perceived.Any(o=>o.Visible&&o.EntityId!=b.EntityId&&o.EntityId!=own.EntityId&&
                    o.Speed<.1f&&o.Position.Distance(b.Position)<=2.4f))alone.Remove(b.EntityId);
                else
                {
                    int since=alone.TryGetValue(b.EntityId,out var stood)&&tick-stood.Seen<=StillMemory&&
                        stood.Where.Distance(b.Position)<=.5f?stood.Since:tick;
                    alone[b.EntityId]=(b.Position,tick,since);
                    if(tick-since>=policy.Patience)weight=2;
                }
                if(weight==0)continue;
                if(!suspicion.TryGetValue(b.EntityId,out var prior)||prior.Until<=tick||weight>=prior.Weight)
                    suspicion[b.EntityId]=(tick+(weight==8?600:240),weight);
            }
            if(own.IncomingUntil>tick)
            {
                if(incomingSeen!=own.IncomingUntil)
                {
                    incomingSeen=own.IncomingUntil;
                    // Imperfect reaction: a missed opportunity stays missed for this windup.
                    parryAt=random.Next(100)<policy.ParryChance?tick+random.Next(policy.ReactionMin,policy.ReactionMax):int.MaxValue;
                }
                if(tick>=parryAt&&tick+1<own.IncomingUntil)
                {
                    parryAt=int.MaxValue;
                    nextStrike=Math.Max(nextStrike,tick+random.Next(policy.CounterMin,policy.CounterMax));
                    return Command(action:VerticalAction.Parry);
                }
                return Command();
            }
            incomingSeen=parryAt=0;
            if(me.Windup)return Command();
            var candidates=perceived.Where(b=>b.EntityId>0&&b.EntityId!=own.EntityId&&b.Visible&&!VerticalAvatarCatalog.IsRoleLook(b.Appearance)&&
                b.Motion==TraversalState.Grounded&&b.Position.Finite&&Math.Abs(b.Position.Height-me.Position.Height)<.25f)
                .Select(b=>(body:b,distance:me.Position.Distance(b.Position)))
                .Where(p=>p.distance>=.001f&&p.distance<=16f).OrderBy(p=>p.distance).ThenBy(p=>p.body.EntityId).ToArray();
            // The target appearance is a clue, not an identity. Civilian doubles can fool the bot.
            bool Suspect(int id)=>suspicion.TryGetValue(id,out var seen)&&seen.Until>tick&&seen.Weight>=2;
            var target=tick<retreatUntil?default:candidates.Where(p=>(own.TargetAppearance<0||p.body.Appearance==own.TargetAppearance)&&
                (!avoidUntil.TryGetValue(p.body.EntityId,out var until)||until<=tick)&&
                (Suspect(p.body.EntityId)||!cleared.TryGetValue(p.body.EntityId,out var innocent)||innocent<=tick))
                .OrderBy(p=>p.distance-(suspicion.TryGetValue(p.body.EntityId,out var seen)&&seen.Until>tick?seen.Weight*policy.EvidenceWeight:0))
                .ThenBy(p=>p.body.EntityId).FirstOrDefault();
            if(target.body.EntityId>0&&target.distance<=1.95f&&tick>=nextStrike)
            {
                float dx=target.body.Position.X-me.Position.X,dz=target.body.Position.Z-me.Position.Z;
                float alignment=(dx*me.FacingX+dz*me.FacingZ)/target.distance;
                bool act=alignment>=.65f&&Suspect(target.body.EntityId);
                if(alignment>=.65f&&!act&&(!cleared.TryGetValue(target.body.EntityId,out var judged)||judged<=tick))
                {
                    // One guess for each person; otherwise look elsewhere.
                    cleared[target.body.EntityId]=tick+ClearedTicks;
                    act=random.Next(100)<policy.Hunch;
                }
                if(act)
                {
                    nextStrike=tick+random.Next(policy.StrikeMin,policy.StrikeMax);leaveSocial=0;
                    pendingTarget=target.body.EntityId;pendingScore=own.Score;pendingUntil=tick+24;retreatUntil=tick+60;
                    return Command(action:VerticalAction.Strike,target:target.body.EntityId);
                }
            }
            if(own.Social)
            {
                if(leaveSocial==0)leaveSocial=tick+random.Next(100,211);
                if(tick>=leaveSocial||target.body.EntityId>0&&target.distance<4)
                {leaveSocial=0;nextSocial=tick+180;return Command(action:VerticalAction.Social);}
                return Command();
            }
            leaveSocial=0;
            if(tick>=nextSocial&&(target.body.EntityId==0||target.distance>6))
            {
                nextSocial=tick+random.Next(120,241);
                var neighbor=candidates.FirstOrDefault(p=>p.distance<=2.3f&&!p.body.Windup&&!p.body.Staggered);
                if(neighbor.body.EntityId>0&&random.Next(100)<60)return Command(action:VerticalAction.Social,target:neighbor.body.EntityId);
            }
            if(TryExplore(tick,sequence,me,target.body.EntityId==0||target.distance>7&&
                (!suspicion.TryGetValue(target.body.EntityId,out var pursuitEvidence)||pursuitEvidence.Until<=tick),out var traversal))
            {lastProgress=-1;patrol=-1;return traversal;}
            bool chasing=target.body.EntityId>0&&(target.distance<=7||Suspect(target.body.EntityId));
            // On a wide map, follow the same radar reading a player is shown until the quarry is near.
            bool guided=!chasing&&route!=null&&own.Radar is VerticalRadar reading&&reading.Sector>=0&&reading.Band<2;
            // Stop at each post for a while, as the townsfolk do.
            if(!chasing&&!guided&&tick<pauseUntil){lastProgress=-1;return Command();}
            if(lastProgress<0){lastProgress=tick;lastPosition=me.Position;}
            else if(tick-lastProgress>=24)
            {
                if(me.Position.Distance(lastPosition)<.15f)
                {
                    blockedUntil=tick+45;detourSign=-detourSign;
                    if(target.body.EntityId>0&&target.distance>2f)avoidUntil[target.body.EntityId]=tick+120;
                    if(patrol>=0)patrol=(patrol+patrolDirection+Street.Length)%Street.Length;
                    else patrol=-1;
                }
                lastProgress=tick;lastPosition=me.Position;
            }
            SpatialPoint goal;
            if(chasing)
            {goal=target.body.Position;patrol=-1;}
            else if(guided)
            {
                double angle=own.Radar!.Value.Sector*Math.PI/6;
                float reach=own.Radar!.Value.Band==0?34:18;
                goal=new SpatialPoint(me.Position.X+reach*(float)Math.Cos(angle),me.Position.Z+reach*(float)Math.Sin(angle),0);
                patrol=-1;
            }
            else
            {
                if(patrol<0)patrol=Enumerable.Range(0,Street.Length).OrderBy(i=>me.Position.Distance(Street[i])).First();
                if(me.Position.Distance(Street[patrol])<1.2f)
                {
                    patrol=(patrol+patrolDirection+Street.Length)%Street.Length;
                    pauseUntil=tick+random.Next(60,181);lastProgress=-1;
                    return Command();
                }
                goal=Street[patrol];
            }
            goal=Steer(tick,me.Position,goal);
            float x=goal.X-me.Position.X,z=goal.Z-me.Position.Z;
            float length=(float)Math.Sqrt(x*x+z*z);
            if(length<.001f)return Command();
            x/=length;z/=length;
            if(tick<blockedUntil)
            {
                // A bounded sidestep; normal authoritative sweep still owns every displacement.
                float old=x;x=.5f*x-.8660254f*z*detourSign;z=.5f*z+.8660254f*old*detourSign;
            }
            // Default walking pace matches the crowd; occasional long pursuit runs vary by slot.
            bool run=policy.RunPeriod>0&&target.body.EntityId>0&&target.distance>9&&((tick/90+slot)%policy.RunPeriod==0);
            return Command(Math.Max(-1,Math.Min(1,x)),Math.Max(-1,Math.Min(1,z)),run);
        }

        private SpatialPoint Steer(int tick,SpatialPoint from,SpatialPoint goal)
        {
            if(route==null||from.Height>.25f)return goal;
            if(path.Length==0||pathGoal.Distance(goal)>1.5f||tick-pathTick>=90)
            {
                path=route(from,goal);
                // A heading can point into a house; stop short of it.
                if(path.Length==0)path=route(from,from.Toward(goal,.5f));
                pathGoal=goal;pathTick=tick;pathWaypoint=0;
            }
            while(pathWaypoint<path.Length-1&&from.Distance(path[pathWaypoint])<=.35f)pathWaypoint++;
            return path.Length>0?path[pathWaypoint]:goal;
        }

        // The authored layout is public to every client. Only the expert policy elects
        // occasional excursions; all movement and link admission still use VerticalIntent.
        private bool TryExplore(int tick,int seq,VerticalPublicBody me,bool freeToExplore,out VerticalIntent command)
        {
            command=new VerticalIntent(seq,0,0,false);
            if(explorationLinks.Length==0)return false;
            bool elevated=me.Position.Height>.25f;
            if(!elevated&&!freeToExplore)
            {
                if(exploration!=null){exploration=null;nextExplore=tick+180;}
                return false;
            }
            if(!elevated&&exploration==null&&tick<nextGroundExcursion)return false;
            if(exploration!=null&&(tick>=explorationDeadline||
                Math.Abs(me.Position.Height-exploration.Entry.Height)>.01f))
            {exploration=null;nextExplore=tick+180;if(!elevated)nextGroundExcursion=tick+600;}
            if(exploration==null)
            {
                if(tick<nextExplore)return elevated&&freeToExplore;
                exploration=explorationLinks.Where(l=>Math.Abs(me.Position.Height-l.Entry.Height)<=.01f&&
                    me.Position.Distance(l.Entry)<=9f&&(elevated?
                    l.Exit.Height<l.Entry.Height&&(l.Kind==TraversalKind.Drop||l.Kind==TraversalKind.Hatch):
                    l.From==1&&l.Kind==TraversalKind.Climb&&l.Exit.Height>l.Entry.Height))
                    .OrderBy(l=>elevated?l.Exit.Height:0).ThenBy(l=>me.Position.Distance(l.Entry)).ThenBy(l=>l.Id).FirstOrDefault();
                if(exploration==null){nextExplore=tick+90;return false;}
                explorationDeadline=tick+300;
            }
            var goal=exploration.Entry;
            if(me.Position.Distance(goal)<=.18f)
            {
                command=new VerticalIntent(seq,0,0,false,VerticalAction.Traverse,link:exploration.Id);
                // One request per excursion; if refused, try elsewhere after a bounded pause.
                if(!elevated)nextGroundExcursion=tick+1800;
                exploration=null;nextExplore=tick+150;return true;
            }
            float x=goal.X-me.Position.X,z=goal.Z-me.Position.Z;
            float length=(float)Math.Sqrt(x*x+z*z);
            if(length<.001f){exploration=null;nextExplore=tick+180;return false;}
            float scale=Math.Min(1/length,AuthoritativeArena.TickRate/TraversalBody.WalkSpeed);
            command=new VerticalIntent(seq,Math.Max(-1,Math.Min(1,x*scale)),Math.Max(-1,Math.Min(1,z*scale)),false);
            return true;
        }
    }
}
