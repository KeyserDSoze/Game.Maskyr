using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // A bot is a participant controller, not a civilian or a privileged match observer.
    // The adapter supplies the same own observation and locally visible public bodies.
    public sealed class TrainingBot
    {
        private readonly Random random;
        private readonly int slot;
        private int sequence,nextStrike,nextSocial,leaveSocial,parryAt,incomingSeen;
        private int lastProgress=-1,blockedUntil,patrol;
        private SpatialPoint lastPosition;
        private float detourSign=1;
        private static readonly SpatialPoint[] Street=
        {
            new SpatialPoint(-22,-12,0),new SpatialPoint(-12,-12,0),new SpatialPoint(0,-12,0),
            new SpatialPoint(12,-12,0),new SpatialPoint(22,-12,0),new SpatialPoint(22,12,0),
            new SpatialPoint(12,12,0),new SpatialPoint(0,12,0),new SpatialPoint(-12,12,0),new SpatialPoint(-22,12,0),
            new SpatialPoint(-25,0,0),new SpatialPoint(0,-20,0),new SpatialPoint(25,0,0),new SpatialPoint(0,20,0)
        };
        public TrainingBot(int seed,int slot)
        {
            if(slot<2||slot>4)throw new ArgumentOutOfRangeException(nameof(slot));
            this.slot=slot;random=new Random(unchecked(seed*397^slot*7919));patrol=(slot*4)%Street.Length;
        }
        public VerticalIntent Decide(int tick,VerticalPrivateBody own,IReadOnlyList<VerticalPublicBody> perceived)
        {
            sequence=Math.Max(sequence,own.Ack)+1;
            VerticalIntent Command(float x=0,float z=0,bool run=false,VerticalAction action=VerticalAction.None,int target=0)
                =>new VerticalIntent(sequence,x,z,run,action,target);
            var me=perceived.FirstOrDefault(b=>b.EntityId==own.EntityId);
            if(!own.Alive||own.StunnedUntil>tick||me.EntityId<=0||!me.Visible||me.Motion!=TraversalState.Grounded)
            {
                lastProgress=-1;incomingSeen=parryAt=0;leaveSocial=0;return Command();
            }
            if(own.IncomingUntil>tick)
            {
                if(incomingSeen!=own.IncomingUntil)
                {
                    incomingSeen=own.IncomingUntil;
                    // Imperfect reaction: a missed opportunity stays missed for this windup.
                    parryAt=random.Next(100)<65?tick+random.Next(3,8):int.MaxValue;
                }
                if(tick>=parryAt&&tick+1<own.IncomingUntil)
                {parryAt=int.MaxValue;return Command(action:VerticalAction.Parry);}
                return Command();
            }
            incomingSeen=parryAt=0;
            if(me.Windup)return Command();
            var candidates=perceived.Where(b=>b.EntityId>0&&b.EntityId!=own.EntityId&&b.Visible&&
                b.Motion==TraversalState.Grounded&&b.Position.Finite&&Math.Abs(b.Position.Height-me.Position.Height)<.25f)
                .Select(b=>(body:b,distance:me.Position.Distance(b.Position)))
                .Where(p=>p.distance>=.001f&&p.distance<=16f).OrderBy(p=>p.distance).ThenBy(p=>p.body.EntityId).ToArray();
            // The target appearance is a clue, not an identity. Civilian doubles can fool the bot.
            var target=candidates.FirstOrDefault(p=>own.TargetAppearance<0||p.body.Appearance==own.TargetAppearance);
            if(target.body.EntityId>0&&target.distance<=1.95f&&tick>=nextStrike)
            {
                float dx=target.body.Position.X-me.Position.X,dz=target.body.Position.Z-me.Position.Z;
                float alignment=(dx*me.FacingX+dz*me.FacingZ)/target.distance;
                if(alignment>=.65f)
                {
                    nextStrike=tick+random.Next(65,121);leaveSocial=0;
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
            if(lastProgress<0){lastProgress=tick;lastPosition=me.Position;}
            else if(tick-lastProgress>=24)
            {
                if(me.Position.Distance(lastPosition)<.15f)
                {blockedUntil=tick+45;detourSign=-detourSign;patrol=(patrol+1)%Street.Length;}
                lastProgress=tick;lastPosition=me.Position;
            }
            SpatialPoint goal;
            if(target.body.EntityId>0)goal=target.body.Position;
            else
            {
                if(me.Position.Distance(Street[patrol])<1.2f)patrol=(patrol+1)%Street.Length;
                goal=Street[patrol];
            }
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
            bool run=target.body.EntityId>0&&target.distance>9&&((tick/90+slot)%4==0);
            return Command(Math.Max(-1,Math.Min(1,x)),Math.Max(-1,Math.Min(1,z)),run);
        }
    }
}
