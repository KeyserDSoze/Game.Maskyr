#include "MaskyrActivity.h"
#include <cassert>
#include <cmath>

using namespace MaskyrActivity;

int main()
{
    // Standing still on the spot, facing the piece: the same test for every body.
    assert(AtSpot(0,0,0,1,0,1,0,0));
    assert(AtSpot(.3,.3,.1,.9,.3,1,0,.1));
    assert(!AtSpot(.5,0,0,1,0,1,0,0));
    assert(!AtSpot(0,0,3.6,1,0,1,0,0));
    assert(!AtSpot(0,0,0,0,1,1,0,0));
    assert(!AtSpot(0,0,0,1,0,1,0,1.4));
    assert(!AtSpot(NAN,0,0,1,0,1,0,0));
    assert(!AtSpot(0,0,0,0,0,1,0,0));

    for(const Kind Use:{Kind::Work,Kind::Browse,Kind::Kneel,Kind::Drink})
    {
        assert(Phase(Use,0)==0.f);
        float Previous=0.f;bool Moved=false;
        for(double T=0;T<20;T+=1./60.)
        {
            const float Now=Phase(Use,T);
            assert(Now>=0.f&&Now<=1.f);
            // Apart from a cycle restarting from the standing pose, time advances smoothly.
            const bool Restart=Previous>.99f&&Now<.05f;
            assert(Restart||std::fabs(Now-Previous)<.03f);
            Moved=Moved||Now>.5f;Previous=Now;
        }
        assert(Moved);
    }
    // A kneeling worker stays down instead of bobbing up and down.
    for(double T=1.;T<30;T+=.1)assert(Phase(Kind::Kneel,T)>=.19f&&Phase(Kind::Kneel,T)<=.71f);
    assert(Phase(Kind::None,5)==0.f&&Phase(Kind::Work,-1)==0.f);
    // Only a body set exactly on a seat, looking out from it, sits.
    assert(AtSeat(.05,0,0,0,1,0,1,0));
    assert(!AtSeat(.3,0,0,0,1,0,1,0)&&!AtSeat(0,0,0,.5,.87,0,1,0)&&!AtSeat(0,0,.5,0,1,0,1,0)&&!AtSeat(0,0,0,0,1,0,1,1.));
    // Lying down, the head ends on the pillows of a 2.1 m bed and the feet stay on it.
    const Rest Down=LyingRoot(10,5,4,1,0);
    assert(Down.FaceX==-1&&Down.FaceY==0&&Down.Z>4.4&&Down.Z<4.6&&Down.Y==5);
    const double Head=Down.X+.89,Feet=Down.X-.56;
    assert(Head>10.6&&Head<10.85&&Feet>10-1.05);
    return 0;
}
