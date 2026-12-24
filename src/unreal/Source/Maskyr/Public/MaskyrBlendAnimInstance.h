#pragma once
#include "CoreMinimal.h"
#include "Animation/AnimInstance.h"
#include "Animation/AnimInstanceProxy.h"
#include "MaskyrPoseBlend.h"
#include "MaskyrFootLock.h"
#include "MaskyrBlendAnimInstance.generated.h"

class UAnimSequence;

// Targets for both hands and both feet, in this order: left hand, right hand,
// left foot, right foot.
struct FMaskyrLimbTargets
{
    FVector Target[4]={FVector::ZeroVector,FVector::ZeroVector,FVector::ZeroVector,FVector::ZeroVector};
    float Weight[4]={0.f,0.f,0.f,0.f};
};

// One playing clip inside the blender.
struct FMaskyrClipState
{
    TWeakObjectPtr<const UAnimSequence> Sequence;
    float Length=0,Time=0;
    bool bLoop=true;
};

struct FMaskyrPoseLayer
{
    FMaskyrClipState Base,Fast,Idle;
    float Speed=-1.f,Rate=1.f,HoldNormalized=0.f;
    bool bHold=false;
};

// Retargets from the visible mixture when a transition is interrupted.
class FMaskyrBlendProxy : public FAnimInstanceProxy
{
public:
    FMaskyrBlendProxy()=default;
    explicit FMaskyrBlendProxy(UAnimInstance* Instance):FAnimInstanceProxy(Instance){}
    virtual void PreUpdate(UAnimInstance* Instance,float DeltaSeconds) override;
    virtual void Update(float DeltaSeconds) override;
    virtual bool Evaluate(FPoseContext& Output) override;
    virtual void PostUpdate(UAnimInstance* Instance) const override;
private:
    static void Advance(FMaskyrClipState& Clip,float Delta,bool bHold);
    static void SetLoop(FMaskyrClipState& Clip,const UAnimSequence* Sequence);
    static void Extract(const FMaskyrClipState& Clip,FPoseContext& Output);
    static void ExtractLocomotion(const FMaskyrClipState& Base,const FMaskyrClipState& Jog,
        const FMaskyrClipState& Rest,float Speed,FPoseContext& Output);
    void ApplyLook(FPoseContext& Output) const;
    void ApplyTorsoLean(FPoseContext& Output) const;
    void ApplyFootGround(FPoseContext& Output);
    void ResetFootLocks();
    FVector FootOffsetForPose(int32 Side,const FVector& Animated,double Ground,double Sole);
    void ApplyHandContact(FPoseContext& Output) const;
    void ApplyLimbs(FPoseContext& Output) const;
    void ApplySpeaker(FPoseContext& Output) const;
    MaskyrPresentationMath::PoseBlend Blend;
    FMaskyrPoseLayer Layers[MaskyrPresentationMath::PoseBlend::Capacity];
    FMaskyrClipState Landing;
    float LandingWeight=0.f,LookYaw=0.f,Speaker=0.f;
    FQuat TorsoLean=FQuat::Identity;
    FVector2D FootGround=FVector2D::ZeroVector;
    FVector FootNormal[2]={FVector::UpVector,FVector::UpVector};
    MaskyrPresentationMath::FootPlacement::FootLock FootLocks[2];
    FTransform FootComponentToWorld=FTransform::Identity;
    FVector FootOffsets[2]={FVector::ZeroVector,FVector::ZeroVector};
    uint32 FootLockFrame=0,LastFootLockFrame[2]={~0u,~0u};
    float FootLockDelta=0.f;
    bool bFootTransformValid=false;
    uint8 FootGroundMask=0;
    FVector HandTarget[2]={FVector::ZeroVector,FVector::ZeroVector};
    float HandWeight[2]={0.f,0.f};
    FMaskyrLimbTargets Limbs;
    uint32 SeenSerial=0;
};

