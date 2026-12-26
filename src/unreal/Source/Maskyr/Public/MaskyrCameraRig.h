#pragma once
#include <algorithm>
#include <cmath>

// Where the third-person camera sits as the mouse tips it. From above it looks down at the body;
// tipped further up it comes in behind the body's back and looks past it, up to the sky (#349).
// Degrees and centimetres; pitch is positive looking down.
namespace MaskyrCameraRig
{
    constexpr double PitchMin=-80., PitchMax=65., Rest=22.;
    // Below this the camera stops sinking toward the street and turns its eye up instead.
    constexpr double LookFrom=10., Closest=.45, Lowest=-60.;

    inline double Clamp(double Pitch){return std::isfinite(Pitch)?std::max(PitchMin,std::min(PitchMax,Pitch)):Rest;}

    struct Arm
    {
        // Behind and above the focus.
        double Back=0., Rise=0.;
        // The elevation to look along, and how far the view leaves the focus for it, 0 to 1.
        double Look=0., Free=0.;
    };

    inline Arm At(double Pitch,double Distance)
    {
        constexpr double Degrees=3.14159265358979323846/180.;
        const double Held=Clamp(Pitch);
        if(Held>=LookFrom)return {Distance,Distance*std::tan(Held*Degrees),-Held,0.};
        const auto Smooth=[](double T){T=std::max(0.,std::min(1.,T));return T*T*(3.-2.*T);};
        const double T=(LookFrom-Held)/(LookFrom-PitchMin);
        const double High=Distance*std::tan(LookFrom*Degrees);
        return {Distance*(1.+(Closest-1.)*Smooth(T)),High+(Lowest-High)*Smooth(T*1.5),-Held,std::min(1.,T*5.)};
    }
}
