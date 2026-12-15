#include "MaskyrMenuState.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrMenuTest,"Maskyr.Native.MenuState",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrMenuTest::RunTest(const FString& Parameters)
{
    FMaskyrMenuState Menu;
    const FString Ready=TEXT("{\"state\":\"ready\",\"busy\":false,\"error\":false,\"level\":1,\"xp\":0,\"characters\":[\"noble\"],\"skills\":[\"disguise\",\"smoke\"],\"character\":\"noble\",\"equipped\":[\"disguise\",\"smoke\"],\"rankedEnabled\":true,\"resumeEnabled\":true}");
    TestTrue(TEXT("Own profile"),Menu.Read(Ready));
    TestEqual(TEXT("Character"),Menu.Character,FString(TEXT("noble")));
    TestEqual(TEXT("Two selected"),Menu.Equipped.Num(),2);
    TestTrue(TEXT("Remove one"),Menu.Toggle(1));
    TestFalse(TEXT("Cannot remove last"),Menu.Toggle(2));
    TestFalse(TEXT("Locked ability"),Menu.Toggle(8));
    TestTrue(TEXT("Add unlocked"),Menu.Toggle(1));
    TestFalse(TEXT("Unknown character"),Menu.Read(Ready.Replace(TEXT("\"character\":\"noble\""),TEXT("\"character\":\"phantom\""))));
    TestFalse(TEXT("Duplicate skill"),Menu.Read(Ready.Replace(TEXT("\"disguise\",\"smoke\""),TEXT("\"disguise\",\"disguise\""))));
    TestTrue(TEXT("Previous valid state retained"),Menu.Character==TEXT("noble"));
    return true;
}
#endif
