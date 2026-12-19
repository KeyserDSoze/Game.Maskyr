#pragma once
#include "MaskyrFootPlacement.h"

namespace MaskyrPresentationMath::FootPlacement
{
    // World-space centimetres, using the uncorrected animation pose as input.
    struct FootLock
    {
        enum class State { Free, Locked, Releasing };
        State Mode=State::Free;
        Vec Previous{},Anchor{};
        bool HasPrevious=false,Armed=true;
        double Stable=0.,Age=0.,ReleaseFrom=0.;

        void Reset(){*this=FootLock{};}
        static double Smooth(double T)
        {
            T=std::clamp(T,0.,1.);
            return T*T*(3.-2.*T);
        }
        Vec Step(Vec Raw,double Gap,double Dt,bool Supported)
        {
            if(!Supported||!Finite(Raw)||!std::isfinite(Gap)||!std::isfinite(Dt)||Dt<=0.||Dt>.1)
            {Reset();return {};}
            if(!HasPrevious){Previous=Raw;HasPrevious=true;return {};}
            const Vec Travel=Sub(Raw,Previous);
            Previous=Raw;
            if(Length(Travel)>35.)
            {Reset();Previous=Raw;HasPrevious=true;return {};}
            const double Speed=std::hypot(Travel.X,Travel.Y)/Dt;
            bool JustReleased=false;
            if(Mode==State::Free)
            {
                if(Speed>=160.||Gap>=9.)Armed=true;
                if(Armed&&Speed<55.&&Gap>=-15.&&Gap<4.)Stable+=Dt;
                else Stable=0.;
                if(Stable>=.035)
                {Mode=State::Locked;Anchor=Raw;Age=0.;Stable=0.;}
            }
            double Weight=0.;
            if(Mode==State::Locked)
            {
                Age+=Dt;
                Weight=Smooth(Age/.055);
                if(Speed>110.||Gap>8.||std::hypot(Raw.X-Anchor.X,Raw.Y-Anchor.Y)>9.||Age>.55)
                {
                    Mode=State::Releasing;ReleaseFrom=Weight;Age=0.;Armed=false;
                    JustReleased=true;
                }
            }
            if(Mode==State::Releasing)
            {
                if(!JustReleased&&(Speed>=160.||Gap>=9.))Armed=true;
                Age+=Dt;
                Weight=ReleaseFrom*(1.-Smooth(Age/.075));
                if(Age>=.075)
                {Mode=State::Free;Age=0.;Stable=0.;return {};}
            }
            if(Mode==State::Free)return {};
            // Fade near the edge of support and cap the displacement even
            // during release. The leg solver independently checks reach.
            Weight*=1.-Smooth((Gap-3.)/9.);
            Weight*=1.-Smooth((-Gap-15.)/10.);
            Vec Offset{Anchor.X-Raw.X,Anchor.Y-Raw.Y,0.};
            const double Distance=Length(Offset);
            if(Distance>6.)Offset=Scale(Offset,6./Distance);
            return Scale(Offset,Weight);
        }
    };
}
