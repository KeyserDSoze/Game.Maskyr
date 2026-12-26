#include "MaskyrSkeletalPose.h"
#include "MaskyrPresentationMath.h"
#include "MaskyrFootPlacement.h"
#include "MaskyrPoseBlend.h"
#include "MaskyrSocialGesture.h"
#include "MaskyrBodyMotion.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrSkeletalPoseTest,"Maskyr.Native.SkeletalPose",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrSkeletalPoseTest::RunTest(const FString& Parameters)
{
    {
        namespace Move=MaskyrPresentationMath::BodyMotion;
        const Move::Vec Path[]={{0,1.5,0},{0,.55,0},{0,.55,3},{0,-.55,3}};
        const Move::RouteSample Sample=Move::LocateOnRoute(Path,4,{0,.55,1.5});
        TestTrue(TEXT("Halfway up is on the wall"),Sample.Where==Move::Stage::Wall&&FMath::IsNearlyEqual(Sample.Progress,.5,1e-6));
        const Move::Limbs Pose=Move::ClimbPose({0,.55,1.5},{0,1,0},Sample.Rim,Sample.Exit,nullptr,0);
        TestTrue(TEXT("Hands and feet take the wall"),Pose.HandWeight[0]>.9&&Pose.HandWeight[1]>.9&&
            Pose.FootWeight[0]>.9&&Pose.FootWeight[1]>.9);
        // Facing the wall toward -Y, the left side is on -X.
        TestTrue(TEXT("Each hand stays on its own side"),Pose.Hand[0].X<Pose.Hand[1].X);
        TestTrue(TEXT("A rear takedown is recognised"),Move::RearTakedown({0,-1,0},{0,0,0},{0,1,0})&&
            !Move::RearTakedown({0,1,0},{0,0,0},{0,1,0}));
        const Move::Ledge Edge{{-2,0,3},{2,0,3},{0,1,0},true};
        TestTrue(TEXT("A hanging body finds its edge"),Move::FindLedge(&Edge,1,{0,.5,1.05},{0,-1,0},-1)==0);
        const Move::Limbs Hung=Move::HangPose({0,.5,1.05},Edge,false);
        TestTrue(TEXT("Both hands hold the edge"),Hung.HandWeight[0]>.9&&Hung.HandWeight[1]>.9&&
            FMath::IsNearlyEqual(Hung.Hand[0].Z,3.02,.01)&&Hung.Hand[0].X<Hung.Hand[1].X);
        TestTrue(TEXT("Low on the edge is no clamber"),Move::LedgePhase(Edge,{0,.5,1.05})<0);
        TestTrue(TEXT("A dive raises the blade"),Move::PlungePose({0,0,3},{0,1,0}).Hand[1].Z>4.8);
    }
    {
        namespace Gesture=MaskyrPresentationMath::SocialGesture;
        bool Left=false,Right=false,Rest=false;
        for(int32 I=0;I<1500;++I)
        {
            const double T=I*.01,Still=Gesture::Sample(7,T,1.,false);
            const double Walk=Gesture::Sample(7,T,1.,true);
            Left|=Still<-.5;Right|=Still>.5;Rest|=Still==0.;
            if(FMath::Abs(Walk)>.450001||FMath::Abs(Still)>1.)
            {AddError(TEXT("Social gesture exceeds its bounds"));break;}
        }
        TestTrue(TEXT("Conversational gestures alternate hands with pauses"),Left&&Right&&Rest);
    }
    {
        namespace Foot=MaskyrPresentationMath::FootPlacement;
        const Foot::Vec Hip{0,0,90},Knee{12,0,48},Ankle{0,0,8},Target{0,0,15};
        Foot::Solution Result;
        const bool Solved=Foot::Solve(Hip,Knee,Ankle,Target,Result);
        TestTrue(TEXT("Ground correction solves a reachable leg"),Solved);
        if(Solved)
        {
            TestTrue(TEXT("Upper leg length is retained"),
                FMath::IsNearlyEqual(Foot::Length(Foot::Sub(Result.Knee,Hip)),Foot::Length(Foot::Sub(Knee,Hip)),1e-5));
            TestTrue(TEXT("Lower leg length is retained"),
                FMath::IsNearlyEqual(Foot::Length(Foot::Sub(Result.Ankle,Result.Knee)),Foot::Length(Foot::Sub(Ankle,Knee)),1e-5));
        }
        TestFalse(TEXT("Unreachable foot is left alone"),Foot::Solve(Hip,Knee,Ankle,{0,0,-20},Result));
        TestEqual(TEXT("Lifted foot is not pinned"),Foot::HeightCorrection(24,0,8),0.);
    }
    {
        MaskyrPresentationMath::PoseBlend Blend;
        const int Ground=Blend.Begin(0.);
        const int Traversal=Blend.Begin(.2);
        Blend.Step(.1);
        const int Air=Blend.Begin(.2);
        TestTrue(TEXT("Interrupted fade retains outgoing poses"),
            FMath::IsNearlyEqual(Blend.Weight(Ground),.5,1e-6)&&
            FMath::IsNearlyEqual(Blend.Weight(Traversal),.5,1e-6)&&Blend.Weight(Air)==0.);
        Blend.Step(.2);
        TestEqual(TEXT("Final pose receives full weight"),Blend.Weight(Air),1.);
        TestFalse(TEXT("Outgoing pose is released"),Blend.Active(Ground));
    }
    TestEqual(TEXT("Rest has full idle weight"),MaskyrPresentationMath::IdleWeight(0.f),1.f);
    TestEqual(TEXT("Walking has no idle weight"),MaskyrPresentationMath::IdleWeight(1.2f),0.f);
    TestTrue(TEXT("Idle fades smoothly"),MaskyrPresentationMath::IdleWeight(.3f)>MaskyrPresentationMath::IdleWeight(.8f));
    using C=EMaskyrSkeletalClip;
    TestTrue(TEXT("Idle"),FMaskyrSkeletalPose::Select(TEXT("grounded"),0,false,false)==C::Idle);
    TestTrue(TEXT("Walk"),FMaskyrSkeletalPose::Select(TEXT("grounded"),2.2f,false,false)==C::Walk);
    TestTrue(TEXT("Run"),FMaskyrSkeletalPose::Select(TEXT("grounded"),5.f,false,false)==C::Run);
    TestTrue(TEXT("Traversal"),FMaskyrSkeletalPose::Select(TEXT("traversing"),1,false,false)==C::Climb);
    TestTrue(TEXT("A wall pose starts from a still body"),FMaskyrSkeletalPose::Select(TEXT("wall"),2,false,false)==C::Idle);
    TestTrue(TEXT("Stepping over an edge clambers"),FMaskyrSkeletalPose::Select(TEXT("mantle"),2,false,false)==C::Climb);
    TestTrue(TEXT("Jump"),FMaskyrSkeletalPose::Select(TEXT("airborne"),3,false,false)==C::Jump);
    TestTrue(TEXT("Dive"),FMaskyrSkeletalPose::Select(TEXT("plunge"),3,false,false)==C::Jump);
    TestTrue(TEXT("Unmatched hang still climbs"),FMaskyrSkeletalPose::Select(TEXT("hanging"),0,false,false)==C::Climb);
    TestTrue(TEXT("Fall recovery"),FMaskyrSkeletalPose::Select(TEXT("interrupted"),1,false,false)==C::Jump);
    TestTrue(TEXT("Windup"),FMaskyrSkeletalPose::Select(TEXT("grounded"),0,true,false)==C::Strike);
    TestTrue(TEXT("Stun priority"),FMaskyrSkeletalPose::Select(TEXT("grounded"),3,true,true)==C::Stun);
    TestTrue(TEXT("Strike is one-shot"),!FMaskyrSkeletalPose::Loops(C::Strike));
    TestTrue(TEXT("Nobody falls over and over"),!FMaskyrSkeletalPose::Loops(C::Stun)&&!FMaskyrSkeletalPose::Loops(C::Stagger));
    TestTrue(TEXT("Walk loops"),FMaskyrSkeletalPose::Loops(C::Walk));
    TestEqual(TEXT("Walk speed"),FMaskyrSkeletalPose::Rate(C::Walk,2.2f),1.f);
    TestEqual(TEXT("Run speed"),FMaskyrSkeletalPose::Rate(C::Run,5.f),1.f);
    TestTrue(TEXT("Renaissance walk is faster per cycle"),FMaskyrSkeletalPose::Rate(C::Walk,2.2f,true)>1.5f);
    TestTrue(TEXT("Climb rate follows path speed"),FMath::IsNearlyEqual(FMaskyrSkeletalPose::Rate(C::Climb,1.8f,true),.85f,.001f)&&FMaskyrSkeletalPose::Rate(C::Climb,.5f,true)<.5f);
    TestEqual(TEXT("Legacy climb is unchanged"),FMaskyrSkeletalPose::Rate(C::Climb,1.f),1.f);
    TestTrue(TEXT("Combat blends fast"),FMaskyrSkeletalPose::BlendSeconds(C::Walk,C::Strike)<FMaskyrSkeletalPose::BlendSeconds(C::Idle,C::Walk));
    TestTrue(TEXT("Blend bounded"),FMaskyrSkeletalPose::BlendSeconds(C::Run,C::Idle)<=.3f);
    TestTrue(TEXT("Letting go of a ledge plays the fall"),FMaskyrSkeletalPose::Select(TEXT("descending"),1,false,false)==C::Jump);
    TestEqual(TEXT("Strike warp starts at zero"),FMaskyrSkeletalPose::StrikeWarp(0),0.f);
    TestEqual(TEXT("Strike warp ends at one"),FMaskyrSkeletalPose::StrikeWarp(1),1.f);
    TestTrue(TEXT("Server peak lands on the thrust peak"),FMath::IsNearlyEqual(FMaskyrSkeletalPose::StrikeWarp(FMaskyrStrikePhase::Extension),.35f,.001f));
    TestTrue(TEXT("Strike warp is monotonic"),FMaskyrSkeletalPose::StrikeWarp(.5f)<FMaskyrSkeletalPose::StrikeWarp(.7f));
    TestFalse(TEXT("Landing is a one-shot"),FMaskyrSkeletalPose::Loops(C::Land));
    {
        FMaskyrAirMotion Air;
        auto Sample=[&](const TCHAR* Motion,C Base,float Speed,double Time,bool Enabled=true)
            {return Air.Update(Motion,Base,Speed,Time,Enabled);};
        Sample(TEXT("grounded"),C::Walk,2,10.);
        TestTrue(TEXT("Takeoff follows grounded movement"),Sample(TEXT("airborne"),C::Jump,2,10.02).Clip==C::JumpStart);
        TestTrue(TEXT("Push-off and tuck play through"),Sample(TEXT("airborne"),C::Jump,2,10.32).Clip==C::JumpStart);
        TestTrue(TEXT("Air pose follows takeoff"),Sample(TEXT("airborne"),C::Jump,2,10.45).Clip==C::Jump);
        const auto Mid=Sample(TEXT("airborne"),C::Jump,2,10.6);
        TestTrue(TEXT("Air pose advances through the jump"),Mid.JumpPhase>.3f&&Mid.JumpPhase<.8f);
        const auto Land=Sample(TEXT("grounded"),C::Run,5,10.9);
        TestTrue(TEXT("Running landing keeps locomotion"),Land.Clip==C::Run&&Land.LandingWeight>0);
        const auto Dip=Sample(TEXT("grounded"),C::Run,5,10.99);
        TestTrue(TEXT("Knees absorb the weight"),Dip.LandingWeight>.9f*Land.LandingWeight&&Dip.LandingPhase>.12f&&Dip.LandingPhase<.3f);
        const auto Recover=Sample(TEXT("grounded"),C::Run,5,11.15);
        TestTrue(TEXT("Landing fades while running"),Recover.LandingWeight<Dip.LandingWeight);
        TestEqual(TEXT("Landing expires"),Sample(TEXT("grounded"),C::Run,5,11.4).LandingWeight,0.f);
        TestTrue(TEXT("Interrupted fall has no takeoff"),Sample(TEXT("interrupted"),C::Jump,1,12.).Clip==C::Jump);
        TestEqual(TEXT("Traversal clears landing"),Sample(TEXT("traversing"),C::Climb,1,12.1).LandingWeight,0.f);
        TestTrue(TEXT("Disabled pose resets"),Sample(TEXT("airborne"),C::Jump,1,13.,false).Clip==C::Jump);
        TestTrue(TEXT("Midair observation does not fabricate takeoff"),Sample(TEXT("airborne"),C::Jump,1,13.1).Clip==C::Jump);
    }
    {
        FMaskyrAirMotion Air;
        Air.Update(TEXT("grounded"),C::Walk,5,20.,true,3.);
        const auto Leap=Air.Update(TEXT("airborne"),C::Jump,5,20.02,true,3.1);
        TestTrue(TEXT("A running jump holds a stride"),Leap.Clip==C::Run&&Leap.JumpPhase>.3f);
        Air.Update(TEXT("airborne"),C::Jump,5,20.6,true,2.);
        TestTrue(TEXT("A high drop ends in a roll"),Air.Update(TEXT("grounded"),C::Walk,5,21.,true,0.).Clip==C::Roll);
        TestTrue(TEXT("The roll ends"),Air.Update(TEXT("grounded"),C::Walk,5,21.7,true,0.).Clip==C::Walk);
        Air.Reset();
        Air.Update(TEXT("grounded"),C::Idle,0,30.,true,3.);
        Air.Update(TEXT("descending"),C::Jump,0,30.1,true,3.);
        Air.Update(TEXT("descending"),C::Jump,0,30.4,true,1.);
        const auto Heavy=Air.Update(TEXT("grounded"),C::Idle,0,30.8,true,0.);
        TestTrue(TEXT("A standing drop lands deeply"),Heavy.Clip==C::Idle&&Heavy.LandingWeight>.9f&&Heavy.LandingWeight<=1.f);
        Air.Reset();
        Air.Update(TEXT("grounded"),C::Walk,5,40.,true,3.);
        TestTrue(TEXT("A dive pushes off instead of striding"),Air.Update(TEXT("plunge"),C::Jump,5,40.02,true,3.1).Clip==C::JumpStart);
    }
    {
        TestTrue(TEXT("Hands on an edge hang"),FMaskyrSkeletalPose::Select(TEXT("hang"),0,false,false,false,true)==C::Hang);
        TestTrue(TEXT("The wall is climbed"),FMaskyrSkeletalPose::Select(TEXT("wall"),0,false,false,false,true)==C::WallClimb);
        TestTrue(TEXT("A sill is still vaulted"),FMaskyrSkeletalPose::Select(TEXT("traversing"),1,false,false,false,true)==C::Climb);
        TestTrue(TEXT("An edge is clambered over"),FMaskyrSkeletalPose::Select(TEXT("mantle"),2,false,false,false,true)==C::Mantle);
        TestTrue(TEXT("Without the clips an edge keeps a still body"),FMaskyrSkeletalPose::Select(TEXT("hang"),0,false,false)==C::Idle);
        FMaskyrAirMotion Air;
        Air.Update(TEXT("grounded"),C::Walk,5,50.,true,3.,true);
        TestTrue(TEXT("A running jump leaps"),Air.Update(TEXT("airborne"),C::Jump,5,50.02,true,3.1,true).Clip==C::Leap);
        Air.Reset();
        Air.Update(TEXT("grounded"),C::Idle,0,60.,true,8.,true);
        Air.Update(TEXT("airborne"),C::Jump,0,60.1,true,8.,true);
        TestTrue(TEXT("A long drop falls"),Air.Update(TEXT("airborne"),C::Jump,0,60.9,true,5.,true).Clip==C::Fall);
        TestTrue(TEXT("A standing drop lands on one knee"),Air.Update(TEXT("grounded"),C::Idle,0,61.2,true,0.,true).Clip==C::LandDeep);
        TestTrue(TEXT("Moving off ends the landing"),Air.Update(TEXT("grounded"),C::Run,5,61.3,true,0.,true).Clip==C::Run);
    }
    {
        const FQuat Start=FQuat::Identity;
        const FVector2D Outward(0,1);
        const FQuat One=FMaskyrSkeletalPose::FaceWall(Start,Outward,1.f/30.f);
        const FQuat Two=FMaskyrSkeletalPose::FaceWall(
            FMaskyrSkeletalPose::FaceWall(Start,Outward,1.f/60.f),Outward,1.f/60.f);
        TestTrue(TEXT("Wall turn is stable across frame rates"),One.Equals(Two,.0002f));
        TestTrue(TEXT("Wall turn advances"),!One.Equals(Start,.001f));
        TestTrue(TEXT("No wall leaves rotation unchanged"),
            FMaskyrSkeletalPose::FaceWall(Start,FVector2D::ZeroVector,.03f).Equals(Start));
        TestTrue(TEXT("Paused wall turn holds"),
            FMaskyrSkeletalPose::FaceWall(Start,Outward,0.f).Equals(Start));
    }
    {
        FMaskyrWallFacing Slow,Fast;
        const FQuat Initial=FQuat::Identity;
        const FVector2D Outward(0,1);
        FQuat A=Initial,B=Initial;
        for(int32 I=0;I<15;++I)A=Slow.Update(Initial,Outward,1.f/30.f);
        for(int32 I=0;I<60;++I)B=Fast.Update(Initial,Outward,1.f/120.f);
        TestTrue(TEXT("Persistent wall turn is frame independent"),A.Equals(B,.0003f));
        TestTrue(TEXT("Wall turn advances even with repeated snapshot facing"),!A.Equals(Initial,.01f));
        Slow.Reset();
        TestTrue(TEXT("A new climb starts from current facing"),Slow.Update(Initial,Outward,0).Equals(Initial,.001f));
        Slow.Update(Initial,FVector2D::ZeroVector,1.f/30.f);
        TestFalse(TEXT("Invalid wall clears state"),Slow.bActive);
    }
    {
        const float Speed=MaskyrPresentationMath::HorizontalSampleSpeed(.1,0.,1./30.);
        TestTrue(TEXT("Snapshot speed uses horizontal displacement"),FMath::IsNearlyEqual(Speed,3.f,.001f));
        TestEqual(TEXT("Cadence survives interpolation end"),
            MaskyrPresentationMath::SnapshotSpeedAtAge(Speed,.08f,1.f/30.f),Speed);
        TestEqual(TEXT("Missing snapshots eventually stop cadence"),
            MaskyrPresentationMath::SnapshotSpeedAtAge(Speed,.3f,1.f/30.f),0.f);
        TestEqual(TEXT("A stationary sample stops cadence immediately"),
            MaskyrPresentationMath::SnapshotSpeedAtAge(0.f,0.f,1.f/30.f),0.f);
    }
    TestEqual(TEXT("Rendered locomotion speed"),FMaskyrSkeletalPose::MovementSpeed(FVector(0,0,0),FVector(5,0,0),.01f),5.f);
    TestTrue(TEXT("Forward X rotation matches imported asset"),FMaskyrSkeletalPose::FacingRotation(FVector2D(1,0)).Rotator().Equals(FRotator(0,-90,0),.01f));
    TestTrue(TEXT("Forward Y rotation matches imported asset"),FMaskyrSkeletalPose::FacingRotation(FVector2D(0,1)).Rotator().Equals(FRotator(0,0,0),.01f));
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
    B.Speed=5.f;TestFalse(TEXT("Running is not a conversation"),FMaskyrSocialPresentation::Pair(A,B));
    B.Speed=.65f;B.bWindup=true;TestFalse(TEXT("Combat is not a conversation"),FMaskyrSocialPresentation::Pair(A,B));
    TestTrue(TEXT("Walk to conversation preserves step phase"),FMaskyrSkeletalPose::PreservePhase(C::Walk,C::TalkWalk));
    TestTrue(TEXT("Run to walk preserves step phase"),FMaskyrSkeletalPose::PreservePhase(C::Run,C::Walk));
    TestFalse(TEXT("Combat always starts at beginning"),FMaskyrSkeletalPose::PreservePhase(C::Walk,C::Strike));
    TestFalse(TEXT("Invalid or one-shot does not preserve phase"),FMaskyrSkeletalPose::PreservePhase(C::Strike,C::TalkWalk));
    TestTrue(TEXT("Stable per-body phase"),FMaskyrSkeletalPose::InitialPhase(19)==FMaskyrSkeletalPose::InitialPhase(19));
    TestTrue(TEXT("Distinct per-body phase"),FMaskyrSkeletalPose::InitialPhase(19)!=FMaskyrSkeletalPose::InitialPhase(20));
    {
        FMaskyrVerticalBody Speaker,L1,L2;
        Speaker.Id=1;L1.Id=2;L2.Id=3;
        Speaker.bVisible=L1.bVisible=L2.bVisible=true;
        Speaker.Motion=L1.Motion=L2.Motion=TEXT("grounded");
        Speaker.Position=FVector(0,0,1.06);Speaker.Facing=FVector2D(0,1);
        L1.Position=FVector(-1,3,0);L2.Position=FVector(1,3,0);
        L1.Facing=FVector2D(1,-3).GetSafeNormal();L2.Facing=FVector2D(-1,-3).GetSafeNormal();
        const FMaskyrVerticalBody Group[]={Speaker,L1,L2};
        TestTrue(TEXT("Raised speaker facing listeners"),FMaskyrAudiencePresentation::Speaker(Speaker,MakeArrayView(Group)));
        TestTrue(TEXT("Listener faces speaker"),FMaskyrAudiencePresentation::Listens(L1,Speaker));
        L1.Facing=FVector2D(0,1);
        TestFalse(TEXT("Facing away does not count"),FMaskyrAudiencePresentation::Listens(L1,Speaker));
        TestFalse(TEXT("Same level is not a platform"),FMaskyrAudiencePresentation::Listens(L2,L1));
    }
    return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrStrikePhaseTest,"Maskyr.Native.StrikePhase",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrStrikePhaseTest::RunTest(const FString& Parameters)
{
    FMaskyrStrikePhase Phase;
    TestTrue(TEXT("No fabricated swing"),Phase.Sample(10)<0);
    Phase.Observe(100,true,true);
    TestEqual(TEXT("Windup begins at authored start"),Phase.Sample(100),0.f);
    TestTrue(TEXT("Windup reaches extension near deadline"),Phase.Sample(108)>.55f);
    Phase.Observe(109,false,true);
    TestTrue(TEXT("Extension aligns with observed nine-tick telegraph"),FMath::IsNearlyEqual(Phase.Sample(109),.66f,.001f));
    TestTrue(TEXT("Finite recovery"),Phase.Sample(112)>.66f&&Phase.Sample(112)<1.f);
    TestTrue(TEXT("Recovery expires"),Phase.Sample(115)<0);
    Phase.Observe(120,true,true);Phase.Observe(123,false,true);
    TestTrue(TEXT("Short cancelled windup never fakes follow-through"),Phase.Sample(123)<0);
    Phase.Observe(130,true,true);Phase.Observe(131,true,false);
    TestTrue(TEXT("Stun, hiding or traversal resets strike pose"),Phase.Sample(131)<0);
    Phase.Observe(140,true,true);Phase.Reset();
    TestTrue(TEXT("Network snap resets pose"),Phase.Sample(141)<0);
    // A drop attack resolves four ticks after the attacker lands.
    Phase.Land(200);Phase.Observe(200,true,true);
    TestTrue(TEXT("A landing strike starts part way"),Phase.Sample(200)>.3f&&Phase.Sample(200)<.5f);
    Phase.Observe(204,false,true);
    TestTrue(TEXT("It extends as the attack resolves"),FMath::IsNearlyEqual(Phase.Sample(204),.66f,.001f));
    return true;
}
#endif
