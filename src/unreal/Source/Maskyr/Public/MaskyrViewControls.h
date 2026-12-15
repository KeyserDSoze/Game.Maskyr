#pragma once
#include "CoreMinimal.h"

struct FMaskyrLockCandidate
{
    int32 Id=0;
    FVector2D Position=FVector2D::ZeroVector; // metres
    bool bVisible=false; // includes conservative local geometry check
};

// Local presentation only. Protocol axes remain in world coordinates.
struct FMaskyrViewControls
{
    double Yaw=45.0,Distance=920.0,Pitch=42.61;
    bool bMenu=false,bDiagnostics=false;
    void MouseOrbit(double X,double Y);
    void Adjust(double Orbit,double Zoom,double Seconds);
    FVector2D Axes(double Forward,double Right,bool bFocused,bool bRun=true) const;
    static int32 ChooseLock(int32 Own,const FVector2D& Position,double Yaw,TArrayView<const FMaskyrLockCandidate> Candidates);
    static int32 ChooseSocial(int32 Own,const FVector2D& Position,double Yaw,int32 Locked,TArrayView<const FMaskyrLockCandidate> Candidates);
    static bool RetainLock(int32 Own,const FVector2D& Position,const FMaskyrLockCandidate& Candidate);
    FVector LockFocus(const FVector& Own,const FVector& Target) const;
    void AssistYaw(const FVector& Own,const FVector& Target,double Dt);
    FVector Camera(const FVector& Focus) const;
};

 // Pure presentation state. Retraction is immediate, extension is damped.
struct FMaskyrCameraMotion
{
    double Fraction=1;
    bool bReady=false;
    void Reset(){Fraction=1;bReady=false;}
    FVector Resolve(const FVector& Focus,const FVector& Desired,double ClearFraction,double Dt,bool bSnap);
};
