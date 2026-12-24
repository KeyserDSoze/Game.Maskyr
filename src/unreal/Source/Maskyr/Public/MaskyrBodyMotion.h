#pragma once
#include <algorithm>
#include <cmath>
#include "MaskyrFootPlacement.h"
#include "MaskyrHandContact.h"

// Cosmetic poses for climbing, takedowns and drops. Nothing here moves a body:
// the server owns position, and every input is public pose or authored layout.
// Unless noted, coordinates are world metres with +Z up.
namespace MaskyrPresentationMath::BodyMotion
{
    using namespace FootPlacement;
    using HandContact::Hold;

    constexpr double TwoPi=6.283185307179586;

    inline double Smooth(double From,double To,double Value)
    {
        const double T=std::clamp((Value-From)/(To-From),0.,1.);
        return T*T*(3.-2.*T);
    }
    inline Vec Mix(Vec A,Vec B,double T){return Add(A,Scale(Sub(B,A),T));}
    inline Vec Flat(Vec A)
    {
        A.Z=0;const double N=Length(A);
        return N>1e-6?Scale(A,1./N):Vec{};
    }
    // Unreal axes: facing +X puts the left side on -Y.
    inline Vec LeftOf(Vec Forward){return {Forward.Y,-Forward.X,0};}
    // 0 is the left hand, 1 the right.
    inline int NearerSide(Vec Position,Vec Forward,Vec Target)
    {return Dot(Sub(Target,Position),LeftOf(Forward))>=0?0:1;}

    // Two bone solve toward any target with an explicit bend direction. The reach
    // is clamped, so a distant target stretches the limb toward it.
    inline bool SolveToward(Vec Root,Vec Mid,Vec End,Vec Target,Vec Pole,Solution& Out)
    {
        if(!Finite(Root)||!Finite(Mid)||!Finite(End)||!Finite(Target)||!Finite(Pole))return false;
        const double Upper=Length(Sub(Mid,Root)),Lower=Length(Sub(End,Mid));
        const Vec Reach=Sub(Target,Root);
        const double Distance=Length(Reach);
        if(!std::isfinite(Upper+Lower+Distance)||Upper<1e-4||Lower<1e-4||Distance<1e-4)return false;
        const Vec Axis=Scale(Reach,1./Distance);
        const double Margin=.001*(Upper+Lower);
        const double Bounded=std::clamp(Distance,std::abs(Upper-Lower)+Margin,Upper+Lower-Margin);
        Vec Bend=Sub(Pole,Scale(Axis,Dot(Pole,Axis)));
        if(Length(Bend)<1e-4)Bend=Sub(Vec{0,0,1},Scale(Axis,Axis.Z));
        if(Length(Bend)<1e-4)Bend=Sub(Vec{1,0,0},Scale(Axis,Axis.X));
        const double Along=(Upper*Upper-Lower*Lower+Bounded*Bounded)/(2.*Bounded);
        const double Height=std::sqrt(std::max(0.,Upper*Upper-Along*Along));
        Out.Knee=Add(Root,Add(Scale(Axis,Along),Scale(Bend,Height/Length(Bend))));
        Out.Ankle=Add(Root,Scale(Axis,Bounded));
        return Finite(Out.Knee)&&Finite(Out.Ankle);
    }

    // Where a body is along an authored climb: walking to the foot of the wall,
    // on the wall, or stepping across from the top.
    enum class Stage{None,Approach,Wall,TopOut};
    struct RouteSample{Stage Where=Stage::None;double Progress=0.,Distance=0.;Vec Rim,Exit;};

