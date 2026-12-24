#include "MaskyrBlendAnimInstance.h"
#include "MaskyrBodyMotion.h"
#include "Animation/AnimSequence.h"
#include "Animation/AnimNodeBase.h"
#include "Animation/AnimationPoseData.h"
#include "AnimationRuntime.h"
#include "MaskyrCombatFx.h"
#include "MaskyrPresentationMath.h"
#include "MaskyrFootPlacement.h"
#include "MaskyrHandContact.h"
#include "Components/SkeletalMeshComponent.h"
#include "BonePose.h"

void UMaskyrBlendAnimInstance::Play(const UAnimSequence* Sequence,bool bLoop,float StartNormalized,float BlendSeconds)
{
    if(!IsValid(Sequence))return;
    Requested=Sequence;bRequestedLoop=bLoop;
    RequestedStart=FMath::IsFinite(StartNormalized)?FMath::Clamp(StartNormalized,0.f,.999f):0.f;
    RequestedBlend=FMath::IsFinite(BlendSeconds)?FMath::Clamp(BlendSeconds,0.f,.6f):0.f;
    bHold=false;
    ++Serial;
}
FAnimInstanceProxy* UMaskyrBlendAnimInstance::CreateAnimInstanceProxy()
{return new FMaskyrBlendProxy(this);}

void FMaskyrBlendProxy::SetLoop(FMaskyrClipState& Clip,const UAnimSequence* Sequence)
{
    if(!IsValid(Sequence)){Clip=FMaskyrClipState();return;}
    if(Clip.Sequence.Get()==Sequence)return;
    Clip=FMaskyrClipState();
    Clip.Sequence=Sequence;Clip.Length=Sequence->GetPlayLength();Clip.bLoop=true;
}

