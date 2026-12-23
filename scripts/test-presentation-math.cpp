// Portable checks for the same presentation math used by the Unreal client.
#include "../src/unreal/Source/Maskyr/Public/MaskyrPresentationMath.h"
#include <algorithm>
#include <cassert>
#include <cmath>
#include <limits>
int main()
{
    using namespace MaskyrPresentationMath;
    assert(ClimbRate(0.f,0.f)==0.f);
    assert(ClimbRate(1.8f,0.f)>.84f&&ClimbRate(1.8f,0.f)<.86f);
    assert(ClimbRate(0.f,2.f)>0.f); // the final mantle moves horizontally
    assert(ClimbRate(3.f,0.f)>ClimbRate(1.f,0.f));
    assert(ClimbRate(100.f,100.f)<=1.5f);
    assert(ClimbRate(-1.f,2.f)==0.f);
    assert(ClimbRate(NAN,1.f)==0.f);
    // Stairs and jumps must follow the authored segment in the observed
    // direction. A stationary sample can retain an existing match.
    assert(TraversalSegmentMatches(1.,0.,1.,0.,0.,0.,2.,0.,2.,1.,0.,1.,false,false));
    assert(!TraversalSegmentMatches(1.,0.,1.,0.,0.,0.,2.,0.,2.,-1.,0.,-1.,false,false));
    assert(!TraversalSegmentMatches(1.,1.,1.,0.,0.,0.,2.,0.,2.,1.,0.,1.,false,false));
    assert(TraversalSegmentMatches(1.,0.,1.,0.,0.,0.,2.,0.,2.,0.,0.,0.,true,true));
    assert(!TraversalSegmentMatches(1.,0.,1.,0.,0.,0.,2.,0.,2.,0.,0.,0.,true,false));
    assert(!TraversalSegmentMatches(NAN,0.,1.,0.,0.,0.,2.,0.,2.,1.,0.,1.,false,false));
    assert(IdleWeight(0.f)==1.f);
    assert(IdleWeight(1.2f)==0.f);
    assert(IdleWeight(.3f)>IdleWeight(.8f));
    assert(IdleWeight(std::numeric_limits<float>::quiet_NaN())==1.f);
    // Sampling uses server snapshots, so render frames cannot interrupt cadence.
    assert(HorizontalSampleSpeed(1.,0.,.2)==5.f);
    assert(HorizontalSampleSpeed(3.,4.,.5)==5.f);
    assert(HorizontalSampleSpeed(1.,0.,0.)==0.f);
    assert(HorizontalSampleSpeed(std::numeric_limits<double>::quiet_NaN(),0.,.1)==0.f);
    assert(SnapshotSpeedAtAge(4.f,.02f,1.f/30.f)==4.f);
    assert(SnapshotSpeedAtAge(4.f,.10f,1.f/30.f)==4.f);
    assert(SnapshotSpeedAtAge(4.f,.30f,1.f/30.f)==0.f);
    assert(SnapshotSpeedAtAge(4.f,.19333333f,1.f/30.f)>1.99f);
    assert(SnapshotSpeedAtAge(4.f,.19333333f,1.f/30.f)<2.01f);
    assert(HorizontalSampleSpeed(100.,100.,.01)==5.f);
    assert(BlendDuration(0)==0.f&&BlendDuration(-3)==0.f);
    {
        // A 5 m/s body, 30 Hz snapshots arriving up to 12 ms early or late, 120 Hz frames:
        // every frame advances, and never falls more than a quarter of a metre behind.
        const double Jitter[]={0.,.012,-.008,.010,-.012,.004,-.003,.012,-.012,0.};
        double Position=0.,Start=0.,Target=0.,Elapsed=0.,Duration=0.;
        int Next=1;
        for(int Frame=1;Frame<=600;++Frame)
        {
            const double Now=Frame/120.,Before=Position;
            if(Now>=Next/30.+Jitter[Next%10])
            {Start=Position;Target=5.*Next/30.;Elapsed=0.;Duration=BlendDuration(1);++Next;}
            Elapsed=std::min(Duration,Elapsed+1./120.);
            Position=Duration>0.?Start+(Target-Start)*Elapsed/Duration:Target;
            if(Frame>60)
            {
                assert(Position-Before>.015);
                assert(5.*Now-Position<.35);
            }
        }
    }
    assert(SnapshotSpeedAtAge(10.f,0.f,.1f)==5.f);
    assert(SnapshotSpeedAtAge(4.f,-.1f,.1f)==0.f);
    assert(SnapshotSpeedAtAge(0.f,0.f,1.f/30.f)==0.f);
    assert(SnapshotSpeedAtAge(4.f,std::numeric_limits<float>::quiet_NaN(),.1f)==0.f);
    assert(PointSegmentDistanceSquared(1.,.2,0.,0.,0.,0.,2.,0.,0.)<.041);
    assert(PointSegmentDistanceSquared(3.,0.,0.,0.,0.,0.,2.,0.,0.)==1.);
    assert(PointSegmentDistanceSquared(1.,0.,3.,0.,0.,0.,2.,0.,0.)==9.);
    assert(PointSegmentDistanceSquared(1.,0.,0.,0.,0.,0.,0.,0.,0.)==1.);
    assert(!std::isfinite(PointSegmentDistanceSquared(NAN,0.,0.,0.,0.,0.,1.,0.,0.)));
    assert(DirectionAlignment(1.,0.,0.,2.,0.,0.)>.99);
    assert(DirectionAlignment(0.,0.,1.,2.,0.,0.)==0.);
    assert(DirectionAlignment(1.,0.,0.,-2.,0.,0.)<-.99);
    assert(DirectionAlignment(0.,0.,0.,2.,0.,0.)==0.);
    assert(DirectionAlignment(NAN,0.,0.,2.,0.,0.)==0.);
    {
        OrbitIntent Orbit;
        assert(Orbit.BeginFrame(true,.016));
        Orbit.MouseInput(30.,0.);
        assert(Orbit.FreeLook&&Orbit.Held&&!Orbit.CanAssist());
        assert(!Orbit.BeginFrame(false,.016));
        Orbit.MouseInput(10.,0.);
        assert(!Orbit.FreeLook&&!Orbit.CanAssist());
        Orbit.BeginFrame(false,.7);
        assert(Orbit.CanAssist());
        Orbit.BeginFrame(true,.016);
        Orbit.BeginFrame(false,.016);
        Orbit.MouseInput(0.,2.);
        assert(Orbit.FreeLook&&!Orbit.CanAssist());
        Orbit.MouseInput(NAN,0.);
        Orbit.BeginFrame(false,NAN);
        assert(!Orbit.CanAssist());
    }
    {
        HeadingMotion Slow,Fast;
        Slow.Reset(170.);Fast.Reset(170.);
        for(int I=0;I<30;++I)Slow.Step(-100.,5.,1./30.);
        for(int I=0;I<120;++I)Fast.Step(-100.,5.,1./120.);
        assert(std::abs(std::remainder(Slow.Yaw-Fast.Yaw,360.))<1e-6);
        assert(std::abs(std::remainder(Slow.Yaw+100.,360.))<.1);
        assert(std::abs(Slow.Rate)<=400.);
        HeadingMotion Turn;Turn.Reset(0.);
        Turn.Step(120.,2.,1./60.);
        assert(Turn.Yaw>0.&&Turn.Rate>0.&&Turn.Rate<=34.);
        const double Before=Turn.Rate;
        Turn.Step(-120.,2.,1./60.);
        assert(Turn.Rate<Before&&Turn.Rate>=0.);
        for(int I=0;I<120;++I)Turn.Step(-120.,2.,1./60.);
        assert(std::abs(std::remainder(Turn.Yaw+120.,360.))<.1);
        assert(std::abs(Turn.Rate)<.1);
        const double Yaw=Turn.Yaw;
        Turn.Step(NAN,0.,.1);Turn.Step(10.,0.,NAN);
        assert(Turn.Yaw==Yaw);
    }
    {
        ShoulderRecovery Camera;
        Camera.Update(.25,.95,.05);
        assert(!Camera.Alternate&&Camera.Scale==1.);
        for(int I=0;I<12;++I)Camera.Update(.25,.95,1./60.);
        assert(Camera.Alternate&&Camera.Scale<1.&&Camera.Scale>=-1.);
        for(int I=0;I<60;++I)Camera.Update(.25,.95,1./60.);
        assert(Camera.Scale<-.95);
        for(int I=0;I<15;++I)Camera.Update(.95,.95,1./60.);
        assert(Camera.Alternate);
        for(int I=0;I<60;++I)Camera.Update(.95,.95,1./60.);
        assert(!Camera.Alternate&&Camera.Scale>.95);
        const double Scale=Camera.Scale;
        Camera.Update(NAN,.9,.1);Camera.Update(.1,.9,NAN);
        assert(Camera.Scale==Scale);
        Camera.Reset();assert(Camera.Scale==1.&&!Camera.Alternate);
    }
    const auto Return=[](double Angle,double Target,double Dt)
    {
        const double Delta=std::remainder(Target-Angle,360.);
        return Angle+Delta*DampingAlpha(18.,Dt);
    };
    double A=170.,B=170.;
    for(int I=0;I<30;++I)A=Return(A,-170.,1./30.);
    for(int I=0;I<120;++I)B=Return(B,-170.,1./120.);
    assert(std::abs(std::remainder(A-B,360.))<1e-8);
    assert(std::abs(std::remainder(A+170.,360.))<1e-5);
    assert(DampingAlpha(18.,0.)==0.);
    assert(DampingAlpha(18.,std::numeric_limits<double>::quiet_NaN())==0.);
    assert(DampingAlpha(18.,-1.)==0.);
}
