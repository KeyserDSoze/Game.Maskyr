#include "MaskyrClientOptions.h"
#include "MaskyrPresentation.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrClientOptionsTest,"Maskyr.Native.ClientOptions",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrClientOptionsTest::RunTest(const FString& Parameters)
{
    FMaskyrClientOptions O;
    O.Quality=99;O.FrameLimit=43;O.Sensitivity=9;O.Normalize();
    TestEqual(TEXT("Quality bounded"),O.Quality,2);
    TestEqual(TEXT("High draws every pixel"),O.ResolutionScale(),100.f);
    O.Quality=3;O.Normalize();TestEqual(TEXT("Epic kept"),O.Quality,3);
    O.Quality=0;TestTrue(TEXT("Low draws fewer pixels"),O.ResolutionScale()<100.f);
    TestEqual(TEXT("Unknown FPS resets"),O.FrameLimit,60);
    TestEqual(TEXT("Sensitivity bounded"),O.Sensitivity,2);
    O.FrameLimit=30;O.CycleFrameLimit();TestEqual(TEXT("30 to 60"),O.FrameLimit,60);
    O.CycleFrameLimit();TestEqual(TEXT("60 to 120"),O.FrameLimit,120);
    O.CycleFrameLimit();TestEqual(TEXT("120 to unlimited"),O.FrameLimit,0);
    O.CycleFrameLimit();TestEqual(TEXT("Unlimited to 30"),O.FrameLimit,30);
    O.Sensitivity=0;TestTrue(TEXT("Low sensitivity"),O.MouseScale()<1.);
    O.Sensitivity=2;TestTrue(TEXT("High sensitivity"),O.MouseScale()>1.);
    FMaskyrTrainingPreferences Training;
    TestEqual(TEXT("Default palette"),Training.Palette,6);
    TestEqual(TEXT("Default difficulty"),Training.Difficulty,1);
    Training.Choice=9;Training.Palette=7;Training.Difficulty=-1;Training.Normalize();
    TestEqual(TEXT("Invalid look"),Training.Choice,0);
    TestEqual(TEXT("Invalid palette"),Training.Palette,6);
    TestEqual(TEXT("Invalid difficulty"),Training.Difficulty,1);
    Training.Choice=7;Training.Palette=8;Training.Difficulty=2;Training.Normalize();
    TestTrue(TEXT("All valid local choices are preserved"),Training.Choice==7&&Training.Palette==8&&Training.Difficulty==2);
    Training.Mode=4;Training.Normalize();TestEqual(TEXT("Fifth mode kept"),Training.Mode,4);
    Training.Mode=5;Training.Normalize();TestEqual(TEXT("Invalid mode"),Training.Mode,0);
    FMaskyrIncomingCue Cue;Cue.Observe(10,20,true);
    TestEqual(TEXT("New attack cue starts full"),Cue.Fraction(10),1.f);
    TestEqual(TEXT("Half window"),Cue.Fraction(15),.5f);
    Cue.Observe(15,20,true);TestEqual(TEXT("Same deadline does not restart"),Cue.Fraction(15),.5f);
    TestEqual(TEXT("Expired"),Cue.Fraction(20),0.f);
    Cue.Observe(21,29,false);TestEqual(TEXT("Dead body has no warning"),Cue.Fraction(21),0.f);
    return true;
}
#endif
