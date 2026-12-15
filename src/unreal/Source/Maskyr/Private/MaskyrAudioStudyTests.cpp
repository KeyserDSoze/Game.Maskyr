#include "MaskyrAudioStudy.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrAudioStudyTest,"Maskyr.Native.AudioStudy",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrAudioStudyTest::RunTest(const FString& Parameters)
{
    FMaskyrStepCadence Cadence;
    TestFalse(TEXT("Stationary"),Cadence.Advance(0));
    TestFalse(TEXT("Partial stride"),Cadence.Advance(40));
    TestTrue(TEXT("Stride"),Cadence.Advance(40));
    TestFalse(TEXT("No duplicate"),Cadence.Advance(0));
    Cadence.Reset();
    TestFalse(TEXT("Teleport does not emit"),Cadence.Advance(200));
    TestFalse(TEXT("Reset"),Cadence.Advance(40));
    TArray<FMaskyrStepRequest> Steps;
    for(int32 I=15;I>=1;--I)Steps.Add({I,FVector(I*30,0,0)});
    Steps.Add({999,FVector(2000,0,0)});
    FMaskyrAudioStudy::Select(FVector::ZeroVector,Steps,12);
    TestEqual(TEXT("Bounded voices"),Steps.Num(),12);
    TestEqual(TEXT("Nearest first"),Steps[0].Id,1);
    TestEqual(TEXT("Farthest selected"),Steps.Last().Id,12);
    TArray<FMaskyrStepRequest> Talk;
    for(int32 I=8;I>=1;--I)Talk.Add({I,FVector(I*100,0,0)});
    FMaskyrAudioStudy::SelectConversation(FVector::ZeroVector,Talk,12);
    TestEqual(TEXT("At most four nearby ambient conversations"),Talk.Num(),4);
    TestEqual(TEXT("Nearest talk first"),Talk[0].Id,1);
    TestEqual(TEXT("Fourth talk"),Talk.Last().Id,4);
    return true;
}
#endif
