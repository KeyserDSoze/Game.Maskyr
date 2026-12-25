#include "MaskyrSpatialBounds.h"
#include <cassert>
#include <limits>
int main()
{
    using namespace MaskyrSpatialBounds;
    assert(Point(80,64,22));
    assert(Foot(-79.5f,63.5f,20));
    assert(!Foot(80,0,0));
    assert(!Point(80.1f,0,0));
    assert(!Point(0,std::numeric_limits<float>::quiet_NaN(),0));
    // The piazza's ground slab and its boundary walls.
    assert(BoxSize(160,128,.4f));
    assert(BoxSize(.4f,128.4f,22));
    assert(BoxSize(160.4f,.4f,22));
    assert(!BoxSize(162,1,1));
    assert(!BoxSize(1,1,0));
    assert(MaxBoxes>=8192);
}
