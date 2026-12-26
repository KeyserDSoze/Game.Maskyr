#include "MaskyrPracticeHUD.h"
#include "MaskyrPracticeView.h"
#include "MaskyrPursuit.h"
#include "Engine/Canvas.h"
#include "Engine/Texture2D.h"
#include "Engine/Engine.h"
#include "HAL/PlatformTime.h"
#include "MaskyrArtStudy.h"
#include "GameFramework/PlayerController.h"
#include "InputCoreTypes.h"
#include "MaskyrLanguage.h"
#include "MaskyrCityLines.h"
#include "MaskyrUi.h"

namespace
{
    FString Local(const TCHAR* En,const TCHAR* It)
    {return MaskyrLanguage::Pick(En,It);}
    const TCHAR* EnNames[]={TEXT("Disguise"),TEXT("Smoke"),TEXT("Decoy"),TEXT("Morph"),TEXT("Reveal"),TEXT("Poison"),TEXT("Silence"),TEXT("Blink")};
    const TCHAR* ItNames[]={TEXT("Travest."),TEXT("Fumo"),TEXT("Esca"),TEXT("Muta"),TEXT("Rivela"),TEXT("Veleno"),TEXT("Silenzio"),TEXT("Scatto")};
    using MaskyrLanguage::LookName;
    FString ResultLabel(const FMaskyrMenuReceipt& R)
    {
        if(R.State==TEXT("aborted"))return Local(TEXT("Aborted"),TEXT("Interrotta"));
        if(!R.bHasScore)return Local(TEXT("No recorded score"),TEXT("Punteggio non registrato"));
        FString Outcome=R.Outcome==TEXT("Victory")?Local(TEXT("Victory"),TEXT("Vittoria")):
            R.Outcome==TEXT("Defeat")?Local(TEXT("Defeat"),TEXT("Sconfitta")):Local(TEXT("Draw"),TEXT("Pareggio"));
        return FString::Printf(TEXT("%s %d"),*Outcome,R.Score);
    }
    const int32 Duration[]={15000,10000,20000,16000,20000,18000,18000,18000};
    FString KeyName(MaskyrFocus::Press Key)
    {
        using MaskyrFocus::Press;
        switch(Key)
        {
            case Press::Take:return TEXT("X");
            case Press::Pass:return TEXT("V");
            case Press::Jump:return Local(TEXT("SPACE"),TEXT("SPAZIO"));
            case Press::Hang:return TEXT("C");
            case Press::Route:return TEXT("R");
            case Press::Strike:return TEXT("E");
            case Press::Social:return TEXT("G");
            case Press::Parry:return TEXT("F");
            default:return FString();
        }
    }
    FString PromptWords(MaskyrFocus::Say Words)
    {
        using MaskyrFocus::Say;
        switch(Words)
        {
            case Say::OpenDoor:return Local(TEXT("Open the door"),TEXT("Apri la porta"));
            case Say::ShutDoor:return Local(TEXT("Shut the door"),TEXT("Chiudi la porta"));
            case Say::GoThrough:return Local(TEXT("Go through and shut"),TEXT("Passa e richiudi"));
            case Say::OpenHatch:return Local(TEXT("Open the hatch"),TEXT("Apri la botola"));
            case Say::ShutHatch:return Local(TEXT("Shut the hatch"),TEXT("Chiudi la botola"));
            case Say::LockedNight:return Local(TEXT("Locked for the night"),TEXT("Chiuso per la notte"));
            case Say::OpenWindow:return Local(TEXT("Open the window"),TEXT("Apri la finestra"));
            case Say::ShutWindow:return Local(TEXT("Shut the window"),TEXT("Chiudi la finestra"));
            case Say::ClimbOut:return Local(TEXT("Climb out and shut"),TEXT("Esci e richiudi"));
            case Say::LeapOut:return Local(TEXT("Jump out"),TEXT("Salta fuori"));
            case Say::ClimbIn:return Local(TEXT("Climb in"),TEXT("Entra"));
            case Say::ClimbInShut:return Local(TEXT("Climb in and shut"),TEXT("Entra e richiudi"));
            case Say::HangDown:return Local(TEXT("Hang from the edge"),TEXT("Appenditi al bordo"));
            case Say::ClimbUp:return Local(TEXT("Climb"),TEXT("Arrampicati"));
            case Say::LetGo:return Local(TEXT("Let go"),TEXT("Lascia la presa"));
            case Say::KickPulley:return Local(TEXT("Kick the pulley"),TEXT("Calcia la carrucola"));
            case Say::PulleyReturning:return Local(TEXT("The counterweight is coming back"),TEXT("Il contrappeso sta tornando"));
            case Say::PickUp:return Local(TEXT("Pick up"),TEXT("Raccogli"));
            case Say::Drop:return Local(TEXT("Put down"),TEXT("Posa"));
            case Say::Throw:return Local(TEXT("Throw"),TEXT("Lancia"));
            case Say::Sit:return Local(TEXT("Sit down"),TEXT("Siediti"));
            case Say::Lie:return Local(TEXT("Lie down"),TEXT("Stenditi"));
            case Say::GetUp:return Local(TEXT("Get up"),TEXT("Alzati"));
            case Say::AskGuard:return Local(TEXT("Ask to be let in"),TEXT("Chiedi di passare"));
            case Say::AskSteward:return Local(TEXT("Ask for an invitation"),TEXT("Chiedi un invito"));
            case Say::Descend:return Local(TEXT("Drop down"),TEXT("Scendi"));
            case Say::Traverse:return Local(TEXT("Cross"),TEXT("Attraversa"));
            case Say::Strike:return Local(TEXT("Strike"),TEXT("Colpisci"));
            case Say::StrikeAbove:return Local(TEXT("Strike from above"),TEXT("Colpisci dall'alto"));
            case Say::Talk:return Local(TEXT("Walk and talk"),TEXT("Cammina e parla"));
            case Say::Leave:return Local(TEXT("Leave their company"),TEXT("Lascia la compagnia"));
            case Say::Parry:return Local(TEXT("PARRY NOW"),TEXT("PARA ORA"));
            default:return FString();
        }
    }
    // The text of the HUD by its size: headings in the title face, the rest sans.
    MaskyrUi::Face FaceFor(float Scale)
    {return Scale>=1.35f?MaskyrUi::Face::Title:Scale>=1.1f?MaskyrUi::Face::Bold:MaskyrUi::Face::Regular;}
    FSlateFontInfo HudFont(float Scale,float U,int32 Tracking=0){return MaskyrUi::Font(FaceFor(Scale),11.f*Scale*U,Tracking);}
    FVector2D Extent(const FString& Value,float Scale,float U,int32 Tracking=0)
    {return MaskyrUi::Measure(Value,HudFont(Scale,U,Tracking));}
}
void AMaskyrPracticeHUD::WriteText(const FString& Value,float X,float Y,float Scale,float U,const FLinearColor& Color,int32 Tracking)
{
    MaskyrUi::Painter(*Canvas,UiMasks).Text(Value,X,Y,HudFont(Scale,U,Tracking),Color);
}
// What the keys do, hung beside the thing or the person they do it to (#355).
void AMaskyrPracticeHUD::DrawPrompts(const AMaskyrPracticeView& View,float W,float H)
{
    const auto Sizes=FMaskyrPresentation::Layout(W,H);
    const float U=Sizes.Scale,M=Sizes.Margin;
    MaskyrUi::Painter Paint(*Canvas,UiMasks);
    const double Now=FPlatformTime::Seconds();
    int32 Place=0;
    for(const FMaskyrPrompt& Prompt:View.Prompts())
    {
        if(Place>=PromptPlaces)break;
        const int32 Slot=Place++;
        FVector2D At;
        if(!PlayerOwner->ProjectWorldLocationToScreen(Prompt.Anchor,At))continue;
        // A new one fades in.
        FString Signature;
        for(int32 I=0;I<Prompt.Count;++I)Signature+=FString::Printf(TEXT("%d."),static_cast<int32>(Prompt.Rows[I].Words));
        if(Signature!=ShownPrompt[Slot]){ShownPrompt[Slot]=Signature;ShownSince[Slot]=Now;}
        const float Fade=FMath::Clamp(static_cast<float>((Now-ShownSince[Slot])/.12),0.f,1.f);
        const float Row=29*U,Cap=22*U,Picture=19*U,Gap=8*U,Pad=8*U;
        float Keys=0,Longest=0;
        for(int32 I=0;I<Prompt.Count;++I)
        {
            const FString Key=KeyName(Prompt.Rows[I].Key);
            if(!Key.IsEmpty())Keys=FMath::Max(Keys,Paint.KeyWidth(Key,Cap));
            Longest=FMath::Max(Longest,static_cast<float>(Extent(PromptWords(Prompt.Rows[I].Words),I?.95f:1.1f,U).X));
        }
        const bool bUrgent=Prompt.Urgency>0;
        const float Lead=Keys>0?Keys+Gap:0;
        const float Width=Pad+Lead+Picture+Gap+Longest+Pad*1.75f,Height=Pad*2+Row*(Prompt.Count-1)+Cap+(bUrgent?7*U:0);
        // Beside what it belongs to, on the other side when there is no room.
        const float SpotX=static_cast<float>(At.X),SpotY=static_cast<float>(At.Y);
        float X=SpotX+24*U,Y=SpotY-Height*.5f;
        if(X+Width>W-M)X=SpotX-24*U-Width;
        X=FMath::Clamp(X,M,FMath::Max(M,W-M-Width));
        Y=FMath::Clamp(Y,M,FMath::Max(M,H-M-Height));
        if(SpotX>M&&SpotX<W-M&&SpotY>M&&SpotY<H-M)
        {
            // The thing itself is marked, and joined to its prompt.
            const float Edge=X>SpotX?X:X+Width,Dot=10*U;
            Paint.Rect(FMath::Min(SpotX,Edge),SpotY,FMath::Abs(Edge-SpotX),FMath::Max(1.f,U),FLinearColor(.91f,.88f,.80f,.45f*Fade));
            Paint.Panel(SpotX-Dot*.5f,SpotY-Dot*.5f,Dot,Dot,Dot*.5f,FLinearColor(.91f,.88f,.80f,.95f*Fade),FLinearColor(0,0,0,.6f*Fade));
        }
        const FLinearColor Alarm(1.f,.30f,.12f,1.f);
        Paint.Panel(X,Y,Width,Height,10*U,FLinearColor(.006f,.008f,.012f,.82f*Fade),
            bUrgent?Alarm.CopyWithNewOpacity(.9f*Fade):MaskyrUi::Gold.CopyWithNewOpacity(.40f*Fade));
        for(int32 I=0;I<Prompt.Count;++I)
        {
            const float Top=Y+Pad+I*Row,Middle=Top+Cap*.5f;
            const FString Key=KeyName(Prompt.Rows[I].Key),Words=PromptWords(Prompt.Rows[I].Words);
            if(!Key.IsEmpty())Paint.Key(Key,X+Pad+(Keys-Paint.KeyWidth(Key,Cap))*.5f,Top,Cap,Fade);
            const FLinearColor Tint=bUrgent?Alarm:I==0?MaskyrUi::Gold:MaskyrUi::Ivory;
            Paint.Symbol(Prompt.Rows[I].Shows,X+Pad+Lead,Middle-Picture*.5f,Picture,Tint.CopyWithNewOpacity((I?.65f:1.f)*Fade));
            const float Scale=I?.95f:1.1f;
            WriteText(Words,X+Pad+Lead+Picture+Gap,Middle-static_cast<float>(Extent(Words,Scale,U).Y)*.5f,Scale,U,
                (bUrgent?Alarm:MaskyrUi::Ivory).CopyWithNewOpacity((I?.82f:1.f)*Fade));
        }
        if(bUrgent)Paint.Rect(X+Pad,Y+Height-7*U,(Width-2*Pad)*FMath::Clamp(Prompt.Urgency,0.f,1.f),3*U,Alarm);
    }
    for(;Place<PromptPlaces;++Place)ShownPrompt[Place].Reset();
}
UTexture2D* AMaskyrPracticeHUD::Portrait(int32 Appearance)
{
    if(Appearance<0||Appearance>=8)return nullptr;
    if(Portraits.IsEmpty())
    {
        const TCHAR* Names[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
        for(const TCHAR* N:Names)
            Portraits.Add(LoadObject<UTexture2D>(nullptr,*FString::Printf(TEXT("/Game/Generated/Materials/PortraitsV2/T_Look_%s.T_Look_%s"),N,N)));
    }
    return Portraits[Appearance].Get();
}
namespace
{
    using MaskyrLanguage::ModeName;
    using MaskyrLanguage::DifficultyName;
    // One line under the title of the play panel, saying what the chosen mode is.
    FString HomeModeSummary(const FString& Mode)
    {
        if(Mode==TEXT("contract"))return Local(TEXT("One target, one hunter | 8 minutes"),TEXT("Un bersaglio, un inseguitore | 8 minuti"));
        if(Mode==TEXT("wanted"))return Local(TEXT("A new target every 30 seconds | 8 minutes"),TEXT("Nuovo bersaglio ogni 30 secondi | 8 minuti"));
        if(Mode==TEXT("assassinate"))return Local(TEXT("No target shown: find your rivals | 8 minutes"),TEXT("Nessun bersaglio indicato: trova i rivali"));
        if(Mode==TEXT("manhunt"))return Local(TEXT("2 against 2, roles swap at half time"),TEXT("2 contro 2, ruoli invertiti a meta"));
        return Local(TEXT("You and 3 rivals | 8 minutes"),TEXT("Tu e 3 rivali | 8 minuti"));
    }
    FString HomeKindName(const FString& Kind)
    {
        if(Kind==TEXT("ranked"))return Local(TEXT("Ranked"),TEXT("Competitiva"));
        if(Kind==TEXT("practice"))return Local(TEXT("Online practice"),TEXT("Allenamento online"));
        // Against the computer or with friends: statistics only.
        return Local(TEXT("Training"),TEXT("Allenamento"));
    }
    FString HomeOutcomeName(const FMaskyrMenuReceipt& R)
    {
        if(R.State==TEXT("aborted"))return Local(TEXT("Aborted"),TEXT("Interrotta"));
        if(R.Outcome==TEXT("Victory"))return Local(TEXT("Victory"),TEXT("Vittoria"));
        if(R.Outcome==TEXT("Defeat"))return Local(TEXT("Defeat"),TEXT("Sconfitta"));
        return R.Outcome==TEXT("Draw")?Local(TEXT("Draw"),TEXT("Pareggio")):FString(TEXT("-"));
    }
}
// A rounded dark panel with a soft shadow, a hairline and a short gold accent.
void AMaskyrPracticeHUD::DrawCard(float X,float Y,float Width,float Height,float U)
{
    MaskyrUi::Painter Paint(*Canvas,UiMasks);
    for(int32 I=3;I>0;--I)
        Paint.Panel(X-I*2*U,Y-I*2*U+5*U,Width+I*4*U,Height+I*4*U,(12+I*2)*U,FLinearColor(0,0,0,.09f));
    Paint.Panel(X,Y,Width,Height,12*U,MaskyrUi::Night,MaskyrUi::Hairline);
    Paint.Rect(X+18*U,Y,40*U,FMath::Max(2.f,2.5f*U),MaskyrUi::Gold);
}
void AMaskyrPracticeHUD::DrawHomeTabs(const AMaskyrPracticeView& View,float W,float H)
{
    const FLinearColor Gold(.78f,.59f,.31f,1),Ivory(.93f,.89f,.81f);
    const float U=FMaskyrPresentation::Layout(W,H).Scale;
    const auto Tabs=FMaskyrPresentation::HomeTabs(W,H,View.IsGuest());
    float MouseX=0,MouseY=0;
    const int32 Over=PlayerOwner->GetMousePosition(MouseX,MouseY)?Tabs.IndexAt(MouseX,MouseY):INDEX_NONE;
    for(int32 I=0;I<Tabs.Count;++I)
    {
        const auto& R=Tabs.Rect[I];
        const bool bHere=Tabs.Tab[I]==View.HomeTab(),bHover=Over==I;
        MaskyrUi::Painter Paint(*Canvas,UiMasks);
        Paint.Panel(R.X,R.Y,R.Width,R.Height,9*U,bHere?MaskyrUi::Warm:bHover?MaskyrUi::Hover:MaskyrUi::Night,
            bHover?MaskyrUi::Gold:MaskyrUi::Hairline);
        if(bHere)Paint.Rect(R.X+R.Width*.32f,R.Y+R.Height-3*U,R.Width*.36f,3*U,MaskyrUi::Gold);
        FString Caption;
        switch(Tabs.Tab[I])
        {
            case EMaskyrHomeTab::Play:Caption=Local(TEXT("PLAY"),TEXT("GIOCA"));break;
            case EMaskyrHomeTab::Profile:Caption=Local(TEXT("PROFILE"),TEXT("PROFILO"));break;
            case EMaskyrHomeTab::Statistics:Caption=Local(TEXT("STATISTICS"),TEXT("STATISTICHE"));break;
            case EMaskyrHomeTab::History:Caption=Local(TEXT("HISTORY"),TEXT("CRONOLOGIA"));break;
            case EMaskyrHomeTab::Settings:Caption=Local(TEXT("SETTINGS"),TEXT("IMPOSTAZIONI"));break;
            case EMaskyrHomeTab::Account:Caption=View.IsGuest()?Local(TEXT("SIGN IN"),TEXT("ACCEDI")):Local(TEXT("SIGN OUT"),TEXT("DISCONNETTI"));break;
        }
        const float Scale=Extent(Caption,.82f,U,60).X>R.Width-10*U?.66f:.82f;
        const FVector2D T=Extent(Caption,Scale,U,60);
        WriteText(Caption,R.X+(R.Width-T.X)*.5f,R.Y+(R.Height-T.Y)*.5f,Scale,U,bHere||bHover?Ivory:Gold,60);
    }
}
void AMaskyrPracticeHUD::DrawRecords(const AMaskyrPracticeView& View,float W,float H)
{
    const FLinearColor Gold(.78f,.59f,.31f,1),Ivory(.93f,.89f,.81f),Muted(.65f,.68f,.65f);
    const float U=FMaskyrPresentation::Layout(W,H).Scale;
    const auto Panel=FMaskyrPresentation::HomePanel(W,H);
    const auto& M=View.MenuView();
    const float X=Panel.X+20*U,Inner=Panel.Width-40*U;
    DrawCard(Panel.X,Panel.Y,Panel.Width,Panel.Height,U);
    float Y=Panel.Y+18*U;
    const auto Write=[&](const FString& Value,float Left,float Scale,const FLinearColor& Tone)
    {WriteText(Value,Left,Y,Scale,U,Tone);};
    if(View.HomeTab()==EMaskyrHomeTab::Profile)
    {
        Write(M.User,X,1.8f,Gold);Y+=44*U;
        Write(FString::Printf(TEXT("%s %d"),*Local(TEXT("Level"),TEXT("Livello")),M.Level),X,1.2f,Ivory);Y+=28*U;
        // Experience toward the next level.
        const float Bar=FMath::Min(Inner,420*U);
        const bool bMaximum=!M.NextXp.IsSet();
        const float Filled=bMaximum?1.f:FMath::Clamp(static_cast<float>(M.Xp-M.LevelXp)/
            static_cast<float>(FMath::Max<int64>(1,M.NextXp.GetValue()-M.LevelXp)),0.f,1.f);
        MaskyrUi::Painter Paint(*Canvas,UiMasks);
        Paint.Panel(X,Y,Bar,10*U,5*U,MaskyrUi::Raised);
        if(Filled>0)Paint.Panel(X,Y,FMath::Max(10*U,Bar*Filled),10*U,5*U,MaskyrUi::Gold);
        Y+=16*U;
        Write(bMaximum?FString::Printf(TEXT("XP %lld | %s"),static_cast<long long>(M.Xp),*Local(TEXT("highest level"),TEXT("livello massimo"))):
            FString::Printf(TEXT("XP %lld / %lld"),static_cast<long long>(M.Xp),static_cast<long long>(M.NextXp.GetValue())),X,.85f,Muted);
        Y+=34*U;
        Write(Local(TEXT("CHARACTERS"),TEXT("PERSONAGGI")),X,1.f,Gold);Y+=28*U;
        const TCHAR* Ids[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
        const float Top=Y,Column=Inner*.5f;
        for(int32 I=0;I<8;++I)
        {
            const float Left=X+(I/4)*Column;Y=Top+(I%4)*48*U;
            if(auto* Face=Portrait(I))DrawTexture(Face,Left,Y,34*U,42*U,0,0,1,1,FLinearColor::White);
            Write(LookName(I),Left+44*U,1.f,Ivory);
            const int32* Needed=M.UnlockLevels.Find(Ids[I]);
            const FString Availability=!Needed?Local(TEXT("Always available"),TEXT("Sempre disponibile")):
                FString::Printf(TEXT("%s %d"),M.Level>=*Needed?*Local(TEXT("Unlocked at level"),TEXT("Sbloccato al livello")):
                    *Local(TEXT("Unlocks at level"),TEXT("Si sblocca al livello")),*Needed);
            Y+=21*U;Write(Availability,Left+44*U,.75f,!Needed||M.Level>=*Needed?Muted:Gold);
        }
        Y=Top+4*48*U+10*U;
        int64 Played=0,Won=0;
        for(const auto& Row:M.Statistics){Played+=Row.Completed;Won+=Row.Victories;}
        Write(FString::Printf(TEXT("%s %lld | %s %lld"),*Local(TEXT("Matches played:"),TEXT("Partite giocate:")),static_cast<long long>(Played),
            *Local(TEXT("Victories:"),TEXT("Vittorie:")),static_cast<long long>(Won)),X,1.f,Ivory);Y+=28*U;
        Write(Local(TEXT("Every character is playable for now."),TEXT("Per ora puoi giocare con tutti i personaggi.")),X,.8f,Muted);Y+=20*U;
        Write(Local(TEXT("XP comes from ranked matches; training, alone or with friends, counts for statistics."),
            TEXT("L'XP arriva dalle competitive; l'allenamento, anche con amici, conta per le statistiche.")),X,.8f,Muted);
        return;
    }
    if(View.HomeTab()==EMaskyrHomeTab::Statistics)
    {
        Write(Local(TEXT("STATISTICS"),TEXT("STATISTICHE")),X,1.6f,Gold);Y+=44*U;
        if(M.Statistics.IsEmpty())
        {Write(Local(TEXT("Nothing yet. Play a match!"),TEXT("Ancora nessuna partita. Giocane una!")),X,1.f,Ivory);return;}
        const float Edges[]={0.f,.34f,.43f,.52f,.62f,.72f,.82f,.91f};
        const FString Heads[]={Local(TEXT("Match"),TEXT("Partita")),Local(TEXT("Played"),TEXT("Giocate")),
            Local(TEXT("Wins"),TEXT("Vinte")),Local(TEXT("Best"),TEXT("Migliore")),Local(TEXT("Average"),TEXT("Media")),
            Local(TEXT("Targets"),TEXT("Bersagli")),Local(TEXT("Mistakes"),TEXT("Errori")),Local(TEXT("Falls"),TEXT("Cadute"))};
        for(int32 I=0;I<8;++I)Write(Heads[I],X+Edges[I]*Inner,.8f,Muted);
        Y+=24*U;
        const auto Row=[&](const FString& Name,const FMaskyrMenuStatistic& S,const FLinearColor& Tone)
        {
            const int64 Average=S.Completed>0?S.TotalScore/S.Completed:0;
            const FString Cells[]={Name,FString::Printf(TEXT("%lld"),static_cast<long long>(S.Completed)),
                FString::Printf(TEXT("%lld"),static_cast<long long>(S.Victories)),
                S.Best.IsSet()?FString::FromInt(S.Best.GetValue()):FString(TEXT("-")),
                FString::Printf(TEXT("%lld"),static_cast<long long>(Average)),
                FString::Printf(TEXT("%lld"),static_cast<long long>(S.Targets)),
                FString::Printf(TEXT("%lld"),static_cast<long long>(S.Mistakes)),
                FString::Printf(TEXT("%lld"),static_cast<long long>(S.Falls))};
            for(int32 I=0;I<8;++I)Write(Cells[I],X+Edges[I]*Inner,.85f,Tone);
            Y+=26*U;
        };
        FMaskyrMenuStatistic Total;
        for(const auto& S:M.Statistics)
        {
            Row(HomeKindName(S.Kind)+TEXT(" - ")+ModeName(S.Mode),S,Ivory);
            Total.Completed+=S.Completed;Total.Victories+=S.Victories;Total.TotalScore+=S.TotalScore;
            Total.Targets+=S.Targets;Total.Mistakes+=S.Mistakes;Total.Falls+=S.Falls;
            if(S.Best.IsSet()&&(!Total.Best.IsSet()||S.Best.GetValue()>Total.Best.GetValue()))Total.Best=S.Best;
        }
        DrawRect(Gold,X,Y,Inner,FMath::Max(1.f,U));Y+=8*U;
        Row(Local(TEXT("Total"),TEXT("Totale")),Total,Gold);
        return;
    }
    Write(Local(TEXT("LAST MATCHES"),TEXT("ULTIME PARTITE")),X,1.6f,Gold);Y+=44*U;
    if(M.History.IsEmpty())
    {Write(Local(TEXT("Nothing yet. Play a match!"),TEXT("Ancora nessuna partita. Giocane una!")),X,1.f,Ivory);return;}
    const float Edges[]={0.f,.15f,.45f,.58f,.67f};
    const FString Heads[]={Local(TEXT("Date"),TEXT("Data")),Local(TEXT("Match"),TEXT("Partita")),Local(TEXT("Outcome"),TEXT("Esito")),
        Local(TEXT("Score"),TEXT("Punti")),Local(TEXT("Details"),TEXT("Dettagli"))};
    for(int32 I=0;I<5;++I)Write(Heads[I],X+Edges[I]*Inner,.8f,Muted);
    Y+=24*U;
    // The server keeps universal time.
    const FTimespan Offset=FDateTime::Now()-FDateTime::UtcNow();
    for(const auto& R:M.History)
    {
        if(Y+26*U>Panel.Y+Panel.Height)break;
        FDateTime When;
        const bool bDated=FDateTime::ParseIso8601(*R.Closed,When);
        const FString Place=MaskyrLanguage::Italian()?FString::Printf(TEXT("%d\u00B0"),R.Placement):FString::Printf(TEXT("#%d"),R.Placement);
        const FString Details=R.Look>=0?FString::Printf(TEXT("%s, %s, %s"),*LookName(R.Look),*DifficultyName(R.Difficulty),*Place):
            FString::Printf(TEXT("XP +%d"),R.Xp);
        const FString Cells[]={bDated?(When+Offset).ToString(TEXT("%d/%m %H:%M")):FString(TEXT("-")),
            HomeKindName(R.Kind)+TEXT(" - ")+ModeName(R.Mode),HomeOutcomeName(R),
            R.bHasScore?FString::FromInt(R.Score):FString(TEXT("-")),Details};
        for(int32 I=0;I<5;++I)Write(Cells[I],X+Edges[I]*Inner,.85f,R.Outcome==TEXT("Victory")?Gold:Ivory);
        Y+=26*U;
    }
}
void AMaskyrPracticeHUD::DrawHUD()
{
    Super::DrawHUD();
    if(!Canvas||!PlayerOwner)return;
    const auto* View=Cast<AMaskyrPracticeView>(PlayerOwner->GetViewTarget());
    // The sign-in form draws the start screen.
    if(!View||View->IsOverview()||View->IsStartScreen())return;
    const float W=Canvas->ClipX,H=Canvas->ClipY;
    if(W<320||H<200)return;
    const float S=FMath::Clamp(W/1000.f,.65f,1.3f);
    const FLinearColor Ink(.03f,.025f,.02f,.85f),Gold(.78f,.59f,.31f,1);
    const bool bHome=View->IsHome();
    if((View->IsNativeGame()&&!View->HasMainMenu())||View->IsVerticalStudy()||bHome)
    {
        const auto L=FMaskyrPresentation::Layout(W,H);const float U=L.Scale,M=L.Margin,P=L.PanelWidth;
        const FLinearColor Ivory(.93f,.89f,.81f),Muted(.65f,.68f,.65f);
        MaskyrUi::Painter Paint(*Canvas,UiMasks);
        auto Text=[&](const FString& T,float X,float Y,float Scale,FLinearColor C)
        {WriteText(T,X,Y,Scale,U,C);};
        auto Center=[&](const FString& T,float Y,float Scale,FLinearColor C)
        {Text(T,(W-static_cast<float>(Extent(T,Scale,U).X))*.5f,Y,Scale,C);};
        auto Card=[&](float X,float Y,float Width,float Height){DrawCard(X,Y,Width,Height,U);};
        // A line of news on a plate of its own, so it reads against a sunlit wall.
        auto Plate=[&](const FString& T,float Y,float Scale,FLinearColor C)
        {
            const FVector2D Room=Extent(T,Scale,U);
            Paint.Panel((W-Room.X)*.5f-14*U,Y-6*U,Room.X+28*U,Room.Y+12*U,9*U,MaskyrUi::Night.CopyWithNewOpacity(.80f*C.A),
                MaskyrUi::Hairline.CopyWithNewOpacity(.28f*C.A));
            Center(T,Y,Scale,C);
        };
        const auto GameMenu=FMaskyrPresentation::GameMenu(W,H);
        float MouseX=0,MouseY=0;
        const bool bMouse=PlayerOwner->GetMousePosition(MouseX,MouseY);
        const auto HoverAction=bMouse?(View->IsOptionsOpen()?GameMenu.OptionsActionAt(MouseX,MouseY):GameMenu.MainActionAt(MouseX,MouseY)):
            EMaskyrGameMenuAction::None;
        // A button with the key that also presses it, small, at its end.
        auto Button=[&](const FMaskyrMenuRect& R,EMaskyrGameMenuAction Action,const FString& Label,float Scale=1.f,bool bPrimary=false,
            const FString& Shortcut=FString())
        {
            const bool bHover=HoverAction==Action;
            Paint.Panel(R.X,R.Y,R.Width,R.Height,8*U,bPrimary?(bHover?MaskyrUi::WarmHover:MaskyrUi::Warm):
                (bHover?MaskyrUi::Hover:MaskyrUi::Raised),bHover?MaskyrUi::Gold:MaskyrUi::Hairline);
            const float Cap=FMath::Min(20*U,R.Height-8*U);
            const float Taken=Shortcut.IsEmpty()?0.f:Paint.KeyWidth(Shortcut,Cap)+8*U;
            // Long captions shrink to what the button holds.
            const float Fit=FMath::Min(1.f,(R.Width-2*FMath::Max(Taken,6*U))/FMath::Max(1.f,static_cast<float>(Extent(Label,Scale,U).X)));
            const float Used=Scale*FMath::Max(.6f,Fit);
            const FVector2D T=Extent(Label,Used,U);
            Text(Label,R.X+(R.Width-T.X)*.5f,R.Y+(R.Height-T.Y)*.5f,Used,bHover||bPrimary?Ivory:Gold);
            if(Taken>0)Paint.Key(Shortcut,R.X+R.Width-Taken,R.Y+(R.Height-Cap)*.5f-1,Cap,bHover?1.f:.72f);
        };
        if(bHome)DrawHomeTabs(*View,W,H);
        if((View->IsGameMenu()||bHome)&&View->IsOptionsOpen())
        {
            const auto& O=View->ClientOptions();
            const float X=GameMenu.PanelX,Y=GameMenu.PanelY,Width=GameMenu.OptionsWidth;
            Card(X,Y,Width,GameMenu.OptionsHeight);
            Text(Local(TEXT("OPTIONS"),TEXT("IMPOSTAZIONI")),X+20*U,Y+18*U,1.6f,Gold);
            const TCHAR* EnQuality[]={TEXT("Low"),TEXT("Medium"),TEXT("High"),TEXT("Epic")};
            const TCHAR* ItQuality[]={TEXT("Bassa"),TEXT("Media"),TEXT("Alta"),TEXT("Epica")};
            const TCHAR* EnMouse[]={TEXT("Low"),TEXT("Normal"),TEXT("High")};
            const TCHAR* ItMouse[]={TEXT("Bassa"),TEXT("Normale"),TEXT("Alta")};
            Button(GameMenu.Quality,EMaskyrGameMenuAction::Quality,
                FString::Printf(TEXT("%s: %s"),*Local(TEXT("Quality"),TEXT("Qualit\u00E0")),*Local(EnQuality[O.Quality],ItQuality[O.Quality])),.9f,false,TEXT("1-4"));
            Button(GameMenu.FrameLimit,EMaskyrGameMenuAction::FrameLimit,
                FString::Printf(TEXT("FPS: %s"),*(O.FrameLimit?FString::FromInt(O.FrameLimit):Local(TEXT("Unlimited"),TEXT("Illimitati")))),.9f,false,TEXT("F"));
            Button(GameMenu.VSync,EMaskyrGameMenuAction::VSync,
                FString::Printf(TEXT("VSync: %s"),O.bVSync?TEXT("ON"):TEXT("OFF")),.9f,false,TEXT("V"));
            Button(GameMenu.Sensitivity,EMaskyrGameMenuAction::Sensitivity,
                FString::Printf(TEXT("%s: %s"),*Local(TEXT("Mouse sensitivity"),TEXT("Sensibilit\u00E0 mouse")),*Local(EnMouse[O.Sensitivity],ItMouse[O.Sensitivity])),.9f,false,TEXT("M"));
            Button(GameMenu.Hints,EMaskyrGameMenuAction::Hints,
                FString::Printf(TEXT("%s: %s"),*Local(TEXT("Control legend"),TEXT("Legenda comandi")),O.bHints?TEXT("ON"):TEXT("OFF")),.9f,false,TEXT("H"));
            Button(GameMenu.Language,EMaskyrGameMenuAction::Language,
                Local(TEXT("Language: English"),TEXT("Lingua: Italiano")),.9f,false,TEXT("L"));
            Button(GameMenu.CloseOptions,EMaskyrGameMenuAction::CloseOptions,
                Local(TEXT("BACK"),TEXT("INDIETRO")),.95f,true,TEXT("ESC"));
            Text(Local(TEXT("Changes saved automatically"),TEXT("Modifiche salvate automaticamente")),X+20*U,Y+338*U,.72f,Muted);
            return;
        }
        if(bHome&&View->HomeTab()!=EMaskyrHomeTab::Play){DrawRecords(*View,W,H);return;}
        if(View->IsGameMenu()||bHome)
        {
            const float X=GameMenu.PanelX,Y=GameMenu.PanelY,Width=GameMenu.PanelWidth;
            Card(X,Y,Width,GameMenu.PanelHeight);
            WriteText(TEXT("MASKYR"),X+20*U,Y+20*U,2.7f,U,Gold,180);
            WriteText(TEXT("PIAZZA DEL PAVONE"),X+21*U,Y+76*U,.8f,U,Muted,260);
            if(bHome)Text(View->IsGuest()?Local(TEXT("Guest: results are not saved"),TEXT("Ospite: i risultati non vengono salvati")):
                FString::Printf(TEXT("%s | %s %d"),*View->MenuView().User,*Local(TEXT("Level"),TEXT("Livello")),View->MenuView().Level),
                X+20*U,Y+100*U,.72f,Gold);
            const FMaskyrRoomState* Room=View->FriendsRoom();
            const FString ModeId=MaskyrTrainingModeId(View->TrainingModeValue());
            Text(View->InRoom()?Local(TEXT("WITH FRIENDS"),TEXT("CON AMICI")):Local(TEXT("TRAINING"),TEXT("ALLENAMENTO")),
                X+20*U,Y+122*U,1.4f,Ivory);
            Text(View->InRoom()&&!(Room&&Room->bHost)?
                Local(TEXT("The host chooses mode and difficulty"),TEXT("Modalita e difficolta: decide il capo stanza")):
                HomeModeSummary(ModeId),X+20*U,Y+155*U,.9f,Muted);
            Text(Local(TEXT("Choose your character"),TEXT("Scegli il personaggio")),X+20*U,Y+186*U,.72f,Muted);
            Button(GameMenu.PreviousCharacter,EMaskyrGameMenuAction::PreviousCharacter,TEXT("<"),1.2f);
            Button(GameMenu.NextCharacter,EMaskyrGameMenuAction::NextCharacter,TEXT(">"),1.2f);
            const FString Name=LookName(View->TrainingChoiceValue());
            Text(Name,X+(Width-static_cast<float>(Extent(Name,1.35f,U).X))*.5f,Y+212*U,1.35f,Ivory);
            Button(GameMenu.Palette,EMaskyrGameMenuAction::Palette,
                FString::Printf(TEXT("%s: %d"),*Local(TEXT("Looks"),TEXT("Aspetti")),View->TrainingPaletteValue()),.88f,false,TEXT("P"));
            const TCHAR* EnDifficulty[]={TEXT("Beginner"),TEXT("Standard"),TEXT("Expert")};
            const TCHAR* ItDifficulty[]={TEXT("Principiante"),TEXT("Normale"),TEXT("Esperto")};
            const int32 Difficulty=View->TrainingDifficultyValue();
            Button(GameMenu.Difficulty,EMaskyrGameMenuAction::Difficulty,
                FString::Printf(TEXT("%s: %s"),*Local(TEXT("Difficulty"),TEXT("Difficolt\u00E0")),*Local(EnDifficulty[Difficulty],ItDifficulty[Difficulty])),.88f,false,TEXT("D"));
            Button(GameMenu.Mode,EMaskyrGameMenuAction::Mode,
                FString::Printf(TEXT("%s: %s"),*Local(TEXT("Mode"),TEXT("Modalit\u00E0")),*ModeName(ModeId)),.88f,false,TEXT("M"));
            FString StartCaption=View->IsTrainingBusy()?Local(TEXT("CONNECTING..."),TEXT("CONNESSIONE...")):
                Local(TEXT("START TRAINING"),TEXT("INIZIA ALLENAMENTO"));
            if(View->InRoom())
                StartCaption=Room&&Room->bPlaying?Local(TEXT("MATCH UNDER WAY"),TEXT("PARTITA IN CORSO")):
                    Room&&Room->bHost?Local(TEXT("START WITH FRIENDS"),TEXT("INIZIA CON GLI AMICI")):
                    Local(TEXT("WAITING FOR THE HOST"),TEXT("IN ATTESA DEL CAPO STANZA"));
            Button(GameMenu.Start,EMaskyrGameMenuAction::StartTraining,StartCaption,1.1f,true,Local(TEXT("ENTER"),TEXT("INVIO")));
            Button(GameMenu.Options,EMaskyrGameMenuAction::Options,Local(TEXT("Options"),TEXT("Impostazioni")),.85f,false,TEXT("O"));
            Button(GameMenu.Exit,EMaskyrGameMenuAction::Exit,
                bHome?Local(TEXT("Quit game"),TEXT("Esci dal gioco")):Local(TEXT("Exit"),TEXT("Esci")),.85f,false,bHome?FString():FString(TEXT("ESC")));
            // This line says why a match did not start; bare, it is lost against the sunlit square.
            if(const FString Notice=View->DisplayStatus();!Notice.IsEmpty())Plate(Notice,H-M-22*U,.9f,Ivory);
            return;
        }
        const auto* F=View->VerticalFrame();
        const FString ReturnHint=View->IsRoomMatch()?
            Local(TEXT("ENTER  Back to the room"),TEXT("INVIO  Torna alla stanza")):View->CanRestartTraining()?
            Local(TEXT("ENTER  Return to menu  |  BACKSPACE  Restart"),TEXT("INVIO  Torna al menu  |  BACKSPACE  Ricomincia")):
            Local(TEXT("ENTER  Return to menu"),TEXT("INVIO  Torna al menu"));
        if(!F||(View->IsNativeGame()&&View->TrainingEnded()&&F->State!=TEXT("finished")))
        {
            Center(View->DisplayStatus(),H*.42f,1.15f,Ivory);
            if(View->IsNativeGame()&&View->TrainingEnded())
                Center(ReturnHint,H*.52f,1.f,Muted);
            return;
        }
        // Friends are still arriving.
        if(F->State==TEXT("waiting")){Center(View->DisplayStatus(),H*.42f,1.15f,Ivory);return;}
        const float Side=FMath::Min(P,W*.3f);
        Card(M,M,Side,76*U);Text(Local(TEXT("SCORE"),TEXT("PUNTI")),M+12*U,M+8*U,.8f,Muted);
        Text(FString::FromInt(F->Score),M+12*U,M+28*U,1.7f,Ivory);
        Card(W-M-Side,M,Side,76*U);
        const FString Clock=FMaskyrPresentation::Clock(F->RemainingMs);
        Text(Local(TEXT("TIME"),TEXT("TEMPO")),W-M-Side+12*U,M+8*U,.8f,Muted);
        Text(Clock,W-M-Side+12*U,M+28*U,1.7f,F->RemainingMs<30000?Gold:Ivory);
        if(F->TargetAppearance>=0&&F->TargetAppearance<8)
        {
            const int32 A=F->TargetAppearance;
            const auto Tone=static_cast<EMaskyrStudyTone>(A<4?A:static_cast<int32>(EMaskyrStudyTone::Merchant)+A-4);
            Card(M,M+84*U,Side,92*U);
            if(auto* Look=Portrait(A))DrawTexture(Look,M+8*U,M+90*U,62*U,75*U,0,0,1,1,FLinearColor::White);
            else DrawRect(FMaskyrArtStudy::Color(Tone),M+14*U,M+98*U,46*U,59*U);
            Text(Local(TEXT("TARGET LOOK"),TEXT("ASPETTO BERSAGLIO")),M+78*U,M+103*U,.68f,Muted);
            Text(LookName(A),M+78*U,M+124*U,1.05f,Ivory);
        }
        // Pursuit radar: a wide crescent toward the target that warms up and blinks as you close in.
        if(F->RadarBand>=0&&F->State==TEXT("running")&&!View->TrainingEnded())
        {
            const double Seconds=FPlatformTime::Seconds();
            const float Radius=38*U,CX=W*.5f,CY=M+Radius+10*U;
            const float Cell=FMath::Max(1.f,1.5f*U);
            const auto Rows=[&](const MaskyrPursuit::Radar& Moon,double Thick,const FLinearColor& Tone)
            {
                MaskyrPursuit::RadarRuns(Moon,Radius,Thick,Cell,[&](double X,double Y,double Width)
                    {DrawRect(Tone,CX+static_cast<float>(X),CY+static_cast<float>(Y),static_cast<float>(Width),Cell);});
            };
            // A faint ring is the dial itself.
            Rows(MaskyrPursuit::RadarArc(-1,3,0,0),2*U,FLinearColor(.9f,.86f,.74f,.22f));
            // The mark at the top is where the camera looks.
            DrawRect(FLinearColor(.9f,.86f,.74f,.6f),CX-U,CY-Radius-7*U,2*U,6*U);
            const auto Fix=MaskyrPursuit::RadarArc(F->RadarSector,F->RadarBand,View->CameraYaw(),Seconds);
            FLinearColor Glow(static_cast<float>(Fix.Red),static_cast<float>(Fix.Green),static_cast<float>(Fix.Blue),
                static_cast<float>(Fix.Alpha));
            Rows(Fix,12*U,Glow);
            Glow.A=1;
            const TCHAR* EnBand[]={TEXT("Far"),TEXT("Somewhere near"),TEXT("Close"),TEXT("Right here!")};
            const TCHAR* ItBand[]={TEXT("Lontano"),TEXT("Nei paraggi"),TEXT("Vicino"),TEXT("\u00C8 qui!")};
            Center(Local(EnBand[F->RadarBand],ItBand[F->RadarBand]),CY+Radius+8*U,.8f,
                F->RadarBand==0?Muted:Glow);
        }
        if(F->State==TEXT("running")&&F->Tick>=View->ClosingTick()&&F->Tick-View->ClosingTick()<MaskyrCity::NoticeTicks)
            Center(Local(TEXT("Closing time: shops and some palaces lock their doors"),TEXT("Ora di chiusura: botteghe e alcuni palazzi sbarrano le porte")),
                H*.16f,1.f,FLinearColor(.93f,.89f,.81f,FMath::Min(1.f,(MaskyrCity::NoticeTicks-(F->Tick-View->ClosingTick()))/60.f)));
        // Something new in the city is told for eight seconds, under the radar; near enough, it is also heard.
        if(const auto* Happening=F->City.IsEmpty()||F->State!=TEXT("running")?nullptr:MaskyrCity::Find(TCHAR_TO_UTF8(*F->City)))
        {
            const auto Say=[](const MaskyrCity::Text& T)
            {return FString(UTF8_TO_TCHAR(MaskyrLanguage::Italian()?T.Italian:T.English));};
            const int32 Age=F->Tick-F->CitySince;
            if(Age<MaskyrCity::NoticeTicks)
                Center(Say(Happening->Notice),H*.2f,1.f,FLinearColor(.93f,.89f,.81f,FMath::Min(1.f,(MaskyrCity::NoticeTicks-Age)/60.f)));
            const auto* Own=F->Bodies.FindByPredicate([F](const FMaskyrVerticalBody& Body){return Body.Id==F->OwnId;});
            if(F->CityLine>=0&&F->CityLine<MaskyrCity::LineCount(*Happening)&&Age%MaskyrCity::LineTicks<MaskyrCity::SaidTicks&&Own&&
                FVector2D::Distance(FVector2D(Own->Position.X,Own->Position.Y),F->CityAt)<=MaskyrCity::Earshot)
            {
                const FString Said=FString::Printf(TEXT("%s: \u00AB%s\u00BB"),*Say(Happening->Speaker),*Say(Happening->Lines[F->CityLine]));
                Plate(Said,H*.25f,.95f,Gold);
            }
        }
        // What those sitting together say, and what the player may say to them.
        if(const FString& Said=View->ChatLine();!Said.IsEmpty()&&F->State==TEXT("running"))
        {
            Plate(Said,H*.66f,.95f,View->IsChatMine()?Ivory:Gold);
        }
        if(View->HasChatChoices()&&F->State==TEXT("running"))
            Center(Local(TEXT("1  Ask    2  Have your say    3  Another subject"),TEXT("1  Chiedi    2  Di' la tua    3  Cambia discorso")),
                H*.715f,.85f,Muted);
        if(const float Fresh=View->TargetNoticeCue().Opacity(FPlatformTime::Seconds());
           Fresh>0&&F->TargetAppearance>=0&&F->State==TEXT("running"))
            Center(FString::Printf(TEXT("%s: %s"),*Local(TEXT("New target"),TEXT("Nuovo bersaglio")),*LookName(F->TargetAppearance)),
                H*.63f,1.15f,FLinearColor(.95f,.8f,.45f,Fresh));
        const auto& Pulse=View->ScoreFeedback();const float Alpha=Pulse.Opacity(FPlatformTime::Seconds());
        if(Alpha>0)
        {
            const FLinearColor C=Pulse.Delta>0?FLinearColor(.48f,.78f,.56f,Alpha):FLinearColor(.92f,.39f,.31f,Alpha);
            Text(FString::Printf(TEXT("%+d"),Pulse.Delta),M+Side+8*U,M+30*U,1.25f,C);
            // Only the assigned target falls; say why the other one is still standing.
            if(Pulse.Delta==-50)Center(Local(TEXT("Not your target"),TEXT("Non era il tuo bersaglio")),H*.69f,1.15f,C);
            else if(Pulse.Delta==-100)Center(Local(TEXT("That was a citizen"),TEXT("Era un cittadino")),H*.69f,1.15f,C);
        }

        if(F->State==TEXT("finished")||View->TrainingEnded())
        {
            const float Width=FMath::Min(W-2*M,490*U),X=(W-Width)*.5f;
            if(View->IsNativeGame())
            {
                const float Height=330*U,Y=(H-Height)*.5f;
                Card(X,Y,Width,Height);
                Center(View->IsRoomMatch()?Local(TEXT("MATCH COMPLETE"),TEXT("PARTITA CONCLUSA")):
                    Local(TEXT("TRAINING COMPLETE"),TEXT("ALLENAMENTO CONCLUSO")),Y+17*U,1.45f,Gold);
                if(const auto* Result=View->TrainingResult())
                {
                    Text(Local(TEXT("RANK / PARTICIPANT"),TEXT("POS. / PARTECIPANTE")),X+18*U,Y+59*U,.84f,Muted);
                    Text(Local(TEXT("SCORE"),TEXT("PUNTI")),X+Width-100*U,Y+59*U,.84f,Muted);
                    for(int32 I=0;I<Result->Rows.Num();++I)
                    {
                        const auto& R=Result->Rows[I];const float RowY=Y+(87+41*I)*U;
                        const bool bOwn=R.Slot==Result->You;
                        Paint.Panel(X+12*U,RowY,Width-24*U,36*U,7*U,bOwn?MaskyrUi::Warm:MaskyrUi::Raised);
                        const FLinearColor C=R.bWinner?Gold:Ivory;
                        Text(FString::FromInt(R.Rank),X+22*U,RowY+8*U,1.f,C);
                        // The computer's seats are numbered in seat order.
                        int32 Machine=0;
                        for(const auto& Other:Result->Rows)Machine+=Other.bBot&&Other.Slot<=R.Slot?1:0;
                        const FString Participant=bOwn?Local(TEXT("You"),TEXT("Tu")):
                            R.bBot?FString::Printf(TEXT("%s %d"),*Local(TEXT("AI"),TEXT("IA")),Machine):
                            R.Name.IsEmpty()?Local(TEXT("Friend"),TEXT("Amico")):R.Name;
                        Text(Participant+TEXT("  |  ")+LookName(R.Appearance),X+58*U,RowY+8*U,.95f,C);
                        const FString Points=FString::FromInt(R.Score);
                        Text(Points,X+Width-23*U-static_cast<float>(Extent(Points,1.05f,U).X),RowY+8*U,1.05f,C);
                    }
                    if(F->Mode==TEXT("manhunt"))
                    {
                        int32 Winners=0;bool bWon=false;
                        for(const auto& Row:Result->Rows)
                        {
                            Winners+=Row.bWinner?1:0;
                            bWon|=Row.bWinner&&Row.Slot==Result->You;
                        }
                        Center(Winners==4?Local(TEXT("The two teams draw"),TEXT("Le due squadre pareggiano")):
                            bWon?Local(TEXT("Your team wins"),TEXT("La tua squadra vince")):
                            Local(TEXT("Your team loses"),TEXT("La tua squadra perde")),Y+257*U,.95f,Gold);
                    }
                }
                else
                {
                    Center(FString::Printf(TEXT("%s %d"),*Local(TEXT("Your score"),TEXT("I tuoi punti")),F->Score),Y+80*U,1.35f,Ivory);
                    Center(View->IsTrainingResultBusy()?Local(TEXT("Receiving final scores..."),TEXT("Ricezione classifica...")):
                        Local(TEXT("Final scoreboard unavailable"),TEXT("Classifica finale non disponibile")),Y+136*U,.95f,Muted);
                    if(View->CanRetryTrainingResult())Center(Local(TEXT("R  Retry scoreboard"),TEXT("R  Riprova classifica")),Y+175*U,.95f,Gold);
                }
                Center(ReturnHint,Y+290*U,1.f,Muted);
            }
            else
            {
                const float Y=H*.32f;Card(X,Y,Width,150*U);
                Center(View->DisplayStatus(),Y+18*U,1.2f,Gold);
                Center(FString::Printf(TEXT("%s %d"),*Local(TEXT("Score"),TEXT("Punti")),F->Score),Y+66*U,1.35f,Ivory);
            }
            return;
        }
        DrawPrompts(*View,W,H);
        FString Hint;
        if(!F->bAlive)Hint=Local(TEXT("Returning to the city..."),TEXT("Rientro in citt\u00E0..."));
        else if(F->StunnedUntil>F->Tick)Hint=Local(TEXT("STUNNED"),TEXT("STORDITO"));
        else if(F->IncomingUntil<=F->Tick)
        {
            if(F->HouseholdHint==2)Hint=View->BeforeGuardedPortal()?
                Local(TEXT("The guard lets you pass"),TEXT("La guardia ti lascia passare")):Local(TEXT("Invitation granted"),TEXT("Invito concesso"));
            else if(F->HouseholdHint==3)Hint=Local(TEXT("Private rooms   |   Ask the steward"),TEXT("Stanze private   |   Chiedi al maggiordomo"));
        }
        const int32 StairHint=View->StairCueHint();
        if(StairHint==1)Hint=Local(TEXT("Excuse me! Hold Left Ctrl to make room"),TEXT("Permesso! Tieni Ctrl sinistro per spostarti"));
        if(StairHint==2)Hint=Local(TEXT("Hey, watch where you're going!"),TEXT("Ehi, fai attenzione!"));
        if(!Hint.IsEmpty())
        {
            const float Y=H*.80f;
            Plate(Hint,Y,1.f,Gold);
        }
        FVector Anchor;FVector2D Screen;
        if(View->LockedScreenAnchor(Anchor)&&PlayerOwner->ProjectWorldLocationToScreen(Anchor,Screen)&&
            Screen.X>M+16*U&&Screen.X<W-M-16*U&&Screen.Y>M+16*U&&Screen.Y<H-M-64*U)
        {
            const float X=Screen.X,Y=Screen.Y,R=12*U,T=2*U,K=6*U;
            const FLinearColor Mark=View->HasStrikeHint()?Ivory:Gold;
            for(float DX:{-1.f,1.f})for(float DY:{-1.f,1.f})
            {
                const float PX=X+DX*R,PY=Y+DY*R;
                DrawRect(Mark,PX+(DX>0?-K:0),PY,K,T);
                DrawRect(Mark,PX,PY+(DY>0?-K:0),T,K);
            }
        }
        Paint.Panel(W*.5f-2.5f*U,H*.5f-2.5f*U,5*U,5*U,2.5f*U,Ivory.CopyWithNewOpacity(.75f),FLinearColor(0,0,0,.5f));
        if(View->ClientOptions().bHints&&PlayerOwner->IsInputKeyDown(EKeys::F1))
        {
        Paint.Panel(M,H-M-48*U,W-2*M,48*U,10*U,MaskyrUi::Night,MaskyrUi::Hairline);
        Center(Local(TEXT("WASD  Walk  |  Shift  Run  |  Q  Lock  |  E  Strike  |  F  Parry  |  X  Take / Door / Pulley  |  V  Pass a door"),TEXT("WASD  Cammina  |  Shift  Corri  |  Q  Aggancia  |  E  Colpisci  |  F  Para  |  X  Prendi / Porta / Carrucola  |  V  Varca la porta")),H-M-39*U,.82f,Ivory);
        Center(Local(TEXT("Mouse  Camera  |  Right Mouse  Look back  |  Space  Jump / Grab  |  C  Hang / Let go / Drop  |  G  Social  |  ESC  Menu"),TEXT("Mouse  Camera  |  Tasto destro  Guarda dietro  |  Spazio  Salta / Afferra  |  C  Appenditi / Lascia / Scendi  |  G  Sociale  |  ESC  Menu")),H-M-20*U,.78f,Muted);
        }
        if(View->IsLocalMenuOpen())
        {
            Card(W*.2f,H*.3f,W*.6f,88*U);
            Center(Local(TEXT("MATCH CONTINUES"),TEXT("LA PARTITA CONTINUA")),H*.3f+14*U,1.2f,Gold);
            Center(View->CanRestartTraining()?
                Local(TEXT("TAB  Resume  |  BACKSPACE  Restart  |  ESC  Menu"),TEXT("TAB  Riprendi  |  BACKSPACE  Ricomincia  |  ESC  Menu")):
                View->IsRoomMatch()?Local(TEXT("TAB  Resume  |  ESC  Leave the match"),TEXT("TAB  Riprendi  |  ESC  Lascia la partita")):
                Local(TEXT("TAB  Resume"),TEXT("TAB  Riprendi")),H*.3f+48*U,1.f,Ivory);
        }
        return;
    }
    DrawRect(Ink,12,10,W-24,36*S);
    DrawText(View->DisplayStatus(),FLinearColor::White,20,16,nullptr,S,false);
    if(View->IsMainMenu())
    {
        const auto& M=View->MenuView();
        const auto Home=FMaskyrPresentation::HomeMenu(W,H);
        const float U=Home.Scale,X=Home.PanelX,Y0=Home.PanelY,Width=Home.PanelWidth;
        float MouseX=0,MouseY=0;
        const bool bMouse=PlayerOwner->GetMousePosition(MouseX,MouseY);
        const auto Hover=bMouse?Home.ActionAt(MouseX,MouseY):EMaskyrHomeMenuAction::None;
        DrawRect(FLinearColor(.025f,.032f,.037f,.94f),X,Y0,Width,215*U);
        DrawRect(Gold,X,Y0,Width,2*U);
        DrawText(TEXT("M A S K Y R"),Gold,X+20*U,Y0+18*U,nullptr,2.2f*U,false);
        DrawText(Local(TEXT("PLAY  |  PROFILE  |  LOCAL TEST"),TEXT("GIOCA  |  PROFILO  |  TEST LOCALE")),
            FLinearColor(.72f,.74f,.72f),X+20*U,Y0+63*U,nullptr,.78f*U,false);
        auto HomeButton=[&](const FMaskyrMenuRect& R,EMaskyrHomeMenuAction Action,const FString& Label,bool bPrimary)
        {
            const bool bHover=Hover==Action;
            DrawRect(bHover?(bPrimary?FLinearColor(.42f,.31f,.15f,1):FLinearColor(.12f,.14f,.14f,1)):
                (bPrimary?FLinearColor(.22f,.16f,.08f,.98f):FLinearColor(.045f,.055f,.062f,.98f)),R.X,R.Y,R.Width,R.Height);
            DrawRect(bHover?FLinearColor::White:Gold,R.X,R.Y,R.Width,FMath::Max(1.f,U));
            float TW=0,TH=0;GetTextSize(Label,TW,TH,nullptr,.9f*U);
            DrawText(Label,bHover?FLinearColor::White:Gold,R.X+(R.Width-TW)*.5f,R.Y+(R.Height-TH)*.5f,nullptr,.9f*U,false);
        };
        if(M.State==TEXT("signed-out"))
            HomeButton(Home.SignIn,EMaskyrHomeMenuAction::SignIn,Local(TEXT("ENTER / CLICK  SIGN IN"),TEXT("INVIO / CLIC  ACCEDI")),false);
        else
            HomeButton(Home.SignIn,EMaskyrHomeMenuAction::None,M.State==TEXT("ready")?
                Local(TEXT("PROFILE ONLINE"),TEXT("PROFILO ONLINE")):M.State.ToUpper(),false);
        const bool bLocalAvailable=M.State==TEXT("signed-out")||M.State==TEXT("ready");
        if(bLocalAvailable)
            HomeButton(Home.LocalTest,EMaskyrHomeMenuAction::LocalTest,
                View->IsTrainingBusy()?Local(TEXT("PREPARING LOCAL TEST..."),TEXT("PREPARAZIONE TEST LOCALE...")):
                    Local(TEXT("T / CLICK  LOCAL TEST — NO LOGIN"),TEXT("T / CLIC  TEST LOCALE — SENZA ACCESSO")),true);
        DrawRect(Ink,X,Y0+225*U,W>=1000?W*.61f-X:W-2*X,H-Y0-245*U);
        float Y=Y0+235*U;
        auto Line=[&](const FString& Text,FLinearColor Color=FLinearColor::White)
        {DrawText(Text,Color,X+12*U,Y,nullptr,S,false);Y+=28*S;};
        Line(Local(TEXT("PROFILE AND PROGRESSION"),TEXT("PROFILO E PROGRESSIONE")),Gold);
        if(M.bError)Line(Local(TEXT("Request failed. Check local services or retry."),TEXT("Richiesta fallita. Controlla i servizi o riprova.")),Gold);
        if(M.bBusy)Line(Local(TEXT("Please wait..."),TEXT("Attendere...")));
        if(M.State==TEXT("signed-out"))Line(Local(TEXT("Sign in is optional. Local Test starts directly."),TEXT("L'accesso è facoltativo. Il Test locale parte direttamente.")));
        else if(M.State==TEXT("ready"))
        {
            Line(FString::Printf(TEXT("%s %d | XP %lld"),*Local(TEXT("Level"),TEXT("Livello")),M.Level,static_cast<long long>(M.Xp)));
            Line(Local(TEXT("C — Character: "),TEXT("C — Personaggio: "))+M.Character);
            Line(Local(TEXT("Unlocked: "),TEXT("Sbloccati: "))+FString::Join(M.Characters,TEXT(", ")));
            Line(Local(TEXT("1–8 — Skills (one or two): "),TEXT("1–8 — Abilita (una o due): "))+FString::Join(M.Equipped,TEXT(", ")));
            Line(FString::Join(M.Skills,TEXT(", ")));
            Line(Local(TEXT("S — Save selection"),TEXT("S — Salva selezione")),M.bDirty?Gold:FLinearColor::White);
            Line(Local(TEXT("F1–F4 — Practice mode: "),TEXT("F1–F4 — Modalita: "))+View->SelectedMode());
            Line(Local(TEXT("P — Join practice queue"),TEXT("P — Coda allenamento")));
            if(M.bRankedEnabled)Line(Local(TEXT("R — Join competitive queue"),TEXT("R — Coda competitiva")));
            Line(Local(TEXT("L — Create lobby | J — Join from clipboard"),TEXT("L — Crea lobby | J — Unisciti da appunti")));
            Line(Local(TEXT("H — Recent history | U — Refresh result"),TEXT("H — Cronologia | U — Aggiorna risultato")));
            if(M.bResultPending)Line(Local(TEXT("Result not yet confirmed"),TEXT("Risultato non ancora confermato")),Gold);
            if(M.Receipt.IsSet())
            {
                const auto& R=M.Receipt.GetValue();
                Line(FString::Printf(TEXT("%s %s | XP +%d"),*Local(TEXT("Saved result:"),TEXT("Risultato salvato:")),*ResultLabel(R),R.Xp),Gold);
                if(M.bHasRating)Line(FString::Printf(TEXT("MMR %d (%+d)"),M.RatingAfter,M.RatingDelta),Gold);
            }
            for(const auto& R:M.History)
            {
                if(Y+28*S>H-25)break;
                Line(FString::Printf(TEXT("%s | %s | %s | XP +%d"),*R.Mode,*R.Kind,*ResultLabel(R),R.Xp));
            }
        }
        else if(M.State==TEXT("lobby")&&M.Lobby.IsSet())
        {
            const auto& L=M.Lobby.GetValue();
            Line(FString::Printf(TEXT("%s | %s | %d/4"),*Local(TEXT("Private lobby"),TEXT("Lobby privata")),*L.Mode,L.Members),Gold);
            if(L.bOwner&&!L.Invite.IsEmpty())Line(Local(TEXT("C — Copy invite code"),TEXT("C — Copia codice invito")));
            if(L.bOwner&&L.Members==4)Line(Local(TEXT("ENTER — Start match"),TEXT("INVIO — Avvia partita")));
            Line(Local(TEXT("ESC — Leave lobby"),TEXT("ESC — Lascia lobby")));
        }
        else if(M.State==TEXT("queued"))Line(Local(TEXT("Waiting for allocation | ESC cancel"),TEXT("In attesa di assegnazione | ESC annulla")));
        else Line(Local(TEXT("ENTER — Return to profile"),TEXT("INVIO — Torna al profilo")));
        return;
    }
    if(View->HasMainMenu()&&(!View->DisplayFrame()||(View->DisplayFrame()->State!=TEXT("running")&&View->DisplayFrame()->State!=TEXT("waiting"))))
        DrawText(Local(TEXT("ENTER — Return when match ends"),TEXT("INVIO — Torna a fine partita")),Gold,20,50*S,nullptr,S*.8f,false);
    if(View->ShowDiagnostics())DrawText(View->Diagnostics(),Gold,20,50*S,nullptr,S*.8f,false);
    if(View->IsLocalMenuOpen())
    {
        const float PanelW=FMath::Min(W-24,520.f*S),X=(W-PanelW)*.5f,Y=H*.25f;
        DrawRect(Ink,X,Y,PanelW,132*S);
        DrawText(Local(TEXT("LOCAL MENU — match continues"),TEXT("MENU LOCALE — la partita continua")),Gold,X+12*S,Y+12*S,nullptr,S,false);
        DrawText(Local(TEXT("TAB resume | WASD walk | Shift run | E strike"),TEXT("TAB riprendi | WASD cammina | Shift corri | E attacca")),FLinearColor::White,X+12*S,Y+44*S,nullptr,S*.85f,false);
        DrawText(Local(TEXT("Q lock | Arrows orbit | Z/X zoom"),TEXT("Q aggancia | Frecce ruota | Z/X zoom")),FLinearColor::White,X+12*S,Y+68*S,nullptr,S*.8f,false);
        DrawText(Local(TEXT("Your input is neutral while this menu is open."),TEXT("Gli input restano neutri con il menu aperto.")),FLinearColor::White,X+12*S,Y+96*S,nullptr,S*.75f,false);
    }
    const auto* Frame=View->DisplayFrame();
    if(!Frame||Frame->OwnId==0||Frame->State!=TEXT("running")||Frame->Cooldowns.Num()!=8)return;
    if(!View->IsLocalMenuOpen())
    {
        if(View->HasTargetLock())DrawText(Local(TEXT("Q — Release lock"),TEXT("Q — Sgancia bersaglio")),Gold,W*.60f,50*S,nullptr,S*.8f,false);
        if(View->HasStrikeHint())DrawText(Local(TEXT("E — Strike in range"),TEXT("E — Colpo in portata")),Gold,W*.40f,H*.67f,nullptr,S,false);
    }
    const int32 Columns=W<760?4:8,Rows=8/Columns;
    const float Gap=4*S,CardW=FMath::Min(150*S,(W-24-Gap*(Columns-1))/Columns),CardH=48*S;
    const float Start=(W-(Columns*CardW+(Columns-1)*Gap))*.5f,Y=H-Rows*CardH-(Rows-1)*Gap-12;
    for(int32 I=0;I<8;++I)
    {
        const float X=Start+(I%Columns)*(CardW+Gap),CY=Y+(I/Columns)*(CardH+Gap);
        const int32 Ms=Frame->Cooldowns[I];
        const bool Equipped=FMaskyrPracticeWire::AbilityAllowed(Frame->EquippedMask,I+1);
        const bool Ready=Ms==0&&Frame->bAlive&&Equipped;
        DrawRect(Ink,X,CY,CardW,CardH);
        DrawRect(Ready?Gold:FLinearColor(.35f,.35f,.35f,1),X,CY,CardW,2*S);
        const FString Name=Local(EnNames[I],ItNames[I]);
        DrawText(FString::Printf(TEXT("%d %s"),I+1,*Name),FLinearColor::White,X+4*S,CY+5*S,nullptr,S*.78f,false);
        DrawText(!Equipped?Local(TEXT("Locked"),TEXT("Bloccata")):Ms==0?(Frame->bAlive?Local(TEXT("Ready"),TEXT("Pronto")):TEXT("—")):FString::Printf(TEXT("%.1fs"),Ms/1000.f),
            Ready?Gold:FLinearColor::White,X+4*S,CY+21*S,nullptr,S*.8f,false);
        DrawRect(Gold,X+2*S,CY+CardH-5*S,(CardW-4*S)*(1.f-FMath::Clamp(Ms/static_cast<float>(Duration[I]),0.f,1.f)),2*S);
    }
    float FeedbackY=78*S;
    for(const auto& Event:View->PrivateFeedback())
    {
        FString Message;
        switch(Event.Kind)
        {
            case EMaskyrFeedbackKind::Score:Message=FString::Printf(TEXT("%s %+d"),*Local(TEXT("Score"),TEXT("Punti")),Event.Value);break;
            case EMaskyrFeedbackKind::AbilityCooldown:if(Event.Value>=1&&Event.Value<=8)Message=Local(EnNames[Event.Value-1],ItNames[Event.Value-1])+Local(TEXT(" — cooldown started"),TEXT(" — ricarica iniziata"));break;
            case EMaskyrFeedbackKind::Down:Message=Local(TEXT("Down"),TEXT("A terra"));break;
            case EMaskyrFeedbackKind::Respawn:Message=Local(TEXT("Respawn"),TEXT("Rinascita"));break;
            case EMaskyrFeedbackKind::Poison:Message=Local(TEXT("Poisoned"),TEXT("Avvelenato"));break;
            case EMaskyrFeedbackKind::Silence:Message=Local(TEXT("Silenced"),TEXT("Silenziato"));break;
        }
        if(!Message.IsEmpty()&&FeedbackY+22*S<Y){DrawText(Message,Gold,20,FeedbackY,nullptr,S,false);FeedbackY+=22*S;}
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
