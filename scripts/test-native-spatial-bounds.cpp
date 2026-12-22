#include "MaskyrSpatialBounds.h"
#include <cassert>
#include <limits>
int main()
{
    using namespace MaskyrSpatialBounds;
    assert(Point(60,50,20));
    assert(Foot(-59.5f,49.5f,18));
    assert(!Foot(60,0,0));
    assert(!Point(60.1f,0,0));
    assert(!Point(0,std::numeric_limits<float>::quiet_NaN(),0));
    assert(BoxSize(120.4f,100.4f,20));
    assert(!BoxSize(122,1,1));
    assert(!BoxSize(1,1,0));
    assert(MaxBoxes>=1024);
}
