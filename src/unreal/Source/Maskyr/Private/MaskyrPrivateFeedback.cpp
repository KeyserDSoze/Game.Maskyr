#include "MaskyrPrivateFeedback.h"

TArray<FMaskyrFeedbackEvent> FMaskyrPrivateFeedback::Between(const FMaskyrPracticeObservation& A,const FMaskyrPracticeObservation& B)
{
    TArray<FMaskyrFeedbackEvent> Events;
    if(A.State!=TEXT("running")||B.State!=TEXT("running")||A.OwnId<=0||A.OwnId!=B.OwnId||
       B.Tick<=A.Tick||A.EquippedMask!=B.EquippedMask)return Events;
    if(B.Score!=A.Score)Events.Add({EMaskyrFeedbackKind::Score,B.Score-A.Score});
    if(A.bAlive!=B.bAlive)Events.Add({B.bAlive?EMaskyrFeedbackKind::Respawn:EMaskyrFeedbackKind::Down,0});
    if(B.bAlive&&A.bAlive&&A.Cooldowns.Num()==8&&B.Cooldowns.Num()==8)
        for(int32 I=0;I<8&&Events.Num()<4;++I)
            if(B.Cooldowns[I]>A.Cooldowns[I]&&FMaskyrPracticeWire::AbilityAllowed(B.EquippedMask,I+1))
                Events.Add({EMaskyrFeedbackKind::AbilityCooldown,I+1});
    if(B.bPoisoned&&!A.bPoisoned&&Events.Num()<4)Events.Add({EMaskyrFeedbackKind::Poison,0});
    if(B.bSilenced&&!A.bSilenced&&Events.Num()<4)Events.Add({EMaskyrFeedbackKind::Silence,0});
    return Events;
}
