#include "MaskyrNavigationAudit.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
#include "Engine/Engine.h"
#include "Engine/World.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrNavigationGeometryTest,"Maskyr.Native.NavigationGeometry",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrNavigationGeometryTest::RunTest(const FString& Parameters)
{
    TestTrue(TEXT("Clear route"),FMaskyrNavigationAudit::ClearSegment(FVector(-300,300,0),FVector(300,300,0)));
    TestFalse(TEXT("Fountain blocks straight segment"),FMaskyrNavigationAudit::ClearSegment(FVector(-300,0,0),FVector(300,0,0)));
    TestFalse(TEXT("Outside bounds"),FMaskyrNavigationAudit::ClearSegment(FVector(-300,300,0),FVector(1300,300,0)));
    TestFalse(TEXT("Capsule clearance"),FMaskyrNavigationAudit::ClearSegment(FVector(-300,155,0),FVector(300,155,0)));
    return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrAuthoredNavTest,"Maskyr.Navigation.AuthoredMap",
    EAutomationTestFlags::ClientContext|EAutomationTestFlags::EngineFilter)
bool FMaskyrAuthoredNavTest::RunTest(const FString& Parameters)
{
    UWorld* World=nullptr;
    if(GEngine)for(const auto& C:GEngine->GetWorldContexts())
        if(C.WorldType==EWorldType::Game&&IsValid(C.World())){World=C.World();break;}
    if(!TestTrue(TEXT("Authored game world required"),IsValid(World)))return false;
    int32 Routes=0;
    if(!TestTrue(TEXT("Real Recast navigation complete and physically clear"),FMaskyrNavigationAudit::Audit(*World,Routes)))return false;
    return TestEqual(TEXT("All representative routes"),Routes,6);
}
#endif
