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
