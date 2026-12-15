#pragma once
#include "CoreMinimal.h"

struct FMaskyrMenuHandoff
{
    FString Match,Ticket,Mode;
    bool bRanked=false;
};
struct FMaskyrMenuState
{
    FString State=TEXT("signed-out"),Character;
    TArray<FString> Characters,Skills,Equipped;
    int32 Level=0;
    int64 Xp=0;
    bool bBusy=false,bError=false,bRankedEnabled=false,bResumeEnabled=false,bDirty=false;
    FString SavedCharacter;
    TArray<FString> SavedSkills;
    TOptional<FMaskyrMenuHandoff> Handoff;
    bool Read(const FString& Json);
    bool Toggle(int32 Code);
    bool Cycle();
    int32 Appearance() const;
    FString SaveCommand() const;
};
