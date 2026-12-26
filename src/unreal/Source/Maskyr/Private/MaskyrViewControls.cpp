#include "MaskyrViewControls.h"
#include "MaskyrPresentationMath.h"
#include "MaskyrPursuit.h"

void FMaskyrViewControls::MouseOrbit(double X,double Y)
{
    if(bMenu||!FMath::IsFinite(X)||!FMath::IsFinite(Y))return;
    if(X==0.&&Y==0.)return;
    // A new horizontal input takes ownership of a returning camera.
    Orbit.MouseInput(X,Y);
    const double Speed=Orbit.FreeLook?1.35:1.;
    Yaw=FMath::UnwindDegrees(Yaw+FMath::Clamp(X,-4000.,4000.)*1.15*Speed);
    Pitch=MaskyrCameraRig::Clamp(Pitch+FMath::Clamp(Y,-4000.,4000.)*.45);
}
void FMaskyrViewControls::UpdateShoulder(double Dt)
{
    if(!FMath::IsFinite(Dt)||Dt<=0)return;
    const double Alpha=MaskyrPresentationMath::DampingAlpha(12.,Dt);
    Shoulder=FMath::Lerp(Shoulder,ShoulderTarget,Alpha);
}
FVector FMaskyrViewControls::ShoulderPosition(const FVector& Position,double Scale) const
{
    const double A=FMath::DegreesToRadians(Yaw);
    return Position+FVector(-FMath::Sin(A),FMath::Cos(A),0)*55.*Shoulder*Scale;
}
FVector FMaskyrViewControls::ShoulderFocus(const FVector& Focus,double Scale) const
{
    const double A=FMath::DegreesToRadians(Yaw);
    return Focus+FVector(-FMath::Sin(A),FMath::Cos(A),0)*24.*Shoulder*Scale;
}
FVector FMaskyrCameraFollow::Update(const FVector& Target,double Dt,bool bSnap)
{
    if(Target.ContainsNaN())return FVector::ZeroVector;
    if(!bReady||bSnap)Height=Target.Z;
    else if(FMath::IsFinite(Dt)&&Dt>0)
    {
        const double Alpha=MaskyrPresentationMath::DampingAlpha(12.,Dt);
        Height=FMath::Clamp(FMath::Lerp(Height,Target.Z,Alpha),Target.Z-35.,Target.Z+35.);
    }
    bReady=true;
    return FVector(Target.X,Target.Y,Height);
}
void FMaskyrViewControls::UpdateFreeLook(bool bHeld,double Dt)
{
    if(bMenu){Orbit.Reset();return;}
    if(Orbit.BeginFrame(bHeld,Dt)){MoveYaw=Yaw;return;}
    if(bHeld||!Orbit.FreeLook)return;
    if(!FMath::IsFinite(Dt)||Dt<=0.)return;
    const double Delta=FMath::FindDeltaAngleDegrees(Yaw,MoveYaw);
    if(FMath::Abs(Delta)<1.){Yaw=MoveYaw;Orbit.FreeLook=false;return;}
    Yaw=FMath::UnwindDegrees(Yaw+Delta*MaskyrPresentationMath::DampingAlpha(18.,Dt));
}
double FMaskyrViewControls::LookOffset(double BodyYaw,double CameraYaw,double Limit)
{
    if(!FMath::IsFinite(BodyYaw)||!FMath::IsFinite(CameraYaw))return 0.;
    return FMath::Clamp(FMath::FindDeltaAngleDegrees(BodyYaw,CameraYaw),-Limit,Limit);
}
FVector FMaskyrCameraMotion::Resolve(const FVector& Focus,const FVector& Desired,double ClearFraction,double Dt,bool bSnap)
{
    if(Focus.ContainsNaN()||Desired.ContainsNaN())return FVector::ZeroVector;
    const double Clear=FMath::IsFinite(ClearFraction)?FMath::Clamp(ClearFraction,0.,1.):0.;
    if(!bReady||bSnap||Clear<Fraction)Fraction=Clear;
    else Fraction=FMath::Min(Clear,FMath::Lerp(Fraction,Clear,MaskyrPresentationMath::DampingAlpha(5.,Dt)));
    bReady=true;
    return FMath::Lerp(Focus,Desired,Fraction);
}
void FMaskyrViewControls::Adjust(double OrbitAxis,double Zoom,double Seconds)
{
    if(!FMath::IsFinite(OrbitAxis)||!FMath::IsFinite(Zoom)||!FMath::IsFinite(Seconds)||Seconds<0||bMenu)return;
    const double Dt=FMath::Min(Seconds,1000.0);
    Yaw=FMath::UnwindDegrees(Yaw+FMath::Clamp(OrbitAxis,-1.0,1.0)*100.0*Dt);
    Distance=FMath::Clamp(Distance+FMath::Clamp(Zoom,-1.0,1.0)*500.0*Dt,450.0,1400.0);
}
FVector2D FMaskyrViewControls::Axes(double Forward,double Right,bool bFocused,bool bRun) const
{
    if(!bFocused||bMenu||!FMath::IsFinite(Forward)||!FMath::IsFinite(Right))return FVector2D::ZeroVector;
    const double A=FMath::DegreesToRadians(EffectiveMoveYaw());
    const FVector2D F(FMath::Cos(A),FMath::Sin(A)),R(-F.Y,F.X);
    const FVector2D V=F*FMath::Clamp(Forward,-1.0,1.0)+R*FMath::Clamp(Right,-1.0,1.0);
    return (V.SizeSquared()>1.0?V.GetSafeNormal():V)*(bRun?1.0:1.5/3.2);
}
FVector FMaskyrViewControls::Camera(const FVector& Focus) const
{
    const double A=FMath::DegreesToRadians(Yaw);
    const MaskyrCameraRig::Arm Arm=MaskyrCameraRig::At(Pitch,Distance);
    return Focus+FVector(-FMath::Cos(A)*Arm.Back,-FMath::Sin(A)*Arm.Back,Arm.Rise);
}
FRotator FMaskyrViewControls::View(const FVector& Toward) const
{
    const MaskyrCameraRig::Arm Arm=MaskyrCameraRig::At(Pitch,Distance);
    FRotator Look=Toward.Rotation();
    if(Arm.Free>0.)
    {
        Look.Pitch+=(Arm.Look-Look.Pitch)*Arm.Free;
        Look.Yaw+=FMath::FindDeltaAngleDegrees(Look.Yaw,Yaw)*Arm.Free;
    }
    return Look;
}

