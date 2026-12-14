#pragma once
#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "MaskyrPracticeHUD.generated.h"

UCLASS()
class MASKYR_API AMaskyrPracticeHUD:public AHUD
{
    GENERATED_BODY()
public:
    virtual void DrawHUD() override;
};
