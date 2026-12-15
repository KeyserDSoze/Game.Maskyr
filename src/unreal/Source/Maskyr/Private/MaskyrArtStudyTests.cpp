#include "MaskyrArtStudy.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrArtStudyTest,"Maskyr.Native.ArtStudy",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrArtStudyTest::RunTest(const FString& Parameters)
{
    FMaskyrGait Gait,Fast;
    Gait.Reset(7);Fast.Reset(7);
    for(int32 I=0;I<30;++I)Gait.Advance(3.2f,1.0/30);
    for(int32 I=0;I<120;++I)Fast.Advance(3.2f,1.0/120);
    TestTrue(TEXT("Distance phase frame-rate invariant"),FMath::IsNearlyEqual(Gait.Phase,Fast.Phase,0.0001));
    const auto Pose=Gait.Sample(7,3.2f,1);
    TestTrue(TEXT("Leg range"),FMath::Abs(Pose.Leg)<=45);
    TestEqual(TEXT("Opposed arms"),Pose.Arm,-Pose.Leg*.65);
    const auto Rest=Gait.Sample(7,0,1);
    TestEqual(TEXT("Rest legs"),Rest.Leg,0.0);
    TestTrue(TEXT("Idle head bounded"),FMath::Abs(Rest.HeadYaw)<=18);
    Gait.Reset(7);TestEqual(TEXT("Reset phase"),Gait.Phase,0.0);
    TestTrue(TEXT("Near detail"),FMaskyrArtStudy::Detailed(800,false));
    TestFalse(TEXT("Far detail"),FMaskyrArtStudy::Detailed(1600,true));
    TestTrue(TEXT("Hysteresis keeps near"),FMaskyrArtStudy::Detailed(1250,true));
    TestFalse(TEXT("Hysteresis keeps far"),FMaskyrArtStudy::Detailed(1250,false));

    for(int32 Appearance=0;Appearance<8;++Appearance)
    {
        TArray<FMaskyrStudyPart> Near,Far;
        FMaskyrArtStudy::Avatar(Appearance,Rest,true,Near);
        FMaskyrArtStudy::Avatar(Appearance,Rest,false,Far);
        TestTrue(TEXT("Bounded detailed body"),Near.Num()<=24&&Near.Num()>Far.Num());
        TestTrue(TEXT("Bounded distant body"),Far.Num()>=5&&Far.Num()<=10);
        for(const auto& P:Near)
            TestTrue(TEXT("Finite transforms"),!P.Transform.ContainsNaN());
    }
    for(int32 I=4;I<8;++I)
    {
        TArray<FMaskyrStudyPart> A,B;
        FMaskyrArtStudy::Avatar(I,Rest,false,A);
        FMaskyrArtStudy::Avatar(0,Rest,false,B);
        TestTrue(TEXT("New silhouettes use distinct cloth palette"),A[0].Tone!=B[0].Tone);
    }
    TArray<FMaskyrStudyPart> Flat,Courtyard;
    FMaskyrArtStudy::Courtyard(false,Flat);
    FMaskyrArtStudy::Courtyard(true,Courtyard);
    TestTrue(TEXT("Bounded courtyard geometry"),Courtyard.Num()>Flat.Num()&&Courtyard.Num()<1500);
    const auto& Layout=FMaskyrArtStudy::Obstacles();
    TestEqual(TEXT("Authored collision footprint"),Layout.Num(),11);
    TestEqual(TEXT("Fountain footprint"),Layout[0].Size,FVector(280,280,120));
    FMaskyrDustField Dust;
    Dust.Add(FVector(0,0,0),0,1.5f,1);
    TestEqual(TEXT("Walking creates no sprint dust"),Dust.Pulses.Num(),0);
    for(int32 I=0;I<40;++I)Dust.Add(FVector(I*10,0,0),0,3.2f,I+1);
    TestEqual(TEXT("Bounded particle count"),Dust.Pulses.Num(),24);
    const FVector Origin=FVector::ZeroVector;
    const auto P=Dust.Sample(.2,Origin);
    TestTrue(TEXT("Finite visible particles"),P.Num()>0&&P.Num()<=24&&!P[0].ContainsNaN());
    Dust.Prune(.9);
    TestEqual(TEXT("Expired dust removed"),Dust.Pulses.Num(),0);
    return true;
}
#endif
