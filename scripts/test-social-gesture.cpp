#include "../src/unreal/Source/Maskyr/Public/MaskyrSocialGesture.h"
#include <cassert>
#include <cmath>
#include <limits>
using namespace MaskyrPresentationMath::SocialGesture;
int main()
{
    assert(Sample(1,0.,0.,false)==0.);
    assert(Sample(1,0.,1.,false)==Sample(1,0.,1.,false));
    assert(Sample(1,std::numeric_limits<double>::quiet_NaN(),1.,false)==0.);
    assert(Sample(1,2.,std::numeric_limits<double>::infinity(),false)==0.);
    assert(Attention(7,std::numeric_limits<double>::quiet_NaN())==0.);
    bool Glance=false,Away=false;
    for(int I=0;I<1000;++I)
    {
        const double A=Attention(7,I*.01);
        assert(A>=0.&&A<=1.);
        assert(std::abs(A-Attention(7,I*.01+.001))<.02);
        Glance|=A>.9;Away|=A<.2;
    }
    assert(Glance&&Away);
    bool Left=false,Right=false,Rest=false,WalkingReduced=false,Different=false;
    for(int I=0;I<3000;++I)
    {
        const double T=I*.01,Still=Sample(7,T,1.,false),Walk=Sample(7,T,1.,true);
        assert(std::abs(Still)<=1.&&std::abs(Walk)<=std::abs(Still)+1e-12);
        assert(std::abs(Walk)<=.45+1e-12);
        assert(std::abs(Still-Sample(7,T,.5,false)*2.)<1e-10);
        assert(std::abs(Still-Sample(7,T+.001,1.,false))<.02);
        Left|=Still<-.5;Right|=Still>.5;Rest|=Still==0.;
        WalkingReduced|=std::abs(Still)>.5&&std::abs(Walk)<std::abs(Still);
        Different|=std::abs(Still-Sample(8,T,1.,false))>.5;
    }
    assert(Left&&Right&&Rest&&WalkingReduced&&Different);
}
