#pragma once
#include "CoreMinimal.h"

struct FMaskyrVerticalBody
{
    int32 Id=0,Appearance=0;
    FVector Position=FVector::ZeroVector; // metres in UE axis order X,Y,Z (Z up)
    FVector2D Facing=FVector2D(0,1);
    float Speed=0;
    FString Motion;
    bool bVisible=false,bWindup=false,bStaggered=false;
};
struct FMaskyrVerticalObservation
{
    FString Mode,State;
    int32 Tick=0,RemainingMs=480000,OwnId=0,Ack=0,Score=0,IncomingUntil=0,StunnedUntil=0,TargetAppearance=-1,Round=0;
    bool bAlive=false,bHunter=false,bSocial=false;
    TArray<FMaskyrVerticalBody> Bodies;
};
struct FMaskyrTrainingScore
{
    int32 Slot=0,Appearance=-1,Score=0,Rank=0;
};
struct FMaskyrTrainingResult
{
    TArray<FMaskyrTrainingScore> Rows;
};
// Experimental offline v2 contract; never reinterpret an accepted v1 frame.
class FMaskyrVerticalWire
{
public:
    static bool Decode(const FString& Json,const FString& ExpectedMode,const FMaskyrVerticalObservation* Previous,
        int32 HighestSent,FMaskyrVerticalObservation& Out,int32 CatalogSize=4);
    static bool DecodeTrainingResult(const FString& Json,int32 OwnScore,int32 OwnAppearance,FMaskyrTrainingResult& Out);
    static bool Input(int32& HighestSent,int32 Ack,float X,float Z,bool bRun,const FString& Action,int32 Target,int32 Link,FString& Out);
};
