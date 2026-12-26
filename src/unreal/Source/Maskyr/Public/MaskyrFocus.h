#pragma once
#include "MaskyrDoorMotion.h"
#include "MaskyrUiRaster.h"
#include <algorithm>
#include <cmath>

// What the player looks at and is near enough to act on, and what can be done with it (#354, #355). It
// reads the world as the server reads a "use" command, so nothing is offered that the server would
// refuse for distance or side. Metres in layout axes, z up.
namespace MaskyrFocus
{
    // As VerticalUse in the rules. Seats, beds and the guard are worked with the ordinary command.
    enum class Use:int{None,Door,DoorThrough,Window,WindowThrough,WindowLeap,Rim,Pulley,Thing,Hold};
    enum class Kind:int{None,Door,Hatch,Window,Sill,Rim,Hold,Pulley,Thing,Seat,Bed,Guard};
    enum class Press:int{None,Take,Pass,Jump,Hang,Route,Strike,Social,Parry};
    enum class Say:int{None,OpenDoor,ShutDoor,GoThrough,OpenHatch,ShutHatch,LockedNight,OpenWindow,ShutWindow,ClimbOut,
        LeapOut,ClimbIn,ClimbInShut,HangDown,ClimbUp,LetGo,KickPulley,PulleyReturning,PickUp,Drop,Throw,Sit,Lie,GetUp,
        AskGuard,AskSteward,Descend,Traverse,Strike,StrikeAbove,Talk,Leave,Parry};

    struct Point{double X=0.,Y=0.,Z=0.;};

    // How far a prompt reaches. Climbing and leaping share a key with the jump, so only from close.
    constexpr double Reach=3.,RimReach=2.2,LeapReach=2.,SeatReach=2.4;
    // Half the angle, in radians, within which a thing counts as looked at.
    constexpr double Cone=.56;

    struct Spot
    {
        Kind What=Kind::None;
        int Id=0;
        Point Anchor;       // where its prompt hangs
        double Walk=0.;     // how far the body would go to reach it
        bool bOpen=false,bLocked=false,bReady=true;
    };
    struct Option
    {
        Press Key=Press::None;
        Use Send=Use::None;
        MaskyrUi::Icon Shows=MaskyrUi::Icon::None;
        Say Words=Say::None;
    };

    inline double Far(double X0,double Y0,double X1,double Y1){return std::hypot(X1-X0,Y1-Y0);}

