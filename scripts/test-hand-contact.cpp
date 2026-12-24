#include "../src/unreal/Source/Maskyr/Public/MaskyrHandContact.h"
#include <cassert>
#include <cmath>
using namespace MaskyrPresentationMath::HandContact;
int main()
{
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
