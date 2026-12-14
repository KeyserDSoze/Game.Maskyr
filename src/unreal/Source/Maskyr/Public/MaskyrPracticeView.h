#pragma once
#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "GameFramework/GameModeBase.h"
#include "MaskyrPracticeWire.h"
#include "MaskyrPracticeView.generated.h"

class IWebSocket;
class UCameraComponent;
class UStaticMesh;

// Development-only native practice client. Never supplies authority or collision.
UCLASS()
class MASKYR_API AMaskyrPracticeView:public AActor
{
    GENERATED_BODY()
public:
    AMaskyrPracticeView();
    virtual void BeginPlay() override;
    virtual void Tick(float DeltaSeconds) override;
    virtual void EndPlay(const EEndPlayReason::Type Reason) override;
private:
    struct FVisual
    {
        TWeakObjectPtr<AActor> Actor;
        FVector Start=FVector::ZeroVector,Target=FVector::ZeroVector;
        FQuat StartRotation=FQuat::Identity,TargetRotation=FQuat::Identity;
        float Elapsed=0,Duration=0;
        bool bVisible=false;
        int32 Appearance=-1;
    };
    UPROPERTY() TObjectPtr<UCameraComponent> Camera;
    UPROPERTY() TObjectPtr<UStaticMesh> Mesh;
    TSharedPtr<IWebSocket> Socket;
    TMap<int32,FVisual> Visuals;
    TArray<TWeakObjectPtr<AActor>> Environment;
    TOptional<FMaskyrPracticeObservation> Latest;
    FString Ticket,Mode,Status;
    FString BuiltMap;
    double LastReceive=0,NextInput=0,ConnectedAt=0;
    int32 HighestSent=0,PendingAbility=0;
    bool bPendingStrike=false,bFailed=false,bConnected=false,bTerminal=false;
    void OnConnected();
    void OnMessage(const FString& Message);
    void OnError(const FString& Error);
    void OnClosed(int32 Code,const FString& Reason,bool bClean);
    void Fail();
    bool Apply(const FMaskyrPracticeObservation& Frame);
    void BuildMap(const FString& Map);
    AActor* Box(const FVector& Position,const FVector& Size);
    void Freeze();
    void Clear();
};

UCLASS()
class MASKYR_API AMaskyrPracticeGameMode:public AGameModeBase
{
    GENERATED_BODY()
public:
    AMaskyrPracticeGameMode();
    virtual void StartPlay() override;
};
