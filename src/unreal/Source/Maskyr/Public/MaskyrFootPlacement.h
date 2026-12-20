#pragma once
#include <algorithm>
#include <cmath>
#include "MaskyrGeometry.h"

namespace MaskyrPresentationMath::FootPlacement
{
    // Component-space centimetres. The solver only changes a cosmetic pose.
    using MaskyrGeometry::Vec;
    using MaskyrGeometry::Add;
    using MaskyrGeometry::Sub;
    using MaskyrGeometry::Scale;
    using MaskyrGeometry::Dot;
    using MaskyrGeometry::Length;
    using MaskyrGeometry::Finite;
    struct Solution { Vec Knee,Ankle; };
    struct SoleTilt { Vec Axis{0,0,1}; double Radians=0.; };

    // Rotate the animated sole toward a supported surface only while near it.
    // The limit keeps the ankle from twisting sharply on stair edges.
    inline SoleTilt SoleAlignment(Vec Normal,double AnkleZ,double GroundZ,double SoleOffset)
    {
        SoleTilt Result;
        if(!Finite(Normal)||!std::isfinite(AnkleZ)||!std::isfinite(GroundZ)||
           !std::isfinite(SoleOffset)||SoleOffset<0.||SoleOffset>18.)return Result;
        const double N=Length(Normal);
        if(!std::isfinite(N)||N<1e-4)return Result;
        Normal=Scale(Normal,1./N);
        if(Normal.Z<.8)return Result;
        const double Gap=AnkleZ-GroundZ-SoleOffset;
        if(Gap<=-25.||Gap>=12.)return Result;
        const double Lift=std::clamp((Gap-3.)/9.,0.,1.);
        const double Sink=std::clamp((-Gap-12.)/13.,0.,1.);
        const double Weight=(1.-Lift*Lift*(3.-2.*Lift))*(1.-Sink*Sink*(3.-2.*Sink));
        const double Horizontal=std::hypot(Normal.X,Normal.Y);
        if(Horizontal<1e-6)return Result;
        Result.Axis={-Normal.Y/Horizontal,Normal.X/Horizontal,0};
        Result.Radians=std::min(std::atan2(Horizontal,Normal.Z),.2094395102)*Weight;
        return Result;
    }

    // Adapted from ALS Refactored's TryCalculatePoleVector.
    // MIT notice: docs/third-party/als-refactored-MIT.txt.
    inline bool TryPoleVector(Vec A,Vec B,Vec C,Vec& Projection,Vec& Pole)
    {
        Projection=A;Pole={};
        if(!Finite(A)||!Finite(B)||!Finite(C))return false;
        const Vec AB=Sub(B,A),AC=Sub(C,A);
        const double ABLength=Length(AB),ACLength=Length(AC);
        if(!std::isfinite(ABLength)||!std::isfinite(ACLength)||ABLength<1e-4)return false;
        if(ACLength<1e-4){Pole=Scale(AB,1./ABLength);return true;}
        const Vec Axis=Scale(AC,1./ACLength);
        Projection=Add(A,Scale(Axis,Dot(AB,Axis)));
        const Vec Direction=Sub(B,Projection);
        const double N=Length(Direction);
        if(!std::isfinite(N)||N<1e-4)return false;
        Pole=Scale(Direction,1./N);
        return true;
    }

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
        Vec Projection,OriginalPole;
        if(Length(Sub(Ankle,Hip))<1e-4||!TryPoleVector(Hip,Knee,Ankle,Projection,OriginalPole)||
           Length(Sub(Knee,Projection))<.01*std::min(Upper,Lower))return false;
        const Vec Axis=Scale(Reach,1./Distance);
        const Vec Pole=Sub(OriginalPole,Scale(Axis,Dot(OriginalPole,Axis)));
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
