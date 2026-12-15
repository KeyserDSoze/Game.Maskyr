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
    FString ResultLabel(const FMaskyrMenuReceipt& R)
    {
        if(R.State==TEXT("aborted"))return Local(TEXT("Aborted"),TEXT("Interrotta"));
        if(!R.bHasScore)return Local(TEXT("No recorded score"),TEXT("Punteggio non registrato"));
        FString Outcome=R.Outcome==TEXT("Victory")?Local(TEXT("Victory"),TEXT("Vittoria")):
            R.Outcome==TEXT("Defeat")?Local(TEXT("Defeat"),TEXT("Sconfitta")):Local(TEXT("Draw"),TEXT("Pareggio"));
        return FString::Printf(TEXT("%s %d"),*Outcome,R.Score);
    }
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
    if(View->IsGameMenu())
    {
        DrawRect(Ink,W*.12f,H*.19f,W*.76f,H*.6f);
        const float X=W*.16f;float Y=H*.25f;
        DrawText(TEXT("MASKYR"),Gold,X,Y,nullptr,S*2.7f,false);Y+=65*S;
        DrawText(Local(TEXT("TRAINING | You vs three AI opponents"),TEXT("ALLENAMENTO | Tu contro tre avversari IA")),FLinearColor::White,X,Y,nullptr,S*1.25f,false);Y+=42*S;
        DrawText(Local(TEXT("Left / Right — Character: "),TEXT("Sinistra / Destra — Personaggio: "))+View->TrainingCharacter(),FLinearColor::White,X,Y,nullptr,S,false);Y+=32*S;
        DrawText(FString::Printf(TEXT("P — %s %d"),*Local(TEXT("Appearance palette"),TEXT("Palette personaggi")),View->TrainingPaletteValue()),FLinearColor::White,X,Y,nullptr,S,false);Y+=40*S;
        DrawText(View->IsTrainingBusy()?Local(TEXT("Connecting..."),TEXT("Connessione...")):Local(TEXT("ENTER — Play training"),TEXT("INVIO — Gioca allenamento")),Gold,X,Y,nullptr,S*1.25f,false);Y+=36*S;
        DrawText(Local(TEXT("ESC — Exit | Multiplayer planned"),TEXT("ESC — Esci | Multiplayer in preparazione")),FLinearColor::White,X,Y,nullptr,S*.85f,false);
        return;
    }
    if(View->IsVerticalStudy())
    {
        const auto* F=View->VerticalFrame();
        if(View->IsNativeGame())DrawText(View->TrainingEnded()?Local(TEXT("ENTER — Return to menu"),TEXT("INVIO — Torna al menu")):Local(TEXT("ESC — Return to menu"),TEXT("ESC — Torna al menu")),Gold,20,52*S,nullptr,S*.8f,false);
        DrawText(Local(TEXT("WASD walk | Shift run | Space jump | R traverse | Q lock | E strike | F parry"),TEXT("WASD cammina | Shift corri | Spazio salta | R attraversa | Q aggancia | E colpisci | F para")),Gold,20,H-36*S,nullptr,S*.75f,false);
        if(F&&F->State==TEXT("running")&&F->bAlive)
        {
            if(F->bSocial)DrawText(Local(TEXT("G - Leave group"),TEXT("G - Lascia gruppo")),Gold,W*.38f,H*.64f,nullptr,S,false);
            else if(View->HasSocialCandidate())DrawText(Local(TEXT("G - Walk and talk"),TEXT("G - Cammina e parla")),Gold,W*.38f,H*.64f,nullptr,S,false);
            if(View->NearbyTraversal()>0)DrawText(Local(TEXT("R - Traverse"),TEXT("R - Attraversa")),Gold,W*.42f,H*.72f,nullptr,S,false);
            if(F->IncomingUntil>F->Tick)DrawText(Local(TEXT("F - PARRY NOW"),TEXT("F - PARA ORA")),FLinearColor::Yellow,W*.36f,H*.55f,nullptr,S*1.4f,false);
            if(F->StunnedUntil>F->Tick)DrawText(Local(TEXT("Stunned"),TEXT("Stordito")),Gold,W*.43f,H*.6f,nullptr,S,false);
        }
        return;
    }
    if(View->IsMainMenu())
    {
        const auto& M=View->MenuView();
        DrawRect(Ink,12,58,W>=1000?W*.61f:W-24,H-80);
        float Y=70;
        auto Line=[&](const FString& Text,FLinearColor Color=FLinearColor::White)
        {DrawText(Text,Color,24,Y,nullptr,S,false);Y+=28*S;};
        Line(Local(TEXT("MASKYR — LOCAL DEVELOPMENT"),TEXT("MASKYR — SVILUPPO LOCALE")),Gold);
        if(M.bError)Line(Local(TEXT("Request failed. Check local services or retry."),TEXT("Richiesta fallita. Controlla i servizi o riprova.")),Gold);
        if(M.bBusy)Line(Local(TEXT("Please complete the current action / browser login"),TEXT("Completa l'azione o l'accesso nel browser")));
        if(M.State==TEXT("signed-out"))Line(Local(TEXT("ENTER — Sign in with browser"),TEXT("INVIO — Accedi dal browser")));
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
            Line(Local(TEXT("H — Recent history | T — Refresh result"),TEXT("H — Cronologia | T — Aggiorna risultato")));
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
