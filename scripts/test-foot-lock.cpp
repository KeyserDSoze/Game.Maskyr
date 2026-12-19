#include "../src/unreal/Source/Maskyr/Public/MaskyrFootLock.h"
#include <cassert>
#include <cmath>
#include <limits>
using namespace MaskyrPresentationMath::FootPlacement;
int main()
{
    FootLock Lock;
    Vec P{0,0,8},Offset{};
    for(int I=0;I<20;++I){P.X+=.3;Offset=Lock.Step(P,0.,1./60.,true);}
    assert(Lock.Mode==FootLock::State::Locked);
    assert(Offset.X<0&&std::abs(Offset.X)<=6.0001&&Offset.Z==0);
    for(int I=0;I<12;++I){P.X+=6;P.Z=20;Offset=Lock.Step(P,12.,1./60.,true);}
    assert(Lock.Mode!=FootLock::State::Locked);
    assert(Length(Offset)<1e-6);
    for(int I=0;I<20;++I){P.X+=.2;P.Z=8;Offset=Lock.Step(P,0.,1./60.,true);}
    assert(Lock.Mode==FootLock::State::Locked);
    P.X+=100;Offset=Lock.Step(P,0.,1./60.,true);
    assert(Lock.Mode==FootLock::State::Free&&Length(Offset)==0);
    assert(Length(Lock.Step(P,0.,.5,true))==0);
    assert(Length(Lock.Step({NAN,0,0},0.,.01,true))==0);
    assert(Length(Lock.Step(P,0.,.01,false))==0);
    assert(Lock.Mode==FootLock::State::Free&&!Lock.HasPrevious);
    FootLock Swing;
    Vec Fast{0,0,8};
    for(int I=0;I<60;++I)
    {
        Fast.X+=4.;
        assert(Length(Swing.Step(Fast,0.,1./60.,true))==0.);
    }
    assert(Swing.Mode==FootLock::State::Free);
    FootLock Release;
    Vec Slow{0,0,8};
    for(int I=0;I<20;++I){Slow.X+=.25;Release.Step(Slow,0.,1./60.,true);}
    Slow.X+=3.;
    Release.Step(Slow,0.,1./60.,true);
    assert(Release.Mode==FootLock::State::Releasing);
    for(int I=0;I<12;++I)Release.Step(Slow,0.,1./60.,true);
    assert(Release.Mode==FootLock::State::Free);
    for(double Dt:{1./30.,1./60.,1./120.})
    {
        FootLock Other;Vec Raw{0,0,8},Delta{};
        for(int I=0;I<static_cast<int>(.35/Dt);++I)
        {
            Raw.X+=18.*Dt;
            Delta=Other.Step(Raw,0.,Dt,true);
            assert(Length(Delta)<=6.0001);
        }
        assert(Other.Mode==FootLock::State::Locked);
        assert(Delta.X<0.);
    }
}
