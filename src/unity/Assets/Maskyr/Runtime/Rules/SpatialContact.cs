using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // Public physical observation only. No actor/player/NPC classification.
    public readonly struct SpatialFigure
    {
        public readonly int Id;
        public readonly SpatialPoint Position;
        public readonly float FacingX,FacingZ;
        public readonly bool Visible;
        public SpatialFigure(int id,SpatialPoint position,float facingX,float facingZ,bool visible)
        {Id=id;Position=position;FacingX=facingX;FacingZ=facingZ;Visible=visible;}
    }
    public interface ISpatialSight
    {
        // Trusted native scene, including floors, walls, dynamic bodies and live effects.
        bool ClearLine(int actor,int candidate,SpatialPoint from,SpatialPoint to);
    }
    public static class SpatialContact
    {
        public const float Range=2,MaximumHeightDifference=.75f,MinimumAlignment=.5f;
        // About a hundred degrees to each side of where someone is looking.
        public const float SightAlignment=-.17f;
        private static bool Valid(SpatialFigure f)=>f.Id>0&&f.Visible&&f.Position.Finite&&
            f.FacingX>=-1&&f.FacingX<=1&&f.FacingZ>=-1&&f.FacingZ<=1&&
            f.FacingX*f.FacingX+f.FacingZ*f.FacingZ>.000001f;
        private static bool Geometry(SpatialFigure actor,SpatialFigure victim,out float dx,out float dz,out float distance)
        {
            dx=victim.Position.X-actor.Position.X;dz=victim.Position.Z-actor.Position.Z;
            distance=actor.Position.Distance(victim.Position);
            return Valid(actor)&&Valid(victim)&&actor.Id!=victim.Id&&distance>=.001f&&distance<=Range&&
                Math.Abs(actor.Position.Height-victim.Position.Height)<=MaximumHeightDifference&&dx*dx+dz*dz>=.000001f;
        }
        private static float Alignment(float dx,float dz,float fx,float fz)=>
            (float)Math.Max(-1,Math.Min(1,(dx*fx+dz*fz)/Math.Sqrt((dx*dx+dz*dz)*(fx*fx+fz*fz))));
        private static SpatialPoint Torso(SpatialPoint p)=>new SpatialPoint(p.X,p.Z,p.Height+1.2f);
        // Behind is geometric only; it does not guarantee success or reveal a role.
        public static bool FromBehind(SpatialFigure actor,SpatialFigure victim)=>
            Geometry(actor,victim,out float dx,out float dz,out _)&&Alignment(-dx,-dz,victim.FacingX,victim.FacingZ)<=-.5f;
        public static bool Sees(SpatialFigure viewer,SpatialFigure other)
        {
            float dx=other.Position.X-viewer.Position.X,dz=other.Position.Z-viewer.Position.Z;
            return dx*dx+dz*dz<.000001f||Alignment(dx,dz,viewer.FacingX,viewer.FacingZ)>=SightAlignment;
        }
        public static int? Choose(SpatialFigure actor,IEnumerable<SpatialFigure> candidates,ISpatialSight sight,int lockedId=0)
        {
            if(lockedId<0||!Valid(actor))return null;
            StrikeCandidate? best=null;
            foreach(var body in candidates)
            {
                if((lockedId!=0&&body.Id!=lockedId)||!Geometry(actor,body,out float dx,out float dz,out float distance))continue;
                var candidate=new StrikeCandidate(body.Id,distance,Alignment(dx,dz,actor.FacingX,actor.FacingZ),true);
                if(!StrikeSelection.IsEligible(candidate,Range,MinimumAlignment)||!StrikeSelection.IsBetter(candidate,best)||
                   !sight.ClearLine(actor.Id,body.Id,Torso(actor.Position),Torso(body.Position)))continue;
                best=candidate;
            }
            return best?.Key;
        }
    }

    // Intended ballistic arc, not a resolved position. The future 3D worker must sweep every
    // step and resolve support/landing, ceiling, ledge and fall contact before committing it.
    public readonly struct JumpArc
    {
        // A real jump is about a metre high and falls a little faster than it rises.
        public const float LaunchVelocity=4.8f,RiseGravity=10.5f,FallGravity=12f;
        public readonly SpatialPoint Origin;
        public readonly float VelocityX,VelocityZ;
        private readonly float launch;
        public JumpArc(SpatialPoint origin,float x,float z,float speed,float launchVelocity=LaunchVelocity)
        {
            launch=launchVelocity;
            if(!origin.Finite||!(x>=-1&&x<=1&&z>=-1&&z<=1&&speed>=0&&speed<=TraversalBody.RunSpeed))
                throw new ArgumentOutOfRangeException(nameof(speed));
            float length=(float)Math.Sqrt(x*x+z*z);
            if(length>1){x/=length;z/=length;}
            Origin=origin;VelocityX=x*speed;VelocityZ=z*speed;
        }
        public SpatialPoint AtTick(int elapsedTicks)
        {
            if(elapsedTicks<0||elapsedTicks>90)throw new ArgumentOutOfRangeException(nameof(elapsedTicks));
            float t=elapsedTicks/(float)AuthoritativeArena.TickRate;
            float apex=launch/RiseGravity,fall=t-apex;
            float height=fall<=0?launch*t-.5f*RiseGravity*t*t:.5f*launch*apex-.5f*FallGravity*fall*fall;
            return new SpatialPoint(Origin.X+VelocityX*t,Origin.Z+VelocityZ*t,Origin.Height+height);
        }
    }
}
