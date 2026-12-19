#pragma once
#include <algorithm>
#include <cmath>
#include <cstddef>

// Analytic, cosmetic droplets from the upper bowl into the lower basin.
// Positions and sizes are in metres, with Z up.
namespace MaskyrFountainFlow
{
    inline constexpr std::size_t Streams=18,Count=Streams*5;
    inline constexpr double Pi=3.14159265358979323846,Gravity=9.81;
    struct Particle
    {
        double X=0,Y=0,Z=0,VX=0,VY=0,VZ=0,Width=0,Length=0;
    };
    inline double Fade(double T)
    {return std::clamp(std::min(T,1.-T)*12.,0.,1.);}
    inline Particle Sample(std::size_t Index,double Time)
    {
        if(Index>=Count||!std::isfinite(Time)||Time<0.)return {};
        const std::size_t Stream=Index/5,Slot=Index%5;
        const double Angle=2.*Pi*(static_cast<double>(Stream)/Streams);
        const double C=std::cos(Angle),S=std::sin(Angle);
        constexpr double StartZ=2.38,WaterZ=.825,InitialV=-.12,RadialV=.68,StartR=.77;
        const double Fall=(InitialV+std::sqrt(InitialV*InitialV+2.*Gravity*(StartZ-WaterZ)))/Gravity;
        if(Slot<3)
        {
            const double Phase=std::fmod(std::fmod(Time,Fall)/Fall+Stream*.61803398875+Slot/3.,1.);
            const double T=Phase*Fall,R=StartR+RadialV*T;
            const double Width=.022*Fade(Phase);
            return {R*C,R*S,StartZ+InitialV*T-.5*Gravity*T*T,
                RadialV*C,RadialV*S,InitialV-Gravity*T,Width,Width*4.5};
        }
        // Small ballistic splashes stay inside the 1.46 m water radius.
        const double Up=Slot==3?.90:1.15,Out=Slot==3?.35:-.30;
        const double Life=2.*Up/Gravity;
        const double Phase=std::fmod(std::fmod(Time,Life)/Life+Stream*.381966+Slot*.27,1.);
        const double T=Phase*Life,R=StartR+RadialV*Fall+Out*T;
        const double Width=.018*Fade(Phase);
        return {R*C,R*S,WaterZ+Up*T-.5*Gravity*T*T,
            Out*C,Out*S,Up-Gravity*T,Width,Width*1.7};
    }
}
