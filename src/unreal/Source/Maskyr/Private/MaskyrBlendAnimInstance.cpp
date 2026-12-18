#include "MaskyrBlendAnimInstance.h"
#include "Animation/AnimSequence.h"
#include "Animation/AnimNodeBase.h"
#include "Animation/AnimationPoseData.h"
#include "AnimationRuntime.h"
#include "MaskyrCombatFx.h"
#include "MaskyrPresentationMath.h"

void UMaskyrBlendAnimInstance::Play(const UAnimSequence* Sequence,bool bLoop,float StartNormalized,float BlendSeconds)
{
    if(!IsValid(Sequence))return;
    Requested=Sequence;bRequestedLoop=bLoop;
    RequestedStart=FMath::Clamp(StartNormalized,0.f,.999f);
    RequestedBlend=FMath::Clamp(BlendSeconds,0.f,.6f);
    bHold=false;
    ++Serial;
}
FAnimInstanceProxy* UMaskyrBlendAnimInstance::CreateAnimInstanceProxy()
{return new FMaskyrBlendProxy(this);}

void FMaskyrBlendProxy::PreUpdate(UAnimInstance* Instance,float DeltaSeconds)
{
    FAnimInstanceProxy::PreUpdate(Instance,DeltaSeconds);
    auto* Owner=Cast<UMaskyrBlendAnimInstance>(Instance);
    if(!Owner)return;
    const FMaskyrClipState OldFast=Fast,OldIdle=Idle;
    const float OldLocoSpeed=LocoSpeed;
    Rate=Owner->Rate;bHold=Owner->bHold;HoldNormalized=Owner->HoldNormalized;
    LocoSpeed=Owner->LocoSpeed;LookYaw=Owner->LookYawRequested;Speaker=Owner->SpeakerRequested;
    LandingWeight=Owner->LandingWeight;
    if(const UAnimSequence* Sequence=Owner->Landing.Get();Sequence&&LandingWeight>0.f)
    {
        Landing.Sequence=Sequence;Landing.Length=Sequence->GetPlayLength();
        Landing.Time=Landing.Length*Owner->LandingPhase;Landing.bLoop=false;
    }
    else {Landing=FMaskyrClipState();LandingWeight=0.f;}
    if(const UAnimSequence* FastSequence=Owner->LocoFast.Get();FastSequence&&LocoSpeed>=0.f)
    {Fast.Sequence=FastSequence;Fast.Length=FastSequence->GetPlayLength();Fast.bLoop=true;}
    else Fast=FMaskyrClipState();
    if(const UAnimSequence* Sequence=Owner->LocoIdle.Get();Sequence&&LocoSpeed>=0.f)
    {
        if(Idle.Sequence.Get()!=Sequence)
        {Idle=FMaskyrClipState();Idle.Sequence=Sequence;Idle.Length=Sequence->GetPlayLength();Idle.bLoop=true;}
    }
    else Idle=FMaskyrClipState();
    if(Owner->Serial==SeenSerial)return;
    SeenSerial=Owner->Serial;
    const UAnimSequence* Next=Owner->Requested.Get();
    if(!Next)return;
    FMaskyrClipState Fresh;
    Fresh.Sequence=Next;Fresh.Length=Next->GetPlayLength();Fresh.bLoop=Owner->bRequestedLoop;
    Fresh.Time=Fresh.Length*Owner->RequestedStart;
    if(Current.Sequence.IsValid()&&Owner->RequestedBlend>0.f)
    {
        Previous=Current;PreviousFast=OldFast;PreviousIdle=OldIdle;PreviousLocoSpeed=OldLocoSpeed;
        BlendDuration=Owner->RequestedBlend;BlendElapsed=0.f;
    }
    else {Previous=FMaskyrClipState();BlendDuration=0.f;}
    Current=Fresh;
}
void FMaskyrBlendProxy::Advance(FMaskyrClipState& Clip,float Delta,bool bPinned)
{
    if(!Clip.Sequence.IsValid()||Clip.Length<=0.f)return;
    Clip.Time+=Delta;
    if(Clip.bLoop)Clip.Time=FMath::Fmod(Clip.Time,Clip.Length);
    else Clip.Time=FMath::Clamp(Clip.Time,0.f,Clip.Length);
}
void FMaskyrBlendProxy::Update(float DeltaSeconds)
{
    FAnimInstanceProxy::Update(DeltaSeconds);
    const float Step=DeltaSeconds*Rate;
    Advance(Idle,DeltaSeconds,false);
    if(bHold&&Current.Sequence.IsValid())Current.Time=FMath::Clamp(HoldNormalized,0.f,1.f)*Current.Length;
    else if(Fast.Sequence.IsValid()&&Current.Length>0.f)
    {
        // Cycles per second from authored stride keeps the planted foot still at any ground speed.
        const float Cycles=FMaskyrLocomotion::CyclesPerSecond(LocoSpeed);
        Current.Time=FMath::Fmod(Current.Time+DeltaSeconds*Cycles*Current.Length,Current.Length);
    }
    else Advance(Current,Step,false);
    if(Previous.Sequence.IsValid())
    {
        if(PreviousFast.Sequence.IsValid()&&Previous.Length>0.f&&PreviousLocoSpeed>=0.f)
        {
            const float Cycles=FMaskyrLocomotion::CyclesPerSecond(PreviousLocoSpeed);
            Previous.Time=FMath::Fmod(Previous.Time+DeltaSeconds*Cycles*Previous.Length,Previous.Length);
        }
        else Advance(Previous,Step,false);
        Advance(PreviousIdle,DeltaSeconds,false);
        BlendElapsed+=DeltaSeconds;
        if(BlendElapsed>=BlendDuration)
        {Previous=FMaskyrClipState();PreviousFast=FMaskyrClipState();PreviousIdle=FMaskyrClipState();PreviousLocoSpeed=-1.f;}
    }
}
void FMaskyrBlendProxy::Extract(const FMaskyrClipState& Clip,FPoseContext& Output)
{
    const UAnimSequence* Sequence=Clip.Sequence.Get();
    if(!Sequence){Output.ResetToRefPose();return;}
    FAnimationPoseData Data(Output);
    // Root motion is ignored: the authoritative server owns position.
    const FAnimExtractContext Context(static_cast<double>(Clip.Time),false,FDeltaTimeRecord(),Clip.bLoop);
    Sequence->GetAnimationPose(Data,Context);
}
void FMaskyrBlendProxy::ApplyLook(FPoseContext& Output) const
{
    const FBoneContainer& Bones=Output.Pose.GetBoneContainer();
    const FReferenceSkeleton& RefPose=Bones.GetReferenceSkeleton();
    struct FLink{const TCHAR* Name;float Share;};
    const FLink Chain[]={{TEXT("spine_03"),.2f},{TEXT("neck_01"),.3f},{TEXT("Head"),.5f}};
    for(const FLink& Link:Chain)
    {
        const int32 Mesh=RefPose.FindBoneIndex(Link.Name);
        if(Mesh==INDEX_NONE)continue;
        const FCompactPoseBoneIndex Compact=Bones.MakeCompactPoseIndex(FMeshPoseBoneIndex(Mesh));
        if(!Compact.IsValid())continue;
        // Bone-local axis that points up in the rest pose; turning about it yaws the bone in world space.
        const FQuat Rest=FAnimationRuntime::GetComponentSpaceTransformRefPose(RefPose,Mesh).GetRotation();
        const FVector Axis=Rest.UnrotateVector(FVector::UpVector);
        Output.Pose[Compact].SetRotation((Output.Pose[Compact].GetRotation()*FQuat(Axis,FMath::DegreesToRadians(LookYaw*Link.Share))).GetNormalized());
    }
}
void FMaskyrBlendProxy::ApplySpeaker(FPoseContext& Output) const
{
    const FBoneContainer& Bones=Output.Pose.GetBoneContainer();
    const FReferenceSkeleton& Ref= Bones.GetReferenceSkeleton();
    // Lift the upper arms gently toward the audience.
    for(const TCHAR* Name:{TEXT("upperarm_l"),TEXT("upperarm_r")})
    {
        const int32 Mesh=Ref.FindBoneIndex(Name);
        if(Mesh==INDEX_NONE)continue;
        const FCompactPoseBoneIndex Compact=Bones.MakeCompactPoseIndex(FMeshPoseBoneIndex(Mesh));
        if(!Compact.IsValid())continue;
        const FQuat Rest=FAnimationRuntime::GetComponentSpaceTransformRefPose(Ref,Mesh).GetRotation();
        const FVector Axis=Rest.UnrotateVector(FVector::RightVector);
        Output.Pose[Compact].SetRotation((Output.Pose[Compact].GetRotation()*
            FQuat(Axis,FMath::DegreesToRadians(-28.f*Speaker))).GetNormalized());
    }
}
void FMaskyrBlendProxy::ExtractLocomotion(const FMaskyrClipState& Base,const FMaskyrClipState& Jog,
    const FMaskyrClipState& Rest,float Speed,FPoseContext& Output)
{
    if(Rest.Sequence.IsValid()&&Speed>=0.f&&MaskyrPresentationMath::IdleWeight(Speed)>=.999f)
    {Extract(Rest,Output);return;}
    Extract(Base,Output);
    if(Jog.Sequence.IsValid()&&Base.Length>0.f&&Jog.Length>0.f&&Speed>=0.f)
    {
        const float Weight=FMaskyrLocomotion::FastWeight(Speed);
        if(Weight>.001f)
        {
            FMaskyrClipState PhaseLocked=Jog;
            PhaseLocked.Time=FMath::Clamp(Base.Time/Base.Length,0.f,.9999f)*Jog.Length;
            FPoseContext Other(Output);
            Extract(PhaseLocked,Other);
            FAnimationPoseData Mine(Output);
            const FAnimationPoseData Theirs(Other);
            FAnimationRuntime::BlendTwoPosesTogetherInPlace(Mine,Theirs,1.f-Weight);
        }
    }
    // Idle has an independent clock and fades into the continuously phased gait.
    if(Rest.Sequence.IsValid()&&Speed>=0.f)
    {
        const float Weight=MaskyrPresentationMath::IdleWeight(Speed);
        if(Weight>.001f)
        {
            FPoseContext Other(Output);
            Extract(Rest,Other);
            FAnimationPoseData Mine(Output);
            const FAnimationPoseData Theirs(Other);
            FAnimationRuntime::BlendTwoPosesTogetherInPlace(Mine,Theirs,1.f-Weight);
        }
    }
}
bool FMaskyrBlendProxy::Evaluate(FPoseContext& Output)
{
    ExtractLocomotion(Current,Fast,Idle,LocoSpeed,Output);
    if(Previous.Sequence.IsValid()&&BlendDuration>0.f)
    {
        FPoseContext Other(Output);
        ExtractLocomotion(Previous,PreviousFast,PreviousIdle,PreviousLocoSpeed,Other);
        // Smoothstep keeps both ends of the fade tangent-continuous.
        const float T=FMath::Clamp(BlendElapsed/BlendDuration,0.f,1.f);
        const float Weight=1.f-(T*T*(3.f-2.f*T));
        FAnimationPoseData Mine(Output);
        const FAnimationPoseData Theirs(Other);
        FAnimationRuntime::BlendTwoPosesTogetherInPlace(Mine,Theirs,1.f-Weight);
    }
    if(Landing.Sequence.IsValid()&&LandingWeight>0.f)
    {
        FPoseContext Other(Output);
        Extract(Landing,Other);
        FAnimationPoseData Mine(Output);
        const FAnimationPoseData Theirs(Other);
        FAnimationRuntime::BlendTwoPosesTogetherInPlace(Mine,Theirs,1.f-LandingWeight);
    }
    if(FMath::Abs(LookYaw)>.2f)ApplyLook(Output);
    if(Speaker>.001f)ApplySpeaker(Output);
    return true;
}
void FMaskyrBlendProxy::PostUpdate(UAnimInstance* Instance) const
{
    FAnimInstanceProxy::PostUpdate(Instance);
    if(auto* Owner=Cast<UMaskyrBlendAnimInstance>(Instance))
        Owner->MirrorNormalized=Current.Length>0.f?Current.Time/Current.Length:0.f;
}
