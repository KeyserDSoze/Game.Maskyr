#include "MaskyrDaylight.h"
#include <cassert>

int main()
{
    using namespace MaskyrDaylight;
    static_assert(SkyRed >= SkyGreen && SkyGreen >= SkyBlue, "Sky fill must not be cyan");
    static_assert(SkyIntensity > 0.f && SkyIntensity < 1.f, "Keep ambient fill below the key");
    static_assert(SkyIntensity <= .25f && SkyBlue <= .65f, "Limit blue sky fill on stone");
    static_assert(ShadowBlue <= .9f && Bloom <= .05f, "Limit pale highlights and blue shadows");
    static_assert(SunIntensity > SkyIntensity, "Sun remains the dominant light");
    static_assert(ShadowRed >= ShadowGreen && ShadowGreen >= ShadowBlue, "Neutral warm shadows");
    static_assert(Bloom >= 0.f && Bloom <= .15f && BloomThreshold >= 1.4f, "Restrained bloom");
    assert(ExposureMin > 0.f && ExposureMax >= ExposureMin);
}
