#pragma once
#include <algorithm>
#include <cmath>

// Presentation of a pursuit: target lock, radar crescent and pulley rig. No engine types.
namespace MaskyrPursuit
{
    // How far somebody can be marked, how far the mark holds, and for how long out of sight.
    constexpr double LockReach=45.,LockKeep=48.,LockGrace=1.5;
    // Lower is better: whoever is nearest the middle of the view, then nearest in metres.
    inline double LockScore(double Alignment,double Distance)
    {return std::acos(std::clamp(Alignment,-1.,1.))*57.29577951308232+.3*Distance;}

    struct Radar
    {
        bool Visible=false;
        // Degrees clockwise from the top of the compass, and half the width of the crescent.
        double Center=0,Half=0;
        double Red=0,Green=0,Blue=0,Alpha=0;
    };
    // The server only says which of twelve directions and how near; the crescent is
    // wide on purpose, so the target still has to be picked out by eye.
    inline Radar RadarArc(int Sector,int Band,double CameraYaw,double Seconds)
    {
        Radar Result;
        const bool Here=Band==3;
        if(Band<0||Band>3||(Here?Sector!=-1:Sector<0||Sector>11)||!std::isfinite(CameraYaw)||!std::isfinite(Seconds))return Result;
        constexpr double Turn=6.283185307179586;
        Result.Visible=true;
        if(!Here)
        {
            double Center=std::fmod(Sector*30.-CameraYaw,360.);
            if(Center>180)Center-=360;
            if(Center<=-180)Center+=360;
            Result.Center=Center;
        }
        Result.Half=Here?180.:55.;
        const double Tone[4][3]={{.85,.82,.72},{.95,.80,.35},{1.,.55,.15},{1.,.18,.10}};
        Result.Red=Tone[Band][0];Result.Green=Tone[Band][1];Result.Blue=Tone[Band][2];
        if(Band==0)Result.Alpha=.35;
        else if(Band==1)Result.Alpha=.6;
        else if(Band==2)Result.Alpha=.85-.25*(.5-.5*std::cos(Turn*1.2*Seconds));
        else Result.Alpha=.25+.75*(.5+.5*std::cos(Turn*3.*Seconds));
        return Result;
    }
    // Whether a point, in screen axes around the dial (Y down), lies on the moon.
    inline bool InCrescent(double X,double Y,const Radar& Fix,double Radius,double Thick)
    {
        double Off=std::fmod(std::atan2(X,-Y)*57.29577951308232-Fix.Center,360.);
        if(Off>180)Off-=360;
        if(Off<-180)Off+=360;
        if(std::abs(Off)>Fix.Half)return false;
        const double Taper=Fix.Half>=180?1.:std::cos(Off/Fix.Half*1.5707963267948966);
        return std::abs(std::hypot(X,Y)-Radius)<=Thick*.5*(.25+.75*Taper);
    }
    // The moon as rows of cells, so it can be drawn with plain rectangles.
    template<class Draw> void RadarRuns(const Radar& Fix,double Radius,double Thick,double Cell,Draw&& Run)
    {
        if(!Fix.Visible||!(Cell>0)||!(Radius>0)||!(Thick>0))return;
        const int Cells=static_cast<int>(std::ceil((Radius+Thick*.5)/Cell));
        for(int Row=-Cells;Row<Cells;++Row)
        {
            int Start=Cells;
            for(int Column=-Cells;Column<=Cells;++Column)
            {
                const bool Inside=Column<Cells&&InCrescent((Column+.5)*Cell,(Row+.5)*Cell,Fix,Radius,Thick);
                if(Inside&&Start==Cells)Start=Column;
                if(!Inside&&Start!=Cells){Run(Start*Cell,Row*Cell,(Column-Start)*Cell);Start=Cells;}
            }
        }
    }

    constexpr double CounterweightLow=.4,RecoverySeconds=5.;
    // Metres above the street. The weight falls as the rider rises and is hauled
    // back once the rope is free; RiderHeight is negative when nobody rides.
    inline double CounterweightHeight(double Top,double RiderHeight,double SinceRide)
    {
        const double High=Top-CounterweightLow;
        if(RiderHeight>=0)return std::clamp(Top-RiderHeight,CounterweightLow,High);
        return std::clamp(CounterweightLow+(High-CounterweightLow)*SinceRide/RecoverySeconds,CounterweightLow,High);
    }
    // 0 off the rig, 1 rising on the rope, 2 swinging in over the edge of the roof.
    struct Ride{int Stage=0;double Phase=0;};
    // The wall is 1.5 m behind the foot of the rope and the landing .9 m beyond it.
    constexpr double PulleyWall=1.5,PulleySpan=2.4;
    // Inward and Aside are metres from the foot of the rope, toward the wall and along it.
    inline Ride OnPulley(double Inward,double Aside,double Height,double Top,double Span=PulleySpan)
    {
        Ride Result;
        if(!std::isfinite(Inward)||!std::isfinite(Aside)||!std::isfinite(Height)||std::abs(Aside)>.3||Inward<-.35)return Result;
        if(Height>=Top-.05&&Height<=Top+.1&&Inward<=Span+.1)
        {Result.Stage=2;Result.Phase=std::clamp(Inward/Span,0.,1.);}
        else if(Inward<=.35&&Height>.1&&Height<Top)Result.Stage=1;
        return Result;
    }
}
