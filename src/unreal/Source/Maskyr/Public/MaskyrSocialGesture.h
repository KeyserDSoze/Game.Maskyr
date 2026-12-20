#pragma once
#include <algorithm>
#include <cmath>
#include <cstdint>

// Cosmetic conversational gestures. Positive values select the right hand,
// negative values the left. The quiet interval leaves the gait unobstructed.
namespace MaskyrPresentationMath::SocialGesture
{
    inline std::uint32_t Mix(std::uint32_t X)
    {
        X^=X>>16;X*=0x7feb352du;X^=X>>15;X*=0x846ca68bu;return X^(X>>16);
    }
    inline double Ease(double X)
    {
        X=std::clamp(X,0.,1.);return X*X*(3.-2.*X);
    }
    // A listener alternates between looking at a partner and looking away.
    inline double Attention(std::uint32_t Id,double Seconds)
    {
        if(!std::isfinite(Seconds)||Seconds<0.)return 0.;
        const std::uint32_t Seed=Mix(Id^0x9e3779b9u);
        const double Period=3.1+static_cast<double>(Seed%151u)*.01;
        const double Offset=static_cast<double>((Seed>>9)%1000u)*.001*Period;
        const double Phase=std::fmod(std::fmod(Seconds,Period)+Offset,Period)/Period;
        return Ease(Phase/.16)*Ease((.72-Phase)/.18);
    }
    inline double Sample(std::uint32_t Id,double Seconds,double Activity,bool Walking)
    {
        if(!std::isfinite(Seconds)||Seconds<0.||!std::isfinite(Activity)||Activity<=0.)return 0.;
        const std::uint32_t Seed=Mix(Id);
        const double Period=5.0+static_cast<double>(Seed%281u)*.01;
        const double Duration=1.20+static_cast<double>((Seed>>9)%36u)*.01;
        const double Offset=static_cast<double>((Seed>>16)%1000u)*.001*Period;
        // Reduce first so large clocks do not overflow the cycle index.
        const double CycleTime=std::fmod(Seconds,Period)+Offset;
        const double Phase=std::fmod(CycleTime,Period);
        if(Phase>=Duration)return 0.;
        const double Envelope=Ease(Phase/(Duration*.32))*Ease((Duration-Phase)/(Duration*.42));
        const bool Right=((Seed>>7)&1u)^((static_cast<std::uint32_t>(
            std::fmod(std::floor(Seconds/Period)+std::floor(CycleTime/Period),2.)))!=0u);
        return (Right?1.:-1.)*Envelope*std::clamp(Activity,0.,1.)*(Walking?.45:1.);
    }
}
