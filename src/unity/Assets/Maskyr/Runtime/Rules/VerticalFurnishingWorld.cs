using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Neutral baskets are moved by contact. All changes are committed only after
    // both the actor sweep and the basket sweep have succeeded.
    public sealed class VerticalFurnishingWorld:ISpatialArenaWorld
    {
        private const float Radius=.30f,Height=.55f;
        private sealed class Basket
        {
            public int Id;
            public SpatialPoint Home,Position;
        }
        private readonly VerticalDistrict district;
        private readonly ISpatialArenaWorld inner;
        private readonly List<Basket> baskets=new();
        private readonly Dictionary<int,SpatialPoint> bodies=new();
        private readonly HashSet<int> hidden=new();
        public VerticalFurnishingWorld(VerticalDistrict district,ISpatialArenaWorld inner,IEnumerable<SpatialPoint>? homes=null)
        {
            this.district=district??throw new ArgumentNullException(nameof(district));
            this.inner=inner??throw new ArgumentNullException(nameof(inner));
            if(homes!=null)
            {
                foreach(var home in homes)Add(home);
                return;
            }
            foreach(var room in district.Rooms)
            {
                float nx=room.NormalX,nz=room.NormalZ,tx=-nz,tz=nx;
                float u=room.Width/2-1.25f;
                foreach(var (side,depth) in new[]{(1f,2.1f),(-1f,2.1f),(1f,5.8f),(-1f,5.8f)})
                {
                    var p=new SpatialPoint(room.DoorX+tx*side*u-nx*depth,room.DoorZ+tz*side*u-nz*depth,0);
                    if(Free(p)){Add(p);break;}
                }
            }
        }
        private static SpatialBox Shape(SpatialPoint p,float radius,float height)=>
            new SpatialBox(new SpatialPoint(p.X,p.Z,p.Height+height/2),new SpatialPoint(radius*2,radius*2,height));
        private bool Free(SpatialPoint p)
        {
            if(!p.Finite||Math.Abs(p.Height)>.001f||
               !district.Map.Bounds.Contains(new SpatialPoint(p.X-Radius,p.Z-Radius,p.Height))||
               !district.Map.Bounds.Contains(new SpatialPoint(p.X+Radius,p.Z+Radius,p.Height+Height)))return false;
            foreach(var box in district.Boxes)
                if(SpatialBlockoutWorld.Segment(p,p,box,Radius,Height))return false;
            foreach(var basket in baskets)
                if(SpatialBlockoutWorld.Segment(p,p,Shape(basket.Position,Radius,Height),Radius,Height))return false;
            return true;
        }
        private void Add(SpatialPoint home)
        {
            if(baskets.Count>=40||!Free(home))throw new ArgumentException("Invalid basket placement.");
            baskets.Add(new Basket{Id=10000+baskets.Count,Home=home,Position=home});
        }
        public VerticalMovable[] Snapshot()=>baskets.Select(b=>
            new VerticalMovable(b.Id,MovableKind.Basket,MovableState.Resting,b.Position,b.Home,0,int.MaxValue)).ToArray();
        private bool BodyClear(SpatialPoint from,SpatialPoint to)
        {
            foreach(var b in baskets)
                if(SpatialBlockoutWorld.Segment(from,to,Shape(b.Position,Radius,Height),SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))return false;
            return true;
        }
        public bool Register(int entity,SpatialPoint position)
        {
            if(!BodyClear(position,position)||!inner.Register(entity,position))return false;
            bodies.Add(entity,position);return true;
        }
        public bool TryPlace(int entity,SpatialPoint position)
        {
            if(!BodyClear(position,position)||!inner.TryPlace(entity,position))return false;
            bodies[entity]=position;return true;
        }
        public bool HasSupport(int entity,SpatialPoint point)=>inner.HasSupport(entity,point);
        public void SetVisible(int entity,bool visible)
        {
            inner.SetVisible(entity,visible);
            if(visible)hidden.Remove(entity);else hidden.Add(entity);
        }
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)
        {
            if(!bodies.TryGetValue(entity,out var actual)||!actual.Equals(from)||hidden.Contains(entity))return false;
            Basket? contact=null;
            foreach(var b in baskets)
            {
                if(!SpatialBlockoutWorld.Segment(from,to,Shape(b.Position,Radius,Height),SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))continue;
                if(contact!=null)return false;
                contact=b;
            }
            SpatialPoint next=default;
            if(contact!=null)
            {
                float dx=to.X-from.X,dz=to.Z-from.Z;
                // Only a short grounded step can push a basket. Traversals and
                // falls never move furniture.
                if(Math.Abs(from.Height)>.001f||Math.Abs(to.Height)>.001f||dx*dx+dz*dz>.25f*.25f||
                   dx*(contact.Position.X-from.X)+dz*(contact.Position.Z-from.Z)<=0)return false;
                next=new SpatialPoint(contact.Position.X+dx,contact.Position.Z+dz,0);
                if(!inner.HasSupport(entity,next))return false;
                foreach(var box in district.Boxes)
                    if(SpatialBlockoutWorld.Segment(contact.Position,next,box,Radius,Height))return false;
                foreach(var b in baskets)
                    if(b!=contact&&SpatialBlockoutWorld.Segment(contact.Position,next,Shape(b.Position,Radius,Height),Radius,Height))return false;
                foreach(var other in bodies)
                    if(other.Key!=entity&&!hidden.Contains(other.Key)&&SpatialBlockoutWorld.Segment(contact.Position,next,
                        Shape(other.Value,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height),Radius,Height))return false;
                if(SpatialBlockoutWorld.Segment(from,to,Shape(next,Radius,Height),SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))return false;
            }
            if(!inner.TrySweep(entity,from,to))return false;
            if(contact!=null)contact.Position=next;
            bodies[entity]=to;return true;
        }
        public bool ClearLine(int actor,int candidate,SpatialPoint from,SpatialPoint to)
        {
            foreach(var b in baskets)
                if(SpatialBlockoutWorld.Segment(from,to,Shape(b.Position,Radius,Height),0,0))return false;
            return inner.ClearLine(actor,candidate,from,to);
        }
    }
}