void FMaskyrBlendProxy::PreUpdate(UAnimInstance* Instance,float DeltaSeconds)
{
    FAnimInstanceProxy::PreUpdate(Instance,DeltaSeconds);
    auto* Owner=Cast<UMaskyrBlendAnimInstance>(Instance);
    if(!Owner)return;
    const USkeletalMeshComponent* MeshComponent=Owner->GetSkelMeshComponent();
    bFootTransformValid=MeshComponent&&!MeshComponent->GetComponentTransform().ContainsNaN();
    if(bFootTransformValid)FootComponentToWorld=MeshComponent->GetComponentTransform();
    LookYaw=Owner->LookYawRequested;Speaker=Owner->SpeakerRequested;
    TorsoLean=Owner->TorsoLeanRequested;
    const uint8 NewGroundMask=Owner->FootGroundMask;
    const float GroundAlpha=static_cast<float>(MaskyrPresentationMath::DampingAlpha(18.,DeltaSeconds));
    for(int32 Side=0;Side<2;++Side)
    {
        const float Goal=static_cast<float>(Side==0?Owner->FootGroundRequested.X:Owner->FootGroundRequested.Y);
        auto& Current=Side==0?FootGround.X:FootGround.Y;
        Current=(FootGroundMask&NewGroundMask&(1<<Side))?
            FMath::Lerp(static_cast<float>(Current),Goal,GroundAlpha):Goal;
        const FVector GoalNormal=Owner->FootNormalRequested[Side];
        FootNormal[Side]=(FootGroundMask&NewGroundMask&(1<<Side))?
            FMath::Lerp(FootNormal[Side],GoalNormal,GroundAlpha).GetSafeNormal():GoalNormal;
    }
    FootGroundMask=NewGroundMask;
    // The client latches and fades each contact before changing its target.
    // Smoothing again here would keep the previous weight on a new hold.
    for(int32 Side=0;Side<2;++Side)
    {
        HandWeight[Side]=Owner->HandWeightRequested[Side];
        if(HandWeight[Side]>0.f)HandTarget[Side]=Owner->HandTargetRequested[Side];
    }
    Limbs=Owner->LimbsRequested;
    LandingWeight=Owner->LandingWeight;
    if(const UAnimSequence* Sequence=Owner->Landing.Get();Sequence&&LandingWeight>0.f)
    {
        Landing.Sequence=Sequence;Landing.Length=Sequence->GetPlayLength();
        Landing.Time=Landing.Length*Owner->LandingPhase;Landing.bLoop=false;
    }
    else {Landing=FMaskyrClipState();LandingWeight=0.f;}
    if(Owner->Serial!=SeenSerial)
    {
        const UAnimSequence* Next=Owner->Requested.Get();
        if(!Next){SeenSerial=Owner->Serial;return;}
        const int Old=Blend.Target();
        const FMaskyrPoseLayer Previous=Old>=0?Layers[Old]:FMaskyrPoseLayer();
        // A returning loop can already be visible in an outgoing layer.
        // Continue its clock instead of restarting the same gait mid-fade.
        int Matching=-1;
        if(Owner->bRequestedLoop)
            for(int I=0;I<MaskyrPresentationMath::PoseBlend::Capacity;++I)
                if(Blend.Active(I)&&Layers[I].Base.bLoop&&Layers[I].Base.Sequence.Get()==Next&&
                    (Matching<0||Blend.Weight(I)>Blend.Weight(Matching)))Matching=I;
        const FMaskyrPoseLayer MatchingLayer=Matching>=0?Layers[Matching]:FMaskyrPoseLayer();
        const int Slot=Blend.Begin(Owner->RequestedBlend);
        if(Slot>=0)
        {
            FMaskyrPoseLayer Fresh;
            Fresh.Base.Sequence=Next;Fresh.Base.Length=Next->GetPlayLength();Fresh.Base.bLoop=Owner->bRequestedLoop;
            Fresh.Base.Time=Fresh.Base.Length*Owner->RequestedStart;
            if(Matching>=0)Fresh.Base.Time=MatchingLayer.Base.Time;
            // The idle clock survives a change of gait or an interrupted fade.
            if(Previous.Idle.Sequence.Get()==Owner->LocoIdle.Get())Fresh.Idle=Previous.Idle;
            Layers[Slot]=Fresh;
            SeenSerial=Owner->Serial;
        }
        // A full mixer retries the latest request on the next update.
    }
    const int Target=Blend.Target();
    if(Target<0||SeenSerial!=Owner->Serial)return;
    auto& Layer=Layers[Target];
    Layer.Speed=Owner->LocoSpeed;
    Layer.Rate=FMath::IsFinite(Owner->Rate)?Owner->Rate:1.f;
    Layer.bHold=Owner->bHold;
    Layer.HoldNormalized=FMath::IsFinite(Owner->HoldNormalized)?Owner->HoldNormalized:0.f;
    SetLoop(Layer.Fast,Layer.Speed>=0.f?Owner->LocoFast.Get():nullptr);
    SetLoop(Layer.Idle,Layer.Speed>=0.f?Owner->LocoIdle.Get():nullptr);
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
    FootLockDelta=DeltaSeconds;
    ++FootLockFrame;
    if(!FMath::IsFinite(DeltaSeconds)||DeltaSeconds<=0.f)return;
    for(int I=0;I<MaskyrPresentationMath::PoseBlend::Capacity;++I)
    {
        if(!Blend.Active(I))continue;
        auto& Layer=Layers[I];
        Advance(Layer.Idle,DeltaSeconds,false);
        if(Layer.bHold&&Layer.Base.Sequence.IsValid())
            Layer.Base.Time=FMath::Clamp(Layer.HoldNormalized,0.f,1.f)*Layer.Base.Length;
        else if(Layer.Fast.Sequence.IsValid()&&Layer.Base.Length>0.f&&Layer.Speed>=0.f)
        {
            const float Cycles=FMaskyrLocomotion::CyclesPerSecond(Layer.Speed);
            Layer.Base.Time=FMath::Fmod(Layer.Base.Time+DeltaSeconds*Cycles*Layer.Base.Length,Layer.Base.Length);
        }
        else Advance(Layer.Base,DeltaSeconds*Layer.Rate,false);
    }
    Blend.Step(DeltaSeconds);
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
void FMaskyrBlendProxy::ResetFootLocks()
{
    for(int32 Side=0;Side<2;++Side)
    {
        FootLocks[Side].Reset();FootOffsets[Side]=FVector::ZeroVector;LastFootLockFrame[Side]=~0u;
    }
}
FVector FMaskyrBlendProxy::FootOffsetForPose(int32 Side,const FVector& Animated,double Ground,double Sole)
{
    using namespace MaskyrPresentationMath::FootPlacement;
    if(!bFootTransformValid){FootLocks[Side].Reset();return FVector::ZeroVector;}
    if(LastFootLockFrame[Side]!=FootLockFrame)
    {
        if(LastFootLockFrame[Side]!=~0u&&LastFootLockFrame[Side]+1u!=FootLockFrame)FootLocks[Side].Reset();
        const FVector Raw=FootComponentToWorld.TransformPosition(Animated);
        const Vec Offset=FootLocks[Side].Step({Raw.X,Raw.Y,Raw.Z},Animated.Z-Ground-Sole,FootLockDelta,true);
        FootOffsets[Side]=FootComponentToWorld.InverseTransformVectorNoScale(FVector(Offset.X,Offset.Y,Offset.Z));
        LastFootLockFrame[Side]=FootLockFrame;
    }
    return FootOffsets[Side];
}
void FMaskyrBlendProxy::ApplyFootGround(FPoseContext& Output)
{
    using namespace MaskyrPresentationMath::FootPlacement;
    const FBoneContainer& Bones=Output.Pose.GetBoneContainer();
    const FReferenceSkeleton& Ref=Bones.GetReferenceSkeleton();
    FCSPose<FCompactPose> ComponentPose;
    ComponentPose.InitPose(Output.Pose);
    const TCHAR* Names[2][3]={{TEXT("thigh_l"),TEXT("calf_l"),TEXT("foot_l")},
                              {TEXT("thigh_r"),TEXT("calf_r"),TEXT("foot_r")}};
    const auto ToVec=[](const FVector& V){return Vec{V.X,V.Y,V.Z};};
    const auto ToUE=[](Vec V){return FVector(V.X,V.Y,V.Z);};
    for(int32 Side=0;Side<2;++Side)
    {
        if(!(FootGroundMask&(1<<Side)))
        {
            FootLocks[Side].Reset();LastFootLockFrame[Side]=~0u;continue;
        }
        FCompactPoseBoneIndex Chain[3];
        bool Valid=true;
        for(int32 I=0;I<3;++I)
        {
            const int32 Mesh=Ref.FindBoneIndex(Names[Side][I]);
            if(Mesh==INDEX_NONE){Valid=false;break;}
            Chain[I]=Bones.MakeCompactPoseIndex(FMeshPoseBoneIndex(Mesh));
            if(!Chain[I].IsValid()){Valid=false;break;}
        }
        if(!Valid||Bones.GetParentBoneIndex(Chain[1]).GetInt()!=Chain[0].GetInt()||
           Bones.GetParentBoneIndex(Chain[2]).GetInt()!=Chain[1].GetInt())continue;
        const FCompactPoseBoneIndex Parent=Bones.GetParentBoneIndex(Chain[0]);
        if(!Parent.IsValid())continue;
        const FTransform Hip=ComponentPose.GetComponentSpaceTransform(Chain[0]);
        const FTransform Knee=ComponentPose.GetComponentSpaceTransform(Chain[1]);
        const FTransform Foot=ComponentPose.GetComponentSpaceTransform(Chain[2]);
        const FQuat ParentRotation=ComponentPose.GetComponentSpaceTransform(Parent).GetRotation();
        const int32 FootMesh=Ref.FindBoneIndex(Names[Side][2]);
        const double Sole=FMath::Clamp(static_cast<double>(
            FAnimationRuntime::GetComponentSpaceTransformRefPose(Ref,FootMesh).GetLocation().Z),0.,18.);
        const FVector H=Hip.GetLocation(),K=Knee.GetLocation(),A=Foot.GetLocation();
        const double Ground=Side==0?FootGround.X:FootGround.Y;
        const double Correction=HeightCorrection(A.Z,Ground,Sole);
        const FVector Horizontal=FootOffsetForPose(Side,A,Ground,Sole);
        const SoleTilt Tilt=SoleAlignment(ToVec(FootNormal[Side]),A.Z,Ground,Sole);
        FQuat KneeRotation=Knee.GetRotation();
        Solution Result;
        const FVector HeightTarget=A+FVector(0,0,Correction);
        bool Solved=false;
        if(!Horizontal.IsNearlyZero(.01))
            Solved=MaskyrPresentationMath::FootPlacement::Solve(ToVec(H),ToVec(K),ToVec(A),ToVec(HeightTarget+Horizontal),Result);
        // Keep the existing vertical correction if the combined target is out of reach.
        if(!Solved&&FMath::Abs(Correction)>=.01)
            Solved=MaskyrPresentationMath::FootPlacement::Solve(ToVec(H),ToVec(K),ToVec(A),ToVec(HeightTarget),Result);
        if(Solved)
        {
            const FVector NewK=ToUE(Result.Knee),NewA=ToUE(Result.Ankle);
            const FVector OldUpper=(K-H).GetSafeNormal(),OldLower=(A-K).GetSafeNormal();
            const FVector NewUpper=(NewK-H).GetSafeNormal(),NewLower=(NewA-NewK).GetSafeNormal();
            const FQuat HipRotation=(FQuat::FindBetweenNormals(OldUpper,NewUpper)*Hip.GetRotation()).GetNormalized();
            KneeRotation=(FQuat::FindBetweenNormals(OldLower,NewLower)*Knee.GetRotation()).GetNormalized();
            Output.Pose[Chain[0]].SetRotation((ParentRotation.Inverse()*HipRotation).GetNormalized());
            Output.Pose[Chain[1]].SetRotation((HipRotation.Inverse()*KneeRotation).GetNormalized());
        }
        const FQuat Slope(ToUE(Tilt.Axis),Tilt.Radians);
        const FQuat FootRotation=(Slope*Foot.GetRotation()).GetNormalized();
        Output.Pose[Chain[2]].SetRotation((KneeRotation.Inverse()*FootRotation).GetNormalized());
    }
}
void FMaskyrBlendProxy::ApplyHandContact(FPoseContext& Output) const
{
    using namespace MaskyrPresentationMath::HandContact;
    const FBoneContainer& Bones=Output.Pose.GetBoneContainer();
    const FReferenceSkeleton& Ref=Bones.GetReferenceSkeleton();
    FCSPose<FCompactPose> ComponentPose;
    ComponentPose.InitPose(Output.Pose);
    const TCHAR* Names[2][3]={{TEXT("upperarm_l"),TEXT("lowerarm_l"),TEXT("hand_l")},
                              {TEXT("upperarm_r"),TEXT("lowerarm_r"),TEXT("hand_r")}};
    const auto Metres=[](const FVector& V){return Vec{V.X*.01,V.Y*.01,V.Z*.01};};
    const auto Centimetres=[](Vec V){return FVector(V.X*100.,V.Y*100.,V.Z*100.);};
    for(int32 Side=0;Side<2;++Side)
    {
        if(HandWeight[Side]<.001f)continue;
        FCompactPoseBoneIndex Chain[3];
        bool Valid=true;
        for(int32 I=0;I<3;++I)
        {
            const int32 Mesh=Ref.FindBoneIndex(Names[Side][I]);
            if(Mesh==INDEX_NONE){Valid=false;break;}
            Chain[I]=Bones.MakeCompactPoseIndex(FMeshPoseBoneIndex(Mesh));
            if(!Chain[I].IsValid()){Valid=false;break;}
        }
        if(!Valid||Bones.GetParentBoneIndex(Chain[1]).GetInt()!=Chain[0].GetInt()||
           Bones.GetParentBoneIndex(Chain[2]).GetInt()!=Chain[1].GetInt())continue;
        const FCompactPoseBoneIndex Parent=Bones.GetParentBoneIndex(Chain[0]);
        if(!Parent.IsValid())continue;
        const FTransform Upper=ComponentPose.GetComponentSpaceTransform(Chain[0]);
        const FTransform Lower=ComponentPose.GetComponentSpaceTransform(Chain[1]);
        const FTransform Hand=ComponentPose.GetComponentSpaceTransform(Chain[2]);
        const FVector H=Upper.GetLocation(),K=Lower.GetLocation(),A=Hand.GetLocation();
        Vec Target;
        if(!BoundedTarget(Metres(A),Metres(HandTarget[Side]),HandWeight[Side],Target))continue;
        // The shared two-bone solver preserves the animated elbow plane.
        Solution Result;
        if(!Solve(Metres(H),Metres(K),Metres(A),Target,Result))continue;
        const FVector NewK=Centimetres(Result.Knee),NewA=Centimetres(Result.Ankle);
        const FQuat UpperRotation=(FQuat::FindBetweenNormals((K-H).GetSafeNormal(),(NewK-H).GetSafeNormal())*Upper.GetRotation()).GetNormalized();
        const FQuat LowerRotation=(FQuat::FindBetweenNormals((A-K).GetSafeNormal(),(NewA-NewK).GetSafeNormal())*Lower.GetRotation()).GetNormalized();
        const FQuat ParentRotation=ComponentPose.GetComponentSpaceTransform(Parent).GetRotation();
        Output.Pose[Chain[0]].SetRotation((ParentRotation.Inverse()*UpperRotation).GetNormalized());
        Output.Pose[Chain[1]].SetRotation((UpperRotation.Inverse()*LowerRotation).GetNormalized());
        Output.Pose[Chain[2]].SetRotation((LowerRotation.Inverse()*Hand.GetRotation()).GetNormalized());
    }
}
void FMaskyrBlendProxy::ApplyLimbs(FPoseContext& Output) const
{
    using namespace MaskyrPresentationMath::BodyMotion;
    if(Limbs.Weight[0]<.001f&&Limbs.Weight[1]<.001f&&Limbs.Weight[2]<.001f&&Limbs.Weight[3]<.001f)return;
    const FBoneContainer& Bones=Output.Pose.GetBoneContainer();
    const FReferenceSkeleton& Ref=Bones.GetReferenceSkeleton();
    FCSPose<FCompactPose> ComponentPose;
    ComponentPose.InitPose(Output.Pose);
    const TCHAR* Names[4][3]={{TEXT("upperarm_l"),TEXT("lowerarm_l"),TEXT("hand_l")},
                              {TEXT("upperarm_r"),TEXT("lowerarm_r"),TEXT("hand_r")},
                              {TEXT("thigh_l"),TEXT("calf_l"),TEXT("foot_l")},
                              {TEXT("thigh_r"),TEXT("calf_r"),TEXT("foot_r")}};
    const auto ToVec=[](const FVector& V){return Vec{V.X,V.Y,V.Z};};
    const auto ToUE=[](Vec V){return FVector(V.X,V.Y,V.Z);};
    for(int32 Limb=0;Limb<4;++Limb)
    {
        const float Weight=Limbs.Weight[Limb];
        if(Weight<.001f)continue;
        FCompactPoseBoneIndex Chain[3];
        bool Valid=true;
        for(int32 I=0;I<3;++I)
        {
            const int32 Mesh=Ref.FindBoneIndex(Names[Limb][I]);
            if(Mesh==INDEX_NONE){Valid=false;break;}
            Chain[I]=Bones.MakeCompactPoseIndex(FMeshPoseBoneIndex(Mesh));
            if(!Chain[I].IsValid()){Valid=false;break;}
        }
        if(!Valid||Bones.GetParentBoneIndex(Chain[1]).GetInt()!=Chain[0].GetInt()||
           Bones.GetParentBoneIndex(Chain[2]).GetInt()!=Chain[1].GetInt())continue;
        const FCompactPoseBoneIndex Parent=Bones.GetParentBoneIndex(Chain[0]);
        if(!Parent.IsValid())continue;
        const FTransform Upper=ComponentPose.GetComponentSpaceTransform(Chain[0]);
        const FTransform Lower=ComponentPose.GetComponentSpaceTransform(Chain[1]);
        const FTransform Tip=ComponentPose.GetComponentSpaceTransform(Chain[2]);
        const FVector H=Upper.GetLocation(),K=Lower.GetLocation(),A=Tip.GetLocation();
        const bool bLeg=Limb>=2;
        const int32 Side=Limb%2;
        // Ease the bend direction in with the weight, so a fading limb does not snap.
        const FVector Wanted=ToUE(bLeg?KneePole(Side):ElbowPole(Side)).GetSafeNormal();
        const FVector Axis=(A-H).GetSafeNormal();
        const FVector Animated=((K-H)-Axis*FVector::DotProduct(K-H,Axis)).GetSafeNormal();
        const FVector Pole=Animated.IsNearlyZero()?Wanted:FMath::Lerp(Animated,Wanted,Weight).GetSafeNormal();
        const FVector Goal=FMath::Lerp(A,Limbs.Target[Limb],Weight);
        MaskyrPresentationMath::FootPlacement::Solution Result;
        if(!SolveToward(ToVec(H),ToVec(K),ToVec(A),ToVec(Goal),ToVec(Pole),Result))continue;
        const FVector NewK=ToUE(Result.Knee),NewA=ToUE(Result.Ankle);
        // Align both the bone and the plane it hinges in, so knees turn out instead of twisting.
        const FVector Natural=bLeg?FVector::YAxisVector:-FVector::YAxisVector;
        FVector OldNormal=FVector::CrossProduct((K-H).GetSafeNormal(),(A-K).GetSafeNormal());
        if(OldNormal.SizeSquared()<.01)OldNormal=FVector::CrossProduct(Natural,Axis);
        const FVector NewNormal=FVector::CrossProduct(Pole,(NewA-H).GetSafeNormal());
        const auto Turn=[&OldNormal,&NewNormal](const FVector& From,const FVector& To)
        {
            return FRotationMatrix::MakeFromXZ(To,NewNormal).ToQuat()*
                FRotationMatrix::MakeFromXZ(From,OldNormal).ToQuat().Inverse();
        };
        const FQuat UpperRotation=(Turn(K-H,NewK-H)*Upper.GetRotation()).GetNormalized();
        const FQuat LowerRotation=(Turn(A-K,NewA-NewK)*Lower.GetRotation()).GetNormalized();
        const FQuat ParentRotation=ComponentPose.GetComponentSpaceTransform(Parent).GetRotation();
        Output.Pose[Chain[0]].SetRotation((ParentRotation.Inverse()*UpperRotation).GetNormalized());
        Output.Pose[Chain[1]].SetRotation((UpperRotation.Inverse()*LowerRotation).GetNormalized());
        // Feet stay level; hands follow the forearm.
        if(bLeg)Output.Pose[Chain[2]].SetRotation((LowerRotation.Inverse()*Tip.GetRotation()).GetNormalized());
    }
}
void FMaskyrBlendProxy::ApplyTorsoLean(FPoseContext& Output) const
{
    const FBoneContainer& Bones=Output.Pose.GetBoneContainer();
    const FReferenceSkeleton& Ref=Bones.GetReferenceSkeleton();
    struct FLink{const TCHAR* Name;float Share;};
    const FLink Chain[]={{TEXT("spine_02"),.6f},{TEXT("spine_03"),.4f}};
    for(const FLink& Link:Chain)
    {
        const int32 Mesh=Ref.FindBoneIndex(Link.Name);
        if(Mesh==INDEX_NONE)continue;
        const FCompactPoseBoneIndex Compact=Bones.MakeCompactPoseIndex(FMeshPoseBoneIndex(Mesh));
        if(!Compact.IsValid())continue;
        const FQuat Rest=FAnimationRuntime::GetComponentSpaceTransformRefPose(Ref,Mesh).GetRotation();
        const FQuat Delta=FQuat::Slerp(FQuat::Identity,TorsoLean,Link.Share).GetNormalized();
        const FQuat Local=Rest.Inverse()*Delta*Rest;
        Output.Pose[Compact].SetRotation((Output.Pose[Compact].GetRotation()*Local).GetNormalized());
    }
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
    // Only the gesturing arm moves. Leave a hand with a contact target alone.
    const int32 Side=Speaker>0.f?1:0;
    if(HandWeight[Side]>=.001f)return;
    const TCHAR* Names[2][2]={{TEXT("upperarm_l"),TEXT("lowerarm_l")},
                              {TEXT("upperarm_r"),TEXT("lowerarm_r")}};
    const float Angles[2]={-28.f,22.f};
    for(int32 Link=0;Link<2;++Link)
    {
        const int32 Mesh=Ref.FindBoneIndex(Names[Side][Link]);
        if(Mesh==INDEX_NONE)continue;
        const FCompactPoseBoneIndex Compact=Bones.MakeCompactPoseIndex(FMeshPoseBoneIndex(Mesh));
        if(!Compact.IsValid())continue;
        const FQuat Rest=FAnimationRuntime::GetComponentSpaceTransformRefPose(Ref,Mesh).GetRotation();
        const FVector Axis=Rest.UnrotateVector(FVector::RightVector);
        Output.Pose[Compact].SetRotation((Output.Pose[Compact].GetRotation()*
            FQuat(Axis,FMath::DegreesToRadians(Angles[Link]*FMath::Abs(Speaker)))).GetNormalized());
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
    double Total=0.;
    for(int I=0;I<MaskyrPresentationMath::PoseBlend::Capacity;++I)
    {
        const double Weight=Blend.Weight(I);
        if(Weight<=0.)continue;
        const auto& Layer=Layers[I];
        if(Total==0.)ExtractLocomotion(Layer.Base,Layer.Fast,Layer.Idle,Layer.Speed,Output);
        else
        {
            FPoseContext Other(Output);
            ExtractLocomotion(Layer.Base,Layer.Fast,Layer.Idle,Layer.Speed,Other);
            FAnimationPoseData Mine(Output);
            const FAnimationPoseData Theirs(Other);
            // BlendTwoPosesTogetherInPlace takes the first pose's weight.
            FAnimationRuntime::BlendTwoPosesTogetherInPlace(Mine,Theirs,static_cast<float>(Total/(Total+Weight)));
        }
        Total+=Weight;
    }
    if(Total==0.)Output.ResetToRefPose();
    if(Landing.Sequence.IsValid()&&LandingWeight>0.f)
    {
        FPoseContext Other(Output);
        Extract(Landing,Other);
        FAnimationPoseData Mine(Output);
        const FAnimationPoseData Theirs(Other);
        FAnimationRuntime::BlendTwoPosesTogetherInPlace(Mine,Theirs,1.f-LandingWeight);
    }
    if(!TorsoLean.Equals(FQuat::Identity,1e-5f))ApplyTorsoLean(Output);
    if(FootGroundMask)ApplyFootGround(Output);
    else ResetFootLocks();
    if(FMath::Abs(LookYaw)>.2f)ApplyLook(Output);
    if(FMath::Abs(Speaker)>.001f)ApplySpeaker(Output);
    if(HandWeight[0]>=.001f||HandWeight[1]>=.001f)ApplyHandContact(Output);
    ApplyLimbs(Output);
    return true;
}
void FMaskyrBlendProxy::PostUpdate(UAnimInstance* Instance) const
{
    FAnimInstanceProxy::PostUpdate(Instance);
    if(auto* Owner=Cast<UMaskyrBlendAnimInstance>(Instance))
    {
        const int Target=Blend.Target();
        const FMaskyrClipState Base=Target>=0?Layers[Target].Base:FMaskyrClipState();
        Owner->MirrorNormalized=Base.Length>0.f?Base.Time/Base.Length:0.f;
    }
}
