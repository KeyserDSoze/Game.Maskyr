#include "MaskyrViewControls.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
#include <limits>

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrViewControlsTest,"Maskyr.Native.ViewControls",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrViewControlsTest::RunTest(const FString& Parameters)
{
    FMaskyrViewControls C;
    C.Yaw=0;
    TestTrue(TEXT("Forward X"),C.Axes(1,0,true).Equals(FVector2D(1,0),.001));
    TestTrue(TEXT("Right Y"),C.Axes(0,1,true).Equals(FVector2D(0,1),.001));
    C.Yaw=90;
    TestTrue(TEXT("Rotated forward"),C.Axes(1,0,true).Equals(FVector2D(0,1),.001));
    TestTrue(TEXT("Diagonal normalized"),FMath::IsNearlyEqual(C.Axes(1,1,true).Size(),1.0,.001));
    TestTrue(TEXT("Unfocused neutral"),C.Axes(1,1,false).IsNearlyZero());
    C.bMenu=true;
    TestTrue(TEXT("Menu neutral"),C.Axes(1,1,true).IsNearlyZero());
    C.bMenu=false;
    C.Adjust(1,1,100);
    TestTrue(TEXT("Yaw bounded"),C.Yaw>=-180&&C.Yaw<=180);
    TestEqual(TEXT("Zoom maximum"),C.Distance,1400.0);
    C.Adjust(-1,-1,100);
    TestEqual(TEXT("Zoom minimum"),C.Distance,450.0);
    TestTrue(TEXT("Finite camera"),!C.Camera(FVector(0,0,100)).ContainsNaN());
    const double Old=C.Distance;
    C.Adjust(1,1,std::numeric_limits<double>::infinity());
    TestEqual(TEXT("Invalid delta ignored"),C.Distance,Old);
    C.Yaw=0;
    TestTrue(TEXT("Walk pace"),FMath::IsNearlyEqual(C.Axes(1,1,true,false).Size(),1.5/3.2,.001));
    TestTrue(TEXT("Run pace"),FMath::IsNearlyEqual(C.Axes(1,1,true,true).Size(),1.0,.001));
    const FMaskyrLockCandidate Bodies[]={{7,FVector2D(0,0),true},{8,FVector2D(6,1),true},{9,FVector2D(4,0),true},{10,FVector2D(2,0),false}};
    TestEqual(TEXT("Role-neutral lock, closest aligned"),FMaskyrViewControls::ChooseLock(7,FVector2D::ZeroVector,0,MakeArrayView(Bodies)),9);
    TestTrue(TEXT("Retains within release range"),FMaskyrViewControls::RetainLock(7,FVector2D::ZeroVector,{9,FVector2D(13,0),true}));
    TestFalse(TEXT("Occluded loses lock"),FMaskyrViewControls::RetainLock(7,FVector2D::ZeroVector,{9,FVector2D(3,0),false}));
    TestFalse(TEXT("Too far loses lock"),FMaskyrViewControls::RetainLock(7,FVector2D::ZeroVector,{9,FVector2D(17,0),true}));
    TestTrue(TEXT("Vertical client marks from far away"),
        FMaskyrViewControls::RetainLock(7,FVector2D::ZeroVector,{9,FVector2D(47,0),true},48.));
    const FMaskyrLockCandidate Distant[]={{9,FVector2D(40,0),true}};
    TestEqual(TEXT("Lock across the piazza"),FMaskyrViewControls::ChooseLock(7,FVector2D::ZeroVector,0,MakeArrayView(Distant),45.,48.),9);
    TestTrue(TEXT("Focus bounded"),FVector::Dist(C.LockFocus(FVector::ZeroVector,FVector(1200,0,0)),FVector::ZeroVector)<=300.001);
    const FMaskyrLockCandidate Social[]={{7,FVector2D(0,0),true},{8,FVector2D(6,0),true},
        {9,FVector2D(1.7,.1),true},{10,FVector2D(1,0),false},{11,FVector2D(-1,0),true}};
    TestEqual(TEXT("Walk-and-talk acquires nearby visible figure without a lock"),
        FMaskyrViewControls::ChooseSocial(7,FVector2D::ZeroVector,0,0,MakeArrayView(Social)),9);
    TestEqual(TEXT("Far locked figure cannot initiate social action"),
        FMaskyrViewControls::ChooseSocial(7,FVector2D::ZeroVector,0,8,MakeArrayView(Social)),0);
    TestEqual(TEXT("Explicit nearby lock takes precedence over aim"),
        FMaskyrViewControls::ChooseSocial(7,FVector2D::ZeroVector,0,11,MakeArrayView(Social)),11);
    TestEqual(TEXT("Hidden lock does not silently select another figure"),
        FMaskyrViewControls::ChooseSocial(7,FVector2D::ZeroVector,0,10,MakeArrayView(Social)),0);
    {
        FMaskyrViewControls Above;Above.Pitch=22;
        for(int32 I=0;I<120;++I)Above.AssistPitch(FVector(0,0,900),FVector(600,0,0),1./60.);
        TestTrue(TEXT("Camera tips down to a mark below"),Above.Pitch>40&&Above.Pitch<=65);
        const double Held=Above.Pitch;
        Above.AssistPitch(FVector::ZeroVector,FVector(600,0,0),.1);
        TestEqual(TEXT("Level marks leave the pitch alone"),Above.Pitch,Held);
    }
    C.Yaw=0;C.Pitch=35;C.Distance=650;
    C.MouseOrbit(20,-10);
    TestTrue(TEXT("Mouse orbit changes yaw"),C.Yaw>0);
    TestTrue(TEXT("Mouse pitch changes"),C.Pitch<35);
    {
        FMaskyrViewControls Look;Look.Yaw=0;
        Look.UpdateFreeLook(true,.016);
        Look.MouseOrbit(80,0);
        TestTrue(TEXT("Free look turns the camera"),Look.Yaw>60.);
        TestTrue(TEXT("Movement stays latched while looking around"),Look.Axes(1,0,true).Equals(FVector2D(1,0),.001));
        Look.UpdateFreeLook(false,.016);
        TestTrue(TEXT("Release keeps movement latched while the camera swings back"),Look.Axes(1,0,true).Equals(FVector2D(1,0),.001));
        for(int32 I=0;I<120;++I)Look.UpdateFreeLook(false,.016);
        TestFalse(TEXT("Free look ends"),Look.Orbit.FreeLook);
        TestTrue(TEXT("Camera returned to the latched heading"),FMath::Abs(Look.Yaw)<1.);
        TestTrue(TEXT("Look offset is bounded"),FMath::IsNearlyEqual(FMaskyrViewControls::LookOffset(0,170),100.));
        TestTrue(TEXT("Look offset is signed"),FMaskyrViewControls::LookOffset(10,-30)<0);
        TestTrue(TEXT("Look offset wraps"),FMath::IsNearlyEqual(FMaskyrViewControls::LookOffset(170,-170),20.));
        TestEqual(TEXT("Non-finite look offset is zero"),FMaskyrViewControls::LookOffset(NAN,0),0.);
    }
    {
        FMaskyrViewControls Look;Look.Yaw=0;
        Look.UpdateFreeLook(true,.016);
        Look.MouseOrbit(60,0);
        Look.UpdateFreeLook(false,.016);
        Look.MouseOrbit(10,0);
        const double ManualYaw=Look.Yaw;
        TestFalse(TEXT("Mouse cancels a released free-look return"),Look.Orbit.FreeLook);
        Look.UpdateFreeLook(false,.016);
        TestEqual(TEXT("Return no longer pulls against the mouse"),Look.Yaw,ManualYaw);
        TestTrue(TEXT("Movement follows the new heading"),FMath::IsNearlyEqual(Look.EffectiveMoveYaw(),ManualYaw));
        Look.AssistYaw(FVector::ZeroVector,FVector(100,0,0),.016);
        TestEqual(TEXT("Lock yields to manual orbit"),Look.Yaw,ManualYaw);
        for(int32 I=0;I<60;++I)Look.UpdateFreeLook(false,.016);
        Look.AssistYaw(FVector::ZeroVector,FVector(100,0,0),.016);
        TestTrue(TEXT("Lock resumes after manual input settles"),Look.Yaw<ManualYaw);
        Look.UpdateFreeLook(true,.016);
        const double HeldHeading=Look.EffectiveMoveYaw();
        Look.MouseOrbit(30,0);
        TestTrue(TEXT("Held free look still latches movement"),Look.Orbit.FreeLook&&Look.EffectiveMoveYaw()==HeldHeading);
    }
    {
        FMaskyrViewControls Fast,Split;Fast.Yaw=Split.Yaw=0;Fast.Pitch=Split.Pitch=35;
        Fast.MouseOrbit(20,-10);
        Split.MouseOrbit(10,-5);Split.MouseOrbit(10,-5);
        TestTrue(TEXT("Mouse input turns immediately"),FMath::IsNearlyEqual(Fast.Yaw,23.0,.001));
        TestTrue(TEXT("Mouse response is independent of frame partition"),FMath::IsNearlyEqual(Fast.Yaw,Split.Yaw,.001)&&FMath::IsNearlyEqual(Fast.Pitch,Split.Pitch,.001));
        Fast.MouseOrbit(NAN,0);
        TestTrue(TEXT("Invalid mouse input is ignored"),FMath::IsNearlyEqual(Fast.Yaw,23.0,.001));
    }
    {
        FMaskyrViewControls Slow,Fast;Slow.Yaw=Fast.Yaw=170.;
        Slow.UpdateFreeLook(true,.01);Fast.UpdateFreeLook(true,.01);
        Slow.MouseOrbit(40,0);Fast.MouseOrbit(40,0);
        const double Before=Slow.Yaw;
        Slow.UpdateFreeLook(false,NAN);
        TestEqual(TEXT("Invalid return time holds"),Slow.Yaw,Before);
        for(int32 I=0;I<30;++I)Slow.UpdateFreeLook(false,1./30.);
        for(int32 I=0;I<120;++I)Fast.UpdateFreeLook(false,1./120.);
        TestTrue(TEXT("Return is frame independent across wrap"),FMath::Abs(FMath::FindDeltaAngleDegrees(Slow.Yaw,Fast.Yaw))<.001);
        FMaskyrViewControls Large,Split;Large.Yaw=Split.Yaw=0.;
        Large.MouseOrbit(600,0);Split.MouseOrbit(300,0);Split.MouseOrbit(300,0);
        TestTrue(TEXT("Large mouse deltas retain full response"),FMath::Abs(FMath::FindDeltaAngleDegrees(Large.Yaw,Split.Yaw))<.001);
    }
    {
        FMaskyrViewControls Rig;
        Rig.Yaw=0;
        TestTrue(TEXT("Default camera is close and low"),Rig.Distance<=650&&Rig.Pitch<=25);
        const FVector Pivot(0,0,100);
        const FVector Right=Rig.ShoulderPosition(Rig.Camera(Pivot));
        TestTrue(TEXT("Right shoulder offsets camera sideways"),Right.Y>40);
        TestTrue(TEXT("Alternate shoulder mirrors the preferred side"),Rig.ShoulderPosition(Rig.Camera(Pivot),-1.).Y<-40);
        TestTrue(TEXT("Centered shoulder has no lateral offset"),Rig.ShoulderFocus(Pivot,0.).Equals(Pivot,.01));
        Rig.SwapShoulder();
        Rig.UpdateShoulder(.016);
        TestTrue(TEXT("Shoulder changes smoothly"),Rig.Shoulder<1&&Rig.Shoulder>0);
        for(int32 I=0;I<120;++I)Rig.UpdateShoulder(.016);
        TestTrue(TEXT("Left shoulder reaches opposite side"),Rig.ShoulderPosition(Rig.Camera(Pivot)).Y<-40);
        TestTrue(TEXT("Aim follows shoulder"),Rig.ShoulderFocus(Pivot).Y<0);
        const double OldShoulder=Rig.Shoulder;
        Rig.UpdateShoulder(NAN);
        TestEqual(TEXT("Invalid delta leaves shoulder unchanged"),Rig.Shoulder,OldShoulder);
    }
    C.MouseOrbit(0,10000);
    TestEqual(TEXT("Pitch upper clamp"),C.Pitch,65.0);
    C.MouseOrbit(0,-10000);
    TestEqual(TEXT("The view tips right up"),C.Pitch,MaskyrCameraRig::PitchMin);
    {
        const FVector Focus(0,0,145);
        FMaskyrViewControls Up=C;Up.Yaw=0;
        const FVector Eye=Up.Camera(Focus);
        TestTrue(TEXT("Looking up, the camera stays above the street and behind"),Eye.Z>40&&Eye.X<-150);
        const FRotator Sky=Up.View(Focus-Eye);
        TestTrue(TEXT("Looking up, it sees the sky ahead"),Sky.Pitch>75&&FMath::Abs(Sky.Yaw)<1&&FMath::IsNearlyZero(Sky.Roll));
        Up.Pitch=22;
        const FVector Back=Up.Camera(Focus);
        TestTrue(TEXT("Looking down, it looks at its aim"),Up.View(Focus-Back).Equals((Focus-Back).Rotation(),.001));
    }
    {
        FMaskyrCameraFollow Follow;
        TestTrue(TEXT("Initial follow snaps"),Follow.Update(FVector(0,0,100),.016,false).Equals(FVector(0,0,100),.01));
        const FVector Step=Follow.Update(FVector(50,20,110),.016,false);
        TestTrue(TEXT("Horizontal follow is immediate"),Step.X==50&&Step.Y==20);
        TestTrue(TEXT("Small height steps are softened"),Step.Z>100&&Step.Z<110);
        const FVector Jump=Follow.Update(FVector(60,20,350),.016,false);
        TestTrue(TEXT("Vertical lag stays bounded"),FMath::Abs(Jump.Z-350)<=35.001);
        TestTrue(TEXT("Teleport snaps"),Follow.Update(FVector(1000,0,0),.016,true).Equals(FVector(1000,0,0),.01));
        Follow.Reset();
        TestTrue(TEXT("Reset snaps on next update"),Follow.Update(FVector(0,0,70),.016,false).Z==70);
    }
    {
        FMaskyrCameraFollow Slow,Fast;
        Slow.Update(FVector(0,0,100),0,true);Fast.Update(FVector(0,0,100),0,true);
        FVector A,B;
        for(int32 I=0;I<30;++I)A=Slow.Update(FVector(0,0,120),1./30.,false);
        for(int32 I=0;I<120;++I)B=Fast.Update(FVector(0,0,120),1./120.,false);
        TestTrue(TEXT("Vertical follow is independent of frame rate"),A.Equals(B,.001));
    }
    const FVector Focus(0,0,100),Desired(-600,0,400);
    FMaskyrCameraMotion Camera;
    TestTrue(TEXT("Initial placement snaps"),Camera.Resolve(Focus,Desired,1.,.016,true).Equals(Desired,.01));
    const FVector Blocked=Camera.Resolve(Focus,Desired,.3,.016,false);
    TestTrue(TEXT("Obstruction retracts immediately"),Blocked.Equals(Focus+(Desired-Focus)*.3,.01));
    const FVector Recover=Camera.Resolve(Focus,Desired,1.,.016,false);
    TestTrue(TEXT("Recovery is smooth"),FVector::Dist(Recover,Focus)>FVector::Dist(Blocked,Focus)&&FVector::Dist(Recover,Focus)<FVector::Dist(Desired,Focus));
    TestTrue(TEXT("Teleport snaps"),Camera.Resolve(Focus+FVector(1000,0,0),Desired+FVector(1000,0,0),1.,.016,true).Equals(Desired+FVector(1000,0,0),.01));
    return true;
}
#endif