    inline bool DoorSpot(const MaskyrDoorMotion::Door& Door,const Point& Feet,bool bOpen,bool bShutForNight,Spot& Out)
    {
        if(Door.StandsOpen&&!bShutForNight)return false;
        if(Door.Hatch)
        {
            const double Top=Door.Floor+Door.Height,Walk=Far(Feet.X,Feet.Y,Door.X,Door.Y);
            if(Feet.Z<=Top-2.8||Feet.Z>=Top+.3||Walk>Reach)return false;
            Out={Kind::Hatch,Door.Id,{Door.X,Door.Y,Top+.15},Walk,bOpen,false,true};
            return true;
        }
        if(std::fabs(Feet.Z-Door.Floor)>.5)return false;
        const float X=static_cast<float>(Feet.X),Y=static_cast<float>(Feet.Y);
        const double Side=MaskyrDoorMotion::Outward(Door,X,Y)<0.f?-1.:1.,Half=std::max(0.,Door.Width/2.-.45);
        const double Along=std::clamp<double>(MaskyrDoorMotion::Along(Door,X,Y),-Half,Half);
        const double Walk=Far(Feet.X,Feet.Y,Door.X-Door.NY*Along+Door.NX*Side*.9,Door.Y+Door.NX*Along+Door.NY*Side*.9);
        if(Walk>Reach)return false;
        const double Face=Side*(Door.Depth/2.+.06);
        Out={Kind::Door,Door.Id,{Door.X+Door.NX*Face,Door.Y+Door.NY*Face,Door.Floor+std::min(1.35,Door.Height*.55)},
            Walk,bOpen,bShutForNight&&!bOpen&&Side>0.,true};
        return true;
    }
    // A facade's window, from the room behind it. (X, Y) is the wall's face under it, (NX, NY) looks out.
    inline bool WindowSpot(int Id,double X,double Y,double Floor,double NX,double NY,const Point& Feet,bool bOpen,Spot& Out)
    {
        if(std::fabs(Feet.Z-Floor)>.3||(Feet.X-X)*NX+(Feet.Y-Y)*NY>=0.)return false;
        const double Along=std::clamp((Feet.Y-Y)*NX-(Feet.X-X)*NY,-.35,.35);
        const double Walk=Far(Feet.X,Feet.Y,X-NY*Along-NX*.9,Y+NX*Along-NY*.9);
        if(Walk>Reach)return false;
        Out={Kind::Window,Id,{X-NX*.3,Y-NY*.3,Floor+1.5},Walk,bOpen,false,true};
        return true;
    }
    // The nearest point of an edge to stand over or under, keeping clear of its ends.
    inline bool AlongEdge(const Point& A,const Point& B,const Point& Feet,Point& At)
    {
        const double X=B.X-A.X,Y=B.Y-A.Y,Long=std::hypot(X,Y);
        if(Long<.05)return false;
        const double Margin=std::min(.2,Long/2.),Way=std::clamp(((Feet.X-A.X)*X+(Feet.Y-A.Y)*Y)/Long,Margin,Long-Margin);
        At={A.X+X/Long*Way,A.Y+Y/Long*Way,A.Z};
        return true;
    }
    // An edge of the floor underfoot, to climb down from. (OX, OY) looks into open air.
    inline bool RimSpot(int Index,const Point& A,const Point& B,double OX,double OY,const Point& Feet,Spot& Out)
    {
        Point At;
        if(std::fabs(A.Z-Feet.Z)>.05||(Feet.X-A.X)*OX+(Feet.Y-A.Y)*OY>.1||!AlongEdge(A,B,Feet,At))return false;
        const double Walk=Far(Feet.X,Feet.Y,At.X-OX*.5,At.Y-OY*.5);
        if(Walk>RimReach)return false;
        Out={Kind::Rim,Index,{At.X,At.Y,At.Z+.1},Walk,false,false,true};
        return true;
    }
    // A hold overhead on a wall, seen from the ground before it.
    inline bool HoldSpot(int Index,const Point& A,const Point& B,double OX,double OY,const Point& Feet,Spot& Out)
    {
        Point At;
        const double Rise=A.Z-Feet.Z;
        if(Rise<2.||Rise>3.6||(Feet.X-A.X)*OX+(Feet.Y-A.Y)*OY<.2||!AlongEdge(A,B,Feet,At))return false;
        const double Walk=Far(Feet.X,Feet.Y,At.X+OX*.75,At.Y+OY*.75);
        if(Walk>Reach)return false;
        Out={Kind::Hold,Index,At,Walk,false,false,true};
        return true;
    }
    inline bool PulleySpot(int Id,const Point& Foot,const Point& Feet,bool bReady,Spot& Out)
    {
        const double Walk=Far(Feet.X,Feet.Y,Foot.X,Foot.Y);
        if(Walk>Reach||std::fabs(Feet.Z-Foot.Z)>.5)return false;
        Out={Kind::Pulley,Id,{Foot.X,Foot.Y,Foot.Z+1.3},Walk,false,false,bReady};
        return true;
    }
    inline bool ThingSpot(int Id,const Point& Thing,const Point& Feet,Spot& Out)
    {
        const double Walk=Far(Feet.X,Feet.Y,Thing.X,Thing.Y);
        if(Walk>Reach||std::fabs(Feet.Z-Thing.Z)>=.8)return false;
        Out={Kind::Thing,Id,{Thing.X,Thing.Y,Thing.Z+.35},Walk,false,false,true};
        return true;
    }

