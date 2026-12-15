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
    TestTrue(TEXT("Stationary talk"),FMaskyrSkeletalPose::Select(TEXT("grounded"),0,false,false,true)==C::TalkIdle);
    TestTrue(TEXT("Moving talk"),FMaskyrSkeletalPose::Select(TEXT("grounded"),.65f,false,false,true)==C::TalkWalk);
    TestTrue(TEXT("Combat overrides talk"),FMaskyrSkeletalPose::Select(TEXT("grounded"),0,true,false,true)==C::Strike);
    TestTrue(TEXT("Talk locomotion loops"),FMaskyrSkeletalPose::Loops(C::TalkWalk));
    FMaskyrVerticalBody A,B;A.Id=1;B.Id=2;A.bVisible=B.bVisible=true;A.Motion=B.Motion=TEXT("grounded");
    A.Position=FVector(0,0,0);B.Position=FVector(1.6,0,0);A.Facing=FVector2D(1,0);B.Facing=FVector2D(-1,0);
    TestTrue(TEXT("Mutual stationary facing"),FMaskyrSocialPresentation::Pair(A,B));
    TestTrue(TEXT("Symmetry"),FMaskyrSocialPresentation::Pair(B,A));
    B.Position.Z=3;TestFalse(TEXT("Different floors"),FMaskyrSocialPresentation::Pair(A,B));B.Position.Z=0;
    A.Facing=B.Facing=FVector2D(0,1);A.Speed=B.Speed=.65f;
    TestTrue(TEXT("Parallel walking conversation"),FMaskyrSocialPresentation::Pair(A,B));
    B.Speed=3.2f;TestFalse(TEXT("Running is not a conversation"),FMaskyrSocialPresentation::Pair(A,B));
    B.Speed=.65f;B.bWindup=true;TestFalse(TEXT("Combat is not a conversation"),FMaskyrSocialPresentation::Pair(A,B));
    TestTrue(TEXT("Walk to conversation preserves step phase"),FMaskyrSkeletalPose::PreservePhase(C::Walk,C::TalkWalk));
    TestTrue(TEXT("Run to walk preserves step phase"),FMaskyrSkeletalPose::PreservePhase(C::Run,C::Walk));
    TestFalse(TEXT("Combat always starts at beginning"),FMaskyrSkeletalPose::PreservePhase(C::Walk,C::Strike));
    TestFalse(TEXT("Invalid or one-shot does not preserve phase"),FMaskyrSkeletalPose::PreservePhase(C::Strike,C::TalkWalk));
    TestTrue(TEXT("Stable per-body phase"),FMaskyrSkeletalPose::InitialPhase(19)==FMaskyrSkeletalPose::InitialPhase(19));
    TestTrue(TEXT("Distinct per-body phase"),FMaskyrSkeletalPose::InitialPhase(19)!=FMaskyrSkeletalPose::InitialPhase(20));
    return true;
}
#endif