UCLASS(Transient)
class MASKYR_API UMaskyrBlendAnimInstance : public UAnimInstance
{
    GENERATED_BODY()
public:
    // Starts a clip; BlendSeconds is the cross-fade from whatever was playing.
    void Play(const UAnimSequence* Sequence,bool bLoop,float StartNormalized,float BlendSeconds);
    void SetRate(float NewRate){Rate=NewRate;}
    // Phase-locks the playing walk cycle with a jog cycle so the feet match the ground speed exactly.
    void SetLocomotion(const UAnimSequence* FastSequence,const UAnimSequence* IdleSequence,float SpeedMetresPerSecond){LocoFast=FastSequence;LocoIdle=IdleSequence;LocoSpeed=SpeedMetresPerSecond;}
    void ClearLocomotion(){LocoFast=nullptr;LocoIdle=nullptr;LocoSpeed=-1.f;}
    // A short landing pose overlays the running cycle without restarting its phase.
    void SetLanding(const UAnimSequence* Sequence,float Phase,float Weight)
    {
        Landing=Sequence;
        LandingPhase=FMath::IsFinite(Phase)?FMath::Clamp(Phase,0.f,1.f):0.f;
        LandingWeight=FMath::IsFinite(Weight)?FMath::Clamp(Weight,0.f,1.f):0.f;
    }
    // Degrees the head turns away from the body heading; shared between spine, neck and head so the glance reads naturally.
    void SetLookYaw(float Degrees){LookYawRequested=FMath::IsFinite(Degrees)?FMath::Clamp(Degrees,-100.f,100.f):0.f;}
    void SetTorsoLean(const FQuat& Lean)
    {TorsoLeanRequested=!Lean.ContainsNaN()&&Lean.SizeSquared()>SMALL_NUMBER?Lean.GetNormalized():FQuat::Identity;}
    void SetFootGround(float Left,float Right,uint8 Mask,const FVector& LeftNormal=FVector::UpVector,const FVector& RightNormal=FVector::UpVector)
    {
        FootGroundMask=Mask&3;
        if(!FMath::IsFinite(Left))FootGroundMask&=~1;
        if(!FMath::IsFinite(Right))FootGroundMask&=~2;
        FootGroundRequested=FVector2D(Left,Right);
        const FVector Normals[2]={LeftNormal,RightNormal};
        for(int32 Side=0;Side<2;++Side)
        {
            if(Normals[Side].ContainsNaN()||Normals[Side].IsNearlyZero())FootGroundMask&=~(1<<Side);
            else FootNormalRequested[Side]=Normals[Side].GetSafeNormal();
        }
    }
    void SetHandContact(int32 Side,const FVector& Target,float Weight)
    {
        if(Side<0||Side>1)return;
        HandWeightRequested[Side]=!Target.ContainsNaN()&&FMath::IsFinite(Weight)?FMath::Clamp(Weight,0.f,1.f):0.f;
        if(HandWeightRequested[Side]>0.f)HandTargetRequested[Side]=Target;
    }
    // Component space. Unlike a hand contact, a limb target may be anywhere in reach.
    void SetLimbs(const FMaskyrLimbTargets& Targets)
    {
        for(int32 I=0;I<4;++I)
        {
            LimbsRequested.Weight[I]=!Targets.Target[I].ContainsNaN()&&FMath::IsFinite(Targets.Weight[I])?
                FMath::Clamp(Targets.Weight[I],0.f,1.f):0.f;
            if(LimbsRequested.Weight[I]>0.f)LimbsRequested.Target[I]=Targets.Target[I];
        }
    }
    // Signed weight selects the right or left hand.
    void SetSpeakerGesture(float Weight){SpeakerRequested=FMath::IsFinite(Weight)?FMath::Clamp(Weight,-2.f,2.f):0.f;}
    // Pins the current clip at a normalized time (used for the server-timed strike telegraph).
    void Scrub(float Normalized){bHold=true;HoldNormalized=Normalized;}
    void Release(){bHold=false;}
    float GetNormalized()const{return MirrorNormalized;}
    bool IsPlaying(const UAnimSequence* Sequence)const{return Requested.Get()==Sequence;}
protected:
    virtual FAnimInstanceProxy* CreateAnimInstanceProxy() override;
private:
    friend class FMaskyrBlendProxy;
    TWeakObjectPtr<const UAnimSequence> Requested,LocoFast,LocoIdle,Landing;
    float LandingPhase=0.f,LandingWeight=0.f;
    float LocoSpeed=-1.f,LookYawRequested=0.f,SpeakerRequested=0.f;
    FQuat TorsoLeanRequested=FQuat::Identity;
    FVector2D FootGroundRequested=FVector2D::ZeroVector;
    FVector FootNormalRequested[2]={FVector::UpVector,FVector::UpVector};
    uint8 FootGroundMask=0;
    FVector HandTargetRequested[2]={FVector::ZeroVector,FVector::ZeroVector};
    float HandWeightRequested[2]={0.f,0.f};
    FMaskyrLimbTargets LimbsRequested;
    bool bRequestedLoop=true,bHold=false;
    float RequestedStart=0.f,RequestedBlend=0.f,Rate=1.f,HoldNormalized=0.f;
    float MirrorNormalized=0.f;
    uint32 Serial=0;
};
