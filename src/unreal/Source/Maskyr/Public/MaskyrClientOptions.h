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
