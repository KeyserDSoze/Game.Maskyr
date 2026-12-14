using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // One-metre orthogonal navigation graph for the original courtyard collision study.
    // Static clearance is conservative; dynamic collision remains the world's responsibility.
    public sealed class CrowdNavigationGrid
    {
        private readonly ArenaObstacle[] obstacles=ArenaLayout.Obstacles;
        private readonly Dictionary<ArenaPoint,ArenaPoint[]> graph=new();
        private readonly ArenaPoint[] spawnCells;
        private readonly ArenaPoint[] landmarks={new(0,3),new(0,-3),new(-4,-5),new(4,5),new(-6,0),new(6,0)};
        private readonly Dictionary<ArenaPoint,int>[] landmarkDistances;
        public int LandmarkCount=>landmarks.Length;

        public CrowdNavigationGrid()
        {
            for(int x=-11;x<=11;x++)
            for(int z=-9;z<=9;z++)
            {
                var point=new ArenaPoint(x,z);
                if(Clear(point,.5f))graph.Add(point,Array.Empty<ArenaPoint>());
            }
            foreach(var point in graph.Keys.ToArray())
            {
                var adjacent=new[]{new ArenaPoint(point.X+1,point.Z),new ArenaPoint(point.X-1,point.Z),
                    new ArenaPoint(point.X,point.Z+1),new ArenaPoint(point.X,point.Z-1)};
                graph[point]=adjacent.Where(p=>graph.ContainsKey(p)&&Clear(
                    new ArenaPoint((point.X+p.X)/2,(point.Z+p.Z)/2),.5f)).ToArray();
            }
            // The four-slot worker is the supported network roster. Other roster sizes use the
            // same grid and may need a lower population if more cells are reserved.
            spawnCells=graph.Keys.Where(p=>graph[p].Length>0&&
                ArenaLayout.Spawns.All(s=>DistanceSquared(p,s)>=1.21f)).OrderBy(p=>p.X).ThenBy(p=>p.Z).ToArray();
            landmarkDistances=landmarks.Select(BuildDistances).ToArray();
        }
        // Reverse breadth-first distance maps are built once; runtime decisions
        // examine at most four adjacent cells, never search the entire map.
        private Dictionary<ArenaPoint,int> BuildDistances(ArenaPoint goal)
        {
            if(!graph.ContainsKey(goal))throw new InvalidOperationException("Landmark is outside the navigation graph.");
            var distances=new Dictionary<ArenaPoint,int>{{goal,0}};
            var pending=new Queue<ArenaPoint>();pending.Enqueue(goal);
            while(pending.Count>0)
            {
                var cell=pending.Dequeue();
                foreach(var next in graph[cell])
                {
                    if(distances.ContainsKey(next))continue;
                    distances.Add(next,distances[cell]+1);pending.Enqueue(next);
                }
            }
            return distances;
        }
        public ArenaPoint Landmark(int index)
        {
            if(index<0||index>=LandmarkCount)throw new ArgumentOutOfRangeException(nameof(index));
            return landmarks[index];
        }
        public int DistanceToLandmark(ArenaPoint point,int index)
        {
            _=Landmark(index);
            return landmarkDistances[index].TryGetValue(point,out int distance)?distance:-1;
        }
#nullable enable
        public ArenaPoint NextToward(ArenaPoint point,int index,Random random,CrowdCongestion? occupancy=null)
        {
            int distance=DistanceToLandmark(point,index);
            if(distance<0)throw new ArgumentException("Point cannot reach landmark.",nameof(point));
            if(distance==0)return point;
            var options=graph[point].Where(p=>DistanceToLandmark(p,index)==distance-1).ToArray();
            if(occupancy is not null&&options.Length>1)
            {
                int least=options.Min(occupancy.Count);
                options=options.Where(p=>occupancy.Count(p)==least).ToArray();
            }
            return options[random.Next(options.Length)];
        }
#nullable restore

        // Consider only public, live spatial effects at a junction. Keep the
        // normal route on equal exposure; a detour must strictly improve it.
        public ArenaPoint NextAvoidingSmoke(ArenaPoint point,ArenaPoint preferred,ArenaPoint previous,
            IReadOnlyList<ArenaSmoke> smoke,long nowMs)
        {
            if(!graph.TryGetValue(point,out var options)||!options.Contains(preferred))
            {
                if(point.Equals(preferred))return preferred;
                throw new ArgumentException("Expected adjacent route edge.",nameof(preferred));
            }
            if(smoke.Count==0)return preferred;
            double best=Exposure(point,preferred,smoke,nowMs);
            if(best<=0)return preferred;
            var selected=preferred;
            foreach(var next in options)
            {
                double cost=Exposure(point,next,smoke,nowMs);
                if(cost<best-1e-8||(cost>0&&Math.Abs(cost-best)<=1e-8&&
                    !selected.Equals(preferred)&&selected.Equals(previous)&&!next.Equals(previous)))
                {selected=next;best=cost;}
                else if(best==0&&cost==0&&!selected.Equals(preferred)&&selected.Equals(previous)&&!next.Equals(previous))
                    selected=next;
            }
            return selected;
        }

        private static double Exposure(ArenaPoint from,ArenaPoint to,IReadOnlyList<ArenaSmoke> smoke,long nowMs)
        {
            double cost=0;
            foreach(var cloud in smoke)
            {
                if(cloud.EndsAtMs<=nowMs||!(cloud.Radius>0)||float.IsInfinity(cloud.Radius)||
                    float.IsNaN(cloud.X)||float.IsNaN(cloud.Z)||float.IsInfinity(cloud.X)||float.IsInfinity(cloud.Z))continue;
                var center=new ArenaPoint(cloud.X,cloud.Z);
                if(!ArenaLayout.SegmentTouchesCircle(from,to,center,cloud.Radius))continue;
                double dx=(double)to.X-cloud.X,dz=(double)to.Z-cloud.Z;
                // Crossing carries a cost; when inside a cloud, shallower
                // endpoint penetration makes an exit edge preferable.
                cost+=1+Math.Max(0,1-Math.Sqrt(dx*dx+dz*dz)/cloud.Radius);
            }
            return cost;
        }

        private bool Clear(ArenaPoint p,float margin)=>!obstacles.Any(o=>o.Contains(p,margin));
        private static float DistanceSquared(ArenaPoint a,ArenaPoint b)
        {float dx=a.X-b.X,dz=a.Z-b.Z;return dx*dx+dz*dz;}
        public ArenaPoint[] PlanSpawns(int count,int seed)=>PlanSpawns(count,seed,ArenaLayout.Spawns);
        public ArenaPoint[] PlanSpawns(int count,int seed,IEnumerable<ArenaPoint> reserved)
        {
            var protectedCells=reserved.ToArray();
            var cells=spawnCells.Where(p=>protectedCells.All(s=>DistanceSquared(p,s)>=1.21f)).ToArray();
            if(count<0||count>cells.Length||count>300)throw new ArgumentOutOfRangeException(nameof(count),"Crowd exceeds clear spawn capacity.");
            var random=new Random(seed);
            for(int i=cells.Length-1;i>0;i--)
            {int j=random.Next(i+1);(cells[i],cells[j])=(cells[j],cells[i]);}
            return cells.Take(count).ToArray();
        }
        public ArenaPoint[] Neighbours(ArenaPoint point)=>graph.TryGetValue(point,out var options)?
            (ArenaPoint[])options.Clone():Array.Empty<ArenaPoint>();
        public ArenaPoint Nearest(ArenaPoint point)
        {
            var best=new ArenaPoint(0,-5);
            float distance=float.MaxValue;
            foreach(var cell in graph.Keys)
            {
                if(graph[cell].Length==0)continue;
                float d=DistanceSquared(point,cell);
                if(d<distance){distance=d;best=cell;}
            }
            return best;
        }
        public ArenaPoint Next(ArenaPoint point,ArenaPoint previous,Random random)
        {
            if(!graph.TryGetValue(point,out var options)||options.Length==0)return Nearest(point);
            if(options.Length==1)return options[0];
            int alternatives=0;
            foreach(var option in options)if(!option.Equals(previous))alternatives++;
            if(alternatives==0)return options[random.Next(options.Length)];
            int index=random.Next(alternatives);
            foreach(var option in options)
                if(!option.Equals(previous)&&index--==0)return option;
            return options[0];
        }
    }
}
