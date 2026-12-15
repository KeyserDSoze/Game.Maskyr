#include "MaskyrPresentation.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrPresentationTest,"Maskyr.Native.VerticalPresentation",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrPresentationTest::RunTest(const FString& Parameters)
{
    using H=EMaskyrContextHint;
    FMaskyrVerticalObservation F;F.State=TEXT("running");F.bAlive=true;F.Tick=10;
    TestTrue(TEXT("No target hint by default"),FMaskyrPresentation::Hint(F,false,false,false)==H::Explore);
    TestTrue(TEXT("Social is contextual"),FMaskyrPresentation::Hint(F,true,false,false)==H::Social);
    F.bSocial=true;
    TestTrue(TEXT("Leave group"),FMaskyrPresentation::Hint(F,true,true,true)==H::Leave);
    F.IncomingUntil=20;F.StunnedUntil=15;
    TestTrue(TEXT("Stun overrides other actions"),FMaskyrPresentation::Hint(F,true,true,true)==H::Stunned);
    F.StunnedUntil=0;
    TestTrue(TEXT("Parry overrides social"),FMaskyrPresentation::Hint(F,true,true,true)==H::Parry);
    F.bAlive=false;
    TestTrue(TEXT("Respawn overrides other actions"),FMaskyrPresentation::Hint(F,true,true,true)==H::Respawn);
    F.State=TEXT("finished");
    TestTrue(TEXT("Terminal has no live action"),FMaskyrPresentation::Hint(F,true,true,true)==H::None);
    TestEqual(TEXT("Remaining time rounds up"),FMaskyrPresentation::Clock(59999),FString(TEXT("01:00")));
    TestEqual(TEXT("Negative time clamped"),FMaskyrPresentation::Clock(-1),FString(TEXT("00:00")));
    const auto Compact=FMaskyrPresentation::Layout(640,360);
    const auto Large=FMaskyrPresentation::Layout(1920,1080);
    TestTrue(TEXT("Responsive panels"),Compact.Scale<Large.Scale&&Compact.PanelWidth<=640-2*Compact.Margin&&Large.PanelWidth<=1920-2*Large.Margin);
    FMaskyrScorePulse P;P.Observe(0,0);P.Observe(120,1);
    TestEqual(TEXT("Own score event"),P.Delta,120);
    TestTrue(TEXT("Visible pulse"),P.Opacity(1.5)>0);
    TestEqual(TEXT("Expires"),P.Opacity(4),0.f);
    P.Observe(20,5);TestEqual(TEXT("Negative score pulse"),P.Delta,-100);
    P.Reset();TestEqual(TEXT("Reset clears"),P.Delta,0);
    return true;
}
#endif
