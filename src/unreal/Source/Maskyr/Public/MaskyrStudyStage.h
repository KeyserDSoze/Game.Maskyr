#pragma once
#include "MaskyrActivity.h"
#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "MaskyrArtStudy.h"
#include "MaskyrSkeletalPose.h"
#include "MaskyrBlendAnimInstance.h"
#include "MaskyrStudyStage.generated.h"

class UInstancedStaticMeshComponent;
class UMaterialInterface;
class USkeletalMesh;
class USkeletalMeshComponent;
class UAnimSequence;

struct FMaskyrFootGroundSample
{
    double LastTime=-1.,WorldZ[2]={0.,0.};
    FVector WorldNormal[2]={FVector::UpVector,FVector::UpVector};
    FVector Origin=FVector::ZeroVector;
    uint8 Mask=0;
};

struct FMaskyrHandTargets
{
    FVector World[2]={FVector::ZeroVector,FVector::ZeroVector};
    float Weight[2]={0.f,0.f};
};

// One renderer for the scene and all public bodies. No gameplay collision.
// The review map uses the same component batches and anatomy as live play.
UCLASS()
class MASKYR_API AMaskyrStudyStage:public AActor
{
    GENERATED_BODY()
public:
    AMaskyrStudyStage();
    UPROPERTY(EditAnywhere,Category="Maskyr") bool bReview=false;
    UPROPERTY(EditAnywhere,Category="Maskyr") bool bReviewCrowd=false;
    virtual void BeginPlay() override;
    bool BuildMap(bool bCourtyard);
    bool EnableSkinned(bool bExpanded=false);
    bool HasSkinned() const{return bSkinned;}
    // Whether the pack has the clips made for climbing, clambering and falling (#358).
    bool HasMoves() const{return bMoves;}
    bool AddSkinnedBody(int32 Id,int32 Appearance,const FString& Motion,float Speed,bool bWindup,bool bStaggered,bool bRunning,const FTransform& World,bool bConversing=false,float StrikePhase=-1.f,bool bDown=false,float LookYaw=0.f,float Speaker=0.f,const FQuat& TorsoLean=FQuat::Identity,const FMaskyrHandTargets& Hands=FMaskyrHandTargets(),float ClimbRate=-1.f,MaskyrActivity::Kind Activity=MaskyrActivity::Kind::None,float ActivityPhase=0.f,const FMaskyrLimbTargets& Limbs=FMaskyrLimbTargets(),float MantlePhase=-1.f);
    void BeginBodies();
    void ResetMatchBodies();
    void AddBody(int32 Appearance,const FMaskyrGaitPose& Pose,bool bDetailed,const FTransform& World);
    bool EndBodies();
    int32 InstanceCount() const;
    int32 ActiveBatches() const;
    void AddDust(const TArray<FTransform>& Motes);
    void AddSmoke(int32 Id,const FVector& Center,double LogicalSeconds);
    // Cosmetic strike effects; they reuse the translucent dust batch and are bounded by the caller.
    void AddEffect(const TArray<FTransform>& Pieces,bool bCubes);
    // Where the gait clip of a body in view stands, from 0 to 1; negative when it cannot be seen.
    double GaitPhase(int32 Id) const;
    // One batched primitive piece (loose objects, shards); bounded like every other batch.
    void AddPart(const FMaskyrStudyPart& Part);
private:
    static constexpr int32 BatchCount=3*static_cast<int32>(EMaskyrStudyTone::Count);
    UPROPERTY() TArray<TObjectPtr<UInstancedStaticMeshComponent>> StaticBatches;
    UPROPERTY() TArray<TObjectPtr<UInstancedStaticMeshComponent>> BodyBatches;
    TArray<TArray<FTransform>> Pending;
    TArray<FMaskyrStudyPart> Scratch;
    UPROPERTY() TArray<TObjectPtr<UMaterialInterface>> Materials;
    bool bSmokeMaterial=false,bSkinned=false,bRenaissancePack=false,bMoves=false;
    UPROPERTY() TArray<TObjectPtr<USkeletalMesh>> SkinnedMeshes;
    // Keeper, shopwoman, lord, guard and preacher, in appearance order from MaskyrLooks::FirstRole.
    UPROPERTY() TArray<TObjectPtr<USkeletalMesh>> RoleMeshes;
    UPROPERTY() TArray<TObjectPtr<UAnimSequence>> SkinnedClips;
    UPROPERTY() TMap<int32,TObjectPtr<USkeletalMeshComponent>> SkinnedBodies;
    // Local axis of the hand bone that points along the fingers; fixed by the character import.
    static constexpr float BladeAxis=1.f;
    TMap<int32,EMaskyrSkeletalClip> Playing;
    // Cosmetic jump state is discarded when a body leaves the visible set.
    TMap<int32,FMaskyrAirMotion> AirMotion;
    TMap<int32,MaskyrPresentationMath::BodyMotion::StunClock> Stuns;
    TMap<int32,MaskyrPresentationMath::BodyMotion::SeatClock> Chairs;
    TMap<int32,FMaskyrFootGroundSample> FootSamples;
    void UpdateFootGround(int32 Id,USkeletalMeshComponent* Component,const FTransform& AtFeet,float Speed,
        UMaskyrBlendAnimInstance* Blend);
    TMap<int32,int32> SkinAppearance;
    TSet<int32> SeenBodies;
    bool InitMaterials();
    UInstancedStaticMeshComponent* Batch(TArray<TObjectPtr<UInstancedStaticMeshComponent>>& Batches,int32 Key);
    static int32 Key(const FMaskyrStudyPart& P);
    bool Fill(TArray<TObjectPtr<UInstancedStaticMeshComponent>>& Batches,int32 Index,const TArray<FTransform>& Instances);
};
