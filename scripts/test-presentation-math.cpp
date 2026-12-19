// Portable checks for the same presentation math used by the Unreal client.
#include "../src/unreal/Source/Maskyr/Public/MaskyrPresentationMath.h"
#include <cassert>
#include <cmath>
#include <limits>
int main()
{
    using namespace MaskyrPresentationMath;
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
