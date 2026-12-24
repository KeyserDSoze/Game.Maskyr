using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // Lets chosen bodies move past each other. Walls, furniture and support are
    // still decided by the wrapped world: only the named bodies are lifted out of
    // one sweep and put back before it returns.
    public sealed class VerticalCrowdWorld:ISpatialArenaWorld
    {
        private readonly ISpatialArenaWorld inner;
        private readonly Dictionary<int,SpatialPoint> bodies=new();
        private readonly HashSet<int> hidden=new();
        private readonly List<int> lifted=new();
        public Func<int,int,bool>? Passes;
        public VerticalCrowdWorld(ISpatialArenaWorld inner)
        {this.inner=inner??throw new ArgumentNullException(nameof(inner));}
        private static float Flat(SpatialPoint a,SpatialPoint b)
        {float x=a.X-b.X,z=a.Z-b.Z;return x*x+z*z;}
        public static bool Overlap(SpatialPoint a,SpatialPoint b)=>
            Math.Abs(a.X-b.X)<SpatialBlockoutWorld.Radius*2-.001f&&Math.Abs(a.Z-b.Z)<SpatialBlockoutWorld.Radius*2-.001f&&
            Math.Abs(a.Height-b.Height)<SpatialBlockoutWorld.Height-.001f;
        public bool Register(int entity,SpatialPoint position)
        {
            if(!inner.Register(entity,position))return false;
            bodies.Add(entity,position);return true;
        }
        public bool TryPlace(int entity,SpatialPoint position)
        {
            if(!inner.TryPlace(entity,position))return false;
            bodies[entity]=position;return true;
        }
        public bool HasSupport(int entity,SpatialPoint point)=>inner.HasSupport(entity,point);
        public void SetVisible(int entity,bool visible)
        {
            inner.SetVisible(entity,visible);
            if(visible)hidden.Remove(entity);else hidden.Add(entity);
        }
        public bool ClearLine(int actor,int candidate,SpatialPoint from,SpatialPoint to)=>inner.ClearLine(actor,candidate,from,to);
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)
        {
            lifted.Clear();
            if(bodies.ContainsKey(entity)&&!hidden.Contains(entity))
                foreach(var other in bodies)
                {
                    if(other.Key==entity||hidden.Contains(other.Key))continue;
                    var p=other.Value;
                    var body=new SpatialBox(new SpatialPoint(p.X,p.Z,p.Height+SpatialBlockoutWorld.Height/2),
                        new SpatialPoint(SpatialBlockoutWorld.Radius*2,SpatialBlockoutWorld.Radius*2,SpatialBlockoutWorld.Height));
                    if(!SpatialBlockoutWorld.Segment(from,to,body,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))continue;
                    // Bodies that already overlap may always come apart again.
                    if(Overlap(from,p)&&Flat(to,p)>=Flat(from,p)||Passes?.Invoke(entity,other.Key)==true)lifted.Add(other.Key);
                }
            foreach(int id in lifted)inner.SetVisible(id,false);
            bool moved=inner.TrySweep(entity,from,to);
            foreach(int id in lifted)inner.SetVisible(id,true);
            if(moved)bodies[entity]=to;
            return moved;
        }
    }
}
