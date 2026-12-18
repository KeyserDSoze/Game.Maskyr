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
    inline double DampingAlpha(double Rate,double Seconds)
    {
        if(!std::isfinite(Rate)||!std::isfinite(Seconds)||Rate<=0.||Seconds<=0.)return 0.;
        return -std::expm1(-Rate*Seconds);
    }
}
