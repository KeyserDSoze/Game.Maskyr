#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // The guards at the open portals let in whoever asks. A person asks with a key; townsfolk and computer
    // opponents stop a moment on the threshold, so that pausing there gives nobody away.
    public sealed partial class VerticalPracticeArena
    {
        // How long leave to pass lasts, how long asking takes and how near the guard one asks.
        public const int GrantTicks=45*AuthoritativeArena.TickRate;
        private const int AskTicks=24,TurnTicks=45;
        private const float AskReach=2.6f,Sill=.3f;
        private readonly Dictionary<int,int> doormen=new();
        private readonly Dictionary<(int Body,int Door),int> granted=new(),asking=new();
        private readonly Dictionary<int,int> turned=new();
        private bool Keeps(int id,out Body guard)=>bodies.TryGetValue(doormen[id],out guard!)&&Live(guard);
        private bool HasGrant(int entity,int door)=>granted.TryGetValue((entity,door),out int until)&&Tick<until;
        private void Grant(Body b,Body guard,int door)
        {
            granted[(b.Id,door)]=Tick+GrantTicks;asking.Remove((b.Id,door));
            Face(guard,b.Motion.Position);turned[guard.Id]=Tick+TurnTicks;
        }
        // Whether nothing but the guard's word stands between two points of a step through a kept portal.
        private bool GuardAllows(int entity,SpatialPoint from,SpatialPoint to)
        {
            foreach(int id in doormen.Keys)
            {
                var door=doors[id];
                float before=door.Outward(from)-Sill,after=door.Outward(to)-Sill;
                if(before<=0||after>0||Math.Abs(from.Height-door.Floor)>2.5f)continue;
                float along=door.Along(from)+(door.Along(to)-door.Along(from))*(before/(before-after));
                if(Math.Abs(along)>door.Width/2||!Keeps(id,out var guard)||HasGrant(entity,id))continue;
                if(!bodies.TryGetValue(entity,out var b)||!OfTheTown(b))return false;
                // Asked afresh when it is long since they last stood here.
                if(!asking.TryGetValue((entity,id),out int since)||Tick-since>AskTicks*3){asking[(entity,id)]=Tick;return false;}
                if(Tick-since<AskTicks)return false;
                Grant(b,guard,id);
            }
            return true;
        }
        // The kept portal somebody stands before, near enough to be heard.
        private int GuardNear(Body b)
        {
            var p=b.Motion.Position;
            foreach(int id in doormen.Keys)
            {
                var door=doors[id];
                if(Math.Abs(p.Height-door.Floor)>.5f||door.Outward(p)<=Sill||!Keeps(id,out var guard))continue;
                if(p.Distance(guard.Motion.Position)<=AskReach||
                   door.Outward(p)<=DoorReach&&Math.Abs(door.Along(p))<=door.Width/2+.3f)return id;
            }
            return 0;
        }
        private bool TryAskGuard(Body b)
        {
            int id=GuardNear(b);
            if(id==0||!Keeps(id,out var guard))return false;
            Grant(b,guard,id);
            return true;
        }
        private PalaceHint GuardHint(Body b)
        {
            int id=GuardNear(b);
            return id==0?PalaceHint.None:HasGrant(b.Id,id)?PalaceHint.Invited:PalaceHint.Request;
        }
        private void GuardStep()
        {
            foreach(var turn in turned.Where(t=>Tick>=t.Value).ToArray())
            {
                turned.Remove(turn.Key);
                if(bodies.TryGetValue(turn.Key,out var guard)){guard.FacingX=guard.SpawnFx;guard.FacingZ=guard.SpawnFz;}
            }
        }
        private void ForgetGrants(int entity)
        {
            foreach(var key in granted.Keys.Where(k=>k.Body==entity).ToArray())granted.Remove(key);
        }
    }
}
