#include "../src/unreal/Source/Maskyr/Public/MaskyrHandContact.h"
#include <cassert>
#include <cmath>
#include <limits>
using namespace MaskyrPresentationMath::HandContact;

int main()
{
    const Vec Out{0,1,0};
    const Hold Holds[]={{{-.19,0,1.28},{0,1,0}},{{1.81,0,1.28},{0,1,0}}};
    Contact C;
    assert(Select(Holds,2,{0,.4,0},Out,0,C)&&C.Index==0);
    assert(std::abs(C.Target.X+.25)<1e-8);
    assert(Select(Holds,2,{2,.4,0},Out,0,C)&&C.Index==1);
    Latch L;
    for(int I=0;I<30;++I)L.Update(Holds,2,{0,.4,0},Out,0,1./60.);
    assert(L.Current.Index==0&&L.Current.Weight>.99);
    const Vec Original=L.Current.Target;
    bool Switched=false;
    for(int I=0;I<60;++I)
    {
        L.Update(Holds,2,{2,.4,0},Out,0,1./60.);
        if(L.Current.Index==0&&L.Current.Weight>0.)assert(Length(Sub(L.Current.Target,Original))<1e-8);
        if(L.Current.Index==1)Switched=true;
        assert(L.Current.Weight>=0.&&L.Current.Weight<=1.);
    }
    assert(Switched&&L.Current.Weight>.99);
    for(int I=0;I<60;++I)L.Update(nullptr,0,{},{},0,1./60.);
    assert(L.Current.Index==-1&&L.Current.Weight==0.);
    L.Update(Holds,2,{0,.4,0},Out,0,std::numeric_limits<double>::quiet_NaN());
    assert(L.Current.Index==-1);
    double Weights[3];
    for(int RateIndex=0;RateIndex<3;++RateIndex)
    {
        const int Rate=30<<RateIndex;
        Latch AtRate;
        for(int I=0;I<Rate/2;++I)AtRate.Update(Holds,2,{0,.4,0},Out,0,1./Rate);
        Weights[RateIndex]=AtRate.Current.Weight;
    }
    assert(std::abs(Weights[0]-Weights[2])<1e-6);
    // Retain a nearly equal previous hold to avoid alternating at a boundary.
    const Hold Close[]={{{-.19,0,1.28},{0,1,0}},{{-.40,0,1.28},{0,1,0}}};
    assert(Select(Close,2,{0,.4,0},Out,0,C,1)&&C.Index==1);
}
