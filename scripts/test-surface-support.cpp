#include "../src/unreal/Source/Maskyr/Public/MaskyrSurfaceSupport.h"
#include <cassert>
#include <cmath>
#include <limits>
using namespace MaskyrSpatial::SurfaceSupport;

int main()
{
    Projection P;
    assert(Project({0,0,1},{30,0,0},P));
    assert(P.Height==0.&&P.Allowance==0.);
    assert(Accepts(P,0.9,{0,0,1}));
    assert(!Accepts(P,1.1,{0,0,1}));
    assert(Project({.6,0,.8},{30,0,0},P));
    assert(std::abs(P.Height+22.5)<1e-8);
    assert(std::abs(P.Allowance-22.5)<1e-8);
    assert(Accepts(P,-22.5,{.6,0,.8}));
    assert(!Accepts(P,0,{.6,0,.8}));
    assert(!Accepts(P,-22.5,{.9,0,.1}));
    assert(!Project({1,0,.5},{30,0,0},P));
    assert(!Project({0,0,0},{30,0,0},P));
    assert(!Project({NAN,0,1},{30,0,0},P));
    assert(!Project({0,0,1},{INFINITY,0,0},P));
    assert(!Project({0,0,1},{0,0,1},P));
    for(int I=0;I<1000;++I)
    {
        const double X=(I%31)-15,Y=(I%17)-8;
        assert(Project({.3,.4,1},{X,Y,0},P));
        assert(std::abs(P.Height+X*.3+Y*.4)<1e-8);
        assert(std::abs(P.Height)<=P.Allowance+1e-8);
    }
}
