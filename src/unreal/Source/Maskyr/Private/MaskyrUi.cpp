#include "MaskyrUi.h"
#include "CanvasItem.h"
#include "Engine/Canvas.h"
#include "Engine/Texture2D.h"
#include "Fonts/CompositeFont.h"
#include "Fonts/FontMeasure.h"
#include "Framework/Application/SlateApplication.h"
#include "HAL/FileManager.h"
#include "Misc/Paths.h"
#include "Rendering/SlateRenderer.h"
#include "Styling/CoreStyle.h"
#include "TextureResource.h"

namespace
{
    TSharedPtr<const FCompositeFont> TitleFont()
    {
        static TSharedPtr<const FCompositeFont> Loaded;
        static bool bTried=false;
        if(!bTried)
        {
            bTried=true;
            const FString Path=FPaths::ProjectContentDir()/TEXT("Maskyr/Fonts/Cinzel-Bold.ttf");
            if(IFileManager::Get().FileExists(*Path))
                Loaded=MakeShared<FCompositeFont>(NAME_None,Path,EFontHinting::Default,EFontLoadingPolicy::LazyLoad);
        }
        return Loaded;
    }
}

FSlateFontInfo MaskyrUi::Font(Face Which,float Points,int32 Tracking)
{
    const int32 Size=FMath::Max(7,FMath::RoundToInt32(Points));
    const TSharedPtr<const FCompositeFont> Title=Which==Face::Title?TitleFont():nullptr;
    FSlateFontInfo Info=Title.IsValid()?FSlateFontInfo(Title,Size):
        FCoreStyle::GetDefaultFontStyle(FName(Which==Face::Light?TEXT("Light"):Which==Face::Regular?TEXT("Regular"):TEXT("Bold")),Size);
    Info.LetterSpacing=Tracking;
    return Info;
}

FVector2D MaskyrUi::Measure(const FString& Value,const FSlateFontInfo& Info)
{
    if(!FSlateApplication::IsInitialized())return FVector2D(Value.Len()*Info.Size*.75,Info.Size*1.6);
    FVector2D Size=FSlateApplication::Get().GetRenderer()->GetFontMeasureService()->Measure(Value,Info);
    // The measure service leaves the tracking out.
    Size.X+=FMath::Max(0,Value.Len()-1)*Info.LetterSpacing*Info.Size/1000.;
    return Size;
}

void MaskyrUi::Painter::Rect(float X,float Y,float Width,float Height,const FLinearColor& Color) const
{
    if(Width<=0||Height<=0)return;
    FCanvasTileItem Tile(FVector2D(X,Y),FVector2D(Width,Height),Color);
    Tile.BlendMode=SE_BLEND_Translucent;
    Canvas.DrawItem(Tile);
}

UTexture2D* MaskyrUi::Painter::Mask(uint32 Name,int32 Size,TFunctionRef<std::vector<uint8_t>()> Make)
{
    if(const auto* Found=Masks.Find(Name))return Found->Get();
    UTexture2D* Picture=Size>0&&Size<=512?UTexture2D::CreateTransient(Size,Size,PF_B8G8R8A8):nullptr;
    if(!Picture)return nullptr;
    Picture->SRGB=true;Picture->Filter=TF_Bilinear;Picture->AddressX=TA_Clamp;Picture->AddressY=TA_Clamp;Picture->NeverStream=true;
    const std::vector<uint8_t> Alpha=Make();
    FTexture2DMipMap& Mip=Picture->GetPlatformData()->Mips[0];
    uint8* Data=static_cast<uint8*>(Mip.BulkData.Lock(LOCK_READ_WRITE));
    for(int32 I=0;I<Size*Size;++I)
    {
        Data[I*4]=Data[I*4+1]=Data[I*4+2]=255;
        Data[I*4+3]=Alpha[I];
    }
    Mip.BulkData.Unlock();
    Picture->UpdateResource();
    Masks.Add(Name,Picture);
    return Picture;
}

