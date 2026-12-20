#pragma once

// Linear scene lighting values shared with the portable presentation check.
namespace MaskyrDaylight
{
    constexpr float SunIntensity=5.2f, SkyIntensity=.72f;
    constexpr float SkyRed=1.f, SkyGreen=.95f, SkyBlue=.87f;
    constexpr float ShadowRed=1.f, ShadowGreen=1.f, ShadowBlue=.98f;
    constexpr float Bloom=.12f, BloomThreshold=1.5f;
    constexpr float ExposureBias=.2f, ExposureMin=.85f, ExposureMax=1.05f;
}
