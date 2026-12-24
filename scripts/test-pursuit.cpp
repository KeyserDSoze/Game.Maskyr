#include "MaskyrPursuit.h"
#include <cassert>
#include <cmath>
#include <iostream>

using namespace MaskyrPursuit;

static bool Near(double A,double B){return std::abs(A-B)<1e-6;}

static void RadarPointsRelativeToTheCamera()
{
    // Sector 3 is world yaw 90; with the camera at 90 the target lies straight ahead, at the top.
    assert(Near(RadarArc(3,1,90,0).Center,0));
    assert(Near(RadarArc(3,1,0,0).Center,90));
    assert(Near(RadarArc(0,1,90,0).Center,-90));
    assert(Near(RadarArc(11,1,-170,0).Center,140));
    assert(RadarArc(3,1,0,0).Half>=50&&RadarArc(3,1,0,0).Half<=65);
    assert(!RadarArc(-1,1,0,0).Visible&&!RadarArc(3,-1,0,0).Visible&&!RadarArc(12,1,0,0).Visible&&!RadarArc(3,4,0,0).Visible);
}

static void RadarGlowsAndBlinksAsTheTargetNears()
{
    const Radar Far=RadarArc(3,0,0,0),Near2=RadarArc(3,2,0,0);
    assert(Far.Visible&&Near2.Alpha>Far.Alpha&&Near2.Red>Near2.Blue);
    // Far readings are steady, near ones pulse, and at hand the whole ring blinks with no direction.
    assert(Near(RadarArc(3,0,0,.1).Alpha,Far.Alpha)&&Near(RadarArc(3,1,0,.3).Alpha,RadarArc(3,1,0,0).Alpha));
    assert(!Near(RadarArc(3,2,0,.2).Alpha,Near2.Alpha));
    const Radar Here=RadarArc(-1,3,45,0);
    assert(Here.Visible&&Near(Here.Half,180)&&Here.Red>Here.Green);
    double Low=1,High=0;
    for(int Frame=0;Frame<60;++Frame)
    {
        const double Alpha=RadarArc(-1,3,0,Frame/60.).Alpha;
        Low=std::min(Low,Alpha);High=std::max(High,Alpha);
    }
    assert(High-Low>.5&&Low>=0&&High<=1);
    assert(RadarArc(3,3,0,0).Visible==false);
}

static void PulleyWeightTradesPlacesWithTheRider()
{
    assert(Near(CounterweightHeight(10,-1,100),9.6));
    assert(Near(CounterweightHeight(10,0,0),9.6));
    assert(Near(CounterweightHeight(10,4,0),6));
    assert(Near(CounterweightHeight(10,10,0),.4));
    // Once the rider is off it is hauled back up over five seconds.
    assert(Near(CounterweightHeight(10,-1,0),.4));
    assert(Near(CounterweightHeight(10,-1,2.5),5));
    assert(Near(CounterweightHeight(10,-1,9),9.6));
}

static void CrescentSitsOnTheSideOfTheTarget()
{
    const auto Count=[](const Radar& Fix,int& Top,int& Bottom,int& Left,int& Right)
    {
        Top=Bottom=Left=Right=0;
        RadarRuns(Fix,40.,12.,2.,[&](double X,double Y,double Width)
        {
            assert(Width>0&&std::abs(X)<=48&&std::abs(X+Width)<=48&&std::abs(Y)<=48);
            const double Middle=X+Width*.5;
            Top+=Y<-20;Bottom+=Y>20;Left+=Middle<-20;Right+=Middle>20;
        });
    };
    int Top,Bottom,Left,Right;
    Count(RadarArc(0,1,0,0),Top,Bottom,Left,Right);
    assert(Top>0&&Bottom==0);
    Count(RadarArc(3,1,0,0),Top,Bottom,Left,Right);
    assert(Right>0&&Left==0);
    Count(RadarArc(9,1,0,0),Top,Bottom,Left,Right);
    assert(Left>0&&Right==0);
    Count(RadarArc(-1,3,0,0),Top,Bottom,Left,Right);
    assert(Top>0&&Bottom>0&&Left>0&&Right>0);
    Count(RadarArc(3,-1,0,0),Top,Bottom,Left,Right);
    assert(Top+Bottom+Left+Right==0);
    // The moon is thick in the middle and thin at its tips.
    const Radar Up=RadarArc(0,1,0,0);
    assert(InCrescent(0,-45,Up,40,12)&&!InCrescent(0,-47,Up,40,12));
    const double Tip=(Up.Half-2)*3.141592653589793/180;
    assert(InCrescent(40*std::sin(Tip),-40*std::cos(Tip),Up,40,12));
    assert(!InCrescent(45*std::sin(Tip),-45*std::cos(Tip),Up,40,12));
}

static void LockPrefersWhatIsAimedAtThenWhatIsNear()
{
    assert(LockScore(1,4)<LockScore(std::cos(.175),5));
    // Exactly aimed far away beats a neighbour well off the middle, not one almost centred.
    assert(LockScore(1,30)<LockScore(std::cos(.35),3));
    assert(LockScore(std::cos(.02),3)<LockScore(1,30));
    assert(LockScore(1.0000001,1)<=LockScore(1,1)&&std::isfinite(LockScore(1.0000001,1)));
    assert(LockKeep>LockReach&&LockReach>=45&&LockGrace>=1&&LockGrace<=2);
}

static void RidersAreFoundOnTheRopeAndOverTheEdge()
{
    Ride Found=OnPulley(0,0,3,9);
    assert(Found.Stage==1);
    assert(OnPulley(0,0,.05,9).Stage==0);
    Found=OnPulley(1.2,0,9,9);
    assert(Found.Stage==2&&Near(Found.Phase,.5));
    assert(OnPulley(2.4,0,9,9).Stage==2&&Near(OnPulley(2.4,0,9,9).Phase,1));
    assert(OnPulley(3.5,0,9,9).Stage==0&&OnPulley(0,.5,3,9).Stage==0&&OnPulley(.8,0,3,9).Stage==0);
    assert(OnPulley(0,0,NAN,9).Stage==0);
}

int main()
{
    RadarPointsRelativeToTheCamera();
    RadarGlowsAndBlinksAsTheTargetNears();
    PulleyWeightTradesPlacesWithTheRider();
    CrescentSitsOnTheSideOfTheTarget();
    LockPrefersWhatIsAimedAtThenWhatIsNear();
    RidersAreFoundOnTheRopeAndOverTheEdge();
    std::cout<<"pursuit presentation ok\n";
}
