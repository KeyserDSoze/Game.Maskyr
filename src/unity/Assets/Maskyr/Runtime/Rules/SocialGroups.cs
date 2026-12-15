using System;
using System.Collections.Generic;
using System.Linq;
namespace Maskyr.Rules
{
    // Physical availability only: no player/NPC classification.
    public readonly struct SocialPresence
    {
        public readonly int Id,Surface;
        public readonly SpatialPoint Position;
        public readonly bool Available;
        public SocialPresence(int id,SpatialPoint position,int surface,bool available)
        {Id=id;Position=position;Surface=surface;Available=available;}
    }
    #nullable enable
    public sealed class SocialGroups
    {
        public const float InteractionRange=2.4f,ReturnRange=.25f;
        public const int StallTicks=90;
        private sealed class Group
        {
            public readonly int Id,Surface;
            public readonly SpatialPoint Origin;
            public readonly int[] Members,Displaced,ReturnUntil;
            public readonly int Started,InitialPause,WalkTicks,PauseTicks;
            public readonly float AxisX,AxisZ;
            public Group(int id,int[] members,SpatialPoint origin,int surface,bool walking,int tick,int seed)
            {
                Id=id;Members=(int[])members.Clone();Displaced=new int[members.Length];ReturnUntil=new int[members.Length];Origin=origin;Surface=surface;Started=tick;
                uint hash=unchecked((uint)seed*2246822519u+(uint)id*2654435761u);
                hash^=hash>>16;hash*=3266489917u;hash^=hash>>15;
                InitialPause=walking?0:240+(int)(hash%121);WalkTicks=120+(int)((hash>>8)%61);PauseTicks=90+(int)((hash>>16)%121);
                // Keep street formations side-by-side along the original authored axis; vary direction per group.
                AxisX=0;AxisZ=(hash&1)==0?1:-1;
            }
        }
        private readonly List<Group> groups=new();
        private int next=1;
        private readonly int seed;
        public SocialGroups(int seed=0){this.seed=seed;}
        private readonly Dictionary<int,int> readyAt=new(),blockedSince=new();
        private static bool Usable(int id,SocialPresence p)=>id>0&&p.Id==id&&p.Available&&p.Surface>0&&p.Position.Finite;
        public bool Contains(int id)=>id>0&&groups.Any(g=>Array.IndexOf(g.Members,id)>=0);
        public bool Returning(int id)=>id>0&&groups.Any(g=>Array.IndexOf(g.Displaced,id)>=0);
        public bool IsBorrower(int id)=>id>0&&groups.Any(g=>Enumerable.Range(0,g.Members.Length).Any(i=>g.Members[i]==id&&g.Displaced[i]!=0));
        public bool Create(int[] members,SpatialPoint center,int surface,bool walking,int tick=0)
        {
            if(groups.Count>=128||members==null||(members.Length!=2&&members.Length!=4)||!center.Finite||surface<=0||
               members.Any(id=>id<=0||Contains(id)||Returning(id))||members.Distinct().Count()!=members.Length)return false;
            groups.Add(new Group(next++,members,center,surface,walking,tick,seed));return true;
        }
        private static float Offset(Group g,int tick)
        {
            if(g.Surface!=1)return 0; // elevated supports have no authored group circuit
            long elapsed=Math.Max(0L,(long)tick-g.Started-g.InitialPause);
            int phase=(int)(elapsed%(2*g.WalkTicks+2*g.PauseTicks));
            int travel=phase<g.WalkTicks?phase:phase<g.WalkTicks+g.PauseTicks?g.WalkTicks:
                phase<2*g.WalkTicks+g.PauseTicks?2*g.WalkTicks+g.PauseTicks-phase:0;
            return travel/30f*.65f;
        }
        private static SpatialPoint Seat(Group g,int seat,int tick)
        {
            float offset=Offset(g,tick),x=g.Origin.X+g.AxisX*offset,z=g.Origin.Z+g.AxisZ*offset;
            if(g.Members.Length==2)return new SpatialPoint(x+(seat==0?-.8f:.8f),z,g.Origin.Height);
            return new SpatialPoint(x+(seat%2==0?-.8f:.8f),z+(seat<2?-.8f:.8f),g.Origin.Height);
        }
        private static int ActiveSeats(Group g)=>Enumerable.Range(0,g.Members.Length).Count(i=>g.Members[i]!=0||g.Displaced[i]!=0);
        private Group? Find(int id)=>groups.FirstOrDefault(g=>Array.IndexOf(g.Members,id)>=0);
        public bool Toggle(int actor,int target,IReadOnlyDictionary<int,SocialPresence> bodies,Func<int,int,bool> clear,int tick)
        {
            if(!bodies.TryGetValue(actor,out var a)||!Usable(actor,a))return false;
            if(Contains(actor)){Disengage(actor,tick);return true;}
            if(Returning(actor)&&target==0){Disengage(actor,tick);return true;}
            if(readyAt.TryGetValue(actor,out int ready)&&tick<ready)return false;
            if(actor==target||target<=0||Returning(actor)||!bodies.TryGetValue(target,out var b)||!Usable(target,b)||
               a.Surface!=b.Surface||a.Position.Distance(b.Position)>InteractionRange||!clear(actor,target))return false;
            var group=Find(target);
            if(group==null)
            {
                if(Returning(target)||(readyAt.TryGetValue(target,out int targetReady)&&tick<targetReady))return false;
                var center=a.Position.Toward(b.Position,.5f);
                int[] ordered=a.Position.X<=b.Position.X?new[]{actor,target}:new[]{target,actor};
                if(!Create(ordered,center,a.Surface,a.Surface==1,tick))return false;
                readyAt[actor]=tick+60;return true;
            }
            int empty=-1;
            for(int i=0;i<group.Members.Length;i++)if(group.Members[i]==0&&group.Displaced[i]==0){empty=i;break;}
            if(empty>=0){group.Members[empty]=actor;readyAt[actor]=tick+60;return true;}
            int seat=Array.IndexOf(group.Members,target);
            if(group.Displaced[seat]!=0)return false; // identical eligibility regardless of role
            group.Displaced[seat]=target;group.Members[seat]=actor;group.ReturnUntil[seat]=0;readyAt[actor]=tick+60;return true;
        }
        public void Leave(int id)
        {
            var g=Find(id);if(g==null)return;
            int index=Array.IndexOf(g.Members,id);g.Members[index]=0;blockedSince.Remove(id);
            // Keep an empty borrowed seat until its original physically comes back.
            if(ActiveSeats(g)<2)groups.Remove(g);
        }
        public void Disengage(int id,int tick)
        {
            Remove(id);if(id>0)readyAt[id]=tick+60;
        }
        public void Remove(int id)
        {
            Leave(id);blockedSince.Remove(id);
            foreach(var g in groups)
                for(int i=0;i<g.Displaced.Length;i++)if(g.Displaced[i]==id){g.Displaced[i]=0;g.ReturnUntil[i]=0;}
            groups.RemoveAll(g=>ActiveSeats(g)<2);
        }
        // A blocked member leaves through the normal seat lifecycle, never snaps to its goal.
        public void ReportSteering(int id,int tick,bool blocked)
        {
            if(!blocked||!Contains(id)){blockedSince.Remove(id);return;}
            if(!blockedSince.TryGetValue(id,out int since)){blockedSince[id]=tick;return;}
            if((long)tick-since>=StallTicks){Leave(id);readyAt[id]=tick+60;}
        }
        public void Advance(int tick,IReadOnlyDictionary<int,SocialPresence> bodies)
        {
            // Collect first: removing a member may dissolve its group.
            var invalid=groups.SelectMany(g=>g.Members.Concat(g.Displaced).Where(id=>id>0&&
                (!bodies.TryGetValue(id,out var p)||!Usable(id,p)||p.Surface!=g.Surface))).Distinct().ToArray();
            foreach(int id in invalid)Remove(id);
            foreach(int id in blockedSince.Keys.Where(id=>!Contains(id)).ToArray())blockedSince.Remove(id);
            foreach(var id in readyAt.Where(p=>p.Value<=tick).Select(p=>p.Key).ToArray())readyAt.Remove(id);
            foreach(var g in groups)
                for(int i=0;i<g.Members.Length;i++)
                {
                    if(g.Members[i]!=0||g.Displaced[i]==0)continue;
                    if(g.ReturnUntil[i]==0)g.ReturnUntil[i]=tick+600;
                    if(tick>=g.ReturnUntil[i]){g.Displaced[i]=0;g.ReturnUntil[i]=0;continue;}
                    int id=g.Displaced[i];
                    if(bodies.TryGetValue(id,out var b)&&Usable(id,b)&&b.Surface==g.Surface&&b.Position.Distance(Seat(g,i,tick))<=ReturnRange)
                    {g.Members[i]=id;g.Displaced[i]=0;g.ReturnUntil[i]=0;}
                }
            groups.RemoveAll(g=>ActiveSeats(g)<2);
        }
        public bool TryGoal(int id,int tick,out SpatialPoint goal)
        {
            foreach(var g in groups)
                for(int i=0;i<g.Members.Length;i++)
                    if(g.Members[i]==id||(g.Members[i]==0&&g.Displaced[i]==id))
                    {goal=Seat(g,i,tick);return true;}
            goal=default;return false;
        }
        public bool TryFace(int id,int tick,out SpatialPoint goal)
        {
            var g=Find(id);
            if(g!=null)
            {
                // Face the walking direction during travel, the conversation centre during pauses.
                float delta=Offset(g,tick)-Offset(g,tick-1);
                if(Math.Abs(delta)>.0001f)
                {
                    var seat=Seat(g,Array.IndexOf(g.Members,id),tick);float sign=Math.Sign(delta);
                    goal=new SpatialPoint(seat.X+g.AxisX*sign,seat.Z+g.AxisZ*sign,seat.Height);return true;
                }
                var a=Seat(g,0,tick);var b=Seat(g,g.Members.Length-1,tick);goal=a.Toward(b,.5f);return true;
            }
            goal=default;return false;
        }
        public void Reset(){groups.Clear();readyAt.Clear();blockedSince.Clear();}
    }

    // Pure role-neutral steering: try straight motion first, then bounded forward angles.
    // The adapter must sweep each proposed displacement and commit at most one.
    public static class SocialSteering
    {
        public static bool TryStep(SpatialPoint from,SpatialPoint goal,int id,Func<float,float,bool> tryWalk)
        {
            if(id<=0||!from.Finite||!goal.Finite||Math.Abs(from.Height-goal.Height)>.01f)return false;
            float dx=goal.X-from.X,dz=goal.Z-from.Z,len=(float)Math.Sqrt(dx*dx+dz*dz);
            if(len<.00001f)return false;
            float scale=Math.Min(1,len/(TraversalBody.WalkSpeed/AuthoritativeArena.TickRate))/len;
            dx*=scale;dz*=scale;
            if(tryWalk(dx,dz))return true;
            float sign=(id&1)==0?1:-1;
            foreach(float angle in new[]{35f*sign,-35f*sign,65f*sign,-65f*sign})
            {
                double rad=angle*Math.PI/180,cos=Math.Cos(rad),sin=Math.Sin(rad);
                if(tryWalk((float)(dx*cos-dz*sin),(float)(dx*sin+dz*cos)))return true;
            }
            return false;
        }
    }
}
