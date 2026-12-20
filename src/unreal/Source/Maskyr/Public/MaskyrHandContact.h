#pragma once
#include "MaskyrFootPlacement.h"

namespace MaskyrPresentationMath::HandContact
{
    using namespace FootPlacement;
    // Authored world coordinates and distances are in metres.
    struct Hold { Vec Point,Normal; };
    struct Contact { Vec Target; double Weight=0.; int Index=-1; };
    inline double Fade(double Value,double Inner,double Outer)
    {
        const double T=std::clamp((Value-Inner)/(Outer-Inner),0.,1.);
        return 1.-T*T*(3.-2.*T);
    }
    inline bool Select(const Hold* Holds,int Count,Vec Feet,Vec Outward,int Side,Contact& Result,int Preferred=-1)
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
        double Best=0.;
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
            if(Weight<=1e-6)continue;
            const Vec Wrist=Add(Add(H.Point,Scale(Outward,.08)),Add(Scale(Across,Sign*.06),Vec{0,0,.04}));
            // Prefer a nearly equal existing hold to prevent rapid changes at
            // the boundary. The wrist always targets one authored hold.
            const double Score=Weight*(I==Preferred?1.30:1.);
            if(Score>Best)
            {
                Best=Score;
                Result={Wrist,Weight,I};
            }
        }
        return Result.Index>=0;
    }
    struct Latch
    {
        Contact Current;
        void Reset(){Current={};}
        Contact Update(const Hold* Holds,int Count,Vec Feet,Vec Outward,int Side,double Seconds)
        {
            if(!std::isfinite(Seconds)||Seconds<0.){Reset();return Current;}
            if(Seconds==0.)return Current;
            const double Dt=std::min(Seconds,.1);
            Contact Candidate;
            Select(Holds,Count,Feet,Outward,Side,Candidate,Current.Index);
            if(Current.Index>=0&&Candidate.Index!=Current.Index)
            {
                // Release at the old hold before moving to another one.
                Current.Weight=std::max(0.,Current.Weight-12.*Dt);
                if(Current.Weight<=.001)Reset();
                return Current;
            }
            if(Candidate.Index<0){Reset();return Current;}
            if(Current.Index<0)Current={Candidate.Target,0.,Candidate.Index};
            else Current.Target=Candidate.Target;
            const double Alpha=-std::expm1(-20.*Dt);
            Current.Weight+=Alpha*(Candidate.Weight-Current.Weight);
            return Current;
        }
    };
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
