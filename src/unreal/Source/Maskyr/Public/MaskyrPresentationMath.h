#pragma once
#include <algorithm>
#include <cmath>
#include <limits>

// Platform-independent presentation curves. No simulation state is modified.
namespace MaskyrPresentationMath
{
    // Scale the climb cycle by vertical travel. A smaller horizontal term
    // keeps the final mantle moving after the body reaches ledge height.
    inline float ClimbRate(float UpMetresPerSecond,float HorizontalMetresPerSecond)
    {
        if(!std::isfinite(UpMetresPerSecond)||!std::isfinite(HorizontalMetresPerSecond)||
           UpMetresPerSecond<0.f||HorizontalMetresPerSecond<0.f)return 0.f;
        const float Travel=std::hypot(std::min(UpMetresPerSecond,10.f),
            .45f*std::min(HorizontalMetresPerSecond,10.f));
        return std::clamp(.85f*Travel/1.8f,0.f,1.5f);
    }
    inline float IdleWeight(float Speed)
    {
        if(!std::isfinite(Speed))return 1.f;
        const float T=std::clamp(Speed/1.15f,0.f,1.f);
        return 1.f-T*T*(3.f-2.f*T);
    }
    inline double DirectionAlignment(double X,double Y,double Z,double EX,double EY,double EZ)
    {
        if(!std::isfinite(X)||!std::isfinite(Y)||!std::isfinite(Z)||
           !std::isfinite(EX)||!std::isfinite(EY)||!std::isfinite(EZ))return 0.;
        const double A=std::sqrt(X*X+Y*Y+Z*Z),B=std::sqrt(EX*EX+EY*EY+EZ*EZ);
        return A>1e-6&&B>1e-6?std::clamp((X*EX+Y*EY+Z*EZ)/(A*B),-1.,1.):0.;
    }
    inline double PointSegmentDistanceSquared(double X,double Y,double Z,
        double AX,double AY,double AZ,double BX,double BY,double BZ)
    {
        if(!std::isfinite(X)||!std::isfinite(Y)||!std::isfinite(Z)||
           !std::isfinite(AX)||!std::isfinite(AY)||!std::isfinite(AZ)||
           !std::isfinite(BX)||!std::isfinite(BY)||!std::isfinite(BZ))
            return std::numeric_limits<double>::infinity();
        const double DX=BX-AX,DY=BY-AY,DZ=BZ-AZ,Length=DX*DX+DY*DY+DZ*DZ;
        const double T=Length>1e-12?std::clamp(((X-AX)*DX+(Y-AY)*DY+(Z-AZ)*DZ)/Length,0.,1.):0.;
        const double RX=X-AX-T*DX,RY=Y-AY-T*DY,RZ=Z-AZ-T*DZ;
        return RX*RX+RY*RY+RZ*RZ;
    }
    // Match public motion to a route segment. Holding samples retain a
    // previous match only while they remain close to the segment.
    inline bool TraversalSegmentMatches(double X,double Y,double Z,
        double AX,double AY,double AZ,double BX,double BY,double BZ,
        double DX,double DY,double DZ,bool Holding,bool WasMatched,bool Bidirectional=false)
    {
        if(!std::isfinite(DX)||!std::isfinite(DY)||!std::isfinite(DZ)||
           PointSegmentDistanceSquared(X,Y,Z,AX,AY,AZ,BX,BY,BZ)>.55*.55)return false;
        if(Holding)return WasMatched;
        const double Alignment=DirectionAlignment(DX,DY,DZ,BX-AX,BY-AY,BZ-AZ);
        return (Bidirectional?std::abs(Alignment):Alignment)>=.55;
    }
    // Blend a little longer than the snapshot spacing: a late snapshot then finds
    // the body still moving instead of parked on the previous position.
    inline float BlendDuration(int Ticks)
    {return Ticks>0?Ticks/30.f+.025f:0.f;}
    // Horizontal metres per second from two authoritative samples.
    inline float HorizontalSampleSpeed(double Dx,double Dy,double Seconds)
    {
        if(!std::isfinite(Dx)||!std::isfinite(Dy)||!std::isfinite(Seconds)||Seconds<=0.)return 0.f;
        return static_cast<float>(std::clamp(std::hypot(Dx,Dy)/Seconds,0.,5.));
    }
    // Hold cadence across the render interpolation boundary, then fade if
    // snapshots stop arriving. A new stationary sample stops it immediately.
    inline float SnapshotSpeedAtAge(float Speed,float Age,float Interval)
    {
        if(!std::isfinite(Speed)||!std::isfinite(Age)||!std::isfinite(Interval)||
           Speed<=0.f||Age<0.f||Interval<=0.f)return 0.f;
        const float T=std::clamp((Age-Interval-.10f)/.12f,0.f,1.f);
        return std::clamp(Speed,0.f,5.f)*(1.f-T*T*(3.f-2.f*T));
    }
    // Relative to the user's chosen shoulder. Clearance is a swept fraction.
    struct ShoulderRecovery
    {
        double Scale=1.,BlockedTime=0.,ClearTime=0.;
        bool Alternate=false;
        void Reset(){Scale=1.;BlockedTime=ClearTime=0.;Alternate=false;}
        bool NeedsAlternate(double Preferred)const
        {return Alternate||Scale!=1.||(std::isfinite(Preferred)&&Preferred<.75);}
        void Update(double Preferred,double Other,double Seconds)
        {
            if(!std::isfinite(Preferred)||!std::isfinite(Other)||!std::isfinite(Seconds)||Seconds<=0.)return;
            const double Dt=std::min(Seconds,.1);
            Preferred=std::clamp(Preferred,0.,1.);Other=std::clamp(Other,0.,1.);
            if(!Alternate)
            {
                BlockedTime=Preferred<.75&&Other>Preferred+.18?BlockedTime+Dt:0.;
                if(BlockedTime>=.18){Alternate=true;BlockedTime=0.;}
            }
            else
            {
                ClearTime=Preferred>.88||Other<Preferred+.05?ClearTime+Dt:0.;
                if(ClearTime>=.45){Alternate=false;ClearTime=0.;}
            }
            const double Goal=Alternate?-1.:1.;
            Scale+=(Goal-Scale)*(-std::expm1(-9.*Dt));
            if(std::abs(Scale-Goal)<.001)Scale=Goal;
        }
    };
    // Persistent yaw response for rendered bodies. It never changes simulation facing.
    struct HeadingMotion
    {
        double Yaw=0.,Rate=0.;
        void Reset(double Heading)
        {
            Yaw=std::isfinite(Heading)?std::remainder(Heading,360.):0.;Rate=0.;
        }
        double Step(double Target,double Speed,double Seconds)
        {
            if(!std::isfinite(Target)||!std::isfinite(Speed)||!std::isfinite(Seconds)||Seconds<=0.)return Yaw;
            const double Pace=std::clamp(Speed/5.,0.,1.);
            const double Limit=620.-220.*Pace,Acceleration=2000.-400.*Pace;
            // Small integration steps keep braking consistent across render rates.
            const double Time=std::min(Seconds,.1);
            const int Steps=static_cast<int>(std::ceil(Time*120.));
            const double Dt=Time/Steps;
            for(int I=0;I<Steps;++I)
            {
                const double Delta=std::remainder(Target-Yaw,360.);
                if(std::abs(Delta)<.01){Yaw=std::remainder(Target,360.);Rate=0.;break;}
                const double Desired=std::copysign(std::min(Limit,std::sqrt(2.*Acceleration*std::abs(Delta))),Delta);
                Rate+=std::clamp(Desired-Rate,-Acceleration*Dt,Acceleration*Dt);
                const double Travel=Rate*Dt;
                if(Travel*Delta>0.&&std::abs(Travel)>=std::abs(Delta))
                {Yaw=std::remainder(Target,360.);Rate=0.;break;}
                Yaw=std::remainder(Yaw+Travel,360.);
            }
            return Yaw;
        }
    };
    // Tracks manual orbit ownership independently of the camera transform.
    struct OrbitIntent
    {
        bool FreeLook=false,Held=false;
        double ManualRemaining=0.;
        bool BeginFrame(bool bHeld,double Seconds)
        {
            if(std::isfinite(Seconds)&&Seconds>0.)ManualRemaining=std::max(0.,ManualRemaining-Seconds);
            const bool Started=bHeld&&!Held;
            Held=bHeld;
            if(Started)FreeLook=true;
            return Started;
        }
        void MouseInput(double X,double Y)
        {
            if(!std::isfinite(X)||!std::isfinite(Y)||(X==0.&&Y==0.))return;
            ManualRemaining=.65;
            if(X!=0.&&FreeLook&&!Held)FreeLook=false;
        }
        bool CanAssist() const{return !FreeLook&&ManualRemaining<=0.;}
        void Reset(){FreeLook=Held=false;ManualRemaining=0.;}
    };
    inline double DampingAlpha(double Rate,double Seconds)
    {
        if(!std::isfinite(Rate)||!std::isfinite(Seconds)||Rate<=0.||Seconds<=0.)return 0.;
        return -std::expm1(-Rate*Seconds);
    }
}

