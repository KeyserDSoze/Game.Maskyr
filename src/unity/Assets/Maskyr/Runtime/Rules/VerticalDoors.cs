#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Shops stand open by day and a guard keeps a palace's main portal; the others are kept shut.
    public enum DoorKind {House,Shop,Guarded,Home}
    // A street portal or a home's front door, in the middle of its wall. The normal points out of the building or home.
    public readonly struct VerticalDoor
    {
        public const float Thickness=.16f;
        public readonly int Id;
        public readonly DoorKind Kind;
        public readonly float X,Z,Floor,Width,Height,NormalX,NormalZ;
        public readonly bool LocksAtNight;
        public VerticalDoor(int id,DoorKind kind,float x,float z,float floor,float width,float height,float normalX,float normalZ,bool locksAtNight)
        {Id=id;Kind=kind;X=x;Z=z;Floor=floor;Width=width;Height=height;NormalX=normalX;NormalZ=normalZ;LocksAtNight=locksAtNight;}
        public bool StandsOpen=>Kind==DoorKind.Shop||Kind==DoorKind.Guarded;
        public SpatialBox Leaf=>new SpatialBox(new SpatialPoint(X,Z,Floor+Height/2),
            new SpatialPoint(NormalX!=0?Thickness:Width,NormalX!=0?Width:Thickness,Height));
        // Positive outside, negative inside.
        public float Outward(SpatialPoint p)=>(p.X-X)*NormalX+(p.Z-Z)*NormalZ;
        public float Along(SpatialPoint p)=>(p.Z-Z)*NormalX-(p.X-X)*NormalZ;
        public SpatialPoint At(float along,float outward)=>
            new SpatialPoint(X-NormalZ*along+NormalX*outward,Z+NormalX*along+NormalZ*outward,Floor);
    }

    // The match's leaves. A shut one stops bodies, sight and thrown things.
    internal sealed class VerticalDoorState
    {
        private readonly IReadOnlyList<VerticalDoor> doors;
        private readonly bool[] open;
        public VerticalDoorState(IReadOnlyList<VerticalDoor> doors){this.doors=doors;open=new bool[doors.Count];Reset();}
        public IReadOnlyList<VerticalDoor> All=>doors;
        public VerticalDoor this[int id]=>doors[id-1];
        public bool IsOpen(int id)=>open[id-1];
        public void Set(int id,bool value)=>open[id-1]=value;
        public void Reset(){for(int i=0;i<open.Length;i++)open[i]=doors[i].StandsOpen;}
        public int[] OpenIds()=>Enumerable.Range(1,open.Length).Where(IsOpen).ToArray();
        // The shut leaf that a body, or with no size a look, would pass through; zero when none.
        public int Blocking(SpatialPoint from,SpatialPoint to,float radius,float height)
        {
            for(int i=0;i<open.Length;i++)
            {
                if(open[i])continue;
                var door=doors[i];float reach=door.Width+radius;
                if(Math.Min(from.X,to.X)>door.X+reach||Math.Max(from.X,to.X)<door.X-reach||
                   Math.Min(from.Z,to.Z)>door.Z+reach||Math.Max(from.Z,to.Z)<door.Z-reach)continue;
                var leaf=door.Leaf;
                if(!SpatialBlockoutWorld.Segment(from,to,leaf,radius,height))continue;
                // A body already against the leaf may always step back from it.
                if(radius>0&&SpatialBlockoutWorld.Segment(from,from,leaf,radius,height)&&
                   Math.Abs(door.Outward(to))>=Math.Abs(door.Outward(from)))continue;
                return door.Id;
            }
            return 0;
        }
    }

    internal sealed class VerticalDoorWorld:ISpatialArenaWorld
    {
        private readonly ISpatialArenaWorld inner;
        private readonly VerticalDoorState doors;
        // Someone walked into a shut leaf.
        public Action<int,int>? Pushed;
        public VerticalDoorWorld(ISpatialArenaWorld inner,VerticalDoorState doors){this.inner=inner;this.doors=doors;}
        public bool Register(int entity,SpatialPoint position)=>inner.Register(entity,position);
        public bool TryPlace(int entity,SpatialPoint position)=>
            doors.Blocking(position,position,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height)==0&&inner.TryPlace(entity,position);
        public bool HasSupport(int entity,SpatialPoint point)=>inner.HasSupport(entity,point);
        public void SetVisible(int entity,bool visible)=>inner.SetVisible(entity,visible);
        public bool ClearLine(int actor,int candidate,SpatialPoint from,SpatialPoint to)=>
            doors.Blocking(from,to,0,0)==0&&inner.ClearLine(actor,candidate,from,to);
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)
        {
            int door=doors.Blocking(from,to,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height);
            if(door!=0){Pushed?.Invoke(entity,door);return false;}
            return inner.TrySweep(entity,from,to);
        }
    }
}
