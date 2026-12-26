#include "MaskyrDaylight.h"
#include "MaskyrDoorMotion.h"
#include <cassert>
#include <cmath>

using namespace MaskyrDaylight;

static float Apart(float A,float B){const float D=std::fmod(std::abs(A-B),360.f);return D>180.f?360.f-D:D;}

static void DayTurnsToNight()
{
    // The established golden afternoon is one moment of the day, and what Home shows.
    const Sky Golden=At(GoldenTick);
    assert(!Golden.Moon && Golden.Pitch==SunPitch && Golden.Yaw==-48.f && Golden.Intensity==SunIntensity);
    assert(Golden.Red==SunRed && Golden.Green==SunGreen && Golden.Blue==SunBlue);
    assert(Golden.Fill==SkyIntensity && Golden.MinExposure==ExposureMin && Golden.MaxExposure==ExposureMax);
    assert(Golden.Night==0.f && Golden.MoonShow==0.f);

    // A match opens in the morning, passes a high noon and comes down to sunset.
    const Sky Morning=At(0),Noon=At(3600),Shutting=At(EveningMoment),Sunset=At(10800),Night=At(MatchTicks);
    assert(!Morning.Moon && -Morning.Pitch>15.f && -Morning.Pitch<45.f);
    assert(-Noon.Pitch>55.f && -Noon.Pitch>-Golden.Pitch && -Shutting.Pitch<-Golden.Pitch);
    // The sun visibly crosses the sky.
    assert(Apart(Morning.Yaw,Shutting.Yaw)>90.f);
    // At the fifth minute, when the shops shut, it is still day, low and warm.
    assert(EveningMoment==9000 && !Shutting.Moon && Shutting.Intensity>=10.f && -Shutting.Pitch<20.f);
    assert(Shutting.Red>Shutting.Green && Shutting.Green>Shutting.Blue && Shutting.Night==0.f);
    // A minute later the sun is all but down: red, and the night coming on.
    assert(-Sunset.Pitch<3.f && Sunset.Blue<.45f && Sunset.Night>.5f);
    // Night: a weak blue moon from high up, stars, and an eye opened wider so it stays playable.
    assert(Night.Moon && Night.Night==1.f && Night.MoonShow==1.f);
    assert(Night.Intensity>=.5f && Night.Intensity<=2.f && Night.Blue>Night.Red && -Night.Pitch>20.f);
    assert(Night.MinExposure<=.3f && Night.MinExposure>0.f && Night.MaxExposure>=Night.MinExposure);
    assert(Night.Fill>SkyIntensity && Night.FillBlue>Night.FillRed);
    assert(Night.CloudLit[0]<.2f && At(3600).CloudLit[0]>2.f && At(9900).CloudLit[0]>At(9900).CloudLit[2]);
    assert(Night.Fog[0]<.1f && Golden.Fog[0]>.5f);
}

static void NothingJumps()
{
    Sky Before=At(0);
    for(int Tick=30;Tick<=MatchTicks;Tick+=30)
    {
        const Sky Now=At(Tick);
        // Where the light passes from sun to moon it is out, so nothing shows the change.
        if(Now.Moon!=Before.Moon)assert(Before.Intensity<=.05f && Now.Intensity<=.05f);
        else assert(Apart(Now.Yaw,Before.Yaw)<1.5f && std::abs(Now.Pitch-Before.Pitch)<1.f);
        assert(std::abs(Now.Intensity-Before.Intensity)<.35f);
        assert(std::abs(Now.Night-Before.Night)<.05f);
        assert(std::abs(Now.MinExposure-Before.MinExposure)<.05f);
        assert(Now.Intensity>=0.f && Now.Night>=0.f && Now.Night<=1.f);
        Before=Now;
    }
    // Outside a match the day holds at its ends.
    assert(At(-5).Pitch==At(0).Pitch && At(MatchTicks*2).Night==1.f);
}

int main()
{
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
    // The eye opens in a shaded alley by day, a little less than by night.
    assert(ExposureMin >= NightExposureMin && ExposureMin <= .5f && ExposureMax >= ExposureMin);
    assert(SunIntensity >= 15.f && SkyIntensity >= .6f);
    DayTurnsToNight();
    NothingJumps();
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
