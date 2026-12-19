#pragma once
#include <algorithm>
#include <cmath>

namespace MaskyrPresentationMath::FootPlacement
{
    // Component-space centimetres. The solver only changes a cosmetic pose.
    struct Vec { double X=0.,Y=0.,Z=0.; };
    inline Vec Add(Vec A,Vec B){return {A.X+B.X,A.Y+B.Y,A.Z+B.Z};}
    inline Vec Sub(Vec A,Vec B){return {A.X-B.X,A.Y-B.Y,A.Z-B.Z};}
    inline Vec Scale(Vec A,double S){return {A.X*S,A.Y*S,A.Z*S};}
    inline double Dot(Vec A,Vec B){return A.X*B.X+A.Y*B.Y+A.Z*B.Z;}
    inline double Length(Vec A){return std::hypot(A.X,A.Y,A.Z);}
    inline bool Finite(Vec A){return std::isfinite(A.X)&&std::isfinite(A.Y)&&std::isfinite(A.Z);}
    struct Solution { Vec Knee,Ankle; };

    // Preserve both bone lengths and the animated knee's bend plane. Reject
    // unreachable and nearly straight chains rather than stretching the leg.
    inline bool Solve(Vec Hip,Vec Knee,Vec Ankle,Vec Target,Solution& Out)
    {
        if(!Finite(Hip)||!Finite(Knee)||!Finite(Ankle)||!Finite(Target))return false;
        const double Upper=Length(Sub(Knee,Hip)),Lower=Length(Sub(Ankle,Knee));
        const Vec Reach=Sub(Target,Hip);
        const double Distance=Length(Reach);
        if(!std::isfinite(Upper+Lower+Distance)||Upper<1e-4||Lower<1e-4||
           Distance<1e-4||Distance>=Upper+Lower-1e-4||Distance<=std::abs(Upper-Lower)+1e-4)return false;
        const Vec Original=Sub(Ankle,Hip),Bend=Sub(Knee,Hip);
        const double OriginalLength=Length(Original);
        if(OriginalLength<1e-4)return false;
        const Vec OriginalAxis=Scale(Original,1./OriginalLength);
        if(Length(Sub(Bend,Scale(OriginalAxis,Dot(Bend,OriginalAxis))))<.01*std::min(Upper,Lower))return false;
        const Vec Axis=Scale(Reach,1./Distance);
        const Vec Pole=Sub(Bend,Scale(Axis,Dot(Bend,Axis)));
        const double PoleLength=Length(Pole);
        if(!std::isfinite(PoleLength)||PoleLength<1e-4)return false;
        const double Along=(Upper*Upper-Lower*Lower+Distance*Distance)/(2.*Distance);
        const double Height=std::sqrt(std::max(0.,Upper*Upper-Along*Along));
        Out.Knee=Add(Hip,Add(Scale(Axis,Along),Scale(Pole,Height/PoleLength)));
        Out.Ankle=Target;
        return Finite(Out.Knee);
    }

    // Fade correction as the animated foot lifts. Large discrepancies usually
    // mean a different floor or a stale sample, so leave the pose untouched.
    inline double HeightCorrection(double AnkleZ,double GroundZ,double SoleOffset)
    {
        if(!std::isfinite(AnkleZ)||!std::isfinite(GroundZ)||!std::isfinite(SoleOffset)||
           SoleOffset<0.||SoleOffset>18.)return 0.;
        const double Gap=AnkleZ-(GroundZ+SoleOffset);
        if(Gap<=-25.||Gap>=12.)return 0.;
        const double T=std::clamp((Gap-3.)/9.,0.,1.);
        const double Weight=1.-T*T*(3.-2.*T);
        return std::clamp(-Gap,-12.,12.)*Weight;
    }
}
