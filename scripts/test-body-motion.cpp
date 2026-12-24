#include "MaskyrBodyMotion.h"
#include <cassert>
#include <cmath>
#include <iostream>
#include <string>

using namespace MaskyrPresentationMath::BodyMotion;

static double Distance(Vec A,Vec B){return Length(Sub(A,B));}
static bool Near(double A,double B,double Tolerance=1e-6){return std::abs(A-B)<=Tolerance;}

static void Sides()
{
    // Facing +X in Unreal axes puts the left hand on -Y.
    assert(Near(LeftOf({1,0,0}).Y,-1));
    assert(Near(LeftOf({0,-1,0}).X,-1));
    assert(NearerSide({0,0,0},{1,0,0},{.4,-.3,1})==0);
    assert(NearerSide({0,0,0},{1,0,0},{.4,.3,1})==1);
}

static void Limb()
{
    const Vec Root{0,0,140},Mid{20,0,121},End{35,2,100};
    Solution Out;
    assert(SolveToward(Root,Mid,End,{10,20,185},{1,0,-1},Out));
    assert(Near(Distance(Root,Out.Knee),Distance(Root,Mid),1e-6));
    assert(Near(Distance(Out.Knee,Out.Ankle),Distance(Mid,End),1e-6));
    assert(Distance(Out.Ankle,{10,20,185})<1e-6);
    // The elbow leans toward the requested side.
    Solution Other;
    assert(SolveToward(Root,Mid,End,{10,20,185},{-1,0,-1},Other));
    assert(Out.Knee.X>Other.Knee.X);
    // A target out of reach straightens the limb toward it instead of failing.
    assert(SolveToward(Root,Mid,End,{0,0,500},{1,0,0},Out));
    assert(Distance(Root,Out.Ankle)<=Distance(Root,Mid)+Distance(Mid,End));
    assert(Out.Ankle.Z>140&&Near(Out.Ankle.X,0,1e-6));
    assert(!SolveToward(Root,Root,End,{0,0,150},{1,0,0},Out));
    assert(!SolveToward(Root,Mid,End,{0,0,NAN},{1,0,0},Out));
}

// A facade climb beside a balcony: walk along the lower ledge, climb, step across.
static const Vec Balcony[]={{1.0,.55,3},{2.1,.55,3},{2.1,.55,6},{1.0,.55,6}};

static void Route()
{
    assert(LocateOnRoute(Balcony,4,{1.4,.55,3}).Where==Stage::Approach);
    const auto Wall=LocateOnRoute(Balcony,4,{2.1,.55,4.2});
    assert(Wall.Where==Stage::Wall&&Near(Wall.Rim.Z,6)&&Near(Wall.Exit.X,1.0));
    const auto Top=LocateOnRoute(Balcony,4,{1.55,.55,6});
    assert(Top.Where==Stage::TopOut&&Near(Top.Progress,.5,1e-3));
    assert(LocateOnRoute(Balcony,4,{5,.55,4}).Where==Stage::None);
    // A jump that catches the ledge starts beside the strip, in mid-air.
    const Vec Low[]={{2.1,.55,0},{2.1,.55,3},{1.0,.55,3}};
    assert(LocateOnRoute(Low,3,{2.6,.9,1.3}).Where==Stage::Wall);
    // The run-up to the wall is ordinary walking.
    assert(LocateOnRoute(Low,3,{2.6,.9,0}).Where==Stage::Approach);
    assert(LocateOnRoute(Low,3,{3.9,2.9,0}).Where==Stage::Approach);
    assert(LocateOnRoute(Low,3,{8,.55,0}).Where==Stage::None);
    // Furniture is one hop from start to finish, never a wall.
    const Vec Table[]={{2.35,0,0},{2.35,0,.9},{1.3,0,.9}};
    const auto Hop=LocateOnRoute(Table,3,{2.35,0,.45});
    assert(Hop.Where==Stage::TopOut&&Near(Hop.Progress,.45/1.95,1e-3));
    assert(LocateOnRoute(Table,3,{1.8,0,.9}).Where==Stage::TopOut);
    assert(LocateOnRoute(Table,3,{3.5,0,0}).Where==Stage::Approach);
    assert(LocateOnRoute(Low,1,{2.1,.55,1}).Where==Stage::None);
    assert(LocateOnRoute(nullptr,3,{2.1,.55,1}).Where==Stage::None);
    assert(Near(RouteFraction(Low,3,{2.1,.55,0}),0));
    assert(Near(RouteFraction(Low,3,{2.1,.55,3}),3/4.1,1e-6));
    assert(Near(RouteFraction(Low,3,{1.0,.55,3}),1));
}

