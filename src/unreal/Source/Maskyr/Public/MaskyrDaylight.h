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
    // No push above middle grey, room to stop down now that the paving bounces light, and room
    // to open up in a shaded alley, which stayed black when it could not (#357).
    constexpr float ExposureBias=0.f, ExposureMin=.45f, ExposureMax=4.5f;
    // A match is a day (#350): morning, a high noon, the golden afternoon above, then sunset when
    // the shops shut at the fifth minute and a moonlit night. The clock is the server's tick, so
    // every player sees the same sky.
    constexpr int MatchTicks=14400, GoldenTick=7200, EveningMoment=9000, MoonTick=11100, MoonRise=900;
    constexpr float MoonIntensity=1.f, NightSkyIntensity=3.f, NightExposureMin=.25f, NightExposureMax=1.5f;

    struct Sky
    {
        // The one directional light, as Unreal turns it: the sun, or after dusk the moon.
        bool Moon;
        float Pitch, Yaw, Intensity, Red, Green, Blue;
        // The fill of the sky light and how far the eye may adapt.
        float Fill, FillRed, FillGreen, FillBlue, MinExposure, MaxExposure;
        // How far the night has come, 0 to 1, and how much of the moon is up.
        float Night, MoonShow;
        float Fog[3], CloudLit[3], CloudShade[3];
    };

    // The sun at a few moments; between them everything moves steadily.
    struct Moment{int Tick;float Elevation,Yaw,Sun,Red,Green,Blue,Night,Glow;};
    constexpr Moment Moments[]={
        {0,            28.f,     -150.f,16.f,        1.f,   .86f,    .68f,   0.f, 0.f},
        {3600,         62.f,     -100.f,SunIntensity,1.f,   .95f,    .86f,   0.f, 0.f},
        {GoldenTick,   -SunPitch,-48.f, SunIntensity,SunRed,SunGreen,SunBlue,0.f, 0.f},
        {EveningMoment,12.f,     -22.f, 14.f,        1.f,   .68f,    .42f,   0.f, .45f},
        {9900,         4.f,      -12.f, 9.f,         1.f,   .52f,    .30f,   .15f,1.f},
        {10800,        1.f,      -5.f,  3.f,         1.f,   .45f,    .30f,   .65f,.7f},
        {MoonTick-30,  .6f,      -3.f,  0.f,         1.f,   .40f,    .30f,   .75f,.4f},
    };

    constexpr float Between(float From,float To,float Amount){return From+(To-From)*Amount;}
    constexpr float Smooth(float T){return T<=0.f?0.f:T>=1.f?1.f:T*T*(3.f-2.f*T);}

    constexpr Sky At(int Tick)
    {
        const int Now=Tick<0?0:Tick>MatchTicks?MatchTicks:Tick;
        constexpr int Count=static_cast<int>(sizeof(Moments)/sizeof(Moments[0]));
        int From=0;
        while(From+1<Count&&Moments[From+1].Tick<=Now)++From;
        const Moment& A=Moments[From];
        const Moment& B=Moments[From+1<Count?From+1:From];
        const float Way=B.Tick>A.Tick?static_cast<float>(Now-A.Tick)/static_cast<float>(B.Tick-A.Tick):0.f;
        Sky Out{};
        Out.Moon=Now>=MoonTick;
        float Glow=Between(A.Glow,B.Glow,Way);
        if(Out.Moon)
        {
            // The moon climbs from the other side of the sky while the last glow dies.
            const float Climb=static_cast<float>(Now-MoonTick)/static_cast<float>(MatchTicks-MoonTick);
            Out.MoonShow=Smooth(static_cast<float>(Now-MoonTick)/MoonRise);
            Out.Pitch=-Between(24.f,45.f,Climb);Out.Yaw=Between(112.f,134.f,Climb);
            Out.Intensity=MoonIntensity*Out.MoonShow;
            Out.Red=.60f;Out.Green=.72f;Out.Blue=1.f;
            Out.Night=Between(.75f,1.f,Smooth(static_cast<float>(Now-MoonTick)/600.f));
            Glow=.4f*(1.f-Smooth(static_cast<float>(Now-MoonTick)/600.f));
        }
        else
        {
            Out.MoonShow=0.f;
            Out.Pitch=-Between(A.Elevation,B.Elevation,Way);Out.Yaw=Between(A.Yaw,B.Yaw,Way);
            Out.Intensity=Between(A.Sun,B.Sun,Way);
            Out.Red=Between(A.Red,B.Red,Way);Out.Green=Between(A.Green,B.Green,Way);Out.Blue=Between(A.Blue,B.Blue,Way);
            Out.Night=Between(A.Night,B.Night,Way);
        }
        Out.Fill=Between(SkyIntensity,NightSkyIntensity,Out.Night);
        Out.FillRed=Between(SkyRed,.55f,Out.Night);
        Out.FillGreen=Between(SkyGreen,.70f,Out.Night);
        Out.FillBlue=Between(SkyBlue,1.f,Out.Night);
        Out.MinExposure=Between(ExposureMin,NightExposureMin,Out.Night);
        Out.MaxExposure=Between(ExposureMax,NightExposureMax,Out.Night);
        constexpr float FogDay[3]={.72f,.58f,.46f}, FogDusk[3]={.70f,.40f,.28f}, FogNight[3]={.025f,.032f,.060f};
        constexpr float LitDay[3]={3.0f,2.85f,2.65f}, LitDusk[3]={3.2f,1.45f,.70f}, LitNight[3]={.060f,.075f,.110f};
        constexpr float ShadeDay[3]={1.25f,1.30f,1.50f}, ShadeDusk[3]={.75f,.42f,.55f}, ShadeNight[3]={.018f,.022f,.040f};
        for(int I=0;I<3;++I)
        {
            Out.Fog[I]=Between(Between(FogDay[I],FogDusk[I],Glow),FogNight[I],Out.Night);
            Out.CloudLit[I]=Between(Between(LitDay[I],LitDusk[I],Glow),LitNight[I],Out.Night);
            Out.CloudShade[I]=Between(Between(ShadeDay[I],ShadeDusk[I],Glow),ShadeNight[I],Out.Night);
        }
        return Out;
    }
}
