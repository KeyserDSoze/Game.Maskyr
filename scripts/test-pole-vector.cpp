#include "../src/unreal/Source/Maskyr/Public/MaskyrFootPlacement.h"
#include <cassert>
#include <cmath>
#include <limits>
using namespace MaskyrPresentationMath::FootPlacement;
int main()
{
    Vec Projection,Pole;
    assert(TryPoleVector({0,0,90},{12,0,48},{0,0,8},Projection,Pole));
    assert(std::abs(Projection.Z-48)<1e-8);
    assert(std::abs(Pole.X-1)<1e-8&&std::abs(Pole.Z)<1e-8);
    assert(!TryPoleVector({0,0,90},{0,0,90},{0,0,8},Projection,Pole));
    assert(!TryPoleVector({0,0,90},{0,0,48},{0,0,8},Projection,Pole));
    assert(TryPoleVector({0,0,90},{12,0,48},{0,0,90},Projection,Pole));
    assert(std::abs(Length(Pole)-1)<1e-8);
    assert(!TryPoleVector({NAN,0,90},{12,0,48},{0,0,8},Projection,Pole));
    const Vec Hip{0,0,90},Knee{12,0,48},Ankle{0,0,8},Target{8,12,15};
    Solution Result;
    assert(Solve(Hip,Knee,Ankle,Target,Result));
    const Vec Axis=Sub(Target,Hip);
    const Vec Bend=Sub(Result.Knee,Hip);
    const Vec Perpendicular=Sub(Bend,Scale(Axis,Dot(Bend,Axis)/Dot(Axis,Axis)));
    const Vec Expected=Sub(Vec{1,0,0},Scale(Axis,Axis.X/Dot(Axis,Axis)));
    assert(Length(Sub(Scale(Perpendicular,1./Length(Perpendicular)),Scale(Expected,1./Length(Expected))))<1e-8);
}
