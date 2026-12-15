#include "MaskyrWorldABI.h"
#include "CoreMinimal.h"
#include "Engine/Engine.h"
#include "Engine/World.h"
#include "GameFramework/Actor.h"
#include "Components/BoxComponent.h"
#include "Components/ShapeComponent.h"
#include "Components/CapsuleComponent.h"
#include "CollisionQueryParams.h"
#include "CollisionShape.h"
#include "Engine/EngineTypes.h"

namespace
{
    constexpr int32 Ok=0, Blocked=1, Fault=-1;
    constexpr double Radius=40.0, HalfHeight=100.0;
    TWeakObjectPtr<UWorld> Scene;
    TMap<int32,TWeakObjectPtr<AActor>> Bodies;
    TArray<TWeakObjectPtr<AActor>> Boxes;

    bool Point(float X,float Z)
    {return FMath::IsFinite(X)&&FMath::IsFinite(Z)&&FMath::Abs(X)<=12.01f&&FMath::Abs(Z)<=10.01f;}
    FVector Position(float X,float Z){return FVector(X*100.0,Z*100.0,HalfHeight);}
    bool Ready(){return IsInGameThread()&&Scene.IsValid();}
    AActor* Find(int32 Id)
    {
        const auto* Found=Bodies.Find(Id);
        return Found?Found->Get():nullptr;
    }
    bool Active(AActor* Actor){return IsValid(Actor)&&Actor->GetActorEnableCollision();}
    AActor* Spawn()
    {
        FActorSpawnParameters Params;
        Params.SpawnCollisionHandlingOverride=ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
        return Scene->SpawnActor<AActor>(FVector::ZeroVector,FRotator::ZeroRotator,Params);
    }
    void Configure(AActor* Actor,UShapeComponent* Shape,ECollisionChannel Channel)
    {
        Actor->AddInstanceComponent(Shape);
        Actor->SetRootComponent(Shape);
        Shape->SetMobility(EComponentMobility::Movable);
        Shape->SetCollisionObjectType(Channel);
        Shape->SetCollisionEnabled(ECollisionEnabled::QueryOnly);
        Shape->SetCollisionResponseToAllChannels(ECR_Block);
        Shape->SetGenerateOverlapEvents(false);
        Shape->RegisterComponent();
    }
}

