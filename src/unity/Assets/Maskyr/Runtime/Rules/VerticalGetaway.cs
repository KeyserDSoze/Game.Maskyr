#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // One theft from the thief's side: up to the counter, wait for the moment, then run for it by
    // the same hoist, walls, planks, leaps and stairs that are there for anybody, to the strongbox.
    internal sealed class VerticalGetaway
    {
        private readonly VerticalThief thief;
        private readonly VerticalRoundsRoutine steps;
        private readonly TraversalLink[] way;
        private int leg;
        public bool Bolted {get;private set;}
        public bool Arrived {get;private set;}
        // Whom a thief still waiting at the counter watches.
        public SpatialPoint? Watching=>Bolted?(SpatialPoint?)null:thief.Victim;
        public VerticalGetaway(VerticalDistrict district,VerticalThief thief)
        {
            this.thief=thief;
            steps=new VerticalRoundsRoutine(district,new VerticalRounds(thief.Ordinal,0,thief.Victim,thief.Mark));
            var first=thief.Hoist?
                district.Pulleys.Select(p=>p.Ride).Where(r=>r.To==thief.FirstRoof):
                district.Links.Where(l=>l.Kind==TraversalKind.Climb&&!l.IsStair&&l.From==1&&l.To==thief.FirstRoof);
            way=first.OrderBy(l=>l.Entry.Distance(thief.Mark)).Take(1)
                .Concat(Path(district,thief.FirstRoof,thief.HomeRoof,l=>l.Kind==TraversalKind.Jump||l.IsWalkway))
                .Concat(Path(district,thief.HomeRoof,thief.Home,l=>l.IsStair)).ToArray();
        }
        private static TraversalLink[] Path(VerticalDistrict district,int from,int to,Func<TraversalLink,bool> allowed)
        {
            var previous=new Dictionary<int,TraversalLink>();
            var queue=new Queue<int>();queue.Enqueue(from);
            while(queue.Count>0&&!previous.ContainsKey(to))
            {
                int surface=queue.Dequeue();
                foreach(var link in district.Links.Where(l=>l.From==surface&&allowed(l)).OrderBy(l=>l.Id))
                {
                    if(link.To==from||previous.ContainsKey(link.To))continue;
                    previous.Add(link.To,link);queue.Enqueue(link.To);
                }
            }
            var result=new List<TraversalLink>();
            for(int at=to;at!=from;at=previous[at].From)
                if(!previous.ContainsKey(at))throw new InvalidOperationException($"No way for a thief from surface {from} to {to}.");
                else result.Add(previous[at]);
            result.Reverse();
            return result.ToArray();
        }
        public void Bolt(){Bolted=true;steps.Interrupt();}
        // take starts a link or a hoist ride, if the body is where it can.
        public void Step(TraversalBody body,IReadOnlyList<SocialNeighbor>? around,Func<TraversalLink,bool> take)
        {
            if(body.State==TraversalState.Interrupted){body.TryRecoverFall();return;}
            if(body.State!=TraversalState.Grounded){body.Step();return;}
            if(!Bolted){steps.Reach(body,thief.Mark,around,false);return;}
            // Thrown off the way: take it up again from whatever is underfoot.
            if(leg>=way.Length?body.SurfaceId!=thief.Home:body.SurfaceId!=way[leg].From)
            {
                int again=Array.FindIndex(way,l=>l.From==body.SurfaceId);
                leg=again>=0?again:body.SurfaceId==thief.Home?way.Length:0;
                steps.Interrupt();
                if(leg<way.Length&&body.SurfaceId!=way[leg].From)return;
            }
            if(leg<way.Length)
            {
                var link=way[leg];
                if(body.Position.Distance(link.Entry)<.9f&&take(link)){leg++;steps.Interrupt();}
                else steps.Reach(body,link.Entry,around,true);
            }
            else if(steps.Reach(body,thief.Safe,around,true))Arrived=true;
        }
    }
}
