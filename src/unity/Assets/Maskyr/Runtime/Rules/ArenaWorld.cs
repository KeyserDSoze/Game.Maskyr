using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    public readonly struct ArenaPoint:IEquatable<ArenaPoint>
    {
        public readonly float X,Z;
        public ArenaPoint(float x,float z){X=x;Z=z;}
        public bool Equals(ArenaPoint other)=>X.Equals(other.X)&&Z.Equals(other.Z);
#nullable enable
        public override bool Equals(object? other)=>other is ArenaPoint point&&Equals(point);
#nullable restore
        public override int GetHashCode()=>unchecked(X.GetHashCode()*397^Z.GetHashCode());
    }
    public readonly struct ArenaObstacle
    {
        public readonly float X,Z,Width,Depth,Height;
        public ArenaObstacle(float x,float z,float width,float depth,float height)
        {X=x;Z=z;Width=width;Depth=depth;Height=height;}
        public bool Contains(ArenaPoint point,float margin)=>
            Math.Abs(point.X-X)<=Width/2+margin&&Math.Abs(point.Z-Z)<=Depth/2+margin;
    }
    public static class ArenaLayout
    {
        public const string Flat="flat",Courtyard="hollow-courtyard-v1";
        // Original collision blockout, not the finished art study.
        public static ArenaPoint[] Spawns=>new[]{new ArenaPoint(0,5),new ArenaPoint(5,0),new ArenaPoint(0,-5),new ArenaPoint(-5,0)};
        public static ArenaObstacle[] Obstacles=>new[]{
            new ArenaObstacle(0,0,2.8f,2.8f,1.2f),
            new ArenaObstacle(-9.8f,-4,2.6f,3,5),new ArenaObstacle(9.8f,-4,2.6f,3,5),
            new ArenaObstacle(-9.8f,4,2.6f,3,5),new ArenaObstacle(9.8f,4,2.6f,3,5),
            new ArenaObstacle(-4.5f,-7,2.4f,1.4f,1.1f),new ArenaObstacle(4.5f,7,2.4f,1.4f,1.1f),
            new ArenaObstacle(-12,0,.4f,20.4f,2),new ArenaObstacle(12,0,.4f,20.4f,2),
            new ArenaObstacle(0,-10,24.4f,.4f,2),new ArenaObstacle(0,10,24.4f,.4f,2)
        };
        public static bool SegmentTouchesCircle(ArenaPoint a,ArenaPoint b,ArenaPoint center,float radius)
        {
            float dx=b.X-a.X,dz=b.Z-a.Z;
            float square=dx*dx+dz*dz;
            float t=square<=.000001f?0:Math.Max(0,Math.Min(1,((center.X-a.X)*dx+(center.Z-a.Z)*dz)/square));
            float x=a.X+t*dx-center.X,z=a.Z+t*dz-center.Z;
            return x*x+z*z<=radius*radius;
        }
    }
    // Called only on the owning simulation thread. World owns collision and occlusion.
    public interface IArenaWorld
    {
        void Register(int id,ArenaPoint point);
        ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired);
        bool TryPlace(int id,ArenaPoint point);
        void SetVisible(int id,bool visible);
        bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to);
    }
    public sealed class FlatArenaWorld:IArenaWorld
    {
        public void Register(int id,ArenaPoint point){}
        public ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired)=>desired;
        public bool TryPlace(int id,ArenaPoint point)=>true;
        public void SetVisible(int id,bool visible){}
        public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)=>true;
    }
    // Common public effect geometry; inactive or malformed clouds never block.
    public static class ArenaSmokeRules
    {
        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        public static bool Live(ArenaSmoke cloud,long nowMs)=>nowMs>=0&&cloud.EndsAtMs>nowMs&&
            Finite(cloud.X)&&Finite(cloud.Z)&&cloud.Radius>0&&Finite(cloud.Radius);
        public static bool Blocks(ArenaPoint from,ArenaPoint to,IReadOnlyList<ArenaSmoke> smoke,long nowMs)
        {
            if(!Finite(from.X)||!Finite(from.Z)||!Finite(to.X)||!Finite(to.Z))return false;
            for(int i=0;i<smoke.Count;i++)
            {
                var cloud=smoke[i];
                if(Live(cloud,nowMs)&&ArenaLayout.SegmentTouchesCircle(from,to,new ArenaPoint(cloud.X,cloud.Z),cloud.Radius))
                    return true;
            }
            return false;
        }
        public static bool Contains(ArenaPoint point,IReadOnlyList<ArenaSmoke> smoke,long nowMs)=>Blocks(point,point,smoke,nowMs);
    }
    public readonly struct ArenaSmoke
    {
        public readonly int EffectId;
        public readonly float X,Z,Radius;
        public readonly long EndsAtMs;
        public ArenaSmoke(int effectId,float x,float z,float radius,long endsAtMs)
        {EffectId=effectId;X=x;Z=z;Radius=radius;EndsAtMs=endsAtMs;}
    }
}
