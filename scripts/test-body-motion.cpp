#include "MaskyrBodyMotion.h"
#include <cassert>
#include <cmath>
#include <iostream>
#include <string>
#include <vector>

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

static void Ledges()
{
    // A six metre roof edge along X with open air toward +Y.
    const Ledge Wall{{-2,0,6},{2,0,6},{0,1,0},true},Higher{{-2,0,9},{2,0,9},{0,1,0},true};
    const Ledge Other{{2,0,6},{2,-3,6},{1,0,0},true};
    const Ledge All[]={Wall,Higher,Other};
    const Vec Facing{0,-1,0},Hung{0,HangOut,6-HangDrop};
    assert(FindLedge(All,3,Hung,Facing,-1)==0);
    // Climbing down and pulling up keep the same edge, though another one hangs above.
    assert(FindLedge(All,3,{0,-.6,6},Facing,-1)==0);
    assert(FindLedge(All,3,{0,.5,6},Facing,0)==0);
    // Round the corner the body faces the other wall.
    assert(FindLedge(All,3,{2.5,-1,6-HangDrop},{-1,0,0},0)==2);
    assert(FindLedge(All,3,{0,6,0},Facing,-1)==-1);
    assert(FindLedge(All,3,Hung,{0,1,0},-1)==-1);
    assert(FindLedge(nullptr,0,Hung,Facing,-1)==-1);

    const Limbs Still=HangPose(Hung,Wall,false);
    // Facing the wall toward -Y the left hand is on -X.
    assert(Still.Hand[0].X<-.1&&Still.Hand[1].X>.1);
    for(int Side=0;Side<2;++Side)
    {
        assert(Near(Still.Hand[Side].Z,6.02,.01)&&std::abs(Still.Hand[Side].Y)<.05&&Still.HandWeight[Side]>.99);
        assert(Still.FootWeight[Side]>.99&&Still.Foot[Side].Y<.12&&Still.Foot[Side].Z>Hung.Z+.1&&Still.Foot[Side].Z<Hung.Z+.7);
        // The drawn body closes on the wall until the arms reach the edge.
        const Vec Shoulder{Hung.X+(Side==0?-.18:.18),Hung.Y-Still.IntoWall,Hung.Z+1.45};
        assert(Distance(Shoulder,Still.Hand[Side])<.66);
    }
    // Moving along the edge, one hand reaches while the other holds its place.
    int Lifted=0;
    for(double X=-1;X<1;X+=.02)
    {
        const Limbs Now=HangPose({X,HangOut,6-HangDrop},Wall,true),Next=HangPose({X+.02,HangOut,6-HangDrop},Wall,true);
        const bool Held0=Near(Now.Hand[0].X,Next.Hand[0].X,1e-6),Held1=Near(Now.Hand[1].X,Next.Hand[1].X,1e-6);
        Lifted+=Now.Hand[0].Z>6.04;
        assert(Held0||Held1);
        for(int Side=0;Side<2;++Side)
            assert(std::abs(Now.Hand[Side].X-Next.Hand[Side].X)<.08&&std::abs(Now.Hand[Side].X-X)<.45);
    }
    assert(Lifted>5);
    // Hands stay on the stone at the end of an edge.
    const Limbs End=HangPose({2,HangOut,6-HangDrop},Wall,false);
    assert(End.Hand[0].X<=2.0001&&End.Hand[1].X<=2.0001);
    // Under a balcony slab the feet have nothing to brace on.
    const Limbs Slab=HangPose(Hung,{Wall.A,Wall.B,Wall.Outward,false},false);
    assert(Slab.FootWeight[0]==0&&Slab.FootWeight[1]==0&&Slab.HandWeight[0]>.99);
    // Over the edge itself the hands let go.
    assert(HangPose({0,-.6,6},Wall,false).HandWeight[0]<.05);
    // The clamber runs from hanging (0) to standing on top (1) without a jump.
    double Last=LedgePhase(Wall,{0,HangOut,6-1.1});
    assert(Near(Last,0,1e-6));
    for(double Z=6-1.1;Z<=6;Z+=.05){const double Now=LedgePhase(Wall,{0,HangOut,Z});assert(Now>=Last&&Now-Last<.1);Last=Now;}
    for(double Y=HangOut;Y>=-.8;Y-=.05){const double Now=LedgePhase(Wall,{0,Y,6});assert(Now>=Last-1e-9&&Now-Last<.1);Last=Now;}
    assert(Last>.95&&LedgePhase(Wall,Hung)<0);

    // Holds take only the hands. There is no clamber over one, and mid leap the hands go on to the next.
    const Ledge Low{{-2,0,3},{2,0,3},{0,1,0},true,true},High{{-2,0,4.6},{2,0,4.6},{0,1,0},true,true};
    const Ledge Courses[]={Low,High};
    assert(FindLedge(Courses,2,{0,HangOut,3-HangDrop},Facing,-1)==0);
    assert(FindLedge(Courses,2,{0,HangOut,3-HangDrop+.4},Facing,0)==0);
    assert(FindLedge(Courses,2,{0,HangOut,3-HangDrop+1.2},Facing,0)==1);
    assert(FindLedge(Courses,2,{0,HangOut,4.6-HangDrop-1.2},Facing,1)==0);
    // Between the last hold and the roof rim above it.
    const Ledge Both[]={High,{{-2,0,6.2},{2,0,6.2},{0,1,0},true}};
    assert(FindLedge(Both,2,{0,HangOut,4.6-HangDrop+1.2},Facing,0)==1);
    assert(FindLedge(Both,2,{0,HangOut,6.2-HangDrop-1.2},Facing,1)==0);
    assert(LedgePhase(Low,{0,HangOut,3-.5})<0);
    assert(!AtRim(Low,{0,-.6,3},{0,1,0}));

    // The rim hint needs the body turned outward, close to the edge of the same floor.
    assert(AtRim(Wall,{0,-.6,6},{0,1,0}));
    assert(!AtRim(Wall,{0,-.6,6},{0,-1,0})&&!AtRim(Wall,{0,-2,6},{0,1,0})&&!AtRim(Wall,{0,-.6,3},{0,1,0})&&!AtRim(Wall,{4,-.6,6},{0,1,0}));
}

