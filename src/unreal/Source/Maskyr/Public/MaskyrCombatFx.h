#pragma once
#include "CoreMinimal.h"

// Cosmetic-only presentation maths for locomotion and combat. Nothing here feeds back into authoritative state,
// and every input is a public pose, so it cannot distinguish players from civilians.

// Authored Quaternius cycle data: root-motion distance per second and per full cycle.
struct FMaskyrLocomotion
{
    static constexpr float WalkSpeed=.97f,JogSpeed=5.36f,WalkStride=1.3f,JogStride=5.0f;
    // 0 = pure walk cycle, 1 = pure jog cycle.
    static float FastWeight(float Speed)
    {
        if(!FMath::IsFinite(Speed))return 0.f;
        const float T=FMath::Clamp((Speed-WalkSpeed)/(JogSpeed-WalkSpeed),0.f,1.f);
        return T*T*(3.f-2.f*T);
    }
    static float Stride(float Weight)
    {return FMath::Lerp(WalkStride,JogStride,FMath::Clamp(Weight,0.f,1.f));}
    // Fraction of one cycle per second that keeps the planted foot still on the ground at this speed.
    static float CyclesPerSecond(float Speed)
    {
        if(!FMath::IsFinite(Speed)||Speed<=0)return 0.f;
        return Speed/Stride(FastWeight(Speed));
    }
};

// Body lean: forward into speed, sideways into a turn. Returned in the character's local frame (forward = +Y).
struct FMaskyrLean
{
    static constexpr float MaxForward=9.f,MaxSide=11.f;
    static float ForwardDegrees(float Speed)
    {
        if(!FMath::IsFinite(Speed)||Speed<=0)return 0.f;
        return FMath::Clamp(Speed*1.7f,0.f,MaxForward)*FMath::SmoothStep(.5f,2.5f,Speed);
    }
    // Positive yaw rate turns right; the body leans toward the inside of the turn.
    static float SideDegrees(float Speed,float YawRateDegreesPerSecond)
    {
        if(!FMath::IsFinite(Speed)||!FMath::IsFinite(YawRateDegreesPerSecond))return 0.f;
        return FMath::Clamp(YawRateDegreesPerSecond*.05f,-MaxSide,MaxSide)*FMath::SmoothStep(1.f,3.5f,Speed);
    }
    // Push is what a start or a stop adds, forward positive.
    static FQuat Local(float Speed,float YawRateDegreesPerSecond,float Push=0.f)
    {
        // UE rotates +Y toward +Z for a positive turn about +X, so a forward lean is negative about X.
        const FQuat Forward(FVector::XAxisVector,FMath::DegreesToRadians(-ForwardDegrees(Speed)-(FMath::IsFinite(Push)?Push:0.f)));
        const FQuat Side(FVector::YAxisVector,FMath::DegreesToRadians(SideDegrees(Speed,YawRateDegreesPerSecond)));
        return (Side*Forward).GetNormalized();
    }
};

