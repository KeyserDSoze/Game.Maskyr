using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // One bounded, role-neutral cell snapshot per simulation tick. Only visible
    // positions enter the map; appearance, owner, slot and identity do not.
    public sealed class CrowdCongestion
    {
        private const int Width=25,Depth=21;
        private readonly int[] counts=new int[Width*Depth];
        private static bool Valid(ArenaPoint point)=>point.X>=-12&&point.X<=12&&point.Z>=-10&&point.Z<=10;
        private static int Cell(ArenaPoint point)=>((int)Math.Floor(point.X+.5f)+12)*Depth+(int)Math.Floor(point.Z+.5f)+10;
        public void Clear()=>Array.Clear(counts,0,counts.Length);
        public void Add(ArenaEntity entity)=>Add(new ArenaPoint(entity.X,entity.Z),entity.Visible);
        public void Add(ArenaPoint point,bool visible)
        {
            if(!visible||!Valid(point))return;
            counts[Cell(point)]++;
        }
        public int Count(ArenaPoint point)=>Valid(point)?counts[Cell(point)]:0;
        public int Ahead(ArenaPoint from,ArenaPoint toward)
        {
            int count=Count(toward);
            return Valid(from)&&Valid(toward)&&Cell(from)==Cell(toward)?Math.Max(0,count-1):count;
        }
        public static float TargetScale(int count)=>1f-.15f*Math.Min(3,Math.Max(0,count));
    }

    // Private startup-only pair assignments. At most one pair per landmark.
    public readonly struct CrowdSocialPlan
    {
        public readonly int First,Second,Landmark;
        public CrowdSocialPlan(int first,int second,int landmark){First=first;Second=second;Landmark=landmark;}
    }
    public static class CrowdSocialPlanner
    {
        public static CrowdSocialPlan[] Plan(CrowdNavigationGrid grid,IReadOnlyList<ArenaPoint> points,int seed)
        {
            int maximum=Math.Min(grid.LandmarkCount,points.Count/4);
            if(maximum==0)return Array.Empty<CrowdSocialPlan>();
            var plans=new List<CrowdSocialPlan>(maximum);
            var used=new bool[points.Count];
            var random=new Random(unchecked(seed*65497^0x2a61));
            int start=random.Next(grid.LandmarkCount),offset=random.Next(points.Count);
            for(int i=0;i<grid.LandmarkCount&&plans.Count<maximum;i++)
            {
                int landmark=(start+i)%grid.LandmarkCount;
                int first=Closest(grid,points,used,landmark,0,offset,-1);
                if(first<0)continue;
                int second=Closest(grid,points,used,landmark,1,offset,first);
                if(second<0)continue;
                used[first]=used[second]=true;
                plans.Add(new CrowdSocialPlan(first,second,landmark));
            }
            return plans.ToArray();
        }
        private static int Closest(CrowdNavigationGrid grid,IReadOnlyList<ArenaPoint> points,bool[] used,
            int landmark,int member,int offset,int excluded)
        {
            int best=-1,distance=13;
            for(int i=0;i<points.Count;i++)
            {
                int index=(offset+i)%points.Count;
                if(used[index]||index==excluded)continue;
                int d=grid.DistanceToSocialAnchor(points[index],landmark,member);
                if(d>=0&&d<distance){best=index;distance=d;}
            }
            return best;
        }
    }

    // One finite encounter shared by exactly two assigned civilians.
    public sealed class CrowdSocialVisit
    {
        public const int DeadlineTick=900,WaitTicks=60;
        public int Landmark {get;}
        private readonly bool[] arrived=new bool[2];
        private int releaseAt=DeadlineTick;
        private bool cancelled;
        public CrowdSocialVisit(int landmark)
        {
            if(landmark<0)throw new ArgumentOutOfRangeException(nameof(landmark));
            Landmark=landmark;
        }
        public bool Active(int tick)=>!cancelled&&tick>=0&&tick<releaseAt;
        public bool HasArrived(int member)=>arrived[member];
        public bool Arrive(int member,int tick)
        {
            if(member<0||member>1)throw new ArgumentOutOfRangeException(nameof(member));
            if(!Active(tick))return false;
            if(arrived[member])return true;
            arrived[member]=true;
            releaseAt=Math.Min(DeadlineTick,tick+WaitTicks);
            return true;
        }
        public void Cancel()=>cancelled=true;
    }

    public enum CrowdRoutineStyle { Commuter, Visitor, Browser }

    // Private deterministic civilian routine. Only resulting position, facing and speed are published.
    public sealed class CrowdRoutine
    {
        private readonly Random random;
        private readonly Random routeRandom;
        private float paceScale=1;
        public float Pace {get;}
        public CrowdRoutineStyle Style {get;}
        public float PaceForDensity(int bodies)
        {
            float target=CrowdCongestion.TargetScale(bodies);
            paceScale+=Math.Max(-.025f,Math.Min(.025f,target-paceScale));
            return Pace*paceScale;
        }
        public int DestinationIndex {get;private set;}=-1;
        public CrowdRoutine(int matchSeed,int ordinal)
        {
            random=new Random(unchecked(matchSeed*397^ordinal*7919));
            routeRandom=new Random(unchecked(matchSeed*104729^ordinal*48611^0x35ac1));
            var styleRandom=new Random(unchecked(matchSeed*8191^ordinal*65537^0x238ab));
            Style=(CrowdRoutineStyle)styleRandom.Next(3);
            float variation=(float)random.NextDouble();
            Pace=Style switch
            {
                CrowdRoutineStyle.Commuter=>.46f+.12f*variation,
                CrowdRoutineStyle.Visitor=>.40f+.14f*variation,
                _=>.36f+.12f*variation
            };
        }
        public static double LandmarkPauseChance(CrowdRoutineStyle style)=>style switch
        {
            CrowdRoutineStyle.Commuter=>.18,
            CrowdRoutineStyle.Visitor=>.32,
            CrowdRoutineStyle.Browser=>.50,
            _=>throw new ArgumentOutOfRangeException(nameof(style))
        };
        private static double OrdinaryPauseChance(CrowdRoutineStyle style)=>style switch
        {
            CrowdRoutineStyle.Commuter=>.04,
            CrowdRoutineStyle.Visitor=>.08,
            _=>.15
        };
#nullable enable
        public ArenaPoint NextWaypoint(CrowdNavigationGrid grid,ArenaPoint point,ArenaPoint previous,CrowdCongestion? occupancy=null)
        {
            if(DestinationIndex<0||grid.DistanceToLandmark(point,DestinationIndex)<=0)
            {
                // Pick only reachable destinations different from the current cell.
                int count=0;
                for(int i=0;i<grid.LandmarkCount;i++)
                    if(grid.DistanceToLandmark(point,i)>0)count++;
                DestinationIndex=-1;
                if(count>0)
                {
                    int choice=routeRandom.Next(count);
                    for(int i=0;i<grid.LandmarkCount;i++)
                        if(grid.DistanceToLandmark(point,i)>0&&choice--==0)
                        {DestinationIndex=i;break;}
                }
            }
            return DestinationIndex<0?grid.Next(point,previous,routeRandom):
                grid.NextToward(point,DestinationIndex,routeRandom,occupancy);
        }
        public ArenaPoint NextVisitWaypoint(CrowdNavigationGrid grid,ArenaPoint point,int landmark,int member,CrowdCongestion? occupancy=null)=>
            grid.NextTowardSocialAnchor(point,landmark,member,routeRandom,occupancy);
#nullable restore
        public ArenaPoint DetourSmoke(CrowdNavigationGrid grid,ArenaPoint point,ArenaPoint preferred,ArenaPoint previous,
            IReadOnlyList<ArenaSmoke> smoke,long nowMs)
        {
            var next=grid.NextAvoidingSmoke(point,preferred,previous,smoke,nowMs);
            if(!next.Equals(preferred))DestinationIndex=-1;
            return next;
        }
        public ArenaPoint RecoverWaypoint(CrowdNavigationGrid grid,ArenaPoint point,ArenaPoint blocked)
        {
            DestinationIndex=-1;
            return grid.Next(point,blocked,routeRandom);
        }
        public static bool KeepDwell(int tick,int until,bool insideSmoke)=>tick<until&&!insideSmoke;
        public int ArrivalPauseTicks(ArenaPoint point,bool insideSmoke=false)
        {
            // Public world landmarks, not a reaction to hidden role classification.
            bool landmark=Near(point,0,0,4)||Near(point,-4.5f,-7,3)||Near(point,4.5f,7,3);
            // Consume both draws every arrival so comparisons and replays are stable.
            double choice=random.NextDouble();
            int duration=Style switch
            {
                CrowdRoutineStyle.Commuter=>random.Next(15,46),
                CrowdRoutineStyle.Visitor=>random.Next(20,76),
                _=>random.Next(30,91)
            };
            return !insideSmoke&&choice<(landmark?LandmarkPauseChance(Style):OrdinaryPauseChance(Style))?duration:0;
        }
        private static bool Near(ArenaPoint p,float x,float z,float radius)
        {
            float dx=p.X-x,dz=p.Z-z;
            return dx*dx+dz*dz<=radius*radius;
        }
    }
}
