#include "MaskyrPracticeHUD.h"
#include "MaskyrPracticeView.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "GameFramework/PlayerController.h"
#include "Internationalization/Internationalization.h"
#include "Internationalization/Culture.h"

namespace
{
    FString Local(const TCHAR* En,const TCHAR* It)
    {return FInternationalization::Get().GetCurrentCulture()->GetTwoLetterISOLanguageName()==TEXT("it")?It:En;}
    const TCHAR* EnNames[]={TEXT("Disguise"),TEXT("Smoke"),TEXT("Decoy"),TEXT("Morph"),TEXT("Reveal"),TEXT("Poison"),TEXT("Silence"),TEXT("Blink")};
    const TCHAR* ItNames[]={TEXT("Travest."),TEXT("Fumo"),TEXT("Esca"),TEXT("Muta"),TEXT("Rivela"),TEXT("Veleno"),TEXT("Silenzio"),TEXT("Scatto")};
    const int32 Duration[]={15000,10000,20000,16000,20000,18000,18000,18000};
}
void AMaskyrPracticeHUD::DrawHUD()
{
    Super::DrawHUD();
    if(!Canvas||!PlayerOwner)return;
    const auto* View=Cast<AMaskyrPracticeView>(PlayerOwner->GetViewTarget());
    if(!View)return;
    const float W=Canvas->ClipX,H=Canvas->ClipY;
    if(W<320||H<200)return;
    const float S=FMath::Clamp(W/1000.f,.65f,1.3f);
    const FLinearColor Ink(.03f,.025f,.02f,.85f),Gold(.78f,.59f,.31f,1);
    DrawRect(Ink,12,10,W-24,36*S);
    DrawText(View->DisplayStatus(),FLinearColor::White,20,16,nullptr,S,false);
    const auto* Frame=View->DisplayFrame();
    if(!Frame||Frame->OwnId==0||Frame->State!=TEXT("running")||Frame->Cooldowns.Num()!=8)return;
    const float Gap=4*S,CardW=FMath::Min(115*S,(W-24-Gap*7)/8),CardH=48*S;
    const float Start=(W-(8*CardW+7*Gap))*.5f,Y=H-CardH-12;
    for(int32 I=0;I<8;++I)
    {
        const float X=Start+I*(CardW+Gap);
        const int32 Ms=Frame->Cooldowns[I];
        const bool Ready=Ms==0&&Frame->bAlive;
        DrawRect(Ink,X,Y,CardW,CardH);
        DrawRect(Ready?Gold:FLinearColor(.35f,.35f,.35f,1),X,Y,CardW,2*S);
        const FString Name=Local(EnNames[I],ItNames[I]);
        DrawText(FString::Printf(TEXT("%d %s"),I+1,*Name),FLinearColor::White,X+4*S,Y+5*S,nullptr,S*.78f,false);
        DrawText(Ms==0?Local(TEXT("Ready"),TEXT("Pronto")):FString::Printf(TEXT("%.1fs"),Ms/1000.f),
            Ready?Gold:FLinearColor::White,X+4*S,Y+21*S,nullptr,S*.8f,false);
        DrawRect(Gold,X+2*S,Y+CardH-5*S,(CardW-4*S)*(1.f-FMath::Clamp(Ms/static_cast<float>(Duration[I]),0.f,1.f)),2*S);
    }
    FString Effect;
    if(!Frame->bAlive)Effect=Local(TEXT("Waiting for respawn"),TEXT("In attesa di rinascita"));
    else
    {
        if(Frame->bPoisoned)Effect=Local(TEXT("Poisoned"),TEXT("Avvelenato"));
        if(Frame->bSilenced)Effect+=(Effect.IsEmpty()?TEXT(""):TEXT(" | "))+Local(TEXT("Silenced"),TEXT("Silenziato"));
    }
    if(!Effect.IsEmpty())
    {
        DrawRect(Ink,12,Y-28*S,W-24,24*S);
        DrawText(Effect,Gold,20,Y-26*S,nullptr,S,false);
    }
}
