#include "MaskyrStudyStage.h"
#include "Components/SceneComponent.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "Materials/MaterialInterface.h"
#include "Materials/MaterialInstanceDynamic.h"

AMaskyrStudyStage::AMaskyrStudyStage()
{
    SetRootComponent(CreateDefaultSubobject<USceneComponent>(TEXT("StudyRoot")));
    PrimaryActorTick.bCanEverTick=false;
    StaticBatches.SetNum(BatchCount);BodyBatches.SetNum(BatchCount);Pending.SetNum(BatchCount);
}
int32 AMaskyrStudyStage::Key(const FMaskyrStudyPart& P)
{return static_cast<int32>(P.Shape)*static_cast<int32>(EMaskyrStudyTone::Count)+static_cast<int32>(P.Tone);}
bool AMaskyrStudyStage::InitMaterials()
{
    if(Materials.Num()!=0)return Materials.Num()==static_cast<int32>(EMaskyrStudyTone::Count);
    auto* Base=LoadObject<UMaterialInterface>(nullptr,TEXT("/Game/Generated/Materials/M_MaskyrStudyDetailV3.M_MaskyrStudyDetailV3"));
    if(!Base)Base=LoadObject<UMaterialInterface>(nullptr,TEXT("/Game/Generated/Materials/M_MaskyrStudy.M_MaskyrStudy"));
    if(!Base)Base=LoadObject<UMaterialInterface>(nullptr,TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
    if(!Base)return false;
    auto* SmokeBase=LoadObject<UMaterialInterface>(nullptr,TEXT("/Game/Generated/Materials/M_MaskyrSmoke.M_MaskyrSmoke"));
    bSmokeMaterial=SmokeBase!=nullptr;
    for(int32 I=0;I<static_cast<int32>(EMaskyrStudyTone::Count);++I)
    {
        const auto Tone=static_cast<EMaskyrStudyTone>(I);
        auto* M=UMaterialInstanceDynamic::Create(Tone==EMaskyrStudyTone::Smoke&&SmokeBase?SmokeBase:Base,this);
        if(!M){Materials.Reset();return false;}
        M->SetVectorParameterValue(TEXT("Color"),FMaskyrArtStudy::Color(Tone));
        M->SetScalarParameterValue(TEXT("Roughness"),FMaskyrArtStudy::Roughness(Tone));
        M->SetScalarParameterValue(TEXT("Metallic"),Tone==EMaskyrStudyTone::Metal?.65f:0.f);
        if(Tone==EMaskyrStudyTone::Smoke)M->SetScalarParameterValue(TEXT("Opacity"),.10f);
        Materials.Add(M);
    }
    return true;
}
UInstancedStaticMeshComponent* AMaskyrStudyStage::Batch(TArray<TObjectPtr<UInstancedStaticMeshComponent>>& Batches,int32 Index)
{
    if(Batches[Index])return Batches[Index];
    if(!InitMaterials())return nullptr;
    const int32 Count=static_cast<int32>(EMaskyrStudyTone::Count);
    const TCHAR* Paths[]={TEXT("/Engine/BasicShapes/Cube.Cube"),TEXT("/Engine/BasicShapes/Sphere.Sphere"),
        TEXT("/Engine/BasicShapes/Cylinder.Cylinder")};
    auto* Mesh=LoadObject<UStaticMesh>(nullptr,Paths[Index/Count]);
    if(!Mesh)return nullptr;
    auto* C=NewObject<UInstancedStaticMeshComponent>(this);
    AddInstanceComponent(C);C->SetupAttachment(GetRootComponent());
    C->SetMobility(EComponentMobility::Movable);C->SetStaticMesh(Mesh);C->SetMaterial(0,Materials[Index%Count]);
    C->SetCollisionEnabled(ECollisionEnabled::NoCollision);C->SetGenerateOverlapEvents(false);
    C->SetCanEverAffectNavigation(false);C->RegisterComponent();
    Batches[Index]=C;return C;
}
bool AMaskyrStudyStage::Fill(TArray<TObjectPtr<UInstancedStaticMeshComponent>>& Batches,int32 I,const TArray<FTransform>& Values)
{
    if(Values.IsEmpty())
    {
        if(Batches[I]&&Batches[I]->GetInstanceCount())Batches[I]->ClearInstances();
        return true;
    }
    auto* C=Batch(Batches,I);if(!C)return false;
    if(C->GetInstanceCount()!=Values.Num())
    {
        C->ClearInstances();C->AddInstances(Values,false,true,false);
        return C->GetInstanceCount()==Values.Num();
    }
    return C->BatchUpdateInstancesTransforms(0,Values,true,true,true);
}
bool AMaskyrStudyStage::BuildMap(bool bCourtyard)
{
    TArray<FMaskyrStudyPart> Parts;FMaskyrArtStudy::Courtyard(bCourtyard,Parts);
    TArray<TArray<FTransform>> Groups;Groups.SetNum(BatchCount);
    for(const auto& P:Parts)Groups[Key(P)].Add(P.Transform);
    for(int32 I=0;I<BatchCount;++I)if(!Fill(StaticBatches,I,Groups[I]))return false;
    return true;
}
void AMaskyrStudyStage::BeginBodies()
{for(auto& Group:Pending)Group.Reset();}
void AMaskyrStudyStage::AddBody(int32 Appearance,const FMaskyrGaitPose& Pose,bool Detail,const FTransform& World)
{
    FMaskyrArtStudy::Avatar(Appearance,Pose,Detail,Scratch);
    for(const auto& P:Scratch)Pending[Key(P)].Add(P.Transform*World);
}
void AMaskyrStudyStage::AddSmoke(int32 Id,const FVector& Center,double LogicalSeconds)
{
    // Bounded translucent procedural wisps. Never create opaque substitutes
    // if the generated smoke material is missing. Ownerless public effect ID.
    if(!InitMaterials()||!bSmokeMaterial)return;
    const int32 Index=static_cast<int32>(EMaskyrStudyShape::Sphere)*static_cast<int32>(EMaskyrStudyTone::Count)
        +static_cast<int32>(EMaskyrStudyTone::Smoke);
    for(int32 I=0;I<12;++I)
    {
        const double A=I*(2*PI/12)+Id*.37+LogicalSeconds*.35;
        const double R=95+(I%3)*39;
        const double H=60+(I%4)*28+15*FMath::Sin(LogicalSeconds*1.1+I);
        const FVector P=Center+FVector(FMath::Cos(A)*R,FMath::Sin(A)*R,H);
        Pending[Index].Add(FTransform(FRotator::ZeroRotator,P,FVector(1.7,1.7,1.4)));
    }
}
bool AMaskyrStudyStage::EndBodies()
{
    for(int32 I=0;I<BatchCount;++I)if(!Fill(BodyBatches,I,Pending[I]))return false;
    return true;
}
void AMaskyrStudyStage::BeginPlay()
{
    Super::BeginPlay();
    if(!bReview)return;
    if(!BuildMap(true)){UE_LOG(LogTemp,Error,TEXT("Maskyr study map build failed"));return;}
    BeginBodies();
    FMaskyrGait Gait;
    if(bReviewCrowd)
    {
        // Deterministic crowd arrangement for screenshots only; no gameplay authority.
        int32 Count=0;
        for(int32 I=0;I<132&&Count<100;++I)
        {
            const double X=-750+(I%12)*130,Y=-620+(I/12)*124;
            if(FMath::Abs(X)<180&&FMath::Abs(Y)<180)continue;
            Gait.Phase=(Count%8)/8.0;
            AddBody(Count%4,Gait.Sample(Count+1,1.3f,1),true,FTransform(FRotator(0,Count*37%360,0),FVector(X,Y,100)));
            ++Count;
        }
        AddSmoke(1,FVector(420,300,0),2.0);
    }
    else for(int32 I=0;I<4;++I)
    {
        Gait.Phase=I*.125;
        AddBody(I,Gait.Sample(I+1,I==0?0:1.6f,1),true,
            FTransform(FRotator(0,-90,0),FVector(-350+I*235,-400,100)));
    }
    if(!EndBodies())UE_LOG(LogTemp,Error,TEXT("Maskyr study body build failed"));
}

int32 AMaskyrStudyStage::InstanceCount() const
{
    int32 Count=0;
    for(const auto& C:StaticBatches)if(C)Count+=C->GetInstanceCount();
    for(const auto& C:BodyBatches)if(C)Count+=C->GetInstanceCount();
    return Count;
}
int32 AMaskyrStudyStage::ActiveBatches() const
{
    int32 Count=0;
    for(const auto& C:StaticBatches)if(C&&C->GetInstanceCount()>0)++Count;
    for(const auto& C:BodyBatches)if(C&&C->GetInstanceCount()>0)++Count;
    return Count;
}
