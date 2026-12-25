using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // Progress and offset use the ascending flight's coordinate system.
    public readonly struct StairTraveler
    {
        public readonly int Id,Flight,Direction;
        public readonly float Progress,Offset;
        // Narrow: a body keeping the middle leaves no room to pass it.
        public readonly bool Player,Running,Yielding,Narrow;
        public StairTraveler(int id,int flight,float progress,int direction,float offset,bool player,bool running,bool yielding,bool narrow=false)
        {Id=id;Flight=flight;Progress=progress;Direction=direction;Offset=offset;Player=player;Running=running;Yielding=yielding;Narrow=narrow;}
    }
    public readonly struct StairDecision
    {
        public readonly float Offset;
        public readonly bool Request,Brush;
        public StairDecision(float offset,bool request=false,bool brush=false){Offset=offset;Request=request;Brush=brush;}
    }
    public enum StairCueKind {Request,Brush,Complaint,Lean}
    public readonly struct StairCue
    {
        public readonly int Entity,Side,Until;
        public readonly StairCueKind Kind;
        public StairCue(int entity,StairCueKind kind,int side,int until)
        {Entity=entity;Kind=kind;Side=side;Until=until;}
    }
    public static class StairTraffic
    {
        public const float HalfWidth=1.25f, SideOffset=.82f, YieldSpeed=1.8f;
        public const float RequestDistance=3.2f, BrushDistance=1.5f;
        public static StairDecision Decide(StairTraveler self,IEnumerable<StairTraveler> others)
        {
            StairTraveler? nearest=null;
            float distance=float.MaxValue;
            foreach(var other in others)
            {
                if(other.Id==self.Id||other.Flight!=self.Flight||other.Direction==self.Direction)continue;
                // Only an approaching traveller requires space.
                float ahead=(other.Progress-self.Progress)*self.Direction;
                if(ahead< -1.25f||ahead>RequestDistance)continue;
                ahead=Math.Abs(ahead);
                if(ahead<distance||(ahead==distance&&(!nearest.HasValue||other.Id<nearest.Value.Id)))
                {nearest=other;distance=ahead;}
            }
            if(self.Narrow&&nearest.HasValue)
                return new StairDecision(Pass(self,nearest.Value),false,self.Player&&self.Running&&self.Direction>0&&distance<=BrushDistance);
            if(self.Direction<0)return new StairDecision(self.Yielding?Side(self,nearest):0);
            if(self.Yielding)return new StairDecision(Side(self,nearest));
            if(!nearest.HasValue)return new StairDecision(0);
            bool brush=self.Running&&distance<=BrushDistance;
            if(!self.Player||self.Running)return new StairDecision(Side(self,nearest),false,brush);
            return new StairDecision(0,true);
        }
        // Both step aside, to opposite walls. The climber keeps the side already taken.
        private static float Pass(StairTraveler self,StairTraveler other)
        {
            int mine=Math.Abs(self.Offset)>.2f?Math.Sign(self.Offset):0,theirs=Math.Abs(other.Offset)>.2f?Math.Sign(other.Offset):0;
            if(self.Direction>0)return SideOffset*(mine!=0?mine:theirs!=0?-theirs:1);
            return SideOffset*(theirs!=0?-theirs:mine!=0?mine:-1);
        }
        private static float Side(StairTraveler self,StairTraveler? other)
        {
            if(other.HasValue&&Math.Abs(other.Value.Offset)>.2f)return other.Value.Offset>0?-SideOffset:SideOffset;
            if(Math.Abs(self.Offset)>.2f)return self.Offset>0?SideOffset:-SideOffset;
            return self.Id%2==0?SideOffset:-SideOffset;
        }
    }
}

namespace Maskyr.Rules
{
    public static class StairEnclosure
    {
        // The noble house has an open grand stair.
        public static bool Closed(int destination)=>destination>0&&destination!=12&&destination%3==0;
    }

    // Tracks forward pressure without treating a passing contact as a shove.
    // A runner shoulders through at once; a walker after a short lean.
    public sealed class CrowdPassage
    {
        private readonly Dictionary<(int,int),(int Tick,int Count)> contacts=new();
        public const float WalkReach=1f,RunReach=1.45f,Corridor=.8f;
        public int Observe(int player,int resident,int tick,float x,float z,float dx,float dz,bool running=false)
        {
            float length=(float)Math.Sqrt(x*x+z*z);
            var key=(player,resident);
            float along=length<.1f?0:(x*dx+z*dz)/length;
            float cross=length<.1f?0:(x*dz-z*dx)/length;
            if(along<=.05f||along>(running?RunReach:WalkReach)||Math.Abs(cross)>=Corridor)
            {contacts.Remove(key);return 0;}
            int count=contacts.TryGetValue(key,out var last)&&last.Tick==tick-1?last.Count+1:1;
            contacts[key]=(tick,count);
            if(count<(running?1:3))return 0;
            return Math.Abs(cross)>.12f?Math.Sign(cross):((player^resident)&1)==0?1:-1;
        }
        public void Prune(int tick)
        {
            var stale=new List<(int,int)>();
            foreach(var pair in contacts)if(pair.Value.Tick<tick-1)stale.Add(pair.Key);
            foreach(var key in stale)contacts.Remove(key);
        }
        public void Clear()=>contacts.Clear();
    }
}

