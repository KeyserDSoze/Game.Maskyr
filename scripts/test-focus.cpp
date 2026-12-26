#include "MaskyrFocus.h"
#include <cassert>
#include <cstdio>
#include <vector>

using namespace MaskyrFocus;

static bool Near(double A,double B){return std::fabs(A-B)<1e-6;}

int main()
{
    Spot S;
    // A door in a wall running east-west, looking north, the body three steps out and to one side.
    MaskyrDoorMotion::Door Door;
    Door.Id=7;Door.X=10.f;Door.Y=5.f;Door.Width=2.4f;Door.Height=2.8f;Door.NY=1.f;
    assert(DoorSpot(Door,{10.6,7.8,0},false,false,S)&&S.What==Kind::Door&&S.Id==7&&!S.bLocked);
    assert(S.Anchor.Y>5.&&S.Anchor.Z>1.&&S.Anchor.Z<1.6&&S.Walk>1.9&&S.Walk<2.);
    // From inside the prompt hangs on the inner face.
    assert(DoorSpot(Door,{10,3,0},false,false,S)&&S.Anchor.Y<5.);
    assert(!DoorSpot(Door,{10,9.5,0},false,false,S)&&!DoorSpot(Door,{10,6,4.2},false,false,S));
    // Locked for the night only to the street.
    assert(DoorSpot(Door,{10,6,0},false,true,S)&&S.bLocked);
    assert(DoorSpot(Door,{10,4,0},false,true,S)&&!S.bLocked);
    Option Out[3];
    assert(DoorSpot(Door,{10,6,0},false,true,S)&&Options(S,Out)==1&&Out[0].Key==Press::None&&Out[0].Words==Say::LockedNight);
    assert(DoorSpot(Door,{10,6,0},true,false,S)&&Options(S,Out)==2&&Out[0].Words==Say::ShutDoor&&Out[1].Send==Use::DoorThrough);
    Door.StandsOpen=true;
    assert(!DoorSpot(Door,{10,6,0},true,false,S)&&DoorSpot(Door,{10,6,0},false,true,S));
    // A hatch from the roof or the stair beneath it.
    MaskyrDoorMotion::Door Hatch;
    Hatch.Id=9;Hatch.Hatch=true;Hatch.Width=5.f;Hatch.Depth=2.6f;Hatch.Height=.2f;Hatch.Floor=8.2f;Hatch.NY=1.f;
    assert(DoorSpot(Hatch,{0,2.2,8.4},false,false,S)&&S.What==Kind::Hatch&&S.Anchor.Z>8.4);
    assert(!DoorSpot(Hatch,{0,4,8.4},false,false,S)&&!DoorSpot(Hatch,{0,0,4.2},false,false,S));

    // A window in a wall looking east: right up against it, and from across the room.
    assert(WindowSpot(3,5,0,4,1,0,{4.62,0,4},false,S)&&S.Walk<.6&&Near(S.Anchor.X,4.7)&&Near(S.Anchor.Z,5.5));
    assert(WindowSpot(3,5,0,4,1,0,{2.6,.8,4},false,S)&&S.Walk>1.5);
    assert(!WindowSpot(3,5,0,4,1,0,{5.6,0,4},false,S));
    assert(!WindowSpot(3,5,0,4,1,0,{4,0,0},false,S)&&!WindowSpot(3,5,0,4,1,0,{.5,0,4},false,S));
    // Shut: open it or go out. Open: the leap too, but only from close by.
    assert(WindowSpot(3,5,0,4,1,0,{4,0,4},false,S)&&Options(S,Out)==2&&Out[0].Send==Use::Window&&Out[1].Send==Use::WindowThrough);
    assert(WindowSpot(3,5,0,4,1,0,{4,0,4},true,S)&&Options(S,Out)==3&&Out[0].Key==Press::Jump&&Out[0].Send==Use::WindowLeap);
    assert(WindowSpot(3,5,0,4,1,0,{1.7,0,4},true,S)&&Options(S,Out)==2&&Out[0].Send==Use::WindowThrough);

    // An edge of a roof running east, open air to the south.
    const Point A{0,10,6},B{4,10,6};
    assert(RimSpot(12,A,B,0,1,{2,8.4,6},S)&&S.Id==12&&Near(S.Anchor.Y,10)&&S.Walk>1&&S.Walk<1.2);
    assert(!RimSpot(12,A,B,0,1,{2,11,6},S)&&!RimSpot(12,A,B,0,1,{2,8.4,0},S)&&!RimSpot(12,A,B,0,1,{2,6,6},S));
    assert(Options(S,Out)==1&&Out[0].Key==Press::Hang&&Out[0].Send==Use::Rim);
    // Past its end the prompt stays on the edge.
    assert(RimSpot(12,A,B,0,1,{5,9,6},S)&&Near(S.Anchor.X,3.8));
    // A hold three metres up a wall, from the street before it.
    assert(HoldSpot(5,{0,10,2.8},{2,10,2.8},0,1,{1,12.2,0},S)&&Near(S.Anchor.Z,2.8));
    assert(!HoldSpot(5,{0,10,2.8},{2,10,2.8},0,1,{1,9,0},S)&&!HoldSpot(5,{0,10,5},{2,10,5},0,1,{1,11,0},S));
    assert(HoldSpot(5,{0,10,2.8},{2,10,2.8},0,1,{1,13.5,0},S)&&Options(S,Out)==0);

    assert(PulleySpot(2,{3,3,0},{5,3,0},false,S)&&Options(S,Out)==1&&Out[0].Words==Say::PulleyReturning);
    assert(PulleySpot(2,{3,3,0},{5,3,0},true,S)&&Options(S,Out)==1&&Out[0].Send==Use::Pulley);
    assert(ThingSpot(4,{1,1,0},{3,1,0},S)&&Options(S,Out)==1&&Out[0].Send==Use::Thing);
    assert(!ThingSpot(4,{1,1,4},{3,1,0},S)&&!ThingSpot(4,{1,1,0},{5,1,0},S));

    // Under a window, hanging: the ordinary commands.
    S={Kind::Sill,3,{},0,true,false,true};
    assert(Options(S,Out)==3&&Out[0].Key==Press::Jump&&Out[0].Send==Use::None);
    S.bOpen=false;S.bLocked=true;
    assert(Options(S,Out)==1&&Out[0].Words==Say::LockedNight);

    // Looking east from head height: what is in the middle wins over what is off to the side or behind.
    const Point Eye{0,0,2.7},Look{1,0,-.2};
    const std::vector<Spot> All{{Kind::Door,1,{4,2,1.3},1.},{Kind::Window,2,{4,.2,1.5},1.},{Kind::Door,3,{-4,0,1.3},1.}};
    const auto Clear=[](const Spot&){return true;};
    assert(Choose(All.data(),3,Eye,Look,Kind::None,0,Clear)==1);
    assert(Score(Eye,Look,All[2])<0);
    // What is behind a wall gives way to what is seen.
    assert(Choose(All.data(),3,Eye,Look,Kind::None,0,[](const Spot& Each){return Each.What!=Kind::Window;})==0);
    // Of two nearly alike, the one already shown stays.
    const std::vector<Spot> Pair{{Kind::Window,1,{4,.15,1.6},1.},{Kind::Window,2,{4,-.22,1.6},1.}};
    assert(Choose(Pair.data(),2,Eye,Look,Kind::None,0,Clear)==0);
    assert(Choose(Pair.data(),2,Eye,Look,Kind::Window,2,Clear)==1);
    std::puts("focus ok");
}
