#pragma once
#include <algorithm>
#include <cmath>
#include <utility>

namespace MaskyrDoorMotion
{
    // A door of the match in layout metres: x and y across the ground, z up. The normal points outward.
    // A hatch lies flat over a stair: width runs along it, depth across, and the normal points across.
    struct Door
    {
        int Id = 0;
        float X = 0, Y = 0, Floor = 0, Width = 0, Height = 0, NX = 0, NY = 0;
        bool Home = false, StandsOpen = false, Night = false, Hatch = false, Guarded = false;
        float Depth = .16f;
    };
    // A flat leaf: hinged along an edge of the opening, running from the hinge toward the direction given.
    struct LidPose { float HingeX = 0, HingeY = 0, HingeZ = 0, DirX = 0, DirY = 0, DirZ = 0, Length = 0; };
    // Hinge on a jamb and the direction the leaf runs from it.
    struct LeafPose { float HingeX = 0, HingeY = 0, DirX = 0, DirY = 0, Length = 0; };

    inline float Outward(const Door& door, float x, float y) { return (x-door.X)*door.NX+(y-door.Y)*door.NY; }
    inline float Along(const Door& door, float x, float y) { return (y-door.Y)*door.NX-(x-door.X)*door.NY; }

    // The same reach as the server: close by, on the same floor and in front.
    inline bool AtHand(const Door& door, float x, float y, float z, float fx, float fy)
    {
        if (door.Hatch)
        {
            // From beside it on the roof or from the stair beneath, whichever way one looks.
            const float halfX = door.NX != 0.f ? door.Depth/2 : door.Width/2, halfY = door.NX != 0.f ? door.Width/2 : door.Depth/2;
            const float ax = std::max(0.f, std::fabs(x-door.X)-halfX), ay = std::max(0.f, std::fabs(y-door.Y)-halfY);
            const float top = door.Floor+door.Height;
            return z > top-2.8f && z < top+.3f && ax*ax+ay*ay <= 1.21f;
        }
        const float out = Outward(door, x, y);
        if (std::fabs(z-door.Floor) > .5f || std::fabs(out) > 1.6f || std::fabs(Along(door, x, y)) > door.Width/2+.3f) return false;
        const float side = out > 0.f ? 1.f : out < 0.f ? -1.f : 0.f;
        return -(fx*door.NX+fy*door.NY)*side >= .3f;
    }

    // A portal has two leaves (side -1 and 1), a home door one (side 1). Both swing inward.
    inline LeafPose Leaf(const Door& door, int side, float opening)
    {
        const float t = std::clamp(std::isfinite(opening) ? opening : 0.f, 0.f, 1.f);
        const float angle = t*t*(3.f-2.f*t)*1.66f, cosine = std::cos(angle), sine = std::sin(angle);
        const float tx = -door.NY*side, ty = door.NX*side, half = door.Width/2-.03f;
        return { door.X+tx*half, door.Y+ty*half,
                 -tx*cosine-door.NX*sine, -ty*cosine-door.NY*sine,
                 door.Home ? half*2 : half };
    }

    // The two halves of a hatch (side -1 and 1) lift from the long edges until they stand just past upright.
    inline LidPose Lid(const Door& door, int side, float opening)
    {
        const float t = std::clamp(std::isfinite(opening) ? opening : 0.f, 0.f, 1.f);
        const float angle = t*t*(3.f-2.f*t)*1.75f, cosine = std::cos(angle), sine = std::sin(angle);
        return { door.X+door.NX*side*door.Depth/2, door.Y+door.NY*side*door.Depth/2, door.Floor+door.Height,
                 -door.NX*side*cosine, -door.NY*side*cosine, sine, door.Depth/2 };
    }

    // Whether a shut door stands between two points.
    inline bool Blocks(const Door& door, const float (&from)[3], const float (&to)[3])
    {
        const float halfX = door.NX != 0.f ? door.Depth/2 : door.Width/2, halfY = door.NX != 0.f ? door.Width/2 : door.Depth/2;
        const float low[3] = { door.X-halfX, door.Y-halfY, door.Floor };
        const float high[3] = { door.X+halfX, door.Y+halfY, door.Floor+door.Height };
        float enter = 0.f, leave = 1.f;
        for (int axis = 0; axis < 3; ++axis)
        {
            const float delta = to[axis]-from[axis];
            if (std::fabs(delta) < 1e-6f)
            {
                if (from[axis] < low[axis] || from[axis] > high[axis]) return false;
                continue;
            }
            float a = (low[axis]-from[axis])/delta, b = (high[axis]-from[axis])/delta;
            if (a > b) std::swap(a, b);
            enter = std::max(enter, a); leave = std::min(leave, b);
            if (enter > leave) return false;
        }
        return true;
    }

    // Cosmetic motion follows all visible bodies, irrespective of role.
    inline bool WantsOpen(float distance, float opening)
    {
        return std::isfinite(distance) && distance >= 0.f &&
            distance < (opening > 0.f ? 4.1f : 3.5f);
    }

    inline float Advance(float opening, bool open, float seconds)
    {
        if (!std::isfinite(opening) || !std::isfinite(seconds) || seconds <= 0.f)
            return std::clamp(std::isfinite(opening) ? opening : 0.f, 0.f, 1.f);
        const float step = std::min(seconds, .25f) / .24f;
        return std::clamp(opening + (open ? step : -step), 0.f, 1.f);
    }

    // Fade the hand target as the handle leaves the body's reach or facing.
    inline float ContactWeight(float distance, float facing)
    {
        if (!std::isfinite(distance) || !std::isfinite(facing) ||
            distance < 0.f || distance >= 120.f || facing <= 0.f) return 0.f;
        const float reach = std::clamp((120.f-distance)/45.f, 0.f, 1.f);
        const float direction = std::clamp(facing/.55f, 0.f, 1.f);
        return reach*reach*(3.f-2.f*reach)*direction;
    }
}
