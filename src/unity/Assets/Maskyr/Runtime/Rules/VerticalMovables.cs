using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public enum MovableKind {Crate,Barrel,Jug,Basket}
    public enum MovableState {Resting,Carried,Flying,Broken}
    public readonly struct VerticalMovableSpawn
    {
        public readonly MovableKind Kind;
        public readonly float X,Z;
        public VerticalMovableSpawn(MovableKind kind,float x,float z){Kind=kind;X=x;Z=z;}
    }
    public readonly struct VerticalMovable
    {
        public readonly int Id,Holder,Health;
        public readonly MovableKind Kind;
        public readonly MovableState State;
        public readonly SpatialPoint Position,Home;
        public VerticalMovable(int id,MovableKind kind,MovableState state,SpatialPoint position,SpatialPoint home,int holder,int health)
        {Id=id;Kind=kind;State=state;Position=position;Home=home;Holder=holder;Health=health;}
    }
    public readonly struct MovableBreak
    {
        public readonly MovableKind Kind;
        public readonly SpatialPoint Position;
        public MovableBreak(MovableKind kind,SpatialPoint position){Kind=kind;Position=position;}
    }

    // Loose objects: picked up, carried, dropped, thrown and smashed. They are public world state and never collide with
    // bodies, so they cannot trap anyone. Townsfolk carry them too, so that having one in hand tells nothing.
    public sealed class VerticalMovables
    {
        public const float PickupReach=1.5f,PickupHeight=.8f,SmashReach=1.7f,CarryAhead=.7f,CarryHeight=1f,DropAhead=.8f,
            ThrowSpeed=9f,ThrowLift=2.6f,Gravity=9.81f;
        public const int RespawnTicks=600,MaxFlightTicks=90,ThrowDamage=1,SmashDamage=1;
        private sealed class Item
        {
            public int Id,Holder,Health,RespawnAt;
            public MovableKind Kind;
            public MovableState State;
            public SpatialPoint Position,Home;
            public float VelocityX,VelocityZ,VelocityY;
            public int FlightTicks;
        }
        private readonly List<Item> items=new();
        private readonly Func<SpatialPoint,SpatialPoint,bool> clear;
        private readonly Func<float,float,float,float> support;
        private readonly List<MovableBreak> breaks=new();
        // clear: whether a segment is free of solids. support: highest walkable top at (x,z) not above the given height, or NaN.
        public VerticalMovables(IEnumerable<VerticalMovableSpawn> spawns,Func<SpatialPoint,SpatialPoint,bool> clear,Func<float,float,float,float> support)
        {
            this.clear=clear??throw new ArgumentNullException(nameof(clear));this.support=support??throw new ArgumentNullException(nameof(support));
            int id=1;
            foreach(var s in spawns??throw new ArgumentNullException(nameof(spawns)))
            {
                var home=new SpatialPoint(s.X,s.Z,0);
                items.Add(new Item{Id=id++,Kind=s.Kind,Position=home,Home=home,Health=MaxHealth(s.Kind)});
            }
        }
        public static int MaxHealth(MovableKind kind)=>kind switch{MovableKind.Jug=>1,MovableKind.Crate=>2,MovableKind.Barrel=>3,_=>int.MaxValue};
        public static float CarryScale(MovableKind kind)=>kind switch{MovableKind.Barrel=>.55f,MovableKind.Crate=>.6f,MovableKind.Basket=>.85f,_=>.9f};
        public int Count=>items.Count;
        public IReadOnlyList<VerticalMovable> Snapshot()=>items.Select(i=>new VerticalMovable(i.Id,i.Kind,i.State,i.Position,i.Home,i.Holder,i.Health)).ToArray();
        public bool Carrying(int holder)=>holder>0&&items.Any(i=>i.State==MovableState.Carried&&i.Holder==holder);
        public float SpeedScale(int holder)=>items.FirstOrDefault(i=>i.State==MovableState.Carried&&i.Holder==holder) is {} item?CarryScale(item.Kind):1f;
        // Where a thing lies, if it lies anywhere.
        public SpatialPoint? Resting(int id)=>id>0&&id<=items.Count&&items[id-1].State==MovableState.Resting?items[id-1].Position:(SpatialPoint?)null;
        // Puts a thing in free hands from wherever it is, for those who come into a match already loaded.
        public bool Give(int id,int holder,SpatialPoint at,float fx,float fz)
        {
            if(holder<=0||!Finite(at,fx,fz)||Resting(id)==null||Carrying(holder))return false;
            var item=items[id-1];var (ux,uz)=Unit(fx,fz);
            item.State=MovableState.Carried;item.Holder=holder;
            item.Position=new SpatialPoint(at.X+ux*CarryAhead,at.Z+uz*CarryAhead,at.Height+CarryHeight);return true;
        }
        public MovableBreak[] DrainBreaks(){var result=breaks.ToArray();breaks.Clear();return result;}

        private static bool Finite(SpatialPoint p,float fx,float fz)=>p.Finite&&float.IsFinite(fx)&&float.IsFinite(fz);
        private static (float X,float Z) Unit(float fx,float fz)
        {
            float length=MathF.Sqrt(fx*fx+fz*fz);
            return length<.001f?(0f,1f):(fx/length,fz/length);
        }
        public bool TryPickUp(int holder,SpatialPoint at,float fx,float fz,int tick)
        {
            if(holder<=0||!Finite(at,fx,fz)||Carrying(holder))return false;
            Item? best=null;float bestDistance=float.MaxValue;
            foreach(var i in items)
            {
                if(i.State!=MovableState.Resting||Math.Abs(i.Position.Height-at.Height)>PickupHeight)continue;
                float d=MathF.Sqrt((i.Position.X-at.X)*(i.Position.X-at.X)+(i.Position.Z-at.Z)*(i.Position.Z-at.Z));
                if(d<=PickupReach&&d<bestDistance){best=i;bestDistance=d;}
            }
            if(best==null)return false;
            best.State=MovableState.Carried;best.Holder=holder;return true;
        }
        public bool Drop(int holder,SpatialPoint at,float fx,float fz)
        {
            var item=items.FirstOrDefault(i=>i.State==MovableState.Carried&&i.Holder==holder);
            if(item==null||!Finite(at,fx,fz))return false;
            var (ux,uz)=Unit(fx,fz);
            var spot=new SpatialPoint(at.X+ux*DropAhead,at.Z+uz*DropAhead,at.Height);
            if(!clear(new SpatialPoint(at.X,at.Z,at.Height+.5f),new SpatialPoint(spot.X,spot.Z,at.Height+.5f)))spot=at;
            Land(item,spot.X,spot.Z,at.Height+.6f);return true;
        }
        public bool Throw(int holder,SpatialPoint at,float fx,float fz,int tick)
        {
            var item=items.FirstOrDefault(i=>i.State==MovableState.Carried&&i.Holder==holder);
            if(item==null||!Finite(at,fx,fz))return false;
            var (ux,uz)=Unit(fx,fz);
            item.State=MovableState.Flying;item.Holder=0;item.FlightTicks=0;
            item.Position=new SpatialPoint(at.X+ux*CarryAhead,at.Z+uz*CarryAhead,at.Height+CarryHeight+.4f);
            item.VelocityX=ux*ThrowSpeed;item.VelocityZ=uz*ThrowSpeed;item.VelocityY=ThrowLift;return true;
        }
        // Blows land on resting objects in a short cone ahead; returns how many were hit.
        public int Smash(SpatialPoint at,float fx,float fz)
        {
            if(!Finite(at,fx,fz))return 0;
            var (ux,uz)=Unit(fx,fz);int hit=0;
            foreach(var i in items)
            {
                if(i.State!=MovableState.Resting||Math.Abs(i.Position.Height-at.Height)>PickupHeight)continue;
                float dx=i.Position.X-at.X,dz=i.Position.Z-at.Z,d=MathF.Sqrt(dx*dx+dz*dz);
                if(d>SmashReach||(d>.5f&&(dx*ux+dz*uz)/d<.5f))continue;
                hit++;Damage(i,SmashDamage);
            }
            return hit;
        }
        public void Step(int tick,Func<int,(SpatialPoint Position,float FacingX,float FacingZ)?> holderPose)
        {
            const float dt=1f/AuthoritativeArena.TickRate;
            foreach(var i in items)
            {
                switch(i.State)
                {
                    case MovableState.Carried:
                    {
                        var pose=holderPose(i.Holder);
                        if(pose==null||!Finite(pose.Value.Position,pose.Value.FacingX,pose.Value.FacingZ))
                        {Land(i,i.Position.X,i.Position.Z,i.Position.Height+.2f);break;}
                        var (ux,uz)=Unit(pose.Value.FacingX,pose.Value.FacingZ);var p=pose.Value.Position;
                        i.Position=new SpatialPoint(p.X+ux*CarryAhead,p.Z+uz*CarryAhead,p.Height+CarryHeight);
                        break;
                    }
                    case MovableState.Flying:
                    {
                        i.FlightTicks++;i.VelocityY-=Gravity*dt;
                        var next=new SpatialPoint(i.Position.X+i.VelocityX*dt,i.Position.Z+i.VelocityZ*dt,i.Position.Height+i.VelocityY*dt);
                        if(!clear(i.Position,next)){Impact(i,i.Position.X,i.Position.Z,i.Position.Height);break;}
                        float floor=support(next.X,next.Z,i.Position.Height+.1f);
                        if(float.IsNaN(floor)&&i.FlightTicks>=MaxFlightTicks)floor=i.Position.Height;
                        if(!float.IsNaN(floor)&&next.Height<=floor){Impact(i,next.X,next.Z,floor);break;}
                        if(i.FlightTicks>=MaxFlightTicks){Impact(i,i.Position.X,i.Position.Z,i.Position.Height);break;}
                        i.Position=next;
                        break;
                    }
                    case MovableState.Broken:
                        if(i.RespawnAt<0)i.RespawnAt=tick+RespawnTicks;
                        else if(tick>=i.RespawnAt)
                        {i.State=MovableState.Resting;i.Position=i.Home;i.Health=MaxHealth(i.Kind);}
                        break;
                }
            }
        }
        private void Impact(Item i,float x,float z,float height)
        {
            i.VelocityX=i.VelocityZ=i.VelocityY=0;
            // A hit on stone or the ground that leaves it whole settles it where it fell.
            Land(i,x,z,height+.2f);
            Damage(i,ThrowDamage);
        }
        private void Land(Item i,float x,float z,float fromHeight)
        {
            float floor=support(x,z,fromHeight);
            i.Position=new SpatialPoint(x,z,float.IsNaN(floor)?Math.Max(0,fromHeight-.6f):floor);
            i.State=MovableState.Resting;i.Holder=0;
        }
        private void Damage(Item i,int amount)
        {
            if(MaxHealth(i.Kind)==int.MaxValue)return;
            i.Health-=amount;
            if(i.Health>0)return;
            i.State=MovableState.Broken;i.Health=0;i.Holder=0;
            // The respawn clock starts at the next Step so it is relative to the arena tick.
            i.RespawnAt=-1;
            breaks.Add(new MovableBreak(i.Kind,i.Position));
        }
    }
}
