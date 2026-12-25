#pragma once
#include <algorithm>
#include <cmath>
#include <cstdint>

// What a figure standing at a piece of furniture appears to be doing. It reads only
// the public pose and the public layout, so players and townsfolk look the same.
namespace MaskyrActivity
{
    enum class Kind:std::uint8_t {None,Work,Browse,Kneel,Drink,Sit};

    // Offsets in metres from the spot; faces are horizontal directions.
    inline bool AtSpot(double Dx,double Dy,double Height,double FaceX,double FaceY,double SpotX,double SpotY,double Speed)
    {
        const double Length=std::hypot(FaceX,FaceY);
        return Dx*Dx+Dy*Dy<=.45*.45&&std::abs(Height)<.2&&Speed>=0.&&Speed<=.15&&Length>1e-4&&
            (FaceX*SpotX+FaceY*SpotY)/Length>=.7;
    }

    // Sitting is read only from a body placed exactly on a seat looking out, as the server places
    // whoever takes one; somebody merely standing by it does not seem to sit.
    inline bool AtSeat(double Dx,double Dy,double Height,double FaceX,double FaceY,double SeatX,double SeatY,double Speed)
    {
        const double Length=std::hypot(FaceX,FaceY);
        return Dx*Dx+Dy*Dy<=.12*.12&&std::abs(Height)<.2&&Speed>=0.&&Speed<=.15&&Length>1e-4&&
            (FaceX*SeatX+FaceY*SeatY)/Length>=.95;
    }

    // Normalized clip time. Every motion starts and ends standing, except kneeling work,
    // which goes down once and stays there.
    inline float Phase(Kind Use,double Seconds)
    {
        if(Use==Kind::None||!std::isfinite(Seconds)||Seconds<=0.)return 0.f;
        if(Use==Kind::Kneel)
        {
            if(Seconds<1.)return static_cast<float>(.19*Seconds);
            const double Turn=std::fmod(Seconds-1.,5.4)/5.4;
            return std::min(.71f,static_cast<float>(.19+.52*(Turn<.5?Turn*2.:2.-Turn*2.)));
        }
        const double Period=Use==Kind::Work?2.6:Use==Kind::Browse?3.4:5.;
        const double Active=Use==Kind::Work?1.8:Use==Kind::Browse?2.:1.6;
        return static_cast<float>(std::min(1.,std::fmod(Seconds,Period)/Active));
    }
}
