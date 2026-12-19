#include "../src/unreal/Source/Maskyr/Public/MaskyrFountainFlow.h"
#include <cassert>
#include <cmath>
#include <limits>
using namespace MaskyrFountainFlow;
int main()
{
    assert(Count==90);
    for(int frame=0;frame<600;++frame)
    {
        const double time=frame/60.;
        for(std::size_t i=0;i<Count;++i)
        {
            const auto p=Sample(i,time),q=Sample(i,time);
            assert(p.Width>=0.&&p.Length>=p.Width);
            assert(p.X==q.X&&p.Y==q.Y&&p.Z==q.Z);
            const double radius=std::hypot(p.X,p.Y);
            assert(radius>.70&&radius<1.46);
            assert(p.Z>=.82&&p.Z<=2.40);
            assert(std::isfinite(p.VX)&&std::isfinite(p.VY)&&std::isfinite(p.VZ));
        }
    }
    const auto invalid=Sample(0,std::numeric_limits<double>::quiet_NaN());
    assert(invalid.Width==0.);
    assert(Sample(Count,0.).Width==0.);
}
