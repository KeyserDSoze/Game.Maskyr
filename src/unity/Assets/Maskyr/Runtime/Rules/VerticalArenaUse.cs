#nullable enable
using System;
using System.Linq;

namespace Maskyr.Rules
{
    // Doing what one looks at from a few steps away (#354): the body walks to where the hand would
    // reach it, turns to it and does it. Pushing elsewhere or pressing anything else takes over.
    public sealed partial class VerticalPracticeArena
    {
        // How far a body goes by itself, how long it may take, how long a key already held is forgiven
        // for pointing elsewhere, and how long it tries against something in the way.
        public const float UseReach=3.5f;
        private const int UseLimit=150,UseGrace=10,UseBlocked=20;
        // How far before a thing on a wall the body squares up to it, if the straight line is taken.
        private const float UseBefore=1.6f;

        private sealed class Approach
        {
            public VerticalUse Use;
            public int Target,Until,Since,Step,Blocked;
            public SpatialPoint[] Way=Array.Empty<SpatialPoint>();
            public float FaceX,FaceZ;
            // Done as soon as it can be, rather than from the spot the body walks to.
            public bool Eager;
        }

        private static float Clamped(float value,float least,float most)=>Math.Max(least,Math.Min(most,value));

        private Approach? Plan(Body b,VerticalUse use,int target)
        {
            var p=b.Motion.Position;
            switch(use)
            {
                case VerticalUse.Door:
                case VerticalUse.DoorThrough:
                {
                    if(target>doors.All.Count)return null;
                    var door=doors[target];
                    if(door.IsHatch)
                        // A hatch is worked from anywhere beside it.
                        return Route(p,new SpatialPoint(door.X,door.Z,p.Height),null,0,0,true);
                    if(Math.Abs(p.Height-door.Floor)>.5f||door.StandsOpen&&!Locked(door))return null;
                    float side=door.Outward(p)<0?-1:1,half=Math.Max(0,door.Width/2-.45f),along=Clamped(door.Along(p),-half,half);
                    return Route(p,door.At(along,side*.9f),door.At(along,side*UseBefore),-side*door.NormalX,-side*door.NormalZ);
                }
                case VerticalUse.Window:
                case VerticalUse.WindowThrough:
                case VerticalUse.WindowLeap:
                {
                    if(target>district.Windows.Count)return null;
                    var w=district.Windows[target-1];
                    if(!w.Facade||Math.Abs(p.Height-w.Floor)>.3f||w.Outward(p)>=0)return null;
                    float along=Clamped(w.Along(p),-.35f,.35f);
                    return Route(p,w.At(along,-WindowStand,0),w.At(along,-UseBefore,0),w.NormalX,w.NormalZ);
                }
                case VerticalUse.Rim:
                {
                    if(target>district.HangEdges.Count)return null;
                    var edge=district.HangEdges[target-1];
                    if(edge.Surface==0||Math.Abs(edge.A.Height-p.Height)>.05f||edge.OutFrom(p)>.1f)return null;
                    float margin=Math.Min(.2f,edge.Length/2),at=Clamped(edge.Project(p),margin,edge.Length-margin);
                    return Route(p,edge.TopAt(at,.5f),edge.TopAt(at,UseBefore),edge.OutwardX,edge.OutwardZ,true);
                }
                case VerticalUse.Hold:
                {
                    if(target>district.HangEdges.Count)return null;
                    var edge=district.HangEdges[target-1];
                    float rise=edge.A.Height-p.Height;
                    if(edge.Surface!=0||rise<2||rise>3.6f||edge.OutFrom(p)<.2f)return null;
                    float margin=Math.Min(.2f,edge.Length/2),at=Clamped(edge.Project(p),margin,edge.Length-margin);
                    var hang=edge.HangAt(at);
                    SpatialPoint Out(float far)=>new SpatialPoint(hang.X+edge.OutwardX*far,hang.Z+edge.OutwardZ*far,p.Height);
                    return Route(p,Out(.25f),Out(UseBefore-HangEdge.Out),-edge.OutwardX,-edge.OutwardZ);
                }
                case VerticalUse.Pulley:
                {
                    var pulley=district.Pulleys.FirstOrDefault(x=>x.Id==target);
                    return pulley==null?null:Route(p,pulley.Ride.Entry,null,-pulley.OutwardX,-pulley.OutwardZ,true);
                }
                case VerticalUse.Thing:
                {
                    if(movables?.Resting(target) is not {} thing||movables.Carrying(b.Id)||
                       Math.Abs(thing.Height-p.Height)>VerticalMovables.PickupHeight)return null;
                    float dx=thing.X-p.X,dz=thing.Z-p.Z,far=(float)Math.Sqrt(dx*dx+dz*dz);
                    float fx=far>.01f?dx/far:b.FacingX,fz=far>.01f?dz/far:b.FacingZ;
                    var stand=far<=.9f?p:new SpatialPoint(thing.X-fx*.8f,thing.Z-fz*.8f,p.Height);
                    return Route(p,stand,null,fx,fz);
                }
                default:return null;
            }
        }
        // Straight there, or square to it first; nothing if it is too far or walled off.
        private Approach? Route(SpatialPoint from,SpatialPoint stand,SpatialPoint? before,float faceX,float faceZ,bool eager=false)
        {
            var goal=new SpatialPoint(stand.X,stand.Z,from.Height);
            if(from.Distance(goal)>UseReach)return null;
            SpatialPoint[] way;
            if(district.ClearForBody(from,goal))way=new[]{goal};
            else
            {
                if(before is not {} square)return null;
                var first=new SpatialPoint(square.X,square.Z,from.Height);
                if(!district.ClearForBody(from,first)||!district.ClearForBody(first,goal))return null;
                way=new[]{first,goal};
            }
            return new Approach{Way=way,FaceX=faceX,FaceZ=faceZ,Eager=eager};
        }
        // Does it, if the hand reaches it from where the body is and as it is turned.
        private bool Perform(Body b,Approach a)
        {
            switch(a.Use)
            {
                case VerticalUse.Door:
                case VerticalUse.DoorThrough:
                {
                    var door=doors[a.Target];
                    var reached=door.IsHatch?HatchAtHand(b):DoorAtHand(b);
                    if(reached is not {} found||found.Id!=a.Target)return false;
                    if(door.IsHatch)TryHatch(b,a.Use==VerticalUse.DoorThrough);
                    else if(a.Use==VerticalUse.Door)TryDoorToggle(b);
                    else TryPass(b);
                    return true;
                }
                case VerticalUse.Window:
                case VerticalUse.WindowThrough:
                case VerticalUse.WindowLeap:
                    if(WindowAtHand(b,out _) is not {} window||window.Id!=a.Target)return false;
                    if(a.Use==VerticalUse.Window)TryWindowToggle(b);
                    else if(a.Use==VerticalUse.WindowThrough)TryWindowPass(b);
                    else TryWindowJump(b);
                    return true;
                case VerticalUse.Rim:return b.Motion.TryHangDown(0,0,a.FaceX,a.FaceZ);
                case VerticalUse.Hold:return b.Motion.TryReachUp(a.FaceX,a.FaceZ);
                case VerticalUse.Pulley:return TryPulley(b);
                case VerticalUse.Thing:return movables!.TryPickUp(b.Id,b.Motion.Position,b.FacingX,b.FacingZ,Tick);
                default:return false;
            }
        }
        private void StartUse(Body b,Input input)
        {
            var use=(VerticalUse)input.Link;int target=input.Target;
            input.Action=VerticalAction.None;b.Approach=null;
            if(Plan(b,use,target) is not {} approach)return;
            approach.Use=use;approach.Target=target;approach.Since=Tick;approach.Until=Tick+UseLimit;
            // Already at hand: no walking.
            var (fx,fz)=(b.FacingX,b.FacingZ);
            if(approach.FaceX!=0||approach.FaceZ!=0){b.FacingX=approach.FaceX;b.FacingZ=approach.FaceZ;}
            b.Motion.Halt();
            if(Perform(b,approach))return;
            b.FacingX=fx;b.FacingZ=fz;
            b.Approach=approach;
        }
        // One tick of the way there. False hands the body back to its player's command.
        private bool StepUse(Body b,Input input)
        {
            var a=b.Approach!;
            var p=b.Motion.Position;
            var goal=a.Way[a.Step];
            float dx=goal.X-p.X,dz=goal.Z-p.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
            float push=(float)Math.Sqrt(input.X*input.X+input.Z*input.Z);
            bool away=Tick-a.Since>UseGrace&&push>.5f&&length>.25f&&input.X*dx+input.Z*dz<.35f*push*length;
            if(away||Tick>a.Until||input.Action!=VerticalAction.None){b.Approach=null;return false;}
            if(a.Eager&&Perform(b,a)){b.Approach=null;return true;}
            if(length<=.05f)
            {
                if(a.Step+1<a.Way.Length){a.Step++;return true;}
                b.Approach=null;
                if(a.FaceX!=0||a.FaceZ!=0){b.FacingX=a.FaceX;b.FacingZ=a.FaceZ;}
                Perform(b,a);
                return true;
            }
            bool run=input.Run||length>1.6f;
            float step=(run?TraversalBody.RunSpeed:TraversalBody.WalkSpeed)*b.Motion.SpeedScale/AuthoritativeArena.TickRate;
            float scale=Math.Min(1,length/step)/length;
            if(b.Motion.TryWalk(dx*scale,dz*scale,run)){b.Motion.CrossWalkway();a.Blocked=0;}
            else if(++a.Blocked>=UseBlocked)b.Approach=null;
            return true;
        }
    }
}
