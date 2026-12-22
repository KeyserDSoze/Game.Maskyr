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
}
