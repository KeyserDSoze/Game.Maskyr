#pragma once
#include <cmath>

namespace MaskyrSpatialBounds
{
    // The widest map's bounds, Piazza del Pavone; they include the outer wall centres.
    constexpr float MaxX=80.f,MaxZ=64.f,MaxHeight=22.f;
    constexpr int MaxBoxes=8192;
    inline bool Point(float X,float Z,float H)
    {
        return std::isfinite(X)&&std::isfinite(Z)&&std::isfinite(H)&&
            std::abs(X)<=MaxX&&std::abs(Z)<=MaxZ&&H>=-2.f&&H<=MaxHeight;
    }
    inline bool Foot(float X,float Z,float H)
    {
        return Point(X,Z,H)&&std::abs(X)<=MaxX-.4f&&std::abs(Z)<=MaxZ-.4f&&H<=MaxHeight-2.f;
    }
    inline bool BoxSize(float W,float D,float H)
    {
        return std::isfinite(W)&&std::isfinite(D)&&std::isfinite(H)&&
            W>0.f&&W<=161.f&&D>0.f&&D<=129.f&&H>0.f&&H<=22.f;
    }
}
