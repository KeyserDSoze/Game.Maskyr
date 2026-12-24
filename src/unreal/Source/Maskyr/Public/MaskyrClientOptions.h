#pragma once
#include "CoreMinimal.h"

struct FMaskyrClientOptions
{
    int32 Quality=2,FrameLimit=60,Sensitivity=1;
    bool bVSync=true,bHints=true;
    void Normalize()
    {
        if(Quality<0||Quality>2)Quality=2;
        if(FrameLimit!=0&&FrameLimit!=30&&FrameLimit!=60&&FrameLimit!=120)FrameLimit=60;
        Sensitivity=FMath::Clamp(Sensitivity,0,2);
    }
    void CycleFrameLimit(){FrameLimit=FrameLimit==30?60:FrameLimit==60?120:FrameLimit==120?0:30;}
    double MouseScale()const{return Sensitivity==0?.65:Sensitivity==2?1.5:1.;}
};

 // Local practice defaults only; never authentication, progression or an unlock authority.
struct FMaskyrTrainingPreferences
{
    int32 Choice=0,Palette=6,Difficulty=1,Mode=0; // Mode: 0 deathmatch, 1 contract
    void Normalize()
    {
        if(Choice<0||Choice>7)Choice=0;
        if(Palette!=4&&Palette!=6&&Palette!=8)Palette=6;
        if(Difficulty<0||Difficulty>2)Difficulty=1;
        if(Mode<0||Mode>1)Mode=0;
    }
};
