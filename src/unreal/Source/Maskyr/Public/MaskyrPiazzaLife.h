#pragma once
#include "CoreMinimal.h"
#include "MaskyrPiazzaBirds.h"

class AMaskyrStudyStage;
struct FMaskyrVerticalObservation;

// Presentation only. The flock never participates in collision or match rules.
struct FMaskyrPiazzaLife
{
    void Reset(){bReady=false;}
    void Draw(AMaskyrStudyStage& Stage,const FMaskyrVerticalObservation& Frame,const FVector& View,double Dt,double Now);
private:
    std::array<MaskyrPiazzaBirds::Bird,MaskyrPiazzaBirds::Anchors.size()> Birds{};
    bool bReady=false;
};
