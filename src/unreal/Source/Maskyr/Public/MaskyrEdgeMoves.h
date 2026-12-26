#pragma once
#include <cstring>
#include "MaskyrBodyMotion.h"

// A movement on a wall drawn from push to catch (#342). The server moves the body; this only
// places hands and feet and shifts the drawn figure, knowing where the movement starts and ends.
// World metres, +Z up.
namespace MaskyrPresentationMath::BodyMotion
{
    enum class Travel{None,Reach,Leap,Shimmy,Catch};

    // Pulling up and climbing down have clips of their own.
    inline Travel TravelFor(const char* Kind)
    {
        if(!Kind)return Travel::None;
        if(!std::strcmp(Kind,"leap")||!std::strcmp(Kind,"return"))return Travel::Leap;
        if(!std::strcmp(Kind,"shimmy"))return Travel::Shimmy;
        if(!std::strcmp(Kind,"reach"))return Travel::Reach;
        if(!std::strcmp(Kind,"catch"))return Travel::Catch;
        return Travel::None;
    }

    struct Travelling
    {
        Limbs Body;
        // How far the drawn figure is from the simulated body.
        Vec Offset;
    };

    // Phase runs from 0 to 1 with the server's ticks and Feet is where the body is drawn now.
    // Start is the ledge left behind, if it was on one; End the ledge it is going to.
    inline Travelling TravelPose(Travel Kind,Vec Feet,Vec From,Vec To,const Ledge* Start,const Ledge& End,double Phase)
    {
        Travelling Result;
        LedgeSample Sample;
        if(Kind==Travel::None||!Finite(Feet)||!Finite(From)||!Finite(To)||!std::isfinite(Phase)||!Measure(End,To,Sample)||
           (Start&&!Measure(*Start,From,Sample)))return Result;
        const double P=std::clamp(Phase,0.,1.);
        const Vec Out=Flat(End.Outward),Left=LeftOf(Scale(Out,-1)),Way=Sub(To,From);
        const Limbs There=HangPose(To,End,false),Here=Start?HangPose(From,*Start,false):Limbs{};
        const bool bSprung=Kind==Travel::Leap||Kind==Travel::Reach;
        // The hand and foot on the side the body goes move first; straight up, the right.
        const int Lead=Dot(Way,Left)>.1?0:1;
        for(int Side=0;Side<2;++Side)
        {
            const bool bFirst=Side==Lead;
            const double Hand=Kind==Travel::Leap?Smooth(bFirst?.1:.26,bFirst?.7:.86,P):
                Kind==Travel::Reach?Smooth(bFirst?.16:.26,bFirst?.7:.82,P):
                Kind==Travel::Shimmy?Smooth(bFirst?0.:.45,bFirst?.55:1.,P):Smooth(0.,.4,P);
            const Vec Gripped=Start?Here.Hand[Side]:There.Hand[Side];
            // Off the stone and over to the next.
            const double Arc=(Kind==Travel::Catch?0.:Kind==Travel::Shimmy?.5:1.)*std::sin(TwoPi*.5*Hand);
            Result.Body.Hand[Side]=Add(Mix(Gripped,There.Hand[Side],Hand),Add(Scale(Out,.12*Arc),Vec{0,0,.07*Arc}));
            Result.Body.HandWeight[Side]=Start?Here.HandWeight[Side]+(There.HandWeight[Side]-Here.HandWeight[Side])*Hand:
                There.HandWeight[Side]*Hand;

            const Vec Under=Sub(There.Foot[Side],To);
            if(Kind==Travel::Catch)
            {
                // The legs are still behind the body and swing in to the wall.
                Result.Body.Foot[Side]=Mix(Add(Feet,Add(Under,Scale(Out,.18))),There.Foot[Side],Smooth(.3,.85,P));
                Result.Body.FootWeight[Side]=There.FootWeight[Side]*Smooth(.15,.75,P);
                continue;
            }
            // Where the foot pushes from: the wall below the hold, or the ground underneath.
            const Vec Stand=Start?Here.Foot[Side]:Add(From,Scale(Left,Side==0?.12:-.12));
            const double Stood=Start?Here.FootWeight[Side]:Smooth(0.,.14,P);
            const double Carried=Kind==Travel::Shimmy?Smooth(bFirst?.05:.4,bFirst?.6:.95,P):Smooth(.2,.92,P);
            const Vec Free=Add(Feet,Add(Mix(Sub(Stand,From),Under,Carried),
                Vec{0,0,(bSprung?.34:.06)*std::sin(TwoPi*.5*Carried)}));
            const double Leave=Kind==Travel::Shimmy?Carried:Smooth(.16,.46,P);
            Result.Body.Foot[Side]=Mix(Mix(Stand,Free,Leave),There.Foot[Side],Smooth(.7,.97,P));
            const double Planted=Stood+(There.FootWeight[Side]-Stood)*Smooth(.3,.85,P);
            Result.Body.FootWeight[Side]=Planted*(1.-(bSprung?.25:0.)*std::sin(TwoPi*.5*Smooth(.2,.9,P)));
        }
        const Vec Behind=Start?Flat(Start->Outward):Out;
        const Vec Off=Start?Scale(Behind,-Here.IntoWall):Vec{};
        Result.Offset=Mix(Off,Scale(Out,-There.IntoWall),Smooth(.1,.9,P));
        const auto Swell=[](double Begin,double Finish,double Value)
        {return std::sin(TwoPi*.5*std::clamp((Value-Begin)/(Finish-Begin),0.,1.));};
        if(bSprung)
        {
            // Gather, then spring off the wall.
            const double Gather=Swell(0.,.3,P);
            Result.Offset=Add(Result.Offset,Add(Scale(Behind,-.04*Gather),Vec{0,0,(Kind==Travel::Reach?-.2:-.11)*Gather}));
            Result.Offset=Add(Result.Offset,Scale(Out,.07*Swell(.22,.8,P)));
        }
        if(Kind!=Travel::Shimmy)
        {
            // The weight comes onto the arms and the body settles under them.
            const double Settle=Swell(Kind==Travel::Catch?.3:.7,1.,P);
            Result.Offset=Add(Result.Offset,Add(Scale(Out,-.04*Settle),Vec{0,0,(Kind==Travel::Catch?-.16:-.1)*Settle}));
        }
        return Result;
    }
}
