#pragma once
#include "CoreMinimal.h"

struct FMaskyrClientOptions
{
    int32 Quality=2,FrameLimit=60,Sensitivity=1;
    bool bVSync=true,bHints=true;
    void Normalize()
    {
        if(Quality<0||Quality>3)Quality=2;
        if(FrameLimit!=0&&FrameLimit!=30&&FrameLimit!=60&&FrameLimit!=120)FrameLimit=60;
        Sensitivity=FMath::Clamp(Sensitivity,0,2);
    }
    void CycleFrameLimit(){FrameLimit=FrameLimit==30?60:FrameLimit==60?120:FrameLimit==120?0:30;}
    double MouseScale()const{return Sensitivity==0?.65:Sensitivity==2?1.5:1.;}
    // Percent of the window that is really drawn. The engine's own "High" draws 87 and looks soft.
    float ResolutionScale()const{return Quality==0?67.f:Quality==1?83.f:100.f;}
};

// The eight looks a player can choose, in selection order.
inline const TCHAR* MaskyrLookId(int32 Index)
{
    const TCHAR* Ids[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
    return Ids[Index>=0&&Index<8?Index:0];
}

// The matches that can be played against the computer and with friends, in selection order.
constexpr int32 MaskyrTrainingModeCount=5;
inline const TCHAR* MaskyrTrainingModeId(int32 Index)
{
    const TCHAR* Ids[]={TEXT("deathmatch"),TEXT("contract"),TEXT("wanted"),TEXT("assassinate"),TEXT("manhunt")};
    return Ids[Index>=0&&Index<MaskyrTrainingModeCount?Index:0];
}

 // Local practice defaults only; never authentication, progression or an unlock authority.
struct FMaskyrTrainingPreferences
{
    int32 Choice=0,Palette=6,Difficulty=1,Mode=0; // Mode: see MaskyrTrainingModeId
    void Normalize()
    {
        if(Choice<0||Choice>7)Choice=0;
        if(Palette!=4&&Palette!=6&&Palette!=8)Palette=6;
        if(Difficulty<0||Difficulty>2)Difficulty=1;
        if(Mode<0||Mode>=MaskyrTrainingModeCount)Mode=0;
    }
};