    // Nearer the middle of the view and nearer the body is better; negative is not looked at.
    inline double Score(const Point& Eye,const Point& Look,const Spot& S)
    {
        const double X=S.Anchor.X-Eye.X,Y=S.Anchor.Y-Eye.Y,Z=S.Anchor.Z-Eye.Z;
        const double Long=std::sqrt(X*X+Y*Y+Z*Z),Ahead=std::sqrt(Look.X*Look.X+Look.Y*Look.Y+Look.Z*Look.Z);
        if(!(Long>.01)||!(Ahead>.01))return -1.;
        const double Angle=std::acos(std::clamp((X*Look.X+Y*Look.Y+Z*Look.Z)/(Long*Ahead),-1.,1.));
        if(Angle>Cone)return -1.;
        // Edges are everywhere; a door or a window looked at near one of them wins.
        return Angle+.09*S.Walk+(S.What==Kind::Rim||S.What==Kind::Hold?.14:0.);
    }
    // The one looked at, holding on to the last one while it is nearly as good, or -1. Seen says
    // whether nothing stands in the way, and is asked only of those that would win.
    template<class Visible>
    inline int Choose(const Spot* All,int Count,const Point& Eye,const Point& Look,Kind Held,int HeldId,Visible&& Seen)
    {
        int Best=-1;double Least=1e9;
        for(int I=0;I<Count;++I)
        {
            double Value=Score(Eye,Look,All[I]);
            if(Value<0.)continue;
            if(All[I].What==Held&&All[I].Id==HeldId)Value-=.07;
            if(Value<Least&&Seen(All[I])){Least=Value;Best=I;}
        }
        return Best;
    }

    // What the keys do to it, the most likely first; three at most.
    inline int Options(const Spot& S,Option (&Out)[3])
    {
        using MaskyrUi::Icon;
        int Count=0;
        const auto Add=[&](Press Key,Use Send,Icon Shows,Say Words){if(Count<3)Out[Count++]={Key,Send,Shows,Words};};
        switch(S.What)
        {
            case Kind::Door:
                if(S.bLocked){Add(Press::None,Use::None,Icon::Lock,Say::LockedNight);break;}
                Add(Press::Take,Use::Door,Icon::Door,S.bOpen?Say::ShutDoor:Say::OpenDoor);
                Add(Press::Pass,Use::DoorThrough,Icon::Enter,Say::GoThrough);
                break;
            case Kind::Hatch:
                Add(Press::Take,Use::Door,Icon::Door,S.bOpen?Say::ShutHatch:Say::OpenHatch);
                if(!S.bOpen)Add(Press::Pass,Use::DoorThrough,Icon::Enter,Say::GoThrough);
                break;
            case Kind::Window:
                if(S.bOpen)
                {
                    if(S.Walk<=LeapReach)Add(Press::Jump,Use::WindowLeap,Icon::Leap,Say::LeapOut);
                    Add(Press::Pass,Use::WindowThrough,Icon::Climb,Say::ClimbOut);
                    Add(Press::Take,Use::Window,Icon::Window,Say::ShutWindow);
                }
                else
                {
                    Add(Press::Take,Use::Window,Icon::Window,Say::OpenWindow);
                    Add(Press::Pass,Use::WindowThrough,Icon::Climb,Say::ClimbOut);
                }
                break;
            // Hanging under a window: these are the ordinary commands, no walking.
            case Kind::Sill:
                if(S.bLocked){Add(Press::None,Use::None,Icon::Lock,Say::LockedNight);break;}
                if(S.bOpen)Add(Press::Jump,Use::None,Icon::Leap,Say::ClimbIn);
                else Add(Press::Take,Use::None,Icon::Window,Say::OpenWindow);
                Add(Press::Pass,Use::None,Icon::Enter,Say::ClimbInShut);
                if(S.bOpen)Add(Press::Take,Use::None,Icon::Window,Say::ShutWindow);
                break;
            case Kind::Rim:Add(Press::Hang,Use::Rim,Icon::Hang,Say::HangDown);break;
            case Kind::Hold:
                if(S.Walk<=LeapReach)Add(Press::Jump,Use::Hold,Icon::Climb,Say::ClimbUp);
                break;
            case Kind::Pulley:
                if(S.bReady)Add(Press::Take,Use::Pulley,Icon::Pulley,Say::KickPulley);
                else Add(Press::None,Use::None,Icon::Wait,Say::PulleyReturning);
                break;
            case Kind::Thing:Add(Press::Take,Use::Thing,Icon::Hand,Say::PickUp);break;
            case Kind::Seat:Add(Press::Take,Use::None,Icon::Chair,Say::Sit);break;
            case Kind::Bed:Add(Press::Take,Use::None,Icon::Bed,Say::Lie);break;
            case Kind::Guard:Add(Press::Take,Use::None,Icon::Key,Say::AskGuard);break;
            case Kind::None:break;
        }
        return Count;
    }
}
