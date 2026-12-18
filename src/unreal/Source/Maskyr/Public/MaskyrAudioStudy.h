#pragma once
#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "MaskyrAudioStudy.generated.h"

class UAudioComponent;
class USoundBase;
class USoundAttenuation;

struct FMaskyrStepCadence
{
    double Distance=0;
    void Reset(){Distance=0;}
    bool Advance(double Centimetres);
};
struct FMaskyrStepRequest {int32 Id=0;FVector Position=FVector::ZeroVector;};
class FMaskyrAudioStudy
{
public:
    static void Select(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests,int32 Limit);
    static void SelectConversation(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests,int32 Limit);
};

// Presentation only: all candidates originate from observed rendered distance.
UCLASS()
class MASKYR_API AMaskyrAudioScene:public AActor
{
    GENERATED_BODY()
public:
    void Configure(bool bCourtyard,bool bSocial=false);
    void PlaySteps(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests);
    void PlayConversations(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests);
    void PlayOwnCue(int32 Index);
    void PlaySwings(const FVector& Listener,TArray<FMaskyrStepRequest>& Requests);
    void Stop();
    virtual void EndPlay(const EEndPlayReason::Type Reason) override;
private:
    UPROPERTY() TArray<TObjectPtr<USoundBase>> Steps;
    UPROPERTY() TArray<TObjectPtr<USoundBase>> Talk;
    UPROPERTY() TArray<TObjectPtr<USoundBase>> Cues;
    UPROPERTY() TObjectPtr<USoundAttenuation> Attenuation;
    TArray<TWeakObjectPtr<UAudioComponent>> Voices,Beds,TalkVoices,CueVoices,SwingVoices;
    int32 Sequence=0;
    bool bConfigured=false;
};