    // Distance to a segment and the fraction of its nearest point.
    inline double ToSegment(Vec P,Vec A,Vec B,double& T)
    {
        const Vec Delta=Sub(B,A);
        const double Squared=Dot(Delta,Delta);
        T=Squared>1e-12?std::clamp(Dot(Sub(P,A),Delta)/Squared,0.,1.):0.;
        return Length(Sub(P,Mix(A,B,T)));
    }
    // Fraction of the whole path length at the point nearest to the feet.
    inline double RouteFraction(const Vec* Path,int Count,Vec Feet)
    {
        if(!Path||Count<2||!Finite(Feet))return 0.;
        double Total=0,Walked=0,Best=0,Nearest=1e18;
        for(int I=1;I<Count;++I)Total+=Length(Sub(Path[I],Path[I-1]));
        if(Total<1e-6)return 0.;
        for(int I=1;I<Count;++I)
        {
            const double Segment=Length(Sub(Path[I],Path[I-1]));
            double T=0;const double Distance=ToSegment(Feet,Path[I-1],Path[I],T);
            if(Distance<Nearest){Nearest=Distance;Best=Walked+T*Segment;}
            Walked+=Segment;
        }
        return Best/Total;
    }
    // A layout path is the entry, any points in between and the exit. The point at
    // exit height just before the exit is the rim the hands reach for.
    inline RouteSample LocateOnRoute(const Vec* Path,int Count,Vec Feet)
    {
        RouteSample Result;
        if(!Path||Count<2||!Finite(Feet))return Result;
        const Vec Entry=Path[0],Exit=Path[Count-1];
        const Vec Rim=Count>2&&std::abs(Path[Count-2].Z-Exit.Z)<.05?Path[Count-2]:Exit;
        Result.Rim=Rim;Result.Exit=Exit;
        double T=0;
        const auto Found=[&Result](Stage Where,double Progress,double Distance)
        {Result.Where=Where;Result.Progress=Progress;Result.Distance=Distance;return Result;};
        // Walking up to the foot of the climb, from wherever it was started.
        const double Away=std::hypot(Feet.X-Entry.X,Feet.Y-Entry.Y);
        const bool RunUp=std::abs(Feet.Z-Entry.Z)<=.1&&Away<=3.5;
        // Furniture is mounted with a single hop from start to finish.
        if(Exit.Z-Entry.Z<1.3)
        {
            double Nearest=1e18;
            for(int I=1;I<Count;++I)Nearest=std::min(Nearest,ToSegment(Feet,Path[I-1],Path[I],T));
            if(Nearest<=.3&&Feet.Z>Entry.Z+.05)return Found(Stage::TopOut,RouteFraction(Path,Count,Feet),Nearest);
            return RunUp?Found(Stage::Approach,0,Away):Result;
        }
        if(std::abs(Feet.Z-Rim.Z)<=.1)
        {
            const double Distance=ToSegment(Feet,Rim,Exit,T);
            if(Distance<=.3)return Found(Stage::TopOut,T,Distance);
        }
        const double Across=std::hypot(Feet.X-Rim.X,Feet.Y-Rim.Y);
        // A leap that catches the edge arrives from beside the strip, already off the ground.
        if(Feet.Z<Rim.Z-.06&&Feet.Z>=Entry.Z-.3&&Rim.Z>Entry.Z+.25&&(Across<=.2||(Across<=.95&&Feet.Z>=Entry.Z+.15)))
            return Found(Stage::Wall,std::clamp((Feet.Z-Entry.Z)/(Rim.Z-Entry.Z),0.,1.),Across);
        if(Count>2&&std::abs(Path[1].Z-Entry.Z)<.05)
        {
            const double Distance=ToSegment(Feet,Entry,Path[1],T);
            if(Distance<=.3)return Found(Stage::Approach,T,Distance);
        }
        return RunUp?Found(Stage::Approach,0,Away):Result;
    }

    // Targets for the hands and feet. Index 0 is the left side, 1 the right.
    struct Limbs
    {
        Vec Hand[2],Foot[2];
        double HandWeight[2]={0.,0.},FootWeight[2]={0.,0.};
        // The drawn body closes on the wall by this much and sways by this much.
        double IntoWall=0.,Sway=0.;
    };

