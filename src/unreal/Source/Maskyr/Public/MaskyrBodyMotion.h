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

    // A top edge a body hangs from, exported with the layout. Outward points into open air.
    // A hold takes only the hands: there is no floor behind it to clamber onto.
    struct Ledge{Vec A,B,Outward;bool Wall=true,Hold=false;};
    // As HangEdge in the rules: the feet hang this far below the edge and out from its face.
    constexpr double HangDrop=1.95,HangOut=.5;
    constexpr double HangDrawn=.3,ShimmyStride=.4,HandApart=.2,ClamberBelow=1.1;

    struct LedgeSample{double Below=0.,Out=0.,Along=0.,Length=0.;};
    inline bool Measure(const Ledge& Edge,Vec Feet,LedgeSample& Sample)
    {
        const Vec Span=Sub(Edge.B,Edge.A),Outward=Flat(Edge.Outward);
        const double Long=Length(Span);
        if(!Finite(Feet)||!Finite(Edge.A)||!Finite(Edge.B)||!(Long>.05)||Length(Outward)<.5)return false;
        const Vec From=Sub(Feet,Edge.A);
        Sample={Edge.A.Z-Feet.Z,Dot(From,Outward),Dot(From,Span)/Long,Long};
        return true;
    }
    // The ledge of a body facing its wall, or -1. The one already held wins while it still fits.
    inline int FindLedge(const Ledge* Ledges,int Count,Vec Feet,Vec Facing,int Held)
    {
        if(!Ledges)return -1;
        const Vec Toward=Scale(Flat(Facing),-1);
        constexpr double Never=1e9;
        const auto Misfit=[&](int Index)
        {
            LedgeSample S;
            const bool Hold=Ledges[Index].Hold;
            if(!Measure(Ledges[Index],Feet,S)||Dot(Toward,Flat(Ledges[Index].Outward))<.9||
               S.Below<(Hold?.7: -.15)||S.Below>(Hold?3.2:2.6)||
               S.Out< -1.2||S.Out>1.||S.Along< -.6||S.Along>S.Length+.6)return Never;
            // Either hanging below the edge or standing on it, about to climb down. A hold is only hung from.
            return (Hold?std::abs(S.Below-HangDrop):std::min(std::abs(S.Below-HangDrop),std::abs(S.Below)))+
                .5*std::abs(S.Out-HangOut)+std::max({0.,-S.Along,S.Along-S.Length});
        };
        int Best=-1;double Least=Never;
        for(int I=0;I<Count;++I)
        {
            const double Now=Misfit(I);
            if(Now<Least){Least=Now;Best=I;}
        }
        if(Held<0||Held>=Count)return Best;
        const double Kept=Misfit(Held);
        if(Kept>=Never)return Best;
        // Between holds the hands go on as soon as the next one clearly fits better. A floor edge
        // is kept through the climb onto it, unless the body is leaping away to a hold.
        if(Best>=0&&(Ledges[Best].Hold||Ledges[Held].Hold))
        {
            LedgeSample S;Measure(Ledges[Held],Feet,S);
            const double Hung=std::abs(S.Below-HangDrop)+.5*std::abs(S.Out-HangOut);
            if(Least+.25<Hung)return Best;
        }
        return Held;
    }
    // Hands hold the edge and take turns moving along it; feet brace on the wall if there is one.
    inline Limbs HangPose(Vec Feet,const Ledge& Edge,bool Moving)
    {
        Limbs Result;LedgeSample S;
        if(!Measure(Edge,Feet,S))return Result;
        const Vec Outward=Flat(Edge.Outward),Left=LeftOf(Scale(Outward,-1)),Run=Scale(Sub(Edge.B,Edge.A),1./S.Length);
        const auto At=[&](double Along){return Add(Edge.A,Scale(Run,std::clamp(Along,0.,S.Length)));};
        const double Grip=Smooth(.2,.9,S.Below);
        for(int Side=0;Side<2;++Side)
        {
            const double Offset=Dot(Left,Run)*(Side==0?HandApart:-HandApart);
            double Along=S.Along,Lift=0;
            if(Moving)
            {
                // As on a climb: a hand keeps its point while the body passes, then reaches on.
                const double Phase=S.Along/ShimmyStride+(Side==0?0.:.5),P=Phase-std::floor(Phase);
                const double T=P<ClimbDuty?0.:(P-ClimbDuty)/(1.-ClimbDuty);
                Along+=ShimmyStride*(ClimbDuty*.5-P+T*T*(3.-2.*T));
                Lift=std::sin(TwoPi*.5*T);
            }
            Vec Hand=Add(At(Along+Offset),Scale(Outward,.02));
            Hand.Z=Edge.A.Z+.02+.05*Lift;
            Result.Hand[Side]=Hand;Result.HandWeight[Side]=Grip;
            Vec Foot=Add(At(S.Along+Offset*.9),Scale(Outward,.08));
            Foot.Z=Feet.Z+(Side==0?.3:.52)+.04*Lift;
            Result.Foot[Side]=Foot;Result.FootWeight[Side]=Edge.Wall?Grip:0.;
        }
        Result.IntoWall=std::max(0.,S.Out-HangDrawn)*Grip;
        return Result;
    }
    // The clamber onto or off a ledge: -1 while hanging well below it, then 0 to 1 until standing inside it.
    inline double LedgePhase(const Ledge& Edge,Vec Feet)
    {
        LedgeSample S;
        if(Edge.Hold||!Measure(Edge,Feet,S)||S.Below>ClamberBelow+1e-9)return -1.;
        return S.Below>.02?.5*std::max(0.,1.-S.Below/ClamberBelow):.5+.5*std::clamp((HangOut-S.Out)/1.2,0.,1.);
    }
    // Standing close to a rim and turned outward, where the body can climb down and hang.
    inline bool AtRim(const Ledge& Edge,Vec Feet,Vec Facing)
    {
        LedgeSample S;
        return !Edge.Hold&&Measure(Edge,Feet,S)&&std::abs(S.Below)<=.02&&S.Along>=-.2&&S.Along<=S.Length+.2&&
            S.Out<=.1&&S.Out>=-1.3&&Dot(Flat(Facing),Flat(Edge.Outward))>=.5;
    }
    // Close enough to the server's choice of a drop attack to hint at it; the server decides.
    inline bool DropTarget(Vec From,Vec Facing,Vec Target,bool Locked)
    {
        const double Drop=From.Z-Target.Z;
        const Vec To=Sub(Target,From);
        const double Across=std::hypot(To.X,To.Y);
        // The server reaches further for a marked target than for whoever is below.
        return Drop>=1.8&&Drop<=(Locked?14.5:9.)&&Across<=(Locked?7.:4.5)&&(Locked||Across<=.8||Dot(Flat(To),Flat(Facing))>=.4);
    }
    // A committed drop: one hand reaches for the target, the other raises the blade.
    inline Limbs PlungePose(Vec Feet,Vec Forward)
    {
        Limbs Result;
        const Vec Ahead=Flat(Forward);
        if(!Finite(Feet)||Length(Ahead)<.5)return Result;
        const Vec Left=LeftOf(Ahead);
        const auto At=[&](double Forth,double Side,double Up)
        {return Add(Feet,Add(Scale(Ahead,Forth),Add(Scale(Left,Side),Vec{0,0,Up})));};
        Result.Hand[0]=At(.55,.2,1.2);Result.Hand[1]=At(-.05,-.28,1.95);
        Result.Foot[0]=At(.28,.14,.42);Result.Foot[1]=At(-.3,-.14,.22);
        for(int Side=0;Side<2;++Side){Result.HandWeight[Side]=1.;Result.FootWeight[Side]=.8;}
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
    // A short blow is shaken off on the feet. One that lasts knocks the figure down, where it
    // stays until it gets up as the stun ends.
    enum class Stunned{Stagger,Fall,GetUp};
    struct StunPose{Stunned Stage=Stunned::Stagger;double Phase=0.;};
    // The stumble outlasts the 12 ticks of a parry; a stun lasts 150 ticks, at 30 a second.
    constexpr double StaggerSeconds=.55,StunSeconds=5.,FallSeconds=.83,GetUpSeconds=1.4;
    inline StunPose StunAt(double Seconds)
    {
        const auto Part=[](double Done){return Done<0.?0.:Done>.999?.999:Done;};
        if(!(Seconds>=StaggerSeconds))return {Stunned::Stagger,Part(Seconds/StaggerSeconds*.65)};
        const double Rise=StunSeconds-GetUpSeconds;
        if(Seconds<Rise)return {Stunned::Fall,Part((Seconds-StaggerSeconds)/FallSeconds)};
        return {Stunned::GetUp,Part((Seconds-Rise)/GetUpSeconds)};
    }
    // Times the public staggered flag, the only thing known of anybody's stun.
    struct StunClock
    {
        double Start=-1.;
        // Seconds since the flag was raised, negative while it is down.
        double Since(bool bStaggered,double Now)
        {
            if(!bStaggered||!std::isfinite(Now)){Start=-1.;return -1.;}
            if(Start<0.||Now<Start)Start=Now;
            return Now-Start;
        }
    };
    // A footfall for each foot: where the clip is seen, as the foot lands in it; where it is
    // not, every half stride covered.
    struct StepCadence
    {
        double Walked=0.,Last=-1.;
        void Reset(){Walked=0.;Last=-1.;}
        bool Advance(double Centimetres,double StepCm=80.)
        {
            if(!std::isfinite(Centimetres)||Centimetres<0.||Centimetres>150.||!(StepCm>0.)){Reset();return false;}
            Last=-1.;Walked+=Centimetres/StepCm;
            if(Walked<1.)return false;
            Walked=std::fmod(Walked,1.);return true;
        }
        // Normalised time of the gait clip, whose feet land just after its start and its middle.
        bool Contact(double Phase)
        {
            if(!std::isfinite(Phase)||Phase<0.){Last=-1.;return false;}
            const double Before=Last;Last=Phase;Walked=0.;
            if(Before<0.)return false;
            const double Passed=Phase-Before-std::floor(Phase-Before);
            if(Passed>=.5)return false;
            const double From=Before-.045-std::floor(Before-.045);
            return std::floor((From+Passed)*2.)>std::floor(From*2.);
        }
    };
    // The body throws itself into a start and braces back into a stop: it pitches by how far the
    // pace has run ahead of what it has been of late.
    struct Momentum
    {
        double Usual=-1.;
        void Reset(){Usual=-1.;}
        // Degrees, forward positive.
        double Pitch(double Speed,double Seconds)
        {
            if(!std::isfinite(Speed)||!std::isfinite(Seconds)||Speed<0.||Seconds<0.){Reset();return 0.;}
            if(Usual<0.)Usual=Speed;
            Usual+=(Speed-Usual)*(1.-std::exp(-Seconds*5.));
            const double Degrees=(Speed-Usual)*2.2;
            return Degrees<-8.?-8.:Degrees>8.?8.:Degrees;
        }
    };
    // Getting onto a seat and off it are movements of their own, each played once.
    enum class Seating{None,Down,Seated,Up};
    struct SeatPose{Seating Stage=Seating::None;double Phase=0.;};
    struct SeatClock
    {
        static constexpr double DownSeconds=1.3,UpSeconds=1.03,LeaveSeconds=.35;
        Seating Stage=Seating::None;
        double Since=0.;
        bool bSeen=false;
        void Reset(){*this=SeatClock();}
        // Taken off the seat by something else; whoever sits again is seen to do it.
        void Leave(){Stage=Seating::None;bSeen=true;}
        // Sit: a still body on a seat. Still: not on its way anywhere.
        SeatPose Step(bool bSit,bool bStill,double Now)
        {
            const bool bOn=Stage==Seating::Down||Stage==Seating::Seated;
            if(bSit&&!bOn){Stage=bSeen?Seating::Down:Seating::Seated;Since=Now;}
            // Called away while still mostly on its feet, a body is simply standing.
            else if(!bSit&&bOn){Stage=Stage==Seating::Down&&Now-Since<.5?Seating::None:Seating::Up;Since=Now;}
            bSeen=true;
            const double Age=Now-Since;
            if(Stage==Seating::Down&&Age>=DownSeconds)Stage=Seating::Seated;
            if(Stage==Seating::Up&&(Age>=UpSeconds||(!bStill&&Age>=LeaveSeconds)))Stage=Seating::None;
            const double Done=Stage==Seating::Down?Age/DownSeconds:Stage==Seating::Up?Age/UpSeconds:0.;
            return {Stage,Done<0.?0.:Done>.999?.999:Done};
        }
    };
    // A load is held just clear of the chest, a hand on each side of it.
    constexpr double CarryHeight=1.05;
    inline Vec CarriedAt(Vec Feet,Vec Forward,double HalfWide)
    {return Add(Feet,Add(Scale(Flat(Forward),.22+HalfWide),{0,0,CarryHeight}));}
    inline Limbs CarryPose(Vec Feet,Vec Forward,double HalfWide)
    {
        Limbs Result;
        const Vec Ahead=Flat(Forward);
        if(!Finite(Feet)||Length(Ahead)<.5||!std::isfinite(HalfWide)||HalfWide<=0.)return Result;
        const Vec Left=LeftOf(Ahead),Load=CarriedAt(Feet,Ahead,HalfWide);
        for(int Side=0;Side<2;++Side)
        {
            const double Out=(Side==0?1.:-1.)*(HalfWide+.02);
            Result.Hand[Side]=Add(Load,Add(Scale(Ahead,-.2),Add(Scale(Left,Out),Vec{0,0,-.05})));
            Result.HandWeight[Side]=1.;
        }
        return Result;
    }
}
