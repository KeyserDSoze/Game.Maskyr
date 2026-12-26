#include "MaskyrCameraRig.h"
#include <cassert>
#include <cmath>

using namespace MaskyrCameraRig;

// The elevation the camera ends up looking at, looking at a focus straight ahead of it.
static double Elevation(double Pitch)
{
    const Arm Held=At(Pitch,620.);
    const double AtFocus=-std::atan2(Held.Rise,Held.Back)*180./3.14159265358979323846;
    return AtFocus+(Held.Look-AtFocus)*Held.Free;
}

int main()
{
    static_assert(PitchMin<=-75. && PitchMax>=65., "The view rises to the sky and still looks down on the street");

    // Looking down, the camera is where it always was and looks at the body.
    const Arm Usual=At(22.,620.);
    assert(std::abs(Usual.Back-620.)<1e-9 && std::abs(Usual.Rise-620.*std::tan(22.*3.14159265358979323846/180.))<1e-6);
    assert(Usual.Free==0.);

    // Tipped up it looks above the horizon, and at the end almost straight up.
    assert(Elevation(-30.)>25. && Elevation(PitchMin)>=75.);

    // The view rises steadily with the mouse, with no jump anywhere.
    double Before=Elevation(PitchMax);
    Arm Last=At(PitchMax,620.);
    for(double Pitch=PitchMax-.25;Pitch>=PitchMin;Pitch-=.25)
    {
        const double Now=Elevation(Pitch);
        const Arm Held=At(Pitch,620.);
        assert(Now>=Before-1e-9 && Now-Before<1.5);
        assert(std::abs(Held.Back-Last.Back)<10. && std::abs(Held.Rise-Last.Rise)<20.);
        Before=Now;Last=Held;
    }

    // Looking up, the camera comes in behind the body and never goes under its feet: the focus is
    // 145 cm above them.
    const Arm Up=At(PitchMin,620.);
    assert(Up.Back<620.*.6 && Up.Back>150.);
    for(double Distance:{450.,620.,1400.})
        for(double Pitch=PitchMin;Pitch<=PitchMax;Pitch+=1.)
            assert(At(Pitch,Distance).Rise>-100.);

    // Out of range or not a number, the pitch is held in range.
    assert(Clamp(200.)==PitchMax && Clamp(-200.)==PitchMin);
    assert(Clamp(std::nan(""))==Rest);
}
