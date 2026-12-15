#pragma once
#include "CoreMinimal.h"
#include "MaskyrPracticeWire.h"

enum class EMaskyrFeedbackKind:uint8 {Score,AbilityCooldown,Down,Respawn,Poison,Silence};
struct FMaskyrFeedbackEvent
{
    EMaskyrFeedbackKind Kind=EMaskyrFeedbackKind::Score;
    int32 Value=0;
};
class FMaskyrPrivateFeedback
{
public:
    // Only the owning, already validated snapshots. No inferred strike victim or public role cue.
    static TArray<FMaskyrFeedbackEvent> Between(const FMaskyrPracticeObservation& Previous,const FMaskyrPracticeObservation& Current);
};
