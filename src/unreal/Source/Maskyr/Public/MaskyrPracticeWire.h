#pragma once
#include "CoreMinimal.h"

struct FMaskyrPublicBody
{
    int32 Id=0,Appearance=0;
    FVector2D Position=FVector2D::ZeroVector,Facing=FVector2D(0,1);
    float Speed=0;
    bool bVisible=false;
};

struct FMaskyrPublicSmoke
{
    int32 Id=0,EndsAtMs=0;
    FVector2D Position=FVector2D::ZeroVector;
};
struct FMaskyrPracticeObservation
{
    FString State,Map,Mode,Outcome;
    int32 Tick=0,RemainingMs=480000,OwnId=0,Ack=0,Score=0;
    int32 TargetAppearance=-1,ContractRemainingMs=0,Team=0,Round=0,TeamScore=0,RoundRemainingMs=0;
    bool bAlive=false,bHunter=false,bSilenced=false,bPoisoned=false;
    int32 RevealedId=0,EquippedMask=255;
    TArray<int32> Cooldowns;
    TArray<FMaskyrPublicBody> Bodies;
    TArray<FMaskyrPublicSmoke> Smoke;
};

class FMaskyrPracticeWire
{
public:
    static bool Mode(const FString& Value);
    static bool Ticket(const FString& Value);
    static bool Decode(const FString& Json,const FString& ExpectedMode,
        const FMaskyrPracticeObservation* Previous,int32 HighestSent,FMaskyrPracticeObservation& Out,bool bRanked=false);
    static bool AbilityAllowed(int32 Mask,int32 Code);
    static bool Input(int32& HighestSent,int32 Ack,float X,float Z,bool bStrike,int32 Ability,FString& Out);
};
