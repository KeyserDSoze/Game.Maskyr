#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Shops stand open by day and a guard keeps a palace's main portal; the others are kept shut.
    public enum DoorKind {House,Shop,Guarded,Home,Hatch,Balcony}
    // A street portal or a home's front door, in the middle of its wall, or a hatch lying over a stair's
    // opening in a roof. The normal points out of the building or home, and across a hatch.
    public readonly struct VerticalDoor
    {
        public const float Thickness=.16f;
        public readonly int Id;
        public readonly DoorKind Kind;
        // Width runs across the normal, depth along it.
        public readonly float X,Z,Floor,Width,Height,Depth,NormalX,NormalZ;
        public readonly bool LocksAtNight;
        public VerticalDoor(int id,DoorKind kind,float x,float z,float floor,float width,float height,float normalX,float normalZ,bool locksAtNight,
            float depth=Thickness)
        {Id=id;Kind=kind;X=x;Z=z;Floor=floor;Width=width;Height=height;NormalX=normalX;NormalZ=normalZ;LocksAtNight=locksAtNight;Depth=depth;}
        public bool StandsOpen=>Kind==DoorKind.Shop||Kind==DoorKind.Guarded;
        public bool IsHatch=>Kind==DoorKind.Hatch;
        public float Top=>Floor+Height;
        public SpatialBox Leaf=>new SpatialBox(new SpatialPoint(X,Z,Floor+Height/2),
            new SpatialPoint(NormalX!=0?Depth:Width,NormalX!=0?Width:Depth,Height));
        // How far a point is from the doorway's footprint on the ground.
        public float Aside(SpatialPoint p)
        {
            float x=Math.Max(0,Math.Abs(p.X-X)-(NormalX!=0?Depth:Width)/2),z=Math.Max(0,Math.Abs(p.Z-Z)-(NormalX!=0?Width:Depth)/2);
            return (float)Math.Sqrt(x*x+z*z);
        }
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
        private readonly VerticalDoor[] hatches;
        private readonly VerticalDistrict district;
        private readonly bool[] open;
        public VerticalDoorState(VerticalDistrict district)
        {this.district=district;doors=district.Doors;hatches=doors.Where(d=>d.IsHatch).ToArray();open=new bool[doors.Count];Reset();}
        public IReadOnlyList<VerticalDoor> All=>doors;
        public VerticalDoor this[int id]=>doors[id-1];
        public bool IsOpen(int id)=>open[id-1];
        public void Set(int id,bool value)=>open[id-1]=value;
        public void Reset(){for(int i=0;i<open.Length;i++)open[i]=doors[i].StandsOpen;}
        public int[] OpenIds()=>Enumerable.Range(1,open.Length).Where(IsOpen).ToArray();
        private static bool Under(VerticalDoor hatch,SpatialPoint p)=>
            Math.Abs(p.Height-hatch.Top)<.001f&&hatch.Aside(p)<SpatialBlockoutWorld.Radius-.001f;
        // Whether a shut hatch holds up somebody standing there, on its own or with the roof around it.
        public bool Carries(SpatialPoint p)
        {
            bool over=false;
            foreach(var hatch in hatches)over|=!IsOpen(hatch.Id)&&Under(hatch,p);
            if(!over)return false;
            float r=SpatialBlockoutWorld.Radius;
            var level=new List<SpatialBox>();
            foreach(var box in district.Index.Around(p.X-r,p.X+r,p.Z-r,p.Z+r))
                if(Math.Abs(box.Center.Height+box.Size.Height/2-p.Height)<.001f)level.Add(box);
            foreach(var hatch in hatches)if(!IsOpen(hatch.Id)&&Under(hatch,p))level.Add(hatch.Leaf);
            return SpatialBlockoutWorld.SupportsFootprint(level,p);
        }
        // The height of the shut hatch under a loose thing, or NaN.
        public float LidBelow(float x,float z,float maxHeight)
        {
            float best=float.NaN;
            foreach(var hatch in hatches)
                if(!IsOpen(hatch.Id)&&hatch.Top<=maxHeight+.001f&&hatch.Aside(new SpatialPoint(x,z,0))<=0&&
                   (float.IsNaN(best)||hatch.Top>best))best=hatch.Top;
            return best;
        }
        // The shut leaf that a body, or with no size a look, would pass through; zero when none.
        public int Blocking(SpatialPoint from,SpatialPoint to,float radius,float height)
        {
            for(int i=0;i<open.Length;i++)
            {
                if(open[i])continue;
                var door=doors[i];float reach=Math.Max(door.Width,door.Depth)+radius;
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
        // The shut shutters of the facades' windows.
        public Func<SpatialPoint,SpatialPoint,float,float,bool>? Shuttered;
        public VerticalDoorWorld(ISpatialArenaWorld inner,VerticalDoorState doors){this.inner=inner;this.doors=doors;}
        public bool Register(int entity,SpatialPoint position)=>inner.Register(entity,position);
        public bool TryPlace(int entity,SpatialPoint position)=>
            doors.Blocking(position,position,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height)==0&&inner.TryPlace(entity,position);
        public bool HasSupport(int entity,SpatialPoint point)=>inner.HasSupport(entity,point)||doors.Carries(point);
        // Somebody whom only the shut hatch is holding up would fall through it.
        public bool Leans(int entity,SpatialPoint point)=>!inner.HasSupport(entity,point)&&doors.Carries(point);
        public void SetVisible(int entity,bool visible)=>inner.SetVisible(entity,visible);
        public bool ClearLine(int actor,int candidate,SpatialPoint from,SpatialPoint to)=>
            doors.Blocking(from,to,0,0)==0&&Shuttered?.Invoke(from,to,0,0)!=true&&inner.ClearLine(actor,candidate,from,to);
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)
        {
            int door=doors.Blocking(from,to,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height);
            if(door!=0){Pushed?.Invoke(entity,door);return false;}
            return Shuttered?.Invoke(from,to,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height)!=true&&inner.TrySweep(entity,from,to);
        }
    }
}
