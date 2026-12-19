#include "../src/unreal/Source/Maskyr/Public/MaskyrFootPlacement.h"
#include <cassert>
#include <cmath>
#include <limits>
using namespace MaskyrPresentationMath::FootPlacement;
static double Distance(Vec A,Vec B){return Length(Sub(A,B));}
int main()
{
    const Vec Hip{0,0,90},Knee{12,0,48},Ankle{0,0,8};
    Solution Result;
    assert(Solve(Hip,Knee,Ankle,Vec{0,0,15},Result));
    assert(std::abs(Distance(Hip,Result.Knee)-Distance(Hip,Knee))<1e-8);
    assert(std::abs(Distance(Result.Knee,Result.Ankle)-Distance(Knee,Ankle))<1e-8);
    assert(Distance(Result.Ankle,Vec{0,0,15})<1e-8);
    assert(Result.Knee.X>0);
    assert(!Solve(Hip,Knee,Ankle,Vec{0,0,-20},Result));
    assert(!Solve(Hip,Hip,Ankle,Ankle,Result));
    assert(!Solve(Hip,Vec{0,0,49},Ankle,Vec{1,0,15},Result));
    assert(!Solve(Hip,Knee,Ankle,Vec{0,0,std::numeric_limits<double>::quiet_NaN()},Result));
    assert(HeightCorrection(8,0,8)==0);
    assert(HeightCorrection(4,0,8)>0);
    assert(HeightCorrection(14,0,8)<0);
    assert(HeightCorrection(24,0,8)==0);
    assert(HeightCorrection(-100,0,8)==0);
    assert(HeightCorrection(std::numeric_limits<double>::infinity(),0,8)==0);
    assert(HeightCorrection(0,0,18)<=12);
    for(int I=1;I<=1000;++I)
    {
        const double Bend=2.+(I%27)*.5;
        const Vec H{0,0,90},K{Bend,0,48},A{0,0,8},T{0,0,9.+(I%10)};
        assert(Solve(H,K,A,T,Result));
        assert(std::abs(Distance(H,Result.Knee)-Distance(H,K))<1e-8);
        assert(std::abs(Distance(Result.Knee,Result.Ankle)-Distance(K,A))<1e-8);
        assert(std::abs(HeightCorrection(I%40,0,8))<=12);
    }
}
