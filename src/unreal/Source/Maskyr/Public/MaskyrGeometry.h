#pragma once
#include <cmath>

namespace MaskyrGeometry
{
    struct Vec { double X=0.,Y=0.,Z=0.; };
    inline Vec Add(Vec A,Vec B){return {A.X+B.X,A.Y+B.Y,A.Z+B.Z};}
    inline Vec Sub(Vec A,Vec B){return {A.X-B.X,A.Y-B.Y,A.Z-B.Z};}
    inline Vec Scale(Vec A,double S){return {A.X*S,A.Y*S,A.Z*S};}
    inline double Dot(Vec A,Vec B){return A.X*B.X+A.Y*B.Y+A.Z*B.Z;}
    inline double Length(Vec A){return std::hypot(A.X,A.Y,A.Z);}
    inline bool Finite(Vec A){return std::isfinite(A.X)&&std::isfinite(A.Y)&&std::isfinite(A.Z);}
}
