#include "MaskyrFacadeBatch.h"
#include "Components/HierarchicalInstancedStaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Materials/MaterialInterface.h"

AMaskyrFacadeBatch::AMaskyrFacadeBatch()
{
    PrimaryActorTick.bCanEverTick = false;
    Instances = CreateDefaultSubobject<UHierarchicalInstancedStaticMeshComponent>(TEXT("FacadeInstances"));
    SetRootComponent(Instances);
    Instances->SetMobility(EComponentMobility::Static);
    Instances->SetCollisionEnabled(ECollisionEnabled::NoCollision);
    Instances->SetCanEverAffectNavigation(false);
    SetActorEnableCollision(false);
}

void AMaskyrFacadeBatch::Configure(UStaticMesh* Mesh, UMaterialInterface* Material, const TArray<FTransform>& Transforms, bool bCastShadows)
{
    check(Mesh && Material);
    Modify();
    Instances->Modify();
    Instances->ClearInstances();
    Instances->SetStaticMesh(Mesh);
    Instances->SetMaterial(0, Material);
    Instances->SetCastShadow(bCastShadows);
    Instances->AddInstances(Transforms, false, false, false);
    Instances->MarkRenderStateDirty();
}
