#pragma once
#include <algorithm>
#include <array>
#include <cmath>
#include <cstddef>

// Cosmetic, client-local birds. Coordinates are district metres in the XY plane.
// The entire 1.15 m disk around each anchor is kept clear of plaza furniture.
namespace MaskyrPiazzaBirds
{
    struct Point { double X,Y; };
    inline constexpr std::array<Point,10> Anchors{{
        {-5,-5},{-5,5},{5,-5},{5,5},{0,-9},{0,9},{-8,0},{8,0},{-3,-10},{3,10}
    }};
    // Offsets from the Piazza del Pavone's fountain, clear of its planters, benches and stalls.
    inline constexpr std::array<Point,10> PeacockOffsets{{
        {0,-9},{0,9},{-9,2},{9,2},{3,10},{-10,-3},{10,-3},{-9,-6},{9,-6},{-12,0}
    }};
    inline double Distance(Point A,Point B)
    {return std::hypot(A.X-B.X,A.Y-B.Y);}
    inline Point Mix(Point A,Point B,double T)
    {return {A.X+(B.X-A.X)*T,A.Y+(B.Y-A.Y)*T};}
    inline double Smooth(double T)
    {return T*T*(3.-2.*T);}
    struct Bird
    {
        Point Anchor{},Current{},Start{},Goal{};
        double Clock=0,Heading=0,FlightTime=0,Duration=1,Cooldown=0;
        bool Flying=false;
        void Reset(std::size_t Index){Reset(Index,Anchors[Index%Anchors.size()]);}
        void Reset(std::size_t Index,Point At)
        {
            Anchor=At;
            Current=Start=Goal=Anchor;
            Clock=static_cast<double>(Index)*1.73;
            Heading=static_cast<double>(Index)*2.39996323;
            FlightTime=Cooldown=0;Duration=1;Flying=false;
        }
        Point Position() const {return Current;}
        double Height() const
        {
            constexpr double Pi=3.14159265358979323846;
            return Flying?1.05*std::sin(Pi*std::clamp(FlightTime/Duration,0.,1.)):0.;
        }
        double Peck() const
        {
            constexpr double Pi=3.14159265358979323846;
            const double Cycle=std::fmod(Clock,3.8);
            return Flying||Cycle>1.3?0.:std::max(0.,std::sin(Cycle*Pi*4./1.3));
        }
        void Advance(double Seconds,const Point* People,std::size_t Count)
        {
            if(!std::isfinite(Seconds)||Seconds<=0.)return;
            const double Dt=std::min(Seconds,.1);
            Clock=std::fmod(Clock+Dt,3600.);
            Cooldown=std::max(0.,Cooldown-Dt);
            if(!Flying&&Cooldown<=0.&&People)
            {
                double Nearest=2.2;
                Point Threat{};
                for(std::size_t I=0;I<Count;++I)
                {
                    if(!std::isfinite(People[I].X)||!std::isfinite(People[I].Y))continue;
                    const double D=Distance(Current,People[I]);
                    if(D<Nearest){Nearest=D;Threat=People[I];}
                }
                if(Nearest<2.2)
                {
                    double X=Current.X-Threat.X,Y=Current.Y-Threat.Y;
                    if(Nearest<1e-5){X=std::cos(Heading);Y=std::sin(Heading);}
                    else {X/=Nearest;Y/=Nearest;}
                    Start=Current;Goal={Anchor.X+1.05*X,Anchor.Y+1.05*Y};
                    Duration=.55+.13*Distance(Start,Goal);
                    FlightTime=0.;Flying=true;
                }
            }
            const Point Previous=Current;
            if(Flying)
            {
                FlightTime=std::min(Duration,FlightTime+Dt);
                Current=Mix(Start,Goal,Smooth(FlightTime/Duration));
                if(FlightTime>=Duration){Flying=false;Cooldown=2.5;}
            }
            else
            {
                // Slow, bounded steps between pecks, including the return from a landing.
                const Point Target{Anchor.X+.34*std::sin(Clock*.62),Anchor.Y+.34*std::cos(Clock*.47)};
                const double D=Distance(Current,Target);
                if(D>1e-8)Current=Mix(Current,Target,std::min(1.,.28*Dt/D));
            }
            if(Distance(Previous,Current)>1e-7)
                Heading=std::atan2(Current.Y-Previous.Y,Current.X-Previous.X);
        }
    };
}
