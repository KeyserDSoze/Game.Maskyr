#pragma once
#include "CoreMinimal.h"

struct FMaskyrMenuHandoff
{
    FString Match,Ticket,Mode;
    bool bRanked=false;
};
struct FMaskyrMenuLobby
{
    FString Id,Mode,Invite;
    int32 Members=0;
    bool bOwner=false;
};
struct FMaskyrMenuReceipt
{
    FString Id,Mode,Kind,State,Outcome,Closed,Difficulty;
    int32 Score=0,Xp=0;
    // Matches against the computer only.
    int32 Look=INDEX_NONE,Placement=0,Targets=0,Mistakes=0,Falls=0;
    bool bHasScore=false;
};
struct FMaskyrMenuStatistic
{
    FString Mode,Kind;
    int64 Completed=0,Victories=0,Defeats=0,Draws=0,TotalScore=0,Targets=0,Mistakes=0,Falls=0;
    TOptional<int32> Best;
};
struct FMaskyrMenuState
{
    FString State=TEXT("signed-out"),Character;
    // The account: its name, the last refusal and the grant that names it to the training server.
    FString User,ErrorCode,Grant;
    int64 LevelXp=0;
    TOptional<int64> NextXp;
    TMap<FString,int32> UnlockLevels;
    TArray<FMaskyrMenuStatistic> Statistics;
    TArray<FString> Characters,Skills,Equipped;
    int32 Level=0;
    int64 Xp=0;
    bool bBusy=false,bError=false,bRankedEnabled=false,bResumeEnabled=false,bDirty=false;
    FString SavedCharacter;
    TArray<FString> SavedSkills;
    TOptional<FMaskyrMenuHandoff> Handoff;
    TOptional<FMaskyrMenuLobby> Lobby;
    TOptional<FMaskyrMenuReceipt> Receipt;
    TArray<FMaskyrMenuReceipt> History;
    bool bResultPending=false,bHasRating=false;
    int32 RatingDelta=0,RatingAfter=0;
    static bool InviteCode(const FString& Value);
    bool Read(const FString& Json);
    bool Toggle(int32 Code);
    bool Cycle();
    int32 Appearance() const;
    FString SaveCommand() const;
};
