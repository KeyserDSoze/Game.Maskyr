#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "MaskyrFacadeBatch.generated.h"

class UHierarchicalInstancedStaticMeshComponent;
class UStaticMesh;
class UMaterialInterface;

// Visual-only district instances, grouped by mesh and material for efficient rendering.
UCLASS()
class MASKYR_API AMaskyrFacadeBatch : public AActor
{
    GENERATED_BODY()

public:
    AMaskyrFacadeBatch();

    // Called by the editor dressing command. Transforms are local to the actor.
    UFUNCTION(BlueprintCallable, Category="Maskyr|District")
    void Configure(UStaticMesh* Mesh, UMaterialInterface* Material, const TArray<FTransform>& Transforms, bool bCastShadows);

private:
    UPROPERTY(VisibleAnywhere, Category="Maskyr|District")
    TObjectPtr<UHierarchicalInstancedStaticMeshComponent> Instances;
};
