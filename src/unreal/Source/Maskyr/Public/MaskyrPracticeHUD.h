#pragma once
#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "MaskyrPracticeHUD.generated.h"

class UTexture2D;
class AMaskyrPracticeView;

UCLASS()
class MASKYR_API AMaskyrPracticeHUD:public AHUD
{
    GENERATED_BODY()
public:
    virtual void DrawHUD() override;
private:
    UPROPERTY() TArray<TObjectPtr<UTexture2D>> Portraits;
    UTexture2D* Portrait(int32 Appearance);
    void DrawCard(float X,float Y,float Width,float Height,float U);
    void DrawHomeTabs(const AMaskyrPracticeView& View,float W,float H);
    // The profile, statistics and history sections of the home screen.
    void DrawRecords(const AMaskyrPracticeView& View,float W,float H);
};
