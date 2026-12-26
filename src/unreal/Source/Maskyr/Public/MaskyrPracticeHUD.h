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
    // The interface's icons and corners, made once for each size they are drawn at.
    UPROPERTY() TMap<uint32,TObjectPtr<UTexture2D>> UiMasks;
    static constexpr int32 PromptPlaces=2;
    FString ShownPrompt[PromptPlaces];
    double ShownSince[PromptPlaces]={0,0};
    void WriteText(const FString& Value,float X,float Y,float Scale,float U,const FLinearColor& Color,int32 Tracking=0);
    void DrawPrompts(const AMaskyrPracticeView& View,float W,float H);
    void DrawCard(float X,float Y,float Width,float Height,float U);
    void DrawHomeTabs(const AMaskyrPracticeView& View,float W,float H);
    // The profile, statistics and history sections of the home screen.
    void DrawRecords(const AMaskyrPracticeView& View,float W,float H);
};