static void Climbing()
{
    const Vec Outward{0,1,0},Rim{0,.55,9},Exit{0,-.9,9};
    // Far below the edge both hands and feet work on the wall.
    Limbs Previous=ClimbPose({0,.55,2},Outward,Rim,Exit,nullptr,0);
    assert(Previous.HandWeight[0]==1&&Previous.HandWeight[1]==1&&Previous.FootWeight[0]==1&&Previous.FootWeight[1]==1);
    assert(Previous.IntoWall>.15&&Previous.IntoWall<.3);
    int Moves[2]={0,0},Planted[2]={0,0};bool Moving[2]={false,false};
    for(int Step=1;Step<=400;++Step)
    {
        const Vec Feet{0,.55,2+Step*.01};
        const Limbs Now=ClimbPose(Feet,Outward,Rim,Exit,nullptr,0);
        for(int Side=0;Side<2;++Side)
        {
            // Hands stay above the shoulders' working range and feet below the hips.
            const double Hand=Now.Hand[Side].Z-Feet.Z,Foot=Now.Foot[Side].Z-Feet.Z;
            assert(Hand>1.15&&Hand<1.95);assert(Foot>.0&&Foot<.8);
            const double Jump=Distance(Now.Hand[Side],Previous.Hand[Side]);
            assert(Jump<.08);
            const bool Move=Jump>.002;
            if(Move&&!Moving[Side])++Moves[Side];
            if(!Move)++Planted[Side];
            Moving[Side]=Move;
        }
        // One hand is always holding the wall.
        assert(Distance(Now.Hand[0],Previous.Hand[0])<.002||Distance(Now.Hand[1],Previous.Hand[1])<.002);
        Previous=Now;
    }
    for(int Side=0;Side<2;++Side)
    {
        // Four metres of climbing are about four reaches per hand, mostly planted.
        assert(Moves[Side]>=3&&Moves[Side]<=5);
        assert(Planted[Side]>150);
    }
    // A leap arriving from further out still puts its hands on the wall.
    const Limbs Far=ClimbPose({0,1.2,2},Outward,Rim,Exit,nullptr,0),Close=ClimbPose({0,.55,2},Outward,Rim,Exit,nullptr,0);
    for(int Side=0;Side<2;++Side)assert(Distance(Far.Hand[Side],Close.Hand[Side])<1e-6);
    // Left hand stays on the body's left (-X when facing -Y).
    assert(Previous.Hand[0].X<0&&Previous.Hand[1].X>0&&Previous.Foot[0].X<0&&Previous.Foot[1].X>0);
}

static void Holds()
{
    const Vec Outward{0,1,0},Rim{0,.55,9},Exit{0,-.9,9};
    const Vec Feet{0,.55,2};
    const Limbs Free=ClimbPose(Feet,Outward,Rim,Exit,nullptr,0);
    Hold Near_{{Free.Hand[0].X-.1,.12,Free.Hand[0].Z-.04},{0,1,0}};
    const Limbs Snapped=ClimbPose(Feet,Outward,Rim,Exit,&Near_,1);
    assert(Distance(Snapped.Hand[0],Near_.Point)<.15);
    assert(Distance(Snapped.Hand[1],Free.Hand[1])<1e-9);
}

static void Edge()
{
    const Vec Outward{0,1,0},Rim{0,.55,6},Roof{0,-.9,6};
    // Within reach of a roof edge both hands grip it.
    const Limbs Grip=ClimbPose({0,.55,4.6},Outward,Rim,Roof,nullptr,0);
    for(int Side=0;Side<2;++Side)assert(Near(Grip.Hand[Side].Z,6.03,.02)&&Grip.Hand[Side].Y<.3);
    // The hands never climb above the edge.
    for(double Z=3;Z<6;Z+=.05)
    {
        const Limbs Now=ClimbPose({0,.55,Z},Outward,Rim,Roof,nullptr,0);
        for(int Side=0;Side<2;++Side)assert(Now.Hand[Side].Z<=6.0301);
    }
    // They let go once the body has pulled itself above it.
    const Limbs Over=ClimbPose({0,.55,5.9},Outward,Rim,Roof,nullptr,0);
    assert(Over.HandWeight[0]<.05&&Over.FootWeight[0]<.05);
    // Beside a balcony only the nearer hand reaches sideways for its edge.
    const Limbs Side=ClimbPose({0,.55,4.6},Outward,Rim,{1.1,.55,6},nullptr,0);
    assert(Side.Hand[1].X>.4&&Side.Hand[0].X<0);
}

