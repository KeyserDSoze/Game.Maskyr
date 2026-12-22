#include "MaskyrDaylight.h"
#include "MaskyrDoorMotion.h"
#include <cassert>

int main()
{
    using namespace MaskyrDaylight;
    static_assert(SkyRed >= SkyGreen && SkyGreen >= SkyBlue, "Sky fill must not be cyan");
    static_assert(SkyIntensity > 0.f && SkyIntensity < 1.f, "Keep ambient fill below the key");
    static_assert(SkyIntensity <= 1.f && SkyBlue <= .65f, "Limit blue sky fill on stone");
    static_assert(ShadowBlue <= .9f && Bloom <= .05f, "Limit pale highlights and blue shadows");
    static_assert(SunIntensity > SkyIntensity, "Sun remains the dominant light");
    static_assert(ShadowRed >= ShadowGreen && ShadowGreen >= ShadowBlue, "Neutral warm shadows");
    static_assert(Bloom >= 0.f && Bloom <= .15f && BloomThreshold >= 1.4f, "Restrained bloom");
    assert(ExposureMin >= 1.f && ExposureMax >= ExposureMin);
    assert(SunIntensity >= 15.f && SkyIntensity >= .6f);
    using namespace MaskyrDoorMotion;
    assert(WantsOpen(3.f,0.f) && !WantsOpen(4.f,0.f));
    assert(WantsOpen(4.f,.5f) && !WantsOpen(4.2f,.5f));
    float opening=Advance(0.f,true,.12f);
    assert(opening > .49f && opening < .51f);
    assert(Advance(opening,true,.12f)==1.f);
    assert(Advance(1.f,false,.25f)==0.f);
    assert(ContactWeight(75.f,1.f)==1.f);
    assert(ContactWeight(120.f,1.f)==0.f && ContactWeight(75.f,0.f)==0.f);
    assert(ContactWeight(100.f,.3f)>0.f && ContactWeight(100.f,.3f)<1.f);
}
