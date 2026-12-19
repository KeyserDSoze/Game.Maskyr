#include "../src/unreal/Source/Maskyr/Public/MaskyrHandContact.h"
#include <cassert>
#include <cmath>
#include <limits>
#include <iostream>
#include <string>
#include <vector>
using namespace MaskyrPresentationMath::HandContact;
using MaskyrPresentationMath::FootPlacement::Length;
using MaskyrPresentationMath::FootPlacement::Sub;
static int CheckLayout()
{
    int Count=0,Samples=0;
    if(!(std::cin>>Count)||Count<1||Count>2048)return 1;
    std::vector<Hold> Holds(Count);
    for(auto& H:Holds)
        if(!(std::cin>>H.Point.X>>H.Point.Y>>H.Point.Z>>H.Normal.X>>H.Normal.Y))return 1;
    if(!(std::cin>>Samples)||Samples<1||Samples>20000)return 1;
    int Either=0,Both=0;
    for(int I=0;I<Samples;++I)
    {
        Vec Feet{},Out{};
        if(!(std::cin>>Feet.X>>Feet.Y>>Feet.Z>>Out.X>>Out.Y))return 1;
        Contact L,R;
        const bool Left=Select(Holds.data(),Count,Feet,Out,0,L);
        const bool Right=Select(Holds.data(),Count,Feet,Out,1,R);
        Either+=Left||Right;Both+=Left&&Right;
        if((Left&&(!(L.Weight>0.)||L.Weight>1.))||(Right&&(!(R.Weight>0.)||R.Weight>1.)))return 1;
    }
    std::cout<<Samples<<" "<<Either<<" "<<Both<<"\n";
    return 0;
}
int main(int argc,char** argv)
{
    if(argc==2&&std::string(argv[1])=="--layout")return CheckLayout();
    const Vec Feet{0,0,0},Out{0,1,0};
    const Hold Holds[]={{{-.2,0,1.3},{0,1,0}},{{.2,0,1.5},{0,1,0}},
                        {{0,0,1.4},{0,-1,0}},{{0,4,1.4},{0,1,0}}};
    Contact Left,Right;
    assert(Select(Holds,4,{0,.4,0},Out,0,Left));
    assert(Select(Holds,4,{0,.4,0},Out,1,Right));
    assert(Left.Weight>0&&Right.Weight>0&&Left.Target.X<Right.Target.X);
    Contact None;
    assert(!Select(Holds,4,{0,4,0},Out,0,None));
    assert(!Select(Holds,4,Feet,{0,0,0},0,None));
    assert(!Select(Holds,4,Feet,Out,2,None));
    assert(!Select(nullptr,0,Feet,Out,0,None));
    assert(!Select(Holds,4,{0,0,std::numeric_limits<double>::quiet_NaN()},Out,0,None));
    Vec Target;
    assert(BoundedTarget({0,0,0},{.2,0,0},1,Target));
    assert(Length(Target)<=.14000001);
    assert(!BoundedTarget({0,0,0},{1,0,0},0,Target));
    assert(!BoundedTarget({0,0,0},{1,0,0},1,Target)); // stale contact
    Solution Arm;
    const Vec Shoulder{0,0,0},Elbow{.25,.12,0},Wrist{.52,0,0};
    assert(Solve(Shoulder,Elbow,Wrist,{.49,.02,0},Arm));
    assert(std::abs(Length(Sub(Arm.Knee,Shoulder))-Length(Sub(Elbow,Shoulder)))<1e-8);
    assert(std::abs(Length(Sub(Arm.Ankle,Arm.Knee))-Length(Sub(Wrist,Elbow)))<1e-8);
    for(int I=1;I<1000;++I)
    {
        const double D=I*.0005;
        if(BoundedTarget({0,0,0},{D,0,0},.8,Target))
            assert(Length(Sub(Target,{0,0,0}))<=.14000001);
    }
}