// Visual step into a strike, never more than a quarter of a metre and zero outside the windup.
struct FMaskyrStrikeFx
{
    static constexpr float MaxLungeCm=26.f;
    static constexpr int32 MaxSlashSegments=14;
    static float Lunge(float Phase)
    {
        if(!FMath::IsFinite(Phase)||Phase<0||Phase>1)return 0.f;
        // Anticipation pulls back slightly, then the step lands on the extension peak.
        const float Pull=FMath::Sin(PI*FMath::Clamp(Phase/.3f,0.f,1.f))*-.18f;
        const float Step=FMath::SmoothStep(.25f,.66f,Phase)*(1.f-FMath::SmoothStep(.66f,1.f,Phase));
        return (Pull*(Phase<.3f?1.f:0.f)+Step)*MaxLungeCm;
    }
    // Brightness of the slash arc: fades in at the extension and out through recovery.
    static float SlashStrength(float Phase)
    {
        if(!FMath::IsFinite(Phase)||Phase<.38f||Phase>.95f)return 0.f;
        return FMath::SmoothStep(.38f,.58f,Phase)*(1.f-FMath::SmoothStep(.72f,.95f,Phase));
    }
    // Dagger thrust: a short bright streak along the strike line at chest height, strongest as the blade lands.
    static int32 Slash(float Phase,const FVector& Feet,const FVector2D& Facing,TArray<FTransform>& Out)
    {
        const float Strength=SlashStrength(Phase);
        if(Strength<=.001f||Facing.ContainsNaN()||Feet.ContainsNaN())return 0;
        const FVector2D F=Facing.GetSafeNormal();
        if(F.IsNearlyZero())return 0;
        const FVector Forward(F.X,F.Y,0),Right(-F.Y,F.X,0);
        const float Reach=FMath::Lerp(40.f,95.f,FMath::SmoothStep(.38f,.66f,Phase));
        constexpr int32 Pieces=8;
        int32 Added=0;
        for(int32 I=0;I<Pieces;++I)
        {
            const float Age=static_cast<float>(I)/(Pieces-1);
            const float Taper=(1.f-Age*.85f)*Strength;
            if(Taper<=.02f)continue;
            const float Distance=Reach-Age*48.f;
            // Slight downward slope: the blade drops into the back rather than skimming the shoulder.
            const FVector Position=Feet+Forward*Distance+Right*10.f+FVector(0,0,128.f-Age*5.f-Distance*.12f);
            Out.Add(FTransform(FRotationMatrix::MakeFromX(Forward).ToQuat(),Position,
                FVector(.16f,.006f+.02f*Taper,.006f+.02f*Taper)));
            ++Added;
        }
        return Added;
    }    // Short burst of motes where a strike lands, expanding and falling; bounded to sixteen.
    static int32 Impact(float AgeSeconds,const FVector& Where,TArray<FTransform>& Out)
    {
        if(!FMath::IsFinite(AgeSeconds)||AgeSeconds<0||AgeSeconds>.45f)return 0;
        const float Fade=1.f-AgeSeconds/.45f;
        for(int32 I=0;I<16;++I)
        {
            const float A=I*(2*PI/16)+I*.7f,Lift=.5f+.5f*FMath::Frac(I*.618f);
            const float R=22.f+AgeSeconds*210.f*(.6f+.4f*FMath::Frac(I*.37f));
            const FVector P=Where+FVector(FMath::Cos(A)*R,FMath::Sin(A)*R,
                95.f+Lift*70.f*AgeSeconds*3.f-380.f*AgeSeconds*AgeSeconds*Lift);
            Out.Add(FTransform(FQuat::Identity,P,FVector(.045f*Fade+.01f)));
        }
        return 16;
    }
};

