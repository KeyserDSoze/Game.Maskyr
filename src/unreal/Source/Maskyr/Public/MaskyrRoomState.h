#pragma once
#include "CoreMinimal.h"

struct FMaskyrRoomMember
{
    FString Name,Character;
    bool bHost=false,bYou=false;
};
// The room a host shares with friends, as the game server describes it to one of its members.
struct FMaskyrRoomState
{
    FString Code,Mode,Difficulty,MatchId;
    int32 Palette=0;
    bool bPlaying=false,bHost=false;
    TArray<FMaskyrRoomMember> Members;
    const FMaskyrRoomMember* Own() const
    {return Members.FindByPredicate([](const FMaskyrRoomMember& M){return M.bYou;});}
    static bool Read(const FString& Json,FMaskyrRoomState& Out);
    // The answer to creating or joining: the code to share and the secret that is this seat.
    static bool ReadTicket(const FString& Json,FString& OutCode,FString& OutTicket);
};
