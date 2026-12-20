#pragma once
#include "MaskyrGeometry.h"
#include <algorithm>

namespace MaskyrSpatial::SurfaceSupport
{
    using MaskyrGeometry::Vec;
    using MaskyrGeometry::Finite;
    using MaskyrGeometry::Length;
    // The slope allowance follows Foothold's ledge-depth probe calculation.
    // Adapted from FootholdTraceLibrary.cpp, Copyright (c) 2026 GregOrigin.
    // MIT notice: docs/third-party/foothold-core-MIT.txt.
    struct Projection { double Height=0.,Allowance=0.; };
    inline bool Walkable(Vec Normal)
    {
        if(!Finite(Normal))return false;
        const double N=Length(Normal);
        return std::isfinite(N)&&N>1e-6&&Normal.Z/N>=.8;
    }
    inline bool Project(Vec Normal,Vec Offset,Projection& Result)
    {
        Result={};
        if(!Walkable(Normal)||!Finite(Offset)||std::abs(Offset.Z)>1e-6)return false;
        const double N=Length(Normal),Cos=std::clamp(Normal.Z/N,.05,1.);
        const double Distance=std::hypot(Offset.X,Offset.Y);
        const double Allowance=Distance*std::sqrt(std::max(0.,1.-Cos*Cos))/Cos;
        const double Height=-(Normal.X*Offset.X+Normal.Y*Offset.Y)/Normal.Z;
        if(!std::isfinite(Allowance)||!std::isfinite(Height)||std::abs(Height)>Allowance+1e-6)return false;
        Result={Height,Allowance};
        return true;
    }
    // Heights are relative to the requested foot position, in centimetres.
    // A wide slope allowance never permits a gap or a step off the local plane.
    inline bool Accepts(Projection P,double HitHeight,Vec HitNormal)
    {
        return std::isfinite(P.Height)&&std::isfinite(P.Allowance)&&P.Allowance>=0.&&
            std::isfinite(HitHeight)&&Walkable(HitNormal)&&std::abs(HitHeight-P.Height)<=1.;
    }
}