// Cosmetic hint for the authored climb anchor that Space (or a run into the wall) would take. It mirrors the
// server's magnetism rules; the server stays authoritative and may choose differently on a stale snapshot.
struct FMaskyrGrabAssist
{
    struct FAnchor{int32 Id=0;FVector Entry=FVector::ZeroVector,Exit=FVector::ZeroVector;FVector2D Outward=FVector2D::ZeroVector;};
    static constexpr double WalkReach=2.1,RunReach=3.4,StandingReach=1.2,HeightTolerance=.6;
    static constexpr int32 MarkerPieces=8;
    // Anchors and feet in metres, input as the wire axes. Returns the anchor id, or 0 for none.
    static int32 Choose(const FVector& Feet,const FVector2D& Input,bool bRun,const TArray<FAnchor>& Anchors)
    {
        if(Feet.ContainsNaN()||Input.ContainsNaN())return 0;
        const double Magnitude=Input.Size(),Reach=bRun?RunReach:WalkReach;
        int32 Best=0;double BestScore=TNumericLimits<double>::Max();
        for(const auto& A:Anchors)
        {
            if(A.Id<=0||A.Exit.Z-A.Entry.Z<.25||FMath::Abs(A.Entry.Z-Feet.Z)>HeightTolerance)continue;
            const FVector2D To(A.Entry.X-Feet.X,A.Entry.Y-Feet.Y);
            const double D=To.Size();
            if(D>Reach||(Magnitude<=.2&&D>StandingReach))continue;
            double Alignment=1;
            if(Magnitude>.2&&D>.5)
            {
                Alignment=FVector2D::DotProduct(To,Input)/(D*Magnitude);
                if(Alignment<.5)continue;
            }
            const double Score=D*(2-Alignment);
            if(Score<BestScore){Best=A.Id;BestScore=Score;}
        }
        return Best;
    }
    // A small pulsing ring on the ledge edge, in the plane of the wall. Centimetres.
    static int32 Marker(const FAnchor& Anchor,double Seconds,TArray<FTransform>& Out)
    {
        if(!FMath::IsFinite(Seconds)||Anchor.Exit.ContainsNaN()||Anchor.Outward.ContainsNaN())return 0;
        const FVector2D Normal=Anchor.Outward.GetSafeNormal();
        if(Normal.IsNearlyZero())return 0;
        const FVector Along(-Normal.Y,Normal.X,0);
        const double Pulse=.5+.5*FMath::Sin(Seconds*5.);
        const double Radius=17.+7.*Pulse;
        const FVector Center=Anchor.Exit*100.+FVector(Normal.X,Normal.Y,0)*14.-FVector(0,0,10);
        const FQuat Facing=FRotationMatrix::MakeFromX(FVector(Normal.X,Normal.Y,0)).ToQuat();
        for(int32 I=0;I<MarkerPieces;++I)
        {
            const double A=I*(2*PI/MarkerPieces)+Seconds*.8;
            Out.Add(FTransform(Facing,Center+Along*(FMath::Cos(A)*Radius)+FVector(0,0,FMath::Sin(A)*Radius),
                FVector(.035+.02*Pulse)));
        }
        return MarkerPieces;
    }
};

// Eye-adaptation helper: how "indoors" the camera is, eased so walking through a doorway never pops.
struct FMaskyrIndoorGrade
{
    static constexpr float CoverRangeCm=700.f,InSpeed=4.f,OutSpeed=2.5f;
    // A camera is covered when something solid sits above it within the range (ceilings, galleries), not under a distant roof bridge.
    static bool Covered(bool bHit,float HitDistanceCm){return bHit&&FMath::IsFinite(HitDistanceCm)&&HitDistanceCm>=0.f&&HitDistanceCm<=CoverRangeCm;}
    static float Step(float Current,bool bCovered,float Dt)
    {
        if(!FMath::IsFinite(Current)||!FMath::IsFinite(Dt)||Dt<0.f)return bCovered?1.f:0.f;
        return FMath::Clamp(FMath::FInterpTo(FMath::Clamp(Current,0.f,1.f),bCovered?1.f:0.f,FMath::Min(Dt,.25f),bCovered?InSpeed:OutSpeed),0.f,1.f);
    }
};

// Short damped camera shake, triggered by strikes that land or hit the player.
struct FMaskyrCameraShake
{
    static constexpr double Duration=.38;
    double Start=-1;float Amplitude=0;
    void Reset(){Start=-1;Amplitude=0;}
    void Trigger(double Now,float AmplitudeCm)
    {
        if(!FMath::IsFinite(Now)||!FMath::IsFinite(AmplitudeCm)||AmplitudeCm<=0)return;
        Start=Now;Amplitude=FMath::Min(AmplitudeCm,14.f);
    }
    FVector Offset(double Now)const
    {
        if(Start<0||!FMath::IsFinite(Now)||Now<Start||Now-Start>Duration)return FVector::ZeroVector;
        const double T=Now-Start;
        const double Envelope=Amplitude*FMath::Exp(-9.*T);
        return FVector(0,FMath::Sin(T*63.)*Envelope,FMath::Cos(T*79.)*Envelope*.7);
    }
};
