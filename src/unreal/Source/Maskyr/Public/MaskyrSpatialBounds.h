#pragma once
#include <cmath>

namespace MaskyrSpatialBounds
{
    // District v3 bounds include the outer wall centres.
    constexpr float MaxX=60.f,MaxZ=50.f,MaxHeight=20.f;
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
            W>0.f&&W<=121.f&&D>0.f&&D<=101.f&&H>0.f&&H<=20.f;
    }
}
