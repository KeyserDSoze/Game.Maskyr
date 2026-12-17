#pragma once
#include "CoreMinimal.h"
#include "Animation/AnimInstance.h"
#include "Animation/AnimInstanceProxy.h"
#include "MaskyrBlendAnimInstance.generated.h"

class UAnimSequence;

// One playing clip inside the blender.
struct FMaskyrClipState
{
    TWeakObjectPtr<const UAnimSequence> Sequence;
    float Length=0,Time=0;
    bool bLoop=true;
};

// Evaluates two sequences and cross-fades between them, so a gait, jump or strike change never pops.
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
    static void Extract(const FMaskyrClipState& Clip,FPoseContext& Output);
    FMaskyrClipState Current,Previous,Fast;
    // Locomotion mode: Current is the walk cycle, Fast the jog cycle, both phase-locked and blended by ground speed.
    float LocoSpeed=-1.f;
    float Rate=1.f,BlendDuration=0.f,BlendElapsed=0.f,HoldNormalized=0.f;
    bool bHold=false;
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
    void SetLocomotion(const UAnimSequence* FastSequence,float SpeedMetresPerSecond){LocoFast=FastSequence;LocoSpeed=SpeedMetresPerSecond;}
    void ClearLocomotion(){LocoFast=nullptr;LocoSpeed=-1.f;}
    // Pins the current clip at a normalized time (used for the server-timed strike telegraph).
    void Scrub(float Normalized){bHold=true;HoldNormalized=Normalized;}
    void Release(){bHold=false;}
    float GetNormalized()const{return MirrorNormalized;}
    bool IsPlaying(const UAnimSequence* Sequence)const{return Requested.Get()==Sequence;}
protected:
    virtual FAnimInstanceProxy* CreateAnimInstanceProxy() override;
private:
    friend class FMaskyrBlendProxy;
    TWeakObjectPtr<const UAnimSequence> Requested,LocoFast;
    float LocoSpeed=-1.f;
    bool bRequestedLoop=true,bHold=false;
    float RequestedStart=0.f,RequestedBlend=0.f,Rate=1.f,HoldNormalized=0.f;
    float MirrorNormalized=0.f;
    uint32 Serial=0;
};
