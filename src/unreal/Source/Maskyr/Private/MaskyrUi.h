#pragma once
#include "CoreMinimal.h"
#include "Fonts/SlateFontInfo.h"
#include "MaskyrUiRaster.h"

class UCanvas;
class UTexture2D;

// One look for the whole interface: the same fonts and colours on the HUD and on the Slate screens, and
// sharp drawing at whatever resolution the screen is (#355, #356).
namespace MaskyrUi
{
    enum class Face:uint8{Light,Regular,Bold,Title};
    // Vector text in points; titles are in Cinzel (Content/Maskyr/Fonts) when it is installed.
    FSlateFontInfo Font(Face Which,float Points,int32 Tracking=0);
    // The room a line takes, tracking included.
    FVector2D Measure(const FString& Value,const FSlateFontInfo& Info);

    inline const FLinearColor Gold(.82f,.60f,.28f),Ivory(.91f,.88f,.80f),Muted(.42f,.45f,.47f),
        Night(.008f,.010f,.014f,.86f),Raised(.030f,.035f,.046f,.92f),Hover(.085f,.095f,.118f,.96f),
        Hairline(.82f,.60f,.28f,.28f),Warm(.30f,.19f,.065f,.97f),WarmHover(.52f,.33f,.10f,1.f);

    // Draws on the HUD's canvas. The masks are kept by the HUD, so they live as long as it does.
    class Painter
    {
    public:
        Painter(UCanvas& InCanvas,TMap<uint32,TObjectPtr<UTexture2D>>& InMasks):Canvas(InCanvas),Masks(InMasks){}
        void Rect(float X,float Y,float Width,float Height,const FLinearColor& Color) const;
        // Rounded, with a hairline round it when Edge can be seen.
        void Panel(float X,float Y,float Width,float Height,float Radius,const FLinearColor& Fill,const FLinearColor& Edge=FLinearColor::Transparent);
        void Symbol(Icon Which,float X,float Y,float Size,const FLinearColor& Color);
        void Text(const FString& Value,float X,float Y,const FSlateFontInfo& Info,const FLinearColor& Color,bool bShadow=true) const;
        // A key as on the keyboard; how wide it came out.
        float KeyWidth(const FString& Label,float Height) const;
        void Key(const FString& Label,float X,float Y,float Height,float Alpha);
    private:
        UTexture2D* Mask(uint32 Name,int32 Size,TFunctionRef<std::vector<uint8_t>()> Make);
        void Corners(UTexture2D* Picture,float X,float Y,float Width,float Height,float Radius,const FLinearColor& Color);
        UCanvas& Canvas;
        TMap<uint32,TObjectPtr<UTexture2D>>& Masks;
    };
}
