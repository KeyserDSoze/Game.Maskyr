#include "../src/unreal/Source/Maskyr/Public/MaskyrPoseBlend.h"
#include <cassert>
#include <cmath>
#include <limits>
#include <array>

int main()
{
    using MaskyrPresentationMath::PoseBlend;
    PoseBlend Blend;
    const int Idle=Blend.Begin(0.);
    assert(Idle>=0&&Blend.Weight(Idle)==1.);
    const int Climb=Blend.Begin(.2);
    assert(Climb>=0&&Blend.Weight(Idle)==1.&&Blend.Weight(Climb)==0.);
    Blend.Step(.1);
    assert(std::abs(Blend.Weight(Idle)-.5)<1e-9);
    assert(std::abs(Blend.Weight(Climb)-.5)<1e-9);
    const int Jump=Blend.Begin(.2);
    assert(Jump>=0&&std::abs(Blend.Weight(Idle)-.5)<1e-9);
    Blend.Step(.1);
    assert(std::abs(Blend.Weight(Idle)-.25)<1e-9);
    assert(std::abs(Blend.Weight(Climb)-.25)<1e-9);
    assert(std::abs(Blend.Weight(Jump)-.5)<1e-9);
    const int Land=Blend.Begin(.2);
    assert(Land>=0);
    Blend.Step(.05);
    assert(Blend.Begin(.2)<0);
    const double Before=Blend.Weight(Land);
    Blend.Step(std::numeric_limits<double>::quiet_NaN());
    Blend.Step(-1.);
    assert(Blend.Weight(Land)==Before);
    Blend.Step(.2);
    assert(Blend.Weight(Land)==1.&&!Blend.Active(Idle)&&!Blend.Active(Climb)&&!Blend.Active(Jump));
    const int Next=Blend.Begin(.1);
    assert(Next>=0);
    Blend.Step(10.);
    assert(Blend.Weight(Next)==1.);
    const int Snap=Blend.Begin(0.);
    assert(Snap>=0&&Blend.Weight(Snap)==1.);
    Blend.Reset();
    assert(Blend.Target()<0);
    assert(Blend.Begin(std::numeric_limits<double>::infinity())<0);

    // Repeated interruptions preserve every visible contribution at retarget.
    PoseBlend Rapid;
    Rapid.Begin(0.);
    for(int Frame=0;Frame<2000;++Frame)
    {
        std::array<double,PoseBlend::Capacity> BeforeWeights{};
        for(int I=0;I<PoseBlend::Capacity;++I)BeforeWeights[I]=Rapid.Weight(I);
        const int Destination=Rapid.Begin(.18);
        for(int I=0;I<PoseBlend::Capacity;++I)
            assert(std::abs(Rapid.Weight(I)-BeforeWeights[I])<1e-12);
        if(Destination>=0)assert(Rapid.Weight(Destination)==0.);
        Rapid.Step(1./60.);
        double Sum=0.;
        for(int I=0;I<PoseBlend::Capacity;++I)
        {
            assert(Rapid.Weight(I)>=0.&&Rapid.Weight(I)<=1.+1e-12);
            Sum+=Rapid.Weight(I);
        }
        assert(std::abs(Sum-1.)<1e-12);
    }
    // The same elapsed time produces the same fade at different frame rates.
    PoseBlend Slow,Fast;
    Slow.Begin(0.);Fast.Begin(0.);
    const int S=Slow.Begin(.4),F=Fast.Begin(.4);
    for(int I=0;I<6;++I)Slow.Step(1./30.);
    for(int I=0;I<12;++I)Fast.Step(1./60.);
    assert(std::abs(Slow.Weight(S)-Fast.Weight(F))<1e-12);
}
