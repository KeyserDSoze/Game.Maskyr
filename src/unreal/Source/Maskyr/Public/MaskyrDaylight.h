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
    constexpr float ExposureBias=.6f, ExposureMin=1.2f, ExposureMax=2.5f;
}