bool FMaskyrViewControls::RetainLock(int32 Own,const FVector2D& Position,const FMaskyrLockCandidate& C,double Keep)
{
    if(Own<=0||C.Id<=0||C.Id==Own||!C.bVisible||Position.ContainsNaN()||C.Position.ContainsNaN())return false;
    const double Distance=(C.Position-Position).SizeSquared();
    return Distance>=.000001&&Distance<=Keep*Keep;
}
int32 FMaskyrViewControls::ChooseLock(int32 Own,const FVector2D& Position,double Yaw,TArrayView<const FMaskyrLockCandidate> Candidates,
    double Choose,double Keep)
{
    if(!FMath::IsFinite(Yaw))return 0;
    const double A=FMath::DegreesToRadians(Yaw);
    const FVector2D Forward(FMath::Cos(A),FMath::Sin(A));
    int32 Id=0;double Best=0;
    for(const auto& C:Candidates)
    {
        if(!RetainLock(Own,Position,C,Keep))continue;
        const FVector2D Delta=C.Position-Position;const double Distance=Delta.Size();
        if(Distance>Choose)continue;
        const double Alignment=FVector2D::DotProduct(Delta/Distance,Forward);
        if(Alignment<.65)continue;
        const double Score=MaskyrPursuit::LockScore(Alignment,Distance);
        if(!Id||Score<Best||(Score==Best&&C.Id<Id)){Id=C.Id;Best=Score;}
    }
    return Id;
}
int32 FMaskyrViewControls::ChooseSocial(int32 Own,const FVector2D& Position,double Yaw,int32 Locked,TArrayView<const FMaskyrLockCandidate> Candidates)
{
    TArray<FMaskyrLockCandidate> Nearby;
    for(const auto& C:Candidates)
        if(RetainLock(Own,Position,C)&&(C.Position-Position).SizeSquared()<=2.4*2.4)
        {
            if(Locked&&C.Id==Locked)return Locked;
            Nearby.Add(C);
        }
    return Locked?0:ChooseLock(Own,Position,Yaw,Nearby);
}
FVector FMaskyrViewControls::LockFocus(const FVector& Own,const FVector& Target) const
{
    if(Own.ContainsNaN()||Target.ContainsNaN())return Own;
    return Own+((Target-Own)*.5).GetClampedToMaxSize(300.0);
}
void FMaskyrViewControls::AssistYaw(const FVector& Own,const FVector& Target,double Dt)
{
    if(bMenu||!Orbit.CanAssist()||Own.ContainsNaN()||Target.ContainsNaN()||!FMath::IsFinite(Dt)||Dt<=0)return;
    const FVector Delta=Target-Own;
    if(Delta.SizeSquared2D()<1)return;
    const double Desired=FMath::RadiansToDegrees(FMath::Atan2(Delta.Y,Delta.X));
    const double Limit=120*FMath::Min(Dt,.25);
    Yaw=FMath::UnwindDegrees(Yaw+FMath::Clamp(FMath::FindDeltaAngleDegrees(Yaw,Desired),-Limit,Limit));
}
void FMaskyrViewControls::AssistPitch(const FVector& Own,const FVector& Target,double Dt)
{
    if(bMenu||!Orbit.CanAssist()||Own.ContainsNaN()||Target.ContainsNaN()||!FMath::IsFinite(Dt)||Dt<=0)return;
    const FVector Delta=Target-Own;
    // On the same level the player keeps the pitch chosen with the mouse.
    if(FMath::Abs(Delta.Z)<200)return;
    const double Down=FMath::RadiansToDegrees(FMath::Atan2(-Delta.Z,FMath::Max(100.,Delta.Size2D())));
    // A mark on a roof overhead tips the view up toward it.
    const double Desired=FMath::Clamp(30.+Down*.6,-35.,65.);
    const double Limit=60*FMath::Min(Dt,.25);
    Pitch=MaskyrCameraRig::Clamp(Pitch+FMath::Clamp(Desired-Pitch,-Limit,Limit));
}
