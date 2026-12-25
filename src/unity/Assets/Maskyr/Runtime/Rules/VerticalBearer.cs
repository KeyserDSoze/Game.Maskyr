#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // A townsman who fetches and carries: takes up a loose object from as near as a player must be,
    // walks it across the quarter at the pace it allows, sets it down and goes for another.
    // Without them whoever had something in hand would be a player.
    internal sealed class VerticalBearer
    {
        // How close to take a thing up, the stretch worth carrying it, and when to think again.
        private const float Near=1.2f,Short=10f,Long=45f;
        private const int Patience=300,Trip=3600;
        private readonly VerticalMovables things;
        private readonly Random random;
        private SpatialPoint? goal;
        private SpatialPoint anchor;
        private int thing,wait,still,spent,aside;
        private float asideX,asideZ;
        public VerticalRoundsRoutine Way {get;}
        public VerticalBearer(VerticalDistrict district,VerticalMovables things,SpatialPoint home,int ordinal,int seed)
        {
            this.things=things;random=new Random(seed);
            Way=new VerticalRoundsRoutine(district,new VerticalRounds(ordinal,0,home,home));
        }
        public void Reset(){goal=null;thing=wait=aside=0;Way.Reset();}
        public void Step(TraversalBody body,int id,float facingX,float facingZ,int tick,IReadOnlyList<SocialNeighbor>? around)
        {
            if(body.State==TraversalState.Interrupted){body.TryRecoverFall();return;}
            if(body.State!=TraversalState.Grounded){body.Step();return;}
            if(wait>0){wait--;return;}
            bool loaded=things.Carrying(id);
            if(goal==null)
            {
                if(!Choose(body.Position,loaded)){wait=90;return;}
                anchor=body.Position;still=spent=aside=0;
            }
            var to=goal!.Value;
            if(body.Position.Distance(anchor)>.5f){anchor=body.Position;still=0;}
            // Stuck, or too long about it: set the load down here, or give that one up.
            // Time spent in company or called away does not count.
            if(++still>Patience||++spent>Trip)
            {
                if(loaded)things.Drop(id,body.Position,facingX,facingZ);
                Rest();return;
            }
            if(loaded)
            {
                if(body.Position.Distance(to)<=.5f){things.Drop(id,body.Position,facingX,facingZ);Rest();return;}
            }
            else
            {
                // Somebody else may have taken it, or thrown it.
                if(things.Resting(thing) is not {} at||at.Distance(to)>.5f){goal=null;return;}
                if(body.Position.Distance(at)<=Near)
                {
                    if(things.TryPickUp(id,body.Position,facingX,facingZ,tick))goal=null;
                    else Rest();
                    return;
                }
            }
            // Somebody stands in the way, as a stallholder who never moves: a few steps aside, then on.
            if(aside==0&&still%60==59)
            {
                double angle=random.NextDouble()*Math.PI*2;
                asideX=(float)Math.Cos(angle);asideZ=(float)Math.Sin(angle);aside=30;Way.Interrupt();
            }
            if(aside>0){aside=body.TryWalk(asideX,asideZ,false)?aside-1:0;return;}
            Way.Reach(body,to,around,false);
        }
        private void Rest(){goal=null;wait=random.Next(60,301);Way.Interrupt();}
        // Loaded, they take it to where some other thing belongs; empty-handed, they go for one.
        private bool Choose(SpatialPoint from,bool loaded)
        {
            var all=things.Snapshot().Where(m=>m.Id!=thing&&(loaded||m.State==MovableState.Resting&&m.Position.Height<.1f)).ToArray();
            var worth=all.Where(m=>
            {
                float distance=(loaded?m.Home:m.Position).Distance(from);
                return distance<=Long&&(!loaded||distance>=Short);
            }).ToArray();
            if(worth.Length==0)worth=all;
            if(worth.Length==0)return false;
            var chosen=worth[random.Next(worth.Length)];
            goal=loaded?chosen.Home:chosen.Position;
            if(!loaded)thing=chosen.Id;
            Way.Interrupt();
            return true;
        }
    }
}
