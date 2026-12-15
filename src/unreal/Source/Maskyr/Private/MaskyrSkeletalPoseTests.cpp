#include "MaskyrSkeletalPose.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrSkeletalPoseTest,"Maskyr.Native.SkeletalPose",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrSkeletalPoseTest::RunTest(const FString& Parameters)
{
    using C=EMaskyrSkeletalClip;
    TestTrue(TEXT("Idle"),FMaskyrSkeletalPose::Select(TEXT("grounded"),0,false,false)==C::Idle);
    TestTrue(TEXT("Walk"),FMaskyrSkeletalPose::Select(TEXT("grounded"),1.5f,false,false)==C::Walk);
    TestTrue(TEXT("Run"),FMaskyrSkeletalPose::Select(TEXT("grounded"),3.2f,false,false)==C::Run);
    TestTrue(TEXT("Traversal"),FMaskyrSkeletalPose::Select(TEXT("traversing"),1,false,false)==C::Climb);
    TestTrue(TEXT("Jump"),FMaskyrSkeletalPose::Select(TEXT("airborne"),3,false,false)==C::Jump);
    TestTrue(TEXT("Fall recovery"),FMaskyrSkeletalPose::Select(TEXT("interrupted"),1,false,false)==C::Jump);
    TestTrue(TEXT("Windup"),FMaskyrSkeletalPose::Select(TEXT("grounded"),0,true,false)==C::Strike);
    TestTrue(TEXT("Stun priority"),FMaskyrSkeletalPose::Select(TEXT("grounded"),3,true,true)==C::Stun);
    TestTrue(TEXT("Strike is one-shot"),!FMaskyrSkeletalPose::Loops(C::Strike));
    TestTrue(TEXT("Walk loops"),FMaskyrSkeletalPose::Loops(C::Walk));
    TestEqual(TEXT("Walk speed"),FMaskyrSkeletalPose::Rate(C::Walk,1.5f),1.f);
    TestEqual(TEXT("Run speed"),FMaskyrSkeletalPose::Rate(C::Run,3.2f),1.f);
    return true;
}
#endif
