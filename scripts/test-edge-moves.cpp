#include "MaskyrEdgeMoves.h"
#include <cassert>
#include <cmath>

using namespace MaskyrPresentationMath::BodyMotion;

static double Apart(Vec A,Vec B){return Length(Sub(A,B));}
// The body as the server moves it: eased from one end to the other.
static Vec Between(Vec From,Vec To,double P){return Mix(From,To,P*P*(3.-2.*P));}

// Ledges on a wall facing -Y, the body before it looking +Y, so its left is +X.
static const Ledge Low{{0,0,5},{8,0,5},{0,-1,0},true,true};
static const Ledge High{{0,0,7},{8,0,7},{0,-1,0},true,true};
static const Ledge Slab{{0,0,7},{8,0,7},{0,-1,0},false,true};

static Vec Under(const Ledge& Edge,double Along){return {Along,-HangOut,Edge.A.Z-HangDrop};}

static void Same(const Travelling& Pose,const Limbs& Held,const Ledge& Edge)
{
    for(int I=0;I<2;++I)
    {
        assert(Apart(Pose.Body.Hand[I],Held.Hand[I])<1e-6 && std::abs(Pose.Body.HandWeight[I]-Held.HandWeight[I])<1e-6);
        assert(std::abs(Pose.Body.FootWeight[I]-Held.FootWeight[I])<1e-6);
        if(Held.FootWeight[I]>0)assert(Apart(Pose.Body.Foot[I],Held.Foot[I])<1e-6);
    }
    assert(Apart(Pose.Offset,Scale(Edge.Outward,-Held.IntoWall))<1e-6);
}

// Nothing may jump as the phase runs: a hundredth of the movement moves a limb a few centimetres.
static void Smoothly(Travel Kind,Vec From,Vec To,const Ledge* Start,const Ledge& End)
{
    Travelling Before=TravelPose(Kind,From,From,To,Start,End,0.);
    for(int Step=1;Step<=200;++Step)
    {
        const double P=Step/200.;
        const Travelling Now=TravelPose(Kind,Between(From,To,P),From,To,Start,End,P);
        for(int I=0;I<2;++I)
        {
            if(Before.Body.HandWeight[I]>.05)assert(Apart(Now.Body.Hand[I],Before.Body.Hand[I])<.09);
            if(Before.Body.FootWeight[I]>.05)assert(Apart(Now.Body.Foot[I],Before.Body.Foot[I])<.09);
            assert(std::abs(Now.Body.HandWeight[I]-Before.Body.HandWeight[I])<.09);
            assert(std::abs(Now.Body.FootWeight[I]-Before.Body.FootWeight[I])<.09);
        }
        assert(Apart(Now.Offset,Before.Offset)<.03);
        Before=Now;
    }
}

int main()
{
    const Vec From=Under(Low,3),Up=Under(High,3),Aside=Under(Low,4.6);

    // A leap starts as the body hung and ends as it hangs, so nothing snaps at either end.
    Same(TravelPose(Travel::Leap,From,From,Up,&Low,High,0.),HangPose(From,Low,false),Low);
    Same(TravelPose(Travel::Leap,Up,From,Up,&Low,High,1.),HangPose(Up,High,false),High);
    Smoothly(Travel::Leap,From,Up,&Low,High);
    Smoothly(Travel::Leap,From,Aside,&Low,Low);
    Smoothly(Travel::Shimmy,From,Aside,&Low,Low);

    // It gathers itself first: the hips sink while the feet still push on the wall.
    const Travelling Push=TravelPose(Travel::Leap,Between(From,Up,.14),From,Up,&Low,High,.14);
    assert(Push.Offset.Z<-.05 && Apart(Push.Body.Foot[0],HangPose(From,Low,false).Foot[0])<.05);

    // In the air the knees come up, then the body sinks under its new hold and settles.
    const Travelling Flight=TravelPose(Travel::Leap,Between(From,Up,.55),From,Up,&Low,High,.55);
    assert(Flight.Body.Foot[0].Z>Between(From,Up,.55).Z+.45);
    const Travelling Catch=TravelPose(Travel::Leap,Between(From,Up,.86),From,Up,&Low,High,.86);
    assert(Catch.Offset.Z<-.05);

    // The hand on the side it goes leaves first: here the left.
    const Travelling Reaching=TravelPose(Travel::Leap,Between(From,Aside,.35),From,Aside,&Low,Low,.35);
    const Limbs Held=HangPose(From,Low,false),There=HangPose(Aside,Low,false);
    const auto Done=[&](int Side){return (Reaching.Body.Hand[Side].X-Held.Hand[Side].X)/(There.Hand[Side].X-Held.Hand[Side].X);};
    assert(Done(0)>Done(1)+.15);

    // Springing up from the street the hands come from nowhere and the feet leave the ground.
    const Vec Ground{3,-.9,0};
    const Ledge First{{0,0,2.8},{8,0,2.8},{0,-1,0},true,true};
    const Vec Hung=Under(First,3);
    const Travelling Crouch=TravelPose(Travel::Reach,Ground,Ground,Hung,nullptr,First,0.);
    assert(Crouch.Body.HandWeight[0]==0 && Crouch.Body.HandWeight[1]==0 && Apart(Crouch.Offset,Vec{})<1e-9);
    assert(TravelPose(Travel::Reach,Ground,Ground,Hung,nullptr,First,.14).Offset.Z<-.12);
    Same(TravelPose(Travel::Reach,Hung,Ground,Hung,nullptr,First,1.),HangPose(Hung,First,false),First);
    Smoothly(Travel::Reach,Ground,Hung,nullptr,First);

    // Caught in the air, the arms take the weight and the body dips under them.
    const Vec Air{3,-.9,3.2};
    const Travelling Grab=TravelPose(Travel::Catch,Between(Air,From,.65),Air,From,nullptr,Low,.65);
    assert(Grab.Body.HandWeight[0]>.99 && Grab.Offset.Z<-.08);
    Smoothly(Travel::Catch,Air,From,nullptr,Low);

    // Under a balcony there is nothing for the feet.
    const Travelling Hanging=TravelPose(Travel::Leap,Under(Slab,3),From,Under(Slab,3),&Low,Slab,1.);
    assert(Hanging.Body.FootWeight[0]==0 && Hanging.Body.FootWeight[1]==0);

    // Nonsense in, nothing out.
    const Travelling Broken=TravelPose(Travel::Leap,{std::nan(""),0,0},From,Up,&Low,High,.5);
    assert(Broken.Body.HandWeight[0]==0 && Broken.Body.FootWeight[1]==0);
    assert(TravelFor("leap")==Travel::Leap && TravelFor("return")==Travel::Leap && TravelFor("shimmy")==Travel::Shimmy &&
        TravelFor("reach")==Travel::Reach && TravelFor("catch")==Travel::Catch && TravelFor("pull")==Travel::None &&
        TravelFor("lower")==Travel::None && TravelFor(nullptr)==Travel::None);
}
