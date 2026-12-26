#include "MaskyrDoorMotion.h"
#include <cassert>
#include <cmath>
#include <cstdio>

using namespace MaskyrDoorMotion;

int main()
{
    // A portal in a wall running east-west, looking north.
    Door portal;
    portal.Id = 1; portal.X = 10.f; portal.Y = 5.f; portal.Width = 2.4f; portal.Height = 2.8f; portal.NY = 1.f;

    // Reached only from close by, on the same floor and facing it, from either side.
    assert(AtHand(portal, 10.f, 6.f, 0.f, 0.f, -1.f));
    assert(AtHand(portal, 10.4f, 4.3f, 0.f, 0.f, 1.f));
    assert(!AtHand(portal, 10.f, 6.f, 0.f, 0.f, 1.f));
    assert(!AtHand(portal, 10.f, 7.f, 0.f, 0.f, -1.f));
    assert(!AtHand(portal, 12.f, 6.f, 0.f, 0.f, -1.f));
    assert(!AtHand(portal, 10.f, 6.f, 4.2f, 0.f, -1.f));

    // Shut, the two leaves meet in the middle of the doorway.
    float metAt[2][2];
    for (int side : { -1, 1 })
    {
        const LeafPose leaf = Leaf(portal, side, 0.f);
        metAt[side > 0][0] = leaf.HingeX+leaf.DirX*leaf.Length;
        metAt[side > 0][1] = leaf.HingeY+leaf.DirY*leaf.Length;
        assert(std::fabs(leaf.HingeY-portal.Y) < .001f);
    }
    assert(std::fabs(metAt[0][0]-10.f) < .05f && std::fabs(metAt[1][0]-10.f) < .05f);
    // Open, both lie inside the building, out of the way of the middle.
    for (int side : { -1, 1 })
    {
        const LeafPose leaf = Leaf(portal, side, 1.f);
        const float tipX = leaf.HingeX+leaf.DirX*leaf.Length, tipY = leaf.HingeY+leaf.DirY*leaf.Length;
        assert(Outward(portal, tipX, tipY) < -1.f);
        assert(std::fabs(tipX-10.f) > .9f);
    }
    // A home door is one leaf as wide as its doorway.
    Door home = portal; home.Home = true; home.Width = 1.6f;
    assert(std::fabs(Leaf(home, 1, 0.f).Length-1.54f) < .01f);

    const float outside[3] = { 10.f, 6.f, 1.5f }, inside[3] = { 10.f, 4.f, 1.5f }, over[3] = { 10.f, 4.f, 6.f };
    const float aside[3] = { 13.f, 6.f, 1.5f }, asideIn[3] = { 13.f, 4.f, 1.5f };
    assert(Blocks(portal, outside, inside));
    assert(!Blocks(portal, aside, asideIn));
    assert(!Blocks(portal, outside, over));
    assert(!Blocks(portal, outside, aside));
    // A hatch over a stair running east-west: hinged on its long edges, flat when shut, up when open.
    Door hatch;
    hatch.Hatch = true; hatch.Width = 5.f; hatch.Depth = 2.6f; hatch.Height = .2f; hatch.Floor = 8.2f; hatch.NY = 1.f;
    assert(AtHand(hatch, 0.f, 0.f, 6.2f, 1.f, 0.f));
    assert(AtHand(hatch, 0.f, 2.2f, 8.4f, 0.f, 1.f));
    assert(!AtHand(hatch, 0.f, 3.f, 8.4f, 0.f, -1.f));
    assert(!AtHand(hatch, 0.f, 0.f, 4.2f, 1.f, 0.f));
    for (int side : { -1, 1 })
    {
        const LidPose shut = Lid(hatch, side, 0.f), open = Lid(hatch, side, 1.f);
        assert(std::fabs(shut.HingeZ-8.4f) < .001f && std::fabs(shut.DirZ) < .001f);
        assert(std::fabs(shut.HingeY+shut.DirY*shut.Length) < .001f);
        assert(open.DirZ > .9f && open.DirY*side >= 0.f);
    }
    const float onRoof[3] = { 0.f, 0.f, 10.f }, below[3] = { 0.f, 0.f, 7.f };
    assert(Blocks(hatch, onRoof, below));
    std::puts("door motion ok");
}
