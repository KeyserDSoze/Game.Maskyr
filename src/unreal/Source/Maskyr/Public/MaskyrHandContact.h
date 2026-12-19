#pragma once
#include "MaskyrFootPlacement.h"

namespace MaskyrPresentationMath::HandContact
{
    using namespace FootPlacement;
    // Authored world coordinates and distances are in metres.
    struct Hold { Vec Point,Normal; };
    struct Contact { Vec Target; double Weight=0.; };
    inline double Fade(double Value,double Inner,double Outer)
    {
        const double T=std::clamp((Value-Inner)/(Outer-Inner),0.,1.);
        return 1.-T*T*(3.-2.*T);
    }
    inline bool Select(const Hold* Holds,int Count,Vec Feet,Vec Outward,int Side,Contact& Result)
    {
        Result={};
        if(!Holds||Count<=0||Side<0||Side>1||!Finite(Feet)||!Finite(Outward))return false;
        Outward.Z=0.;
        const double N=Length(Outward);
        if(!std::isfinite(N)||N<.5)return false;
        Outward=Scale(Outward,1./N);
        const Vec Across{Outward.Y,-Outward.X,0.};
        const double Sign=Side==0?-1.:1.;
        const Vec Desired=Add(Add(Feet,Scale(Across,Sign*.19)),Vec{0,0,1.4+Sign*.12});
        Vec Sum{};
        double Total=0.,Peak=0.;
        for(int I=0;I<Count;++I)
        {
            const Hold& H=Holds[I];
            if(!Finite(H.Point)||!Finite(H.Normal)||Dot(H.Normal,Outward)<.95)continue;
            const Vec Delta=Sub(Feet,H.Point);
            const double Plane=Dot(Delta,Outward);
            if(Plane<.02||Plane>1.3)continue;
            const double Lateral=std::abs(Dot(Sub(H.Point,Desired),Across));
            const double Vertical=std::abs(H.Point.Z-Desired.Z);
            const double Weight=Fade(Lateral,.12,1.1)*Fade(Vertical,.12,.8)*Fade(Plane,.8,1.3);
            if(Weight<=0.)continue;
            const Vec Wrist=Add(Add(H.Point,Scale(Outward,.08)),Add(Scale(Across,Sign*.06),Vec{0,0,.04}));
            Sum=Add(Sum,Scale(Wrist,Weight));Total+=Weight;Peak=std::max(Peak,Weight);
        }
        if(Total<=1e-6)return false;
        Result={Scale(Sum,1./Total),Peak};
        return true;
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