    // Bend directions in mesh space, where +X is the left side and +Y is forward:
    // climbing elbows point out and down, knees turn out to clear the wall.
    inline Vec ElbowPole(int Side){return {Side==0?.8:-.8,-.4,-.45};}
    inline Vec KneePole(int Side){return {Side==0?1.:-1.,.35,0.};}

    // Climbing paths run this far out from the wall face.
    constexpr double WallDistance=.55;
    constexpr double ClimbStride=1.,ClimbDuty=.55,HandHigh=1.86,FootHigh=.66,IntoWall=.22;

    // One hand or foot: it holds a fixed point of the wall while the body rises
    // past it, then reaches a stride higher. Offset staggers the four limbs.
    struct Reach{double From,To,Blend,Lift;};
    inline Reach Cycle(double FeetZ,double High,double Offset)
    {
        const double Phase=FeetZ/ClimbStride+Offset;
        const double P=Phase-std::floor(Phase);
        const double From=FeetZ+High-P*ClimbStride;
        const double S=P<ClimbDuty?0.:(P-ClimbDuty)/(1.-ClimbDuty);
        return {From,From+ClimbStride,S*S*(3.-2.*S),std::sin(TwoPi*.5*S)};
    }
    inline Vec OnHold(Vec Point,Vec Outward,const Hold* Holds,int Count)
    {
        if(!Holds)return Point;
        double Best=.3;Vec Result=Point;
        for(int I=0;I<Count;++I)
        {
            const Hold& H=Holds[I];
            if(!Finite(H.Point)||Dot(H.Normal,Outward)<.95||std::abs(H.Point.Z-Point.Z)>.25)continue;
            const double Distance=Length(Sub(H.Point,Point));
            // The wrist rests just outside and above the stone.
            if(Distance<Best){Best=Distance;Result=Add(H.Point,Add(Scale(Outward,.06),Vec{0,0,.04}));}
        }
        return Result;
    }

    inline Limbs ClimbPose(Vec Feet,Vec Outward,Vec Rim,Vec Exit,const Hold* Holds,int Count)
    {
        Limbs Result;
        Outward=Flat(Outward);
        if(!Finite(Feet)||!Finite(Rim)||!Finite(Exit)||Length(Outward)<.5)return Result;
        const Vec Forward=Scale(Outward,-1),Left=LeftOf(Forward);
        // Targets sit on the wall behind the rim, even when a leap arrives from further out.
        const Vec Base=Add(Sub(Rim,Scale(Outward,WallDistance)),Scale(Left,Dot(Sub(Feet,Rim),Left)));
        const auto OnWall=[&](double Out,double Lateral,double Z)
        {
            Vec Point=Add(Base,Add(Scale(Outward,Out),Scale(Left,Lateral)));
            Point.Z=Z;return Point;
        };
        const double Above=Rim.Z-Feet.Z;
        const Vec Across=Flat(Sub(Exit,Rim));
        const double Step=std::hypot(Exit.X-Rim.X,Exit.Y-Rim.Y);
        // Over a roof edge the exit lies ahead; beside a balcony it lies to one side.
        const bool Sideways=Step>.05&&std::abs(Dot(Across,Forward))<.5;
        const double Grip=Smooth(2.1,1.7,Above);
        for(int Side=0;Side<2;++Side)
        {
            const double Sign=Side==0?1.:-1.,Offset=Side==0?0.:.5;
            const Reach Hand=Cycle(Feet.Z,HandHigh,Offset);
            const auto HandAt=[&](double Z)
            {return OnHold(OnWall(.1,Sign*.22,std::min(Z,Rim.Z+.03)),Outward,Holds,Count);};
            Vec Target=Mix(HandAt(Hand.From),HandAt(Hand.To),Hand.Blend);
            Target=Add(Target,Scale(Outward,.07*Hand.Lift));
            Target.Z=std::min(Target.Z,Rim.Z+.03);
            const bool Leading=!Sideways||Dot(Across,Left)*Sign>0;
            if(Leading&&Grip>0)
            {
                Vec Edge=Sideways?Add(Rim,Add(Scale(Across,std::min(.55,Step)),Scale(Forward,IntoWall))):
                    Add(Rim,Add(Scale(Across,std::min(.45,Step)),Scale(Left,Sign*.18)));
                Edge.Z=Rim.Z+.03;
                Target=Mix(Target,Edge,Grip);
            }
            Result.Hand[Side]=Target;
            Result.HandWeight[Side]=Smooth(.15,.5,Above);

            // Opposite hand and foot reach together.
            const Reach Foot=Cycle(Feet.Z,FootHigh,Side==0?.5:0.);
            Vec Step_=OnWall(.07+.06*Foot.Lift,Sign*.18,Foot.From+(Foot.To-Foot.From)*Foot.Blend);
            Step_.Z=std::min(Step_.Z,Rim.Z-.1);
            Result.Foot[Side]=Step_;
            Result.FootWeight[Side]=Smooth(.15,.45,Above);
        }
        Result.IntoWall=IntoWall*Smooth(0.,.45,Above);
        Result.Sway=.035*std::sin(TwoPi*Feet.Z/ClimbStride)*Smooth(.2,.6,Above);
        return Result;
    }

