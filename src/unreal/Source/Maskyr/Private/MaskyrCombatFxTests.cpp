#include "MaskyrCombatFx.h"
#include "MaskyrMovables.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrCombatFxTest,"Maskyr.Native.CombatFx",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrCombatFxTest::RunTest(const FString& Parameters)
{
    // Locomotion: pure walk below the walk speed, pure jog above the jog speed, monotonic in between.
    TestEqual(TEXT("Slow is pure walk"),FMaskyrLocomotion::FastWeight(.5f),0.f);
    TestEqual(TEXT("Fast is pure jog"),FMaskyrLocomotion::FastWeight(6.f),1.f);
    TestTrue(TEXT("Blend is monotonic"),FMaskyrLocomotion::FastWeight(2.f)<FMaskyrLocomotion::FastWeight(3.f));
    TestEqual(TEXT("Non-finite speed is safe"),FMaskyrLocomotion::FastWeight(NAN),0.f);
    // Feet stay planted: cycles/s times the blended stride equals the ground speed.
    for(const float Speed:{.4f,.97f,2.2f,4.f,5.36f,5.f})
    {
        const float Stride=FMaskyrLocomotion::Stride(FMaskyrLocomotion::FastWeight(Speed));
        TestTrue(FString::Printf(TEXT("No foot slide at %.2f m/s"),Speed),
            FMath::IsNearlyEqual(FMaskyrLocomotion::CyclesPerSecond(Speed)*Stride,Speed,.001f));
    }
    TestEqual(TEXT("Standing still does not cycle"),FMaskyrLocomotion::CyclesPerSecond(0),0.f);
    // Lean is bounded, signed by the turn and absent when standing still.
    TestEqual(TEXT("No lean at rest"),FMaskyrLean::ForwardDegrees(0),0.f);
    TestTrue(TEXT("Forward lean is bounded"),FMaskyrLean::ForwardDegrees(99)<=FMaskyrLean::MaxForward+.001f);
    TestTrue(TEXT("Right turn leans right"),FMaskyrLean::SideDegrees(5,300)>0);
    TestTrue(TEXT("Left turn leans left"),FMaskyrLean::SideDegrees(5,-300)<0);
    TestTrue(TEXT("Side lean is bounded"),FMath::Abs(FMaskyrLean::SideDegrees(5,99999))<=FMaskyrLean::MaxSide+.001f);
    TestEqual(TEXT("No side lean at rest"),FMaskyrLean::SideDegrees(0,500),0.f);
    TestTrue(TEXT("A start pitches the body, a stop pulls it back"),
        !FMaskyrLean::Local(0,0,6.f).Equals(FMaskyrLean::Local(0,0,-6.f))&&FMaskyrLean::Local(0,0,0).Equals(FQuat::Identity));
    TestTrue(TEXT("Lean quaternion is a rotation"),FMath::IsNearlyEqual(static_cast<float>(FMaskyrLean::Local(5,200).Size()),1.f,.001f));
    // Strike: lunge is zero outside the windup and never exceeds the bound.
    TestEqual(TEXT("No lunge before windup"),FMaskyrStrikeFx::Lunge(-1),0.f);
    TestEqual(TEXT("No lunge after recovery"),FMaskyrStrikeFx::Lunge(1.2f),0.f);
    float Peak=0;for(int32 I=0;I<=100;++I)Peak=FMath::Max(Peak,FMath::Abs(FMaskyrStrikeFx::Lunge(I/100.f)));
    TestTrue(TEXT("Lunge is bounded"),Peak<=FMaskyrStrikeFx::MaxLungeCm+.001f&&Peak>10.f);
    TArray<FTransform> Arc;
    TestEqual(TEXT("No slash before the extension"),FMaskyrStrikeFx::Slash(.2f,FVector::ZeroVector,FVector2D(1,0),Arc),0);
    TestTrue(TEXT("Slash appears at the peak"),FMaskyrStrikeFx::Slash(.66f,FVector::ZeroVector,FVector2D(1,0),Arc)>=6);
    TestTrue(TEXT("Thrust is bounded"),Arc.Num()<=FMaskyrStrikeFx::MaxSlashSegments);
    for(const auto& T:Arc)TestTrue(TEXT("Thrust is at chest height"),T.GetLocation().Z>90.f&&T.GetLocation().Z<150.f);
    for(const auto& T:Arc)
    {
        TestFalse(TEXT("Slash is finite"),T.ContainsNaN());
        TestTrue(TEXT("Slash stays in front of the attacker"),T.GetLocation().X>-5.f&&T.GetLocation().Size2D()<=111.f);
    }
    Arc.Reset();
    TestEqual(TEXT("Bad facing draws nothing"),FMaskyrStrikeFx::Slash(.66f,FVector::ZeroVector,FVector2D(NAN,0),Arc),0);
    Arc.Reset();
    TestEqual(TEXT("Impact is bounded"),FMaskyrStrikeFx::Impact(.1f,FVector::ZeroVector,Arc),16);
    TestEqual(TEXT("Impact ends"),FMaskyrStrikeFx::Impact(.6f,FVector::ZeroVector,Arc),0);
    // Camera shake is bounded, decays and ends.
    FMaskyrCameraShake Shake;
    TestTrue(TEXT("Idle shake is zero"),Shake.Offset(1).IsZero());
    Shake.Trigger(10,500);
    TestTrue(TEXT("Amplitude is capped"),Shake.Amplitude<=14.f);
    float Max=0;for(int32 I=0;I<40;++I)Max=FMath::Max(Max,static_cast<float>(Shake.Offset(10+I*.01).Size()));
    TestTrue(TEXT("Shake is perceptible but small"),Max>1.f&&Max<=14.f);
    TestTrue(TEXT("Shake ends"),Shake.Offset(10.5).IsZero());
    // Grab hint: the anchor Space would pick is the aligned, reachable one; a run-up reaches further.
    TArray<FMaskyrGrabAssist::FAnchor> Anchors;
    Anchors.Add({1,FVector(0,0,0),FVector(0,0,3),FVector2D(0,-1)});
    Anchors.Add({2,FVector(0,6,0),FVector(0,6,3),FVector2D(0,-1)});
    Anchors.Add({3,FVector(10,0,6),FVector(10,0,9),FVector2D(0,-1)});
    const FVector Feet(0,3.2,0);
    TestEqual(TEXT("Walking does not reach 3.2 m"),FMaskyrGrabAssist::Choose(Feet,FVector2D(0,-.47),false,Anchors),0);
    TestEqual(TEXT("A run-up reaches it"),FMaskyrGrabAssist::Choose(Feet,FVector2D(0,-1),true,Anchors),1);
    TestEqual(TEXT("Facing away picks nothing aligned"),FMaskyrGrabAssist::Choose(Feet,FVector2D(1,0),true,Anchors),0);
    TestEqual(TEXT("Standing still only reaches 1.2 m"),FMaskyrGrabAssist::Choose(Feet,FVector2D::ZeroVector,true,Anchors),0);
    TestEqual(TEXT("Standing close grabs"),FMaskyrGrabAssist::Choose(FVector(0,1,0),FVector2D::ZeroVector,false,Anchors),1);
    TestEqual(TEXT("Another height is ignored"),FMaskyrGrabAssist::Choose(FVector(10,2,0),FVector2D(0,-1),true,Anchors),0);
    TestEqual(TEXT("Bad input is safe"),FMaskyrGrabAssist::Choose(Feet,FVector2D(NAN,0),true,Anchors),0);
    Arc.Reset();
    TestTrue(TEXT("Marker is bounded and finite"),FMaskyrGrabAssist::Marker(Anchors[0],1.3,Arc)==FMaskyrGrabAssist::MarkerPieces&&Arc.Num()==FMaskyrGrabAssist::MarkerPieces);
    for(const auto& T:Arc)
    {
        TestFalse(TEXT("Marker is finite"),T.ContainsNaN());
        TestTrue(TEXT("Marker hovers at the ledge"),FMath::Abs(T.GetLocation().Z-300.f)<40.f);
    }
    Arc.Reset();
    TestEqual(TEXT("Bad time draws nothing"),FMaskyrGrabAssist::Marker(Anchors[0],NAN,Arc),0);
    // Indoor grade: ceilings cover the camera, distant bridges do not, and the blend stays bounded and smooth.
    TestTrue(TEXT("A ceiling covers"),FMaskyrIndoorGrade::Covered(true,250.f));
    TestFalse(TEXT("A far roof bridge does not"),FMaskyrIndoorGrade::Covered(true,780.f));
    TestFalse(TEXT("No hit is open sky"),FMaskyrIndoorGrade::Covered(false,0.f));
    float Cover=0.f;for(int32 I=0;I<20;++I)Cover=FMaskyrIndoorGrade::Step(Cover,true,.03f);
    TestTrue(TEXT("Entering rises smoothly"),Cover>.3f&&Cover<1.f);
    for(int32 I=0;I<400;++I)Cover=FMaskyrIndoorGrade::Step(Cover,true,.03f);
    TestTrue(TEXT("Stays within range"),Cover<=1.f&&Cover>.99f);
    TestTrue(TEXT("Leaving falls"),FMaskyrIndoorGrade::Step(1.f,false,.03f)<1.f);
    TestEqual(TEXT("Bad dt snaps safely"),FMaskyrIndoorGrade::Step(.5f,true,NAN),1.f);
    // Movables: every kind builds a bounded, finite model; shards last under a second and never exceed twelve.
    for(const TCHAR* Name:{TEXT("crate"),TEXT("barrel"),TEXT("jug"),TEXT("basket")})
    {
        EMaskyrMovableKind Kind;
        TestTrue(TEXT("Known kind"),FMaskyrMovableModel::KindFromName(Name,Kind));
        TArray<FMaskyrStudyPart> Model;FMaskyrMovableModel::Build(Kind,FTransform(FRotator(0,40,0),FVector(100,200,0)),Model);
        TestTrue(TEXT("Model has parts"),Model.Num()>=3&&Model.Num()<=8);
        for(const auto& P:Model){TestFalse(TEXT("Model is finite"),P.Transform.ContainsNaN());TestTrue(TEXT("Model stands on the ground"),P.Transform.GetLocation().Z>=-1.f&&P.Transform.GetLocation().Z<=100.f);}
        TArray<FMaskyrStudyPart> Shards;
        TestEqual(TEXT("Burst size"),FMaskyrMovableModel::Debris(Kind,.2,FVector(0,0,0),5,Shards),FMaskyrMovableModel::DebrisPieces);
        TestEqual(TEXT("Burst ends"),FMaskyrMovableModel::Debris(Kind,1.0,FVector(0,0,0),5,Shards),0);
        TestEqual(TEXT("Negative age draws nothing"),FMaskyrMovableModel::Debris(Kind,-1.0,FVector(0,0,0),5,Shards),0);
    }
    EMaskyrMovableKind Unknown;
    TestFalse(TEXT("Unknown kind is rejected"),FMaskyrMovableModel::KindFromName(TEXT("throne"),Unknown));
    TestTrue(TEXT("Tumble is a rotation"),FMath::IsNearlyEqual(static_cast<float>(FMaskyrMovableModel::Tumble(.7,3).Size()),1.f,.001f));
    TestTrue(TEXT("Bad age does not tumble"),FMaskyrMovableModel::Tumble(NAN,3).Equals(FQuat::Identity));
    return true;
}
#endif
