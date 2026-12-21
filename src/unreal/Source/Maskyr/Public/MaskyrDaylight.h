#pragma once

// Linear scene lighting values shared with the portable presentation check.
namespace MaskyrDaylight
{
    constexpr float SunIntensity=5.2f, SkyIntensity=.22f;
    constexpr float SkyRed=1.f, SkyGreen=.86f, SkyBlue=.62f;
    constexpr float ShadowRed=1.f, ShadowGreen=.97f, ShadowBlue=.88f;
    constexpr float Bloom=.035f, BloomThreshold=1.8f;
    constexpr float ExposureBias=.05f, ExposureMin=.85f, ExposureMax=1.05f;
}
