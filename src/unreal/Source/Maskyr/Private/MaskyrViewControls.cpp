#include "MaskyrViewControls.h"

void FMaskyrViewControls::Adjust(double Orbit,double Zoom,double Seconds)
{
    if(!FMath::IsFinite(Orbit)||!FMath::IsFinite(Zoom)||!FMath::IsFinite(Seconds)||Seconds<0||bMenu)return;
    const double Dt=FMath::Min(Seconds,1000.0);
    Yaw=FMath::UnwindDegrees(Yaw+FMath::Clamp(Orbit,-1.0,1.0)*100.0*Dt);
    Distance=FMath::Clamp(Distance+FMath::Clamp(Zoom,-1.0,1.0)*500.0*Dt,450.0,1400.0);
}
FVector2D FMaskyrViewControls::Axes(double Forward,double Right,bool bFocused) const
{
    if(!bFocused||bMenu||!FMath::IsFinite(Forward)||!FMath::IsFinite(Right))return FVector2D::ZeroVector;
    const double A=FMath::DegreesToRadians(Yaw);
    const FVector2D F(FMath::Cos(A),FMath::Sin(A)),R(-F.Y,F.X);
    const FVector2D V=F*FMath::Clamp(Forward,-1.0,1.0)+R*FMath::Clamp(Right,-1.0,1.0);
    return V.SizeSquared()>1.0?V.GetSafeNormal():V;
}
FVector FMaskyrViewControls::Camera(const FVector& Focus) const
{
    const double A=FMath::DegreesToRadians(Yaw);
    return Focus+FVector(-FMath::Cos(A)*Distance,-FMath::Sin(A)*Distance,Distance*.92);
}
