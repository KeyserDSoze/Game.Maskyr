#include "MaskyrDaylight.h"
#include "MaskyrDoorMotion.h"
#include <cassert>

int main()
{
    using namespace MaskyrDaylight;
    static_assert(SkyRed >= SkyGreen && SkyGreen >= SkyBlue, "Sky fill must not be cyan");
    static_assert(SkyIntensity > 0.f && SkyIntensity <= 1.2f, "Keep ambient fill below the key");
    // Clear-sky radiance is roughly (0.35, 0.55, 1.0): judge the tinted fill, not the tint.
    constexpr float FillRed=.35f*SkyRed, FillGreen=.55f*SkyGreen, FillBlue=1.f*SkyBlue;
    static_assert(FillBlue <= FillRed*1.05f && FillGreen <= FillRed*1.05f, "Sky fill must not stay blue");
    static_assert(FillBlue >= FillRed*.8f, "Warm neutral fill, not orange");
    static_assert(SunRed >= SunGreen && SunGreen >= SunBlue && SunBlue <= .7f, "Golden key light");
    static_assert(SunPitch <= -20.f && SunPitch >= -40.f, "Afternoon sun with long shadows");
    static_assert(WhiteTemperature >= 6500.f && WhiteTemperature <= 7500.f, "Gently warm white balance");
    static_assert(ShadowBlue <= .9f && Bloom <= .05f, "Limit pale highlights and blue shadows");
    static_assert(SunIntensity > SkyIntensity, "Sun remains the dominant light");
    static_assert(ShadowRed >= ShadowGreen && ShadowGreen >= ShadowBlue, "Neutral warm shadows");
    static_assert(Bloom >= 0.f && Bloom <= .15f && BloomThreshold >= 1.4f, "Restrained bloom");
    assert(ExposureMin >= 1.f && ExposureMax >= ExposureMin);
    assert(SunIntensity >= 15.f && SkyIntensity >= .6f);
    static_assert(Dusk(100,400)==0.f && Dusk(400,400)==0.f, "Daylight until dusk is announced");
    static_assert(Dusk(700,400)==.5f && Dusk(9000,400)==1.f, "Evening falls over twenty seconds and stays");
    static_assert(DuskSunIntensity<SunIntensity && DuskSunIntensity>DuskSkyIntensity, "A weaker sun still leads");
    static_assert(DuskSunPitch>SunPitch && DuskSunPitch<=-8.f, "A lower sun that still reaches the square");
    static_assert(DuskSunGreen<SunGreen && DuskSunBlue<SunBlue && DuskSunRed>=DuskSunGreen, "Redder at evening");
    static_assert(Between(20.f,8.f,.5f)==14.f, "Light changes gradually");
    static_assert(Evening(9000,9000,false,0)==0.f && Evening(9900,9000,false,0)==TurnShare/2, "The light turns as the shops shut");
    static_assert(Evening(12600,9000,true,12600)==TurnShare && Evening(13200,9000,true,12600)==1.f, "Dusk goes on from there");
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
