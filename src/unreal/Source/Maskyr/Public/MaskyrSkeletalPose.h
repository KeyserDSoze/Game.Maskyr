#pragma once
#include "CoreMinimal.h"

enum class EMaskyrSkeletalClip:uint8 {Idle,Walk,Run,Strike,Hit,Down,Respawn,Parry,Climb,Jump,Stun,Count};

// No player/NPC classification, own-only state or hidden role enters this selector.
class FMaskyrSkeletalPose
{
public:
    static EMaskyrSkeletalClip Select(const FString& Motion,float Speed,bool bWindup,bool bStaggered)
    {
        using C=EMaskyrSkeletalClip;
        if(bStaggered)return C::Stun;
        if(bWindup)return C::Strike;
        if(Motion==TEXT("traversing"))return C::Climb;
        if(Motion==TEXT("airborne")||Motion==TEXT("interrupted"))return C::Jump;
        return Speed>=2.2f?C::Run:Speed>=.08f?C::Walk:C::Idle;
    }
    static bool Loops(EMaskyrSkeletalClip Clip)
    {
        using C=EMaskyrSkeletalClip;
        return Clip==C::Idle||Clip==C::Walk||Clip==C::Run||Clip==C::Climb||Clip==C::Stun;
    }
    static float Rate(EMaskyrSkeletalClip Clip,float Speed)
    {
        using C=EMaskyrSkeletalClip;
        if(!FMath::IsFinite(Speed))return 1;
        return Clip==C::Walk?FMath::Clamp(Speed/1.5f,.5f,1.6f):
            Clip==C::Run?FMath::Clamp(Speed/3.2f,.5f,1.6f):1.f;
    }
};
