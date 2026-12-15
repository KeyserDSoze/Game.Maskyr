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
            public readonly bool Walking;
            public readonly int Started;
            public Group(int id,int[] members,SpatialPoint origin,int surface,bool walking,int tick)
            {Id=id;Members=(int[])members.Clone();Displaced=new int[members.Length];ReturnUntil=new int[members.Length];Origin=origin;Surface=surface;Walking=walking;Started=tick;}
        }
        private readonly List<Group> groups=new();
        private int next=1;
        private readonly Dictionary<int,int> readyAt=new(),blockedSince=new();
        private static bool Usable(int id,SocialPresence p)=>id>0&&p.Id==id&&p.Available&&p.Surface>0&&p.Position.Finite;
        public bool Contains(int id)=>id>0&&groups.Any(g=>Array.IndexOf(g.Members,id)>=0);
        public bool Returning(int id)=>id>0&&groups.Any(g=>Array.IndexOf(g.Displaced,id)>=0);
        public bool IsBorrower(int id)=>id>0&&groups.Any(g=>Enumerable.Range(0,g.Members.Length).Any(i=>g.Members[i]==id&&g.Displaced[i]!=0));
        public bool Create(int[] members,SpatialPoint center,int surface,bool walking,int tick=0)
        {
            if(groups.Count>=128||members==null||(members.Length!=2&&members.Length!=4)||!center.Finite||surface<=0||
               members.Any(id=>id<=0||Contains(id)||Returning(id))||members.Distinct().Count()!=members.Length)return false;
            groups.Add(new Group(next++,members,center,surface,walking,tick));return true;
        }
        private static SpatialPoint Seat(Group g,int seat,int tick)
        {
            // Fixed group circuit, walking and conversational pauses. Same goal for every role.
            int phase=Math.Max(0,tick-g.Started)%480;
            float offset=g.Walking?(phase<180?phase/30f*.65f:phase<240?3.9f:phase<420?(420-phase)/30f*.65f:0):0;
            if(g.Members.Length==2)return new SpatialPoint(g.Origin.X+(seat==0?-.8f:.8f),g.Origin.Z+offset,g.Origin.Height);
            return new SpatialPoint(g.Origin.X+(seat%2==0?-.8f:.8f),g.Origin.Z+(seat<2?-.8f:.8f)+offset,g.Origin.Height);
        }
        private Group? Find(int id)=>groups.FirstOrDefault(g=>Array.IndexOf(g.Members,id)>=0);
        public bool Toggle(int actor,int target,IReadOnlyDictionary<int,SocialPresence> bodies,Func<int,int,bool> clear,int tick)
        {
            if(!bodies.TryGetValue(actor,out var a)||!Usable(actor,a))return false;
            if(Contains(actor)){Leave(actor);return true;}
            if(Returning(actor)&&target==0){Remove(actor);return true;}
            if(readyAt.TryGetValue(actor,out int ready)&&tick<ready)return false;
            if(actor==target||target<=0||Returning(actor)||!bodies.TryGetValue(target,out var b)||!Usable(target,b)||
               a.Surface!=b.Surface||a.Position.Distance(b.Position)>InteractionRange||!clear(actor,target))return false;
            var group=Find(target);
            if(group==null)
            {
                if(Returning(target))return false;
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
            if(g.Members.Count(x=>x!=0)+g.Displaced.Count(x=>x!=0)<2)groups.Remove(g);
        }
        public void Remove(int id)
        {
            Leave(id);blockedSince.Remove(id);
            foreach(var g in groups)
                for(int i=0;i<g.Displaced.Length;i++)if(g.Displaced[i]==id)g.Displaced[i]=0;
            groups.RemoveAll(g=>g.Members.Count(x=>x!=0)+g.Displaced.Count(x=>x!=0)<2);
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
            groups.RemoveAll(g=>g.Members.Count(x=>x!=0)+g.Displaced.Count(x=>x!=0)<2);
        }
        public bool TryWanderGoal(int id,int tick,out SpatialPoint goal)
        {
            foreach(var g in groups)
                for(int i=0;i<g.Members.Length;i++)if(g.Displaced[i]==id&&g.Members[i]!=0)
                {
                    var seat=Seat(g,i,tick);
                    float phase=(tick%240)/240f;
                    goal=new SpatialPoint(seat.X+(i%2==0?-1:1)*2.5f,seat.Z+(phase<.5f?phase:1-phase)*3,seat.Height);
                    return true;
                }
            goal=default;return false;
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
                // Look towards conversation centre when stationary.
                var a=Seat(g,0,tick);var b=Seat(g,g.Members.Length-1,tick);goal=a.Toward(b,.5f);return true;
            }
            goal=default;return false;
        }
        public void Reset(){groups.Clear();readyAt.Clear();blockedSince.Clear();}
    }
}
