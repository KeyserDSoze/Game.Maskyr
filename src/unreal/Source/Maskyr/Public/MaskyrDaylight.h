#pragma once

// Linear scene lighting values shared with the portable presentation check.
namespace MaskyrDaylight
{
    constexpr float SunIntensity=5.2f, SkyIntensity=.4f;
    constexpr float SkyRed=1.f, SkyGreen=.91f, SkyBlue=.78f;
    constexpr float ShadowRed=1.f, ShadowGreen=.99f, ShadowBlue=.94f;
    constexpr float Bloom=.07f, BloomThreshold=1.8f;
    constexpr float ExposureBias=.2f, ExposureMin=.85f, ExposureMax=1.05f;
}
