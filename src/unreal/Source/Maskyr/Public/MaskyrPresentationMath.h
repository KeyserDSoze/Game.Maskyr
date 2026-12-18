#pragma once
#include <algorithm>
#include <cmath>

// Platform-independent presentation curves. No simulation state is modified.
namespace MaskyrPresentationMath
{
    inline float IdleWeight(float Speed)
    {
        if(!std::isfinite(Speed))return 1.f;
        const float T=std::clamp(Speed/1.15f,0.f,1.f);
        return 1.f-T*T*(3.f-2.f*T);
    }
    inline double DampingAlpha(double Rate,double Seconds)
    {
        if(!std::isfinite(Rate)||!std::isfinite(Seconds)||Rate<=0.||Seconds<=0.)return 0.;
        return -std::expm1(-Rate*Seconds);
    }
}
