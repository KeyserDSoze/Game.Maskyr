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
        private sealed class Group
        {
            public readonly int Id,Surface;
            public readonly SpatialPoint Origin;
            public readonly int[] Members,Displaced;
            public readonly bool Walking;
            public readonly int Started;
            public Group(int id,int[] members,SpatialPoint origin,int surface,bool walking,int tick)
            {Id=id;Members=(int[])members.Clone();Displaced=new int[members.Length];Origin=origin;Surface=surface;Walking=walking;Started=tick;}
        }
        private readonly List<Group> groups=new();
        private int next=1;
        public bool Contains(int id)=>groups.Any(g=>Array.IndexOf(g.Members,id)>=0);
        public bool Returning(int id)=>groups.Any(g=>Array.IndexOf(g.Displaced,id)>=0);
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
            if(!bodies.TryGetValue(actor,out var a)||!a.Available)return false;
            if(Contains(actor)){Leave(actor);return true;}
            if(actor==target||target<=0||Returning(actor)||!bodies.TryGetValue(target,out var b)||!b.Available||
               a.Surface!=b.Surface||a.Position.Distance(b.Position)>InteractionRange||!clear(actor,target))return false;
            var group=Find(target);
            if(group==null)
            {
                if(Returning(target))return false;
                var center=a.Position.Toward(b.Position,.5f);
                return Create(new[]{actor,target},center,a.Surface,true,tick);
            }
            int empty=Array.FindIndex(group.Members,x=>x==0);
            if(empty>=0&&group.Displaced[empty]==0){group.Members[empty]=actor;return true;}
            int seat=Array.IndexOf(group.Members,target);
            if(group.Displaced[seat]!=0)return false; // identical eligibility regardless of role
            group.Displaced[seat]=target;group.Members[seat]=actor;return true;
        }
        public void Leave(int id)
        {
            var g=Find(id);if(g==null)return;
            int index=Array.IndexOf(g.Members,id);g.Members[index]=0;
            // Keep an empty borrowed seat until its original physically comes back.
            if(g.Members.Count(x=>x!=0)+g.Displaced.Count(x=>x!=0)<2)groups.Remove(g);
        }
        public void Remove(int id)
        {
            Leave(id);
            foreach(var g in groups)
                for(int i=0;i<g.Displaced.Length;i++)if(g.Displaced[i]==id)g.Displaced[i]=0;
            groups.RemoveAll(g=>g.Members.Count(x=>x!=0)+g.Displaced.Count(x=>x!=0)<2);
        }
        public void Advance(int tick,IReadOnlyDictionary<int,SocialPresence> bodies)
        {
            foreach(var g in groups)
                for(int i=0;i<g.Members.Length;i++)
                {
                    if(g.Members[i]!=0||g.Displaced[i]==0)continue;
                    int id=g.Displaced[i];
                    if(bodies.TryGetValue(id,out var b)&&b.Available&&b.Surface==g.Surface&&b.Position.Distance(Seat(g,i,tick))<=ReturnRange)
                    {g.Members[i]=id;g.Displaced[i]=0;}
                }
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
        public void Reset()=>groups.Clear();
    }
}
