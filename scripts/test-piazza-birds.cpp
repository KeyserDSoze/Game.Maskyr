#include "../src/unreal/Source/Maskyr/Public/MaskyrPiazzaBirds.h"
#include <cassert>
#include <cmath>
#include <limits>

using namespace MaskyrPiazzaBirds;
int main()
{
    assert(Anchors.size()==10);
    Bird idle;
    idle.Reset(0);
    for(int i=0;i<600;++i)idle.Advance(1./60.,nullptr,0);
    assert(!idle.Flying && idle.Height()==0.);
    assert(Distance(idle.Position(),Anchors[0])<=1.15);
    Bird a,b;
    a.Reset(0);b.Reset(0);
    const Point threat{Anchors[0].X-.6,Anchors[0].Y};
    a.Advance(1./60.,&threat,1);
    assert(a.Flying);
    bool lifted=false;
    for(int i=0;i<60;++i)
    {
        const Point previous=a.Position();
        a.Advance(1./60.,&threat,1);
        assert(Distance(previous,a.Position())<.12);
        assert(Distance(a.Position(),Anchors[0])<=1.151);
        lifted=lifted||a.Height()>.5;
    }
    assert(lifted&&!a.Flying);
    assert(a.Position().X>Anchors[0].X+.5);
    // The same inputs produce identical presentation state.
    Bird c,d;c.Reset(3);d.Reset(3);
    for(int i=0;i<500;++i){c.Advance(.02,nullptr,0);d.Advance(.02,nullptr,0);}
    assert(Distance(c.Position(),d.Position())<1e-10);
    const Point before=c.Position();
    c.Advance(-1.,nullptr,0);
    c.Advance(std::numeric_limits<double>::quiet_NaN(),nullptr,0);
    assert(Distance(before,c.Position())==0.);
    // A long rendering hitch cannot teleport the bird outside its clear area.
    c.Advance(50.,nullptr,0);
    assert(Distance(c.Position(),Anchors[3])<=1.151);
}
