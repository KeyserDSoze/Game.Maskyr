#pragma once
#include "CoreMinimal.h"
#include "MaskyrPresentationMath.h"
#include "MaskyrCameraRig.h"

struct FMaskyrLockCandidate
{
    int32 Id=0;
    FVector2D Position=FVector2D::ZeroVector; // metres
    bool bVisible=false; // includes conservative local geometry check
};

// Local presentation only. Protocol axes remain in world coordinates.
struct FMaskyrViewControls
{
    double Yaw=45.0,Distance=620.0,Pitch=22.0;
    bool bMenu=false,bDiagnostics=false;
    // Free look: the camera orbits freely while movement stays latched to the heading held when it began.
    MaskyrPresentationMath::OrbitIntent Orbit;
    double MoveYaw=45.0;
    // Held = look around; released = the camera swings back to the latched heading and movement resumes relative to it.
    void UpdateFreeLook(bool bHeld,double Dt);
    double EffectiveMoveYaw()const{return Orbit.FreeLook?MoveYaw:Yaw;}
    void MouseOrbit(double X,double Y);
    // Shoulder changes are local to the camera and never change movement axes.
    double Shoulder=1.,ShoulderTarget=1.;
    void SwapShoulder(){ShoulderTarget=-ShoulderTarget;}
    void UpdateShoulder(double Dt);
    FVector ShoulderPosition(const FVector& Position,double Scale=1.) const;
    FVector ShoulderFocus(const FVector& Focus,double Scale=1.) const;
    // Angle in degrees from a body heading to the camera heading, limited to the neck and spine range.
    static double LookOffset(double BodyYaw,double CameraYaw,double Limit=100.0);
    void Adjust(double OrbitAxis,double Zoom,double Seconds);
    FVector2D Axes(double Forward,double Right,bool bFocused,bool bRun=true) const;
    // Choose is how far somebody can be marked; Keep is how far the mark holds.
    static int32 ChooseLock(int32 Own,const FVector2D& Position,double Yaw,TArrayView<const FMaskyrLockCandidate> Candidates,
        double Choose=12.,double Keep=16.);
    static int32 ChooseSocial(int32 Own,const FVector2D& Position,double Yaw,int32 Locked,TArrayView<const FMaskyrLockCandidate> Candidates);
    static bool RetainLock(int32 Own,const FVector2D& Position,const FMaskyrLockCandidate& Candidate,double Keep=16.);
    FVector LockFocus(const FVector& Own,const FVector& Target) const;
    void AssistYaw(const FVector& Own,const FVector& Target,double Dt);
    // Tips the camera down toward a mark below, or up toward one above.
    void AssistPitch(const FVector& Own,const FVector& Target,double Dt);
    FVector Camera(const FVector& Focus) const;
    // The way the camera looks: toward its aim, or past it at the sky as the mouse tips it up.
    FRotator View(const FVector& Toward) const;
};

 // Pure presentation state. Retraction is immediate, extension is damped.
struct FMaskyrCameraMotion
{
    double Fraction=1;
    bool bReady=false;
    void Reset(){Fraction=1;bReady=false;}
    FVector Resolve(const FVector& Focus,const FVector& Desired,double ClearFraction,double Dt,bool bSnap);
};

// Follow horizontal movement immediately while softening small vertical steps.
struct FMaskyrCameraFollow
{
    double Height=0.;
    bool bReady=false;
    void Reset(){bReady=false;}
    FVector Update(const FVector& Target,double Dt,bool bSnap);
};