static void Drops()
{
    const Vec Roof{0,0,6},Street{0,2.5,0},Ahead{0,1,0};
    assert(DropTarget(Roof,Ahead,Street,false));
    assert(!DropTarget(Roof,{0,-1,0},Street,false)&&DropTarget(Roof,{0,-1,0},Street,true));
    // Marking somebody stretches the reach, as on the server: 7 m across and 14.5 m down.
    assert(!DropTarget(Roof,Ahead,{0,2.5,5},true)&&DropTarget(Roof,Ahead,{0,6,0},true)&&!DropTarget(Roof,Ahead,{0,6,0},false));
    assert(!DropTarget(Roof,Ahead,{0,7.5,0},true)&&DropTarget({0,0,12},Ahead,Street,true)&&!DropTarget({0,0,12},Ahead,Street,false));
    assert(!DropTarget({0,0,15},Ahead,Street,true));
    const Limbs Dive=PlungePose({0,0,3},{1,0,0});
    // The blade hand is raised over the head and the other reaches for the target.
    assert(Dive.Hand[1].Z>3+1.8&&Dive.Hand[0].X>.4&&Dive.Hand[0].Z<3+1.5);
    for(int Side=0;Side<2;++Side)assert(Dive.HandWeight[Side]>.9&&Dive.FootWeight[Side]>.5&&Dive.Foot[Side].Z>3);
    assert(PlungePose({0,0,3},{0,0,0}).HandWeight[0]==0);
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

// From every exported edge's own hang position the client finds an edge holding that point.
static int CheckLedges()
{
    int Total=0;
    if(!(std::cin>>Total)||Total<1||Total>4096)return 1;
    std::vector<Ledge> All(Total);
    for(Ledge& Edge:All)
    {
        int Wall=0;
        if(!(std::cin>>Edge.A.X>>Edge.A.Y>>Edge.A.Z>>Edge.B.X>>Edge.B.Y>>Edge.B.Z>>Edge.Outward.X>>Edge.Outward.Y>>Wall))return 1;
        Edge.Wall=Wall!=0;
    }
    for(const Ledge& Edge:All)
    {
        const Vec Middle=Mix(Edge.A,Edge.B,.5),Facing=Scale(Edge.Outward,-1);
        const Vec Hung=Add(Middle,Add(Scale(Edge.Outward,HangOut),{0,0,-HangDrop}));
        const int Found=FindLedge(All.data(),Total,Hung,Facing,-1);
        LedgeSample S;
        if(Found<0||!Measure(All[Found],Hung,S)||std::abs(S.Below-HangDrop)>.01||std::abs(S.Out-HangOut)>.01||
           S.Along< -.01||S.Along>S.Length+.01)return 2;
        if(!AtRim(Edge,Add(Middle,Scale(Edge.Outward,-.6)),Edge.Outward))return 3;
    }
    std::cout<<Total<<"\n";
    return 0;
}

// A parry is shaken off on the feet; a stun knocks the figure down once and it gets up as it ends.
static void Stuns()
{
    constexpr double Tick=1./30.;
    // What is seen, tick by tick, while the public flag stays raised for so many ticks.
    const auto Play=[](int Ticks,StunClock& Clock,double From)
    {
        std::vector<StunPose> Seen;
        for(int I=0;I<Ticks;++I)Seen.push_back(StunAt(Clock.Since(true,From+I*Tick)));
        Clock.Since(false,From+Ticks*Tick);
        return Seen;
    };
    StunClock Clock;
    // Twelve ticks, even seen a tick or two late, never knock anybody down.
    for(const auto& Each:Play(14,Clock,10.))assert(Each.Stage==Stunned::Stagger);
    // A hundred and fifty: a stumble, one fall, on the ground, one rise.
    const auto Long=Play(150,Clock,20.);
    int Changes=0;
    for(size_t I=1;I<Long.size();++I)
    {
        assert(Long[I].Phase>=0&&Long[I].Phase<1);
        if(Long[I].Stage!=Long[I-1].Stage){++Changes;assert(static_cast<int>(Long[I].Stage)==static_cast<int>(Long[I-1].Stage)+1);}
        else assert(Long[I].Phase>=Long[I-1].Phase);
    }
    assert(Changes==2&&Long.front().Stage==Stunned::Stagger);
    assert(Long[75].Stage==Stunned::Fall&&Long[75].Phase>.99);
    assert(Long.back().Stage==Stunned::GetUp&&Long.back().Phase>.95);
    // The next blow starts over.
    assert(Play(5,Clock,40.).front().Stage==Stunned::Stagger);
    // A flag that stays up longer than the five seconds, as on a slow server, never plays a second fall:
    // nobody already stunned can be stunned again.
    const auto Slow=Play(230,Clock,50.);
    for(size_t I=151;I<Slow.size();++I)assert(Slow[I].Stage==Stunned::GetUp&&Slow[I].Phase>.99);
    assert(Clock.Since(false,70.)<0);
}

// One footfall for each foot, whether it is read from the clip or from the ground covered.
static void Footfalls()
{
    StepCadence Steps;
    // The clip's feet land just after its start and its middle: two a cycle, at any frame rate.
    for(const double Frame:{.004,.031,.2})
    {
        Steps.Reset();
        int Heard=0;
        for(double Cycle=.3;Cycle<10.3;Cycle+=Frame)
            if(Steps.Contact(Cycle-std::floor(Cycle)))
            {
                ++Heard;
                const double Since=std::fmod(Cycle-.045+.5,.5);
                assert(Since<=Frame+1e-9);
            }
        assert(Heard>=19&&Heard<=21);
    }
    // A clip stepping back a little, as when it is restarted, makes no sound.
    Steps.Reset();
    assert(!Steps.Contact(.5)&&Steps.Contact(.6)&&!Steps.Contact(.5));
    // Unseen, by distance: a step each half stride, and none for a teleport.
    Steps.Reset();
    assert(!Steps.Advance(60,100)&&Steps.Advance(60,100)&&!Steps.Advance(60,100)&&Steps.Advance(60,100));
    assert(!Steps.Advance(200,100)&&!Steps.Advance(60,100));
}

// Into a start and back out of a stop, and upright again soon after either.
static void Starting()
{
    Momentum Push;
    assert(Push.Pitch(0,0)==0);
    double Most=0,Least=0,Speed=0,Degrees=0;
    for(int I=0;I<240;++I)
    {
        const double Goal=I<120?5.:0.;
        Speed+=(Goal-Speed)*(1.-std::exp(-12./60.));
        Degrees=Push.Pitch(Speed,1./60.);
        Most=std::max(Most,Degrees);Least=std::min(Least,Degrees);
        if(I==100||I==239)assert(std::abs(Degrees)<.5);
    }
    assert(Most>3.5&&Most<=8&&Least<-3.5&&Least>=-8);
    // Somebody first seen already running is not thrown forward.
    Momentum Seen;
    assert(Seen.Pitch(5,1./60.)==0&&std::abs(Seen.Pitch(5,1./60.))<1e-9);
}

static void Seats()
{
    const auto Run=[](SeatClock& Chair,bool Sit,bool Still,double From,double Until)
    {
        SeatPose Last;
        for(double Now=From;Now<Until;Now+=1./60.)Last=Chair.Step(Sit,Still,Now);
        return Last;
    };
    // Already seated when first seen: there is nothing to play.
    SeatClock Chair;
    assert(Chair.Step(true,true,1.).Stage==Seating::Seated);
    Chair.Reset();
    Run(Chair,false,false,0,1);
    SeatPose Pose=Chair.Step(true,true,1.);
    assert(Pose.Stage==Seating::Down&&Pose.Phase==0);
    Pose=Run(Chair,true,true,1.,1.7);
    assert(Pose.Stage==Seating::Down&&Pose.Phase>.4&&Pose.Phase<.6);
    assert(Run(Chair,true,true,1.7,3.).Stage==Seating::Seated);
    // Getting up where one is, the whole of it; walking off, only the start.
    assert(Chair.Step(false,true,3.).Stage==Seating::Up);
    assert(Run(Chair,false,true,3.,3.8).Stage==Seating::Up);
    assert(Run(Chair,false,true,3.8,4.2).Stage==Seating::None);
    Run(Chair,true,true,5,7);
    assert(Run(Chair,false,false,7,7.3).Stage==Seating::Up);
    assert(Run(Chair,false,false,7.3,7.5).Stage==Seating::None);
    // Called away while still on the way down, one is simply standing.
    Run(Chair,true,true,8,8.3);
    assert(Chair.Step(false,false,8.3).Stage==Seating::None);
    // Knocked off a seat, the next sitting is played again.
    Run(Chair,true,true,9,11);Chair.Leave();
    assert(Chair.Step(true,true,11.).Stage==Seating::Down);
}

// A load is held clear of the chest, a hand on each side and within reach.
static void Carrying()
{
    for(const double Half:{.17,.25,.29,.35})
    {
        const Vec Feet{2,3,1},Forward{0,1,0};
        const Vec Load=CarriedAt(Feet,Forward,Half),Left=LeftOf(Forward);
        assert(Load.Y-Feet.Y-Half>=.2&&Near(Load.Z-Feet.Z,CarryHeight));
        const Limbs Pose=CarryPose(Feet,Forward,Half);
        for(int Side=0;Side<2;++Side)
        {
            const double Sign=Side==0?1.:-1.;
            const Vec Shoulder=Add(Feet,Add(Scale(Left,Sign*.18),{0,0,1.45}));
            assert(Pose.HandWeight[Side]==1&&Pose.FootWeight[Side]==0);
            assert(Dot(Sub(Pose.Hand[Side],Load),Left)*Sign>=Half);
            assert(Distance(Shoulder,Pose.Hand[Side])<.66);
        }
    }
    assert(CarryPose({0,0,0},{0,0,0},.2).HandWeight[0]==0);
}

int main(int argc,char** argv)
{
    if(argc==2&&std::string(argv[1])=="--layout")return CheckLayout();
    if(argc==2&&std::string(argv[1])=="--ledges")return CheckLedges();
    Sides();Limb();Route();Climbing();Holds();Edge();Takedowns();Air();Ledges();Drops();Stuns();
    Footfalls();Starting();Seats();Carrying();
    return 0;
}
