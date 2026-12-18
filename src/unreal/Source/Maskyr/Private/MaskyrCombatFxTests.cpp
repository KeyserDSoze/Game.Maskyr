#include "MaskyrCombatFx.h"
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
    return true;
}
#endif
