#pragma once
#include <algorithm>
#include <cmath>

namespace MaskyrDoorMotion
{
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