int32_t Maskyr_ABI(){return 2;}
int32_t Maskyr_Begin()
{
    if(!IsInGameThread()||Scene.IsValid()||!GEngine)return Fault;
    for(const FWorldContext& Context:GEngine->GetWorldContexts())
    {
        if(Context.WorldType==EWorldType::Game||Context.WorldType==EWorldType::PIE)
        {
            if(IsValid(Context.World()))
            {
                Scene=Context.World();return Ok;
            }
        }
    }
    return Fault;
}
int32_t Maskyr_End()
{
    if(!Ready())return Fault;
    for(auto& Pair:Bodies)if(AActor* Actor=Pair.Value.Get()){Actor->SetActorEnableCollision(false);Actor->Destroy();}
    for(auto& Box:Boxes)if(AActor* Actor=Box.Get()){Actor->SetActorEnableCollision(false);Actor->Destroy();}
    Bodies.Empty();Boxes.Empty();Scene.Reset();return Ok;
}
int32_t Maskyr_AddBox(float X,float Z,float Width,float Depth,float Height)
{
    if(!Ready()||!Point(X,Z)||Boxes.Num()>=32||
       !(Width>0&&Width<=30&&Depth>0&&Depth<=30&&Height>0&&Height<=10))return Fault;
    AActor* Actor=Spawn();if(!Actor)return Fault;
    UBoxComponent* Box=NewObject<UBoxComponent>(Actor);
    Box->SetBoxExtent(FVector(Width*50.0,Depth*50.0,Height*50.0));
    Configure(Actor,Box,ECC_WorldStatic);
    Actor->SetActorLocation(FVector(X*100.0,Z*100.0,Height*50.0));
    Boxes.Add(Actor);return Ok;
}
int32_t Maskyr_StaticClear(float X,float Z,float TX,float TZ)
{
    if(!Ready()||!Point(X,Z)||!Point(TX,TZ))return Fault;
    // Query only authored static objects, never dynamic bodies or hidden roles.
    FCollisionObjectQueryParams Objects;
    Objects.AddObjectTypesToQuery(ECC_WorldStatic);
    FCollisionQueryParams Params(SCENE_QUERY_STAT(MaskyrStaticClear),false);
    const auto Shape=FCollisionShape::MakeCapsule(Radius,HalfHeight-2.0);
    const FVector A=Position(X,Z),B=Position(TX,TZ);
    if(Scene->OverlapAnyTestByObjectType(A,FQuat::Identity,Objects,Shape,Params)||
       Scene->OverlapAnyTestByObjectType(B,FQuat::Identity,Objects,Shape,Params))return Blocked;
    if(A.Equals(B,.001))return Ok;
    return Scene->SweepTestByObjectType(A,B,FQuat::Identity,Objects,Shape,Params)?Blocked:Ok;
}
int32_t Maskyr_Register(int32_t Id,float X,float Z)
{
    if(!Ready()||Id<=0||!Point(X,Z)||Bodies.Contains(Id)||Bodies.Num()>=308)return Fault;
    AActor* Actor=Spawn();if(!Actor)return Fault;
    UCapsuleComponent* Capsule=NewObject<UCapsuleComponent>(Actor);
    Capsule->InitCapsuleSize(Radius,HalfHeight);
    Configure(Actor,Capsule,ECC_Pawn);
    Actor->SetActorLocation(Position(X,Z));Bodies.Add(Id,Actor);return Ok;
}
int32_t Maskyr_Move(int32_t Id,float X,float Z,float DX,float DZ,float* AX,float* AZ)
{
    if(!Ready()||!AX||!AZ||!Point(X,Z)||!Point(DX,DZ))return Fault;
    AActor* Actor=Find(Id);if(!Active(Actor))return Fault;
    if(!Actor->GetActorLocation().Equals(Position(X,Z),0.1))return Fault;
    FHitResult Hit;
    Actor->SetActorLocation(Position(DX,DZ),true,&Hit,ETeleportType::None);
    const FVector P=Actor->GetActorLocation();
    *AX=static_cast<float>(P.X/100.0);*AZ=static_cast<float>(P.Y/100.0);
    return Point(*AX,*AZ)?Ok:Fault;
}
int32_t Maskyr_Place(int32_t Id,float X,float Z)
{
    if(!Ready()||!Point(X,Z))return Fault;
    AActor* Actor=Find(Id);if(!IsValid(Actor))return Fault;
    FCollisionQueryParams Params(SCENE_QUERY_STAT(MaskyrPlace),false,Actor);
    if(Scene->OverlapBlockingTestByChannel(Position(X,Z),FQuat::Identity,ECC_Pawn,
        FCollisionShape::MakeCapsule(38.0,98.0),Params))return Blocked;
    Actor->SetActorLocation(Position(X,Z),false,nullptr,ETeleportType::TeleportPhysics);
    return Ok;
}
int32_t Maskyr_Visible(int32_t Id,int32_t Visible)
{
    if(!Ready()||(Visible!=0&&Visible!=1))return Fault;
    AActor* Actor=Find(Id);if(!IsValid(Actor))return Fault;
    Actor->SetActorEnableCollision(Visible==1);return Ok;
}
int32_t Maskyr_Line(int32_t Id,int32_t Victim,float X,float Z,float TX,float TZ)
{
    if(!Ready()||!Point(X,Z)||!Point(TX,TZ))return Fault;
    AActor* Source=Find(Id);AActor* Target=Find(Victim);
    if(!Active(Source)||!Active(Target))return Blocked;
    const FVector A=Position(X,Z),B=Position(TX,TZ);
    if(FVector::DistSquared(A,B)<0.01)return Blocked;
    FCollisionQueryParams Params(SCENE_QUERY_STAT(MaskyrLine),false,Source);
    Params.AddIgnoredActor(Target);
    return Scene->LineTraceTestByChannel(A,B,ECC_Visibility,Params)?Blocked:Ok;
}