void MaskyrUi::Painter::Corners(UTexture2D* Picture,float X,float Y,float Width,float Height,float Radius,const FLinearColor& Color)
{
    if(!Picture||!Picture->GetResource())return;
    const auto Draw=[&](float Left,float Top,float U0,float V0)
    {
        FCanvasTileItem Tile(FVector2D(Left,Top),Picture->GetResource(),FVector2D(Radius,Radius),
            FVector2D(U0,V0),FVector2D(1-U0,1-V0),Color);
        Tile.BlendMode=SE_BLEND_Translucent;
        Canvas.DrawItem(Tile);
    };
    Draw(X,Y,0,0);Draw(X+Width-Radius,Y,1,0);Draw(X,Y+Height-Radius,0,1);Draw(X+Width-Radius,Y+Height-Radius,1,1);
}

void MaskyrUi::Painter::Panel(float X,float Y,float Width,float Height,float Radius,const FLinearColor& Fill,const FLinearColor& Edge)
{
    // On whole pixels, or the edges blur.
    X=FMath::RoundToFloat(X);Y=FMath::RoundToFloat(Y);Width=FMath::RoundToFloat(Width);Height=FMath::RoundToFloat(Height);
    const int32 R=FMath::Max(0,FMath::Min(FMath::RoundToInt32(Radius),FMath::FloorToInt32(FMath::Min(Width,Height)*.5f)));
    if(Fill.A>0)
    {
        Rect(X+R,Y,Width-2*R,R,Fill);
        Rect(X,Y+R,Width,Height-2*R,Fill);
        Rect(X+R,Y+Height-R,Width-2*R,R,Fill);
        if(R>0)Corners(Mask(0x10000u|R,R,[R]{return Corner(R);}),X,Y,Width,Height,R,Fill);
    }
    if(Edge.A<=0)return;
    const float Line=1.f;
    Rect(X+R,Y,Width-2*R,Line,Edge);
    Rect(X+R,Y+Height-Line,Width-2*R,Line,Edge);
    Rect(X,Y+R,Line,Height-2*R,Edge);
    Rect(X+Width-Line,Y+R,Line,Height-2*R,Edge);
    if(R>0)Corners(Mask(0x20000u|R,R,[R]{return Corner(R,1.25);}),X,Y,Width,Height,R,Edge);
}

void MaskyrUi::Painter::Symbol(Icon Which,float X,float Y,float Size,const FLinearColor& Color)
{
    const int32 Pixels=FMath::Clamp(FMath::RoundToInt32(Size),8,256);
    UTexture2D* Picture=Mask((static_cast<uint32>(Which)+8u)<<16|Pixels,Pixels,[Which,Pixels]{return Render(Which,Pixels);});
    if(!Picture||!Picture->GetResource())return;
    FCanvasTileItem Tile(FVector2D(FMath::RoundToFloat(X),FMath::RoundToFloat(Y)),Picture->GetResource(),FVector2D(Pixels,Pixels),
        FVector2D(0,0),FVector2D(1,1),Color);
    Tile.BlendMode=SE_BLEND_Translucent;
    Canvas.DrawItem(Tile);
}

void MaskyrUi::Painter::Text(const FString& Value,float X,float Y,const FSlateFontInfo& Info,const FLinearColor& Color,bool bShadow) const
{
    FCanvasTextItem Item(FVector2D(FMath::RoundToFloat(X),FMath::RoundToFloat(Y)),FText::FromString(Value),Info,Color);
    if(bShadow)Item.EnableShadow(FLinearColor(0,0,0,.75f*Color.A));
    Item.BlendMode=SE_BLEND_Translucent;
    Canvas.DrawItem(Item);
}

float MaskyrUi::Painter::KeyWidth(const FString& Label,float Height) const
{
    return FMath::Max(Height,static_cast<float>(Measure(Label,Font(Face::Bold,Height*.44f)).X)+Height*.55f);
}

void MaskyrUi::Painter::Key(const FString& Label,float X,float Y,float Height,float Alpha)
{
    const float Width=KeyWidth(Label,Height);
    const FSlateFontInfo Info=Font(Face::Bold,Height*.44f);
    const FVector2D Size=Measure(Label,Info);
    // A raised cap: its side showing below.
    Panel(X,Y+2,Width,Height,Height*.24f,FLinearColor(.16f,.15f,.13f,Alpha));
    Panel(X,Y,Width,Height,Height*.24f,FLinearColor(.84f,.81f,.73f,Alpha));
    Text(Label,X+(Width-Size.X)*.5f,Y+(Height-Size.Y)*.5f,Info,FLinearColor(.012f,.012f,.016f,Alpha),false);
}
