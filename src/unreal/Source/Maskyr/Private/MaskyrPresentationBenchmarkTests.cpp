#include "MaskyrPresentationBenchmark.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
#include "Misc/ScopeExit.h"
#include "Engine/Engine.h"
#include "Engine/World.h"
#include "MaskyrStudyStage.h"
#include "HAL/PlatformMisc.h"
#include "Misc/FileHelper.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrPresentationBenchmarkTest,"Maskyr.Native.PresentationBenchmark",
    EAutomationTestFlags::ClientContext|EAutomationTestFlags::EngineFilter)
bool FMaskyrPresentationBenchmarkTest::RunTest(const FString& Parameters)
{
    UWorld* World=nullptr;
    if(GEngine)for(const auto& C:GEngine->GetWorldContexts())
        if(C.WorldType==EWorldType::Game&&IsValid(C.World())){World=C.World();break;}
    if(!TestTrue(TEXT("Game world required"),IsValid(World)))return false;
    auto* Stage=World->SpawnActor<AMaskyrStudyStage>();
    if(!TestTrue(TEXT("Shared stage"),IsValid(Stage)))return false;
    ON_SCOPE_EXIT {Stage->Destroy();};
    if(!TestTrue(TEXT("Build actual instance stage"),Stage->BuildMap(true)))return false;
    FString Report;
    if(!TestTrue(TEXT("All three populations benchmarked"),FMaskyrPresentationBenchmark::Run(*Stage,Report)))return false;
    const FString Path=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_UNREAL_PRESENTATION_REPORT"));
    return TestTrue(TEXT("Actual benchmark report saved"),!Path.IsEmpty()&&FFileHelper::SaveStringToFile(Report,*Path,FFileHelper::EEncodingOptions::ForceUTF8WithoutBOM));
}
#endif
