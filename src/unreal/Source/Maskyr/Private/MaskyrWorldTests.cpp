#include "MaskyrWorldABI.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
#include "Misc/ScopeExit.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrWorldCollisionTest,"Maskyr.Native.WorldCollision",
    EAutomationTestFlags::ClientContext|EAutomationTestFlags::EngineFilter)
bool FMaskyrWorldCollisionTest::RunTest(const FString& Parameters)
{
    if(!TestEqual(TEXT("ABI"),Maskyr_ABI(),2))return false;
    if(!TestEqual(TEXT("Begin game world"),Maskyr_Begin(),0))return false;
    ON_SCOPE_EXIT {TestEqual(TEXT("End world"),Maskyr_End(),0);};
    TestEqual(TEXT("Add wall"),Maskyr_AddBox(0,0,2.8f,2.8f,1.2f),0);
    TestEqual(TEXT("Static clear point"),Maskyr_StaticClear(-3,0,-3,0),0);
    TestEqual(TEXT("Static occupied point"),Maskyr_StaticClear(0,0,0,0),1);
    TestEqual(TEXT("Static swept edge"),Maskyr_StaticClear(-3,0,3,0),1);
    TestEqual(TEXT("Static open edge"),Maskyr_StaticClear(-3,3,3,3),0);
    TestEqual(TEXT("Static invalid point"),Maskyr_StaticClear(13,0,13,0),-1);
    TestEqual(TEXT("Register A"),Maskyr_Register(1,-3,0),0);
    TestEqual(TEXT("Register B"),Maskyr_Register(2,3,0),0);
    TestEqual(TEXT("Static query ignores crowd"),Maskyr_StaticClear(-3,0,-3,0),0);
    TestEqual(TEXT("Duplicate ID"),Maskyr_Register(1,-3,0),-1);
    TestEqual(TEXT("Occluded"),Maskyr_Line(1,2,-3,0,3,0),1);
    float X=0,Z=0;
    TestEqual(TEXT("Swept movement"),Maskyr_Move(1,-3,0,3,0,&X,&Z),0);
    TestTrue(TEXT("Cannot cross wall"),X<-1.4f);
    TestEqual(TEXT("Occupied placement"),Maskyr_Place(1,0,0),1);
    TestEqual(TEXT("Open placement A"),Maskyr_Place(1,-3,3),0);
    TestEqual(TEXT("Open placement B"),Maskyr_Place(2,3,3),0);
    TestEqual(TEXT("Open trace"),Maskyr_Line(1,2,-3,3,3,3),0);
    TestEqual(TEXT("Hide B"),Maskyr_Visible(2,0),0);
    TestEqual(TEXT("Hidden endpoint"),Maskyr_Line(1,2,-3,3,3,3),1);
    TestEqual(TEXT("Unknown body"),Maskyr_Visible(99,1),-1);
    return true;
}
#endif
