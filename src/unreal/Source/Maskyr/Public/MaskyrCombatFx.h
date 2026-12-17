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
    static FQuat Local(float Speed,float YawRateDegreesPerSecond)
    {
        // UE rotates +Y toward +Z for a positive turn about +X, so a forward lean is negative about X.
        const FQuat Forward(FVector::XAxisVector,FMath::DegreesToRadians(-ForwardDegrees(Speed)));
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
    // Sword-sweep crescent in front of the attacker, right-high to left-low, centimetres.
    static int32 Slash(float Phase,const FVector& Feet,const FVector2D& Facing,TArray<FTransform>& Out)
    {
        const float Strength=SlashStrength(Phase);
        if(Strength<=.001f||Facing.ContainsNaN()||Feet.ContainsNaN())return 0;
        const FVector2D F=Facing.GetSafeNormal();
        if(F.IsNearlyZero())return 0;
        const FVector Forward(F.X,F.Y,0),Right(-F.Y,F.X,0);
        const float Head=FMath::Lerp(-30.f,70.f,FMath::Clamp((Phase-.38f)/.34f,0.f,1.f));
        constexpr float Trail=60.f,Radius=105.f;
        int32 Added=0;
        auto Point=[&](float Degrees)
        {
            const float A=FMath::DegreesToRadians(Degrees);
            const float H=FMath::Lerp(165.f,55.f,FMath::Clamp((Degrees+90.f)/160.f,0.f,1.f));
            return Feet+Forward*(FMath::Cos(A)*Radius)+Right*(FMath::Sin(A)*Radius)+FVector(0,0,H);
        };
        for(int32 I=0;I<MaxSlashSegments;++I)
        {
            const float Age=static_cast<float>(I)/(MaxSlashSegments-1);
            const float Degrees=Head-Trail*Age;
            const FVector Position=Point(Degrees);
            // The tangent follows the real 3D path so neighbouring pieces join into one streak.
            const FVector Tangent=(Point(Degrees+2.f)-Point(Degrees-2.f)).GetSafeNormal();
            const float Taper=(1.f-Age)*Strength;
            if(Taper<=.02f)continue;
            Out.Add(FTransform(FRotationMatrix::MakeFromX(Tangent).ToQuat(),Position,
                FVector(.55f,.01f+.05f*Taper,.008f+.04f*Taper)));
            ++Added;
        }
        return Added;
    }
    // Short burst of motes where a strike lands, expanding and falling; bounded to sixteen.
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
