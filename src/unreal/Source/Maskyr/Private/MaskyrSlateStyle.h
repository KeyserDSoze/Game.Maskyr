#pragma once
#include "MaskyrUi.h"
#include "Brushes/SlateRoundedBoxBrush.h"
#include "Styling/CoreStyle.h"
#include "Styling/SlateTypes.h"

// The Slate screens (sign in, friends) in the same plates, buttons and fields as the HUD (#356).
// The styles are kept for the whole run: Slate holds on to their address.
namespace MaskyrUi
{
    inline const FSlateBrush* PlateBrush()
    {
        static const FSlateRoundedBoxBrush Brush(FLinearColor(.008f,.010f,.014f,.93f),14.f,FLinearColor(.82f,.60f,.28f,.35f),1.f);
        return &Brush;
    }
    // White, so the button's own colour is what shows.
    inline const FButtonStyle* ButtonStyle()
    {
        static const FButtonStyle Style=FButtonStyle()
            .SetNormal(FSlateRoundedBoxBrush(FLinearColor(1,1,1,1),8.f))
            .SetHovered(FSlateRoundedBoxBrush(FLinearColor(1.8f,1.8f,1.8f,1),8.f,FLinearColor(.82f,.60f,.28f,1),1.f))
            .SetPressed(FSlateRoundedBoxBrush(FLinearColor(.7f,.7f,.7f,1),8.f))
            .SetDisabled(FSlateRoundedBoxBrush(FLinearColor(.45f,.45f,.45f,1),8.f))
            .SetNormalPadding(FMargin(0))
            .SetPressedPadding(FMargin(0,1,0,0));
        return &Style;
    }
    inline const FEditableTextBoxStyle* FieldStyle()
    {
        static const FEditableTextBoxStyle Style=[]
        {
            FEditableTextBoxStyle Field=FCoreStyle::Get().GetWidgetStyle<FEditableTextBoxStyle>("NormalEditableTextBox");
            const FSlateRoundedBoxBrush Resting(FLinearColor(.030f,.035f,.046f,1),8.f,FLinearColor(1,1,1,.10f),1.f);
            const FSlateRoundedBoxBrush Writing(FLinearColor(.045f,.050f,.064f,1),8.f,FLinearColor(.82f,.60f,.28f,.9f),1.f);
            Field.BackgroundImageNormal=Resting;Field.BackgroundImageReadOnly=Resting;
            Field.BackgroundImageHovered=Writing;Field.BackgroundImageFocused=Writing;
            Field.BackgroundColor=FSlateColor(FLinearColor::White);
            Field.ForegroundColor=FSlateColor(Ivory);Field.FocusedForegroundColor=FSlateColor(Ivory);
            Field.Padding=FMargin(11.f,9.f);
            return Field;
        }();
        return &Style;
    }
}
