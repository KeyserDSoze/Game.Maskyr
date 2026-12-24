#pragma once
#include "MaskyrFootPlacement.h"

namespace MaskyrPresentationMath::HandContact
{
    using namespace FootPlacement;
    // Authored world coordinates and distances are in metres.
    struct Hold { Vec Point,Normal; };
    inline double Fade(double Value,double Inner,double Outer)
    {
        const double T=std::clamp((Value-Inner)/(Outer-Inner),0.,1.);
        return 1.-T*T*(3.-2.*T);
    }
    // Never pull an arm toward a distant or stale contact. The two-bone
    // solver still checks reach and preserves bone lengths.
    inline bool BoundedTarget(Vec Animated,Vec Goal,double Weight,Vec& Target)
    {
        if(!Finite(Animated)||!Finite(Goal)||!std::isfinite(Weight)||Weight<=0.)return false;
        const Vec Delta=Sub(Goal,Animated);
        const double Distance=Length(Delta);
        if(!std::isfinite(Distance)||Distance<1e-5||Distance>=.45)return false;
        const double Amount=std::min(Distance,.14)*std::clamp(Weight,0.,1.)*Fade(Distance,.25,.45);
        Target=Add(Animated,Scale(Delta,Amount/Distance));
        return true;
    }
}
