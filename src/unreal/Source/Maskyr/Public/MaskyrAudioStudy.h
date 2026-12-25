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
    // The square's music, then the music and the spoken line of what is happening. Silent without files.
    void PlayCity(const FString& Kind,int32 Since,int32 Line,int32 Now,const FVector& Listener,const FVector& At,bool bItalian);
    void Stop();
    virtual void EndPlay(const EEndPlayReason::Type Reason) override;
private:
    UPROPERTY() TArray<TObjectPtr<USoundBase>> Steps;
    UPROPERTY() TArray<TObjectPtr<USoundBase>> Talk;
    UPROPERTY() TArray<TObjectPtr<USoundBase>> Cues;
    UPROPERTY() TObjectPtr<USoundAttenuation> Attenuation;
    // Wider than footsteps: an event is heard from across its part of the square.
    UPROPERTY() TObjectPtr<USoundAttenuation> Stage;
    TArray<TWeakObjectPtr<UAudioComponent>> Voices,Beds,TalkVoices,CueVoices,SwingVoices;
    TWeakObjectPtr<UAudioComponent> SquareMusic,EventMusic,SaidVoice;
    UPROPERTY() TMap<FString,TObjectPtr<USoundBase>> Library;
    FString EventKind;
    int32 SaidSince=-1,SaidWindow=-1;
    USoundBase* Sound(const FString& Name);
    int32 Sequence=0;
    bool bConfigured=false;
};