    // Behind means the attacker looks the same way the target does.
    inline bool RearTakedown(Vec Attacker,Vec Victim,Vec VictimForward)
    {return Dot(Flat(Sub(Victim,Attacker)),Flat(VictimForward))>.35;}
    // Where the attacker's feet slide to, within arm's reach of the target.
    inline Vec TakedownStand(Vec Victim,Vec VictimForward,bool Rear)
    {return Add(Victim,Scale(Flat(VictimForward),Rear?-.44:.55));}
    // One hand takes the shoulder, the other draws the blade back and drives it in.
    inline Limbs TakedownPose(Vec Attacker,Vec Victim,Vec VictimForward,bool Rear,double Phase)
    {
        Limbs Result;
        const Vec Forward=Flat(VictimForward);
        if(!Finite(Attacker)||!Finite(Victim)||Length(Forward)<.5||!std::isfinite(Phase))return Result;
        const Vec Left=LeftOf(Forward);
        // Face to face, the attacker's left hand meets the target's right shoulder.
        Result.Hand[0]=Add(Victim,Add(Scale(Left,Rear?.14:-.14),Add(Scale(Forward,Rear?.04:.08),Vec{0,0,Rear?1.46:1.44})));
        const Vec Contact=Add(Victim,Add(Scale(Forward,Rear?-.12:.12),Vec{0,0,1.18}));
        const Vec Drawn=Add(Contact,Add(Scale(Forward,Rear?-.2:.2),Vec{0,0,-.04}));
        Result.Hand[1]=Mix(Drawn,Contact,Smooth(.45,.66,Phase));
        const double Release=1.-Smooth(.86,1.,Phase);
        Result.HandWeight[0]=Smooth(.08,.4,Phase)*Release;
        Result.HandWeight[1]=Smooth(.15,.42,Phase)*Release;
        return Result;
    }
    // A target struck from behind twists as it goes down, so it falls away from the attacker.
    inline double GhostTurn(double AgeSeconds){return 180.*Smooth(.2,.75,AgeSeconds);}

    inline bool RunningTakeoff(double GroundSpeed){return std::isfinite(GroundSpeed)&&GroundSpeed>=3.5;}
    enum class Landing{Soft,Heavy,Roll};
    // A level jump peaks near 1.1 m, so only a real drop reaches the threshold.
    inline Landing LandingFor(double Drop,double Speed)
    {
        if(!std::isfinite(Drop)||!std::isfinite(Speed)||Drop<1.8)return Landing::Soft;
        return Speed>=1.2?Landing::Roll:Landing::Heavy;
    }
}
