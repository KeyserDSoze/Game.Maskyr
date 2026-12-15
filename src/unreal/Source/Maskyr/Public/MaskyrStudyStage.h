#pragma once
#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "MaskyrArtStudy.h"
#include "MaskyrStudyStage.generated.h"

class UInstancedStaticMeshComponent;
class UMaterialInterface;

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
    void BeginBodies();
    void AddBody(int32 Appearance,const FMaskyrGaitPose& Pose,bool bDetailed,const FTransform& World);
    bool EndBodies();
    int32 InstanceCount() const;
    int32 ActiveBatches() const;
    void AddSmoke(int32 Id,const FVector& Center,double LogicalSeconds);
private:
    static constexpr int32 BatchCount=3*static_cast<int32>(EMaskyrStudyTone::Count);
    UPROPERTY() TArray<TObjectPtr<UInstancedStaticMeshComponent>> StaticBatches;
    UPROPERTY() TArray<TObjectPtr<UInstancedStaticMeshComponent>> BodyBatches;
    TArray<TArray<FTransform>> Pending;
    TArray<FMaskyrStudyPart> Scratch;
    UPROPERTY() TArray<TObjectPtr<UMaterialInterface>> Materials;
    bool bSmokeMaterial=false;
    bool InitMaterials();
    UInstancedStaticMeshComponent* Batch(TArray<TObjectPtr<UInstancedStaticMeshComponent>>& Batches,int32 Key);
    static int32 Key(const FMaskyrStudyPart& P);
    bool Fill(TArray<TObjectPtr<UInstancedStaticMeshComponent>>& Batches,int32 Index,const TArray<FTransform>& Instances);
};
