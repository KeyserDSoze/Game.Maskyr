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
// Loose world object in a solo-training frame; Position is metres (base for resting, centre for carried or flying).
struct FMaskyrVerticalMovable
{
    int32 Id=0,Holder=0;
    FString Kind,State;
    FVector Position=FVector::ZeroVector;
};
struct FMaskyrStairCue
{
    int32 Id=0,Side=1,Until=0;
    FString Kind;
};
// Somebody moving on a wall: from where to where, and how far along in ticks.
struct FMaskyrEdgeMove
{
    int32 Id=0,Tick=0,Ticks=1;
    FString Kind;
    FVector From=FVector::ZeroVector,To=FVector::ZeroVector; // metres, as bodies
};
struct FMaskyrVerticalObservation
{
    FString Mode,State;
    int32 Tick=0,RemainingMs=480000,OwnId=0,Ack=0,Score=0,IncomingUntil=0,StunnedUntil=0,ProtectedUntil=0,TargetAppearance=-1,Round=0,HouseholdHint=0;
    bool bAlive=false,bHunter=false,bSocial=false;
    // Pursuit radar: one of twelve directions (-1 when at hand) and how near, 0 far to 3; band -1 without a target.
    int32 RadarSector=-1,RadarBand=-1;
    TArray<FMaskyrVerticalBody> Bodies;
    TArray<FMaskyrVerticalMovable> Movables;
    TArray<FMaskyrStairCue> StairCues;
    TArray<int32> OpenWindows;
    TArray<int32> OpenDoors;
    TArray<FMaskyrEdgeMove> Moves;
    // What the city is doing and since which tick; empty on an ordinary minute.
    FString City;
    int32 CitySince=0;
    // The line being said (-1 for none) and where, in metres.
    int32 CityLine=-1;
    FVector2D CityAt=FVector2D::ZeroVector;
};
struct FMaskyrTrainingScore
{
    int32 Slot=0,Appearance=-1,Score=0,Rank=0;
    bool bBot=false,bWinner=false;
    // The name a friend signed in with; empty for the computer and for guests.
    FString Name;
};
struct FMaskyrTrainingResult
{
    TArray<FMaskyrTrainingScore> Rows;
    // The seat of this player.
    int32 You=1;
};
// Experimental offline v2 contract; never reinterpret an accepted v1 frame.
class FMaskyrVerticalWire
{
public:
    static bool Decode(const FString& Json,const FString& ExpectedMode,const FMaskyrVerticalObservation* Previous,
        int32 HighestSent,FMaskyrVerticalObservation& Out,int32 CatalogSize=4);
    // bTeams: seats 1-2 and 3-4 win together, as in Manhunt.
    static bool DecodeTrainingResult(const FString& Json,int32 OwnScore,int32 OwnAppearance,FMaskyrTrainingResult& Out,
        bool bTeams=false);
    static bool Input(int32& HighestSent,int32 Ack,float X,float Z,bool bRun,const FString& Action,int32 Target,int32 Link,FString& Out);
};
