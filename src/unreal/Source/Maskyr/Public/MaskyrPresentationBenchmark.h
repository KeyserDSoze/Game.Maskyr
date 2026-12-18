#pragma once
#include "CoreMinimal.h"

class AMaskyrStudyStage;
class FMaskyrPresentationBenchmark
{
public:
    // Actual mesh instance submission on the game thread, not GPU frame timing.
    static bool Run(AMaskyrStudyStage& Stage,FString& Report);
};
