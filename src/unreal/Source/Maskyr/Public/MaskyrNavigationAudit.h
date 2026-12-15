#pragma once
#include "CoreMinimal.h"

class UWorld;
// Optional verification of a real authored Recast map; C# route policy unchanged.
class FMaskyrNavigationAudit
{
public:
    static bool ClearSegment(const FVector& A,const FVector& B);
    static bool Audit(UWorld& World,int32& Routes);
};
