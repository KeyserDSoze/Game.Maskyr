#include "MaskyrPrivateFeedback.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrPrivateFeedbackTest,"Maskyr.Native.PrivateFeedback",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrPrivateFeedbackTest::RunTest(const FString& Parameters)
{
    FMaskyrPracticeObservation A,B;
    A.State=B.State=TEXT("running");A.OwnId=B.OwnId=7;A.bAlive=B.bAlive=true;A.Tick=3;B.Tick=6;
    A.Cooldowns.SetNumZeroed(8);B.Cooldowns.SetNumZeroed(8);
    B.Score=150;B.Cooldowns[1]=10000;B.bPoisoned=true;
    auto Events=FMaskyrPrivateFeedback::Between(A,B);
    TestEqual(TEXT("Score and private transitions"),Events.Num(),3);
    TestEqual(TEXT("Score delta"),Events[0].Value,150);
    TestEqual(TEXT("Ability code"),Events[1].Value,2);
    A=B;B.Tick=9;B.Cooldowns[1]=9900;
    TestTrue(TEXT("No repeated cooldown feedback"),FMaskyrPrivateFeedback::Between(A,B).IsEmpty());
    B.Score=300;B.OwnId=8;
    TestTrue(TEXT("No foreign identity feedback"),FMaskyrPrivateFeedback::Between(A,B).IsEmpty());
    B.OwnId=7;B.State=TEXT("finished");
    TestTrue(TEXT("No terminal animation"),FMaskyrPrivateFeedback::Between(A,B).IsEmpty());
    return true;
}
#endif
