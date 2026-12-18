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
