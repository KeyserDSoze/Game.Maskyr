#pragma once

// Linear scene lighting values shared with the portable presentation check.
namespace MaskyrDaylight
{
    constexpr float SunIntensity=20.f, SkyIntensity=1.1f;
    // Low golden afternoon key light.
    constexpr float SunRed=1.f, SunGreen=.85f, SunBlue=.64f, SunPitch=-31.f;
    // The sky light captures a blue sky: the tint must counter it, or every
    // shadow and every interior turns blue.
    constexpr float SkyRed=1.f, SkyGreen=.62f, SkyBlue=.34f;
    constexpr float ShadowRed=1.f, ShadowGreen=.95f, ShadowBlue=.84f;
    constexpr float WhiteTemperature=6900.f;
    constexpr float Bloom=.035f, BloomThreshold=1.8f;
    // No push above middle grey, and room to stop down now that the paving bounces light.
    constexpr float ExposureBias=0.f, ExposureMin=1.2f, ExposureMax=4.5f;
    // Evening falls over the square: a lower, redder and weaker sun.
    constexpr float DuskSunIntensity=8.f, DuskSkyIntensity=.85f;
    constexpr float DuskSunRed=1.f, DuskSunGreen=.6f, DuskSunBlue=.36f, DuskSunPitch=-13.f;
    constexpr int DuskTicks=600;
    constexpr float Dusk(int Tick,int Since)
    {
        return Tick<=Since?0.f:Tick-Since>=DuskTicks?1.f:static_cast<float>(Tick-Since)/DuskTicks;
    }
    // The shops shut as the light first turns, a while before the evening proper.
    constexpr int TurnTicks=1800;
    constexpr float TurnShare=.45f;
    constexpr float Evening(int Tick,int Shutting,bool bProper,int Since)
    {
        const float Turned=Tick<=Shutting?0.f:Tick-Shutting>=TurnTicks?TurnShare:TurnShare*static_cast<float>(Tick-Shutting)/TurnTicks;
        return bProper?Turned+(1.f-Turned)*Dusk(Tick,Since):Turned;
    }
    constexpr float Between(float Day,float Evening,float Amount){return Day+(Evening-Day)*Amount;}
}
