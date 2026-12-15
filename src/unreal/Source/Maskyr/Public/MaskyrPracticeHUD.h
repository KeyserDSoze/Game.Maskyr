#pragma once
#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "MaskyrPracticeHUD.generated.h"

class UTexture2D;

UCLASS()
class MASKYR_API AMaskyrPracticeHUD:public AHUD
{
    GENERATED_BODY()
public:
    virtual void DrawHUD() override;
private:
    UPROPERTY() TArray<TObjectPtr<UTexture2D>> Portraits;
    UTexture2D* Portrait(int32 Appearance);
};