static void Takedowns()
{
    const Vec Victim{0,0,0},Forward{1,0,0};
    assert(RearTakedown({-.8,0,0},Victim,Forward));
    assert(!RearTakedown({.8,0,0},Victim,Forward));
    assert(!RearTakedown({0,.8,0},Victim,Forward));
    const Vec Behind=TakedownStand(Victim,Forward,true),Front=TakedownStand(Victim,Forward,false);
    assert(Behind.X<-.35&&Front.X>.45);
    for(const bool Rear:{true,false})
    {
        const Vec Stand=TakedownStand(Victim,Forward,Rear);
        const Limbs Start=TakedownPose(Stand,Victim,Forward,Rear,0);
        assert(Start.HandWeight[0]==0&&Start.HandWeight[1]==0);
        const Limbs Chamber=TakedownPose(Stand,Victim,Forward,Rear,.42);
        const Limbs Strike=TakedownPose(Stand,Victim,Forward,Rear,.66);
        const Limbs End=TakedownPose(Stand,Victim,Forward,Rear,1);
        assert(Strike.HandWeight[0]==1&&Strike.HandWeight[1]==1);
        assert(End.HandWeight[0]==0&&End.HandWeight[1]==0);
        // The blade draws back, then drives into the target.
        assert(std::abs(Chamber.Hand[1].X)>std::abs(Strike.Hand[1].X)+.1);
        // Both targets are within an arm of the attacker's shoulders.
        const Vec Facing{Rear?1.:-1.,0,0};
        for(int Side=0;Side<2;++Side)
        {
            const Vec Shoulder=Add(Add(Stand,Vec{0,0,1.4}),Scale(LeftOf(Facing),Side==0?.18:-.18));
            assert(Distance(Shoulder,Strike.Hand[Side])<.56);
        }
    }
    assert(Near(GhostTurn(0),0)&&Near(GhostTurn(2),180));
}

static void Air()
{
    assert(!RunningTakeoff(0)&&!RunningTakeoff(2.2)&&RunningTakeoff(5)&&!RunningTakeoff(NAN));
    assert(LandingFor(1.1,5)==Landing::Soft);
    assert(LandingFor(3,5)==Landing::Roll);
    assert(LandingFor(3,.4)==Landing::Heavy);
    assert(LandingFor(NAN,5)==Landing::Soft);
}

// Every authored climb in the district is recognised along its own path.
static int CheckLayout()
{
    int Count=0,Walls=0,Hops=0,Total=0;
    if(!(std::cin>>Total)||Total<1||Total>4096)return 1;
    for(int Link=0;Link<Total;++Link)
    {
        Vec Path[12];
        if(!(std::cin>>Count)||Count<2||Count>12)return 1;
        for(int I=0;I<Count;++I)if(!(std::cin>>Path[I].X>>Path[I].Y>>Path[I].Z))return 1;
        const auto Foot=LocateOnRoute(Path,Count,Path[0]);
        const bool Low=Path[Count-1].Z-Path[0].Z<1.3;
        if(Low)
        {
            if(LocateOnRoute(Path,Count,Path[Count-1]).Where!=Stage::TopOut)return 2;
            ++Hops;continue;
        }
        const Vec Rim=Foot.Rim;
        // Halfway up the strip the body is on the wall; at the end it is stepping across.
        if(LocateOnRoute(Path,Count,{Rim.X,Rim.Y,(Path[0].Z+Rim.Z)/2}).Where!=Stage::Wall)return 3;
        if(LocateOnRoute(Path,Count,Path[Count-1]).Where!=Stage::TopOut)return 4;
        ++Walls;
    }
    std::cout<<Walls<<" "<<Hops<<"\n";
    return 0;
}

int main(int argc,char** argv)
{
    if(argc==2&&std::string(argv[1])=="--layout")return CheckLayout();
    Sides();Limb();Route();Climbing();Holds();Edge();Takedowns();Air();
    return 0;
}
