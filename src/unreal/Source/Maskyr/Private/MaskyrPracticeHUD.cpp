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
#include "Internationalization/Internationalization.h"
#include "Internationalization/Culture.h"

namespace
{
    FString Local(const TCHAR* En,const TCHAR* It)
    {return FInternationalization::Get().GetCurrentCulture()->GetTwoLetterISOLanguageName()==TEXT("it")?It:En;}
    const TCHAR* EnNames[]={TEXT("Disguise"),TEXT("Smoke"),TEXT("Decoy"),TEXT("Morph"),TEXT("Reveal"),TEXT("Poison"),TEXT("Silence"),TEXT("Blink")};
    const TCHAR* ItNames[]={TEXT("Travest."),TEXT("Fumo"),TEXT("Esca"),TEXT("Muta"),TEXT("Rivela"),TEXT("Veleno"),TEXT("Silenzio"),TEXT("Scatto")};
    FString LookName(int32 Id)
    {
        const TCHAR* En[]={TEXT("Noble"),TEXT("Alchemist"),TEXT("Mercenary"),TEXT("Phantom"),TEXT("Merchant"),TEXT("Scholar"),TEXT("Artisan"),TEXT("Pilgrim")};
        const TCHAR* It[]={TEXT("Nobile"),TEXT("Alchimista"),TEXT("Mercenario"),TEXT("Fantasma"),TEXT("Mercante"),TEXT("Studioso"),TEXT("Artigiano"),TEXT("Pellegrino")};
        return Id>=0&&Id<8?Local(En[Id],It[Id]):FString();
    }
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
void AMaskyrPracticeHUD::DrawHUD()
{
    Super::DrawHUD();
    if(!Canvas||!PlayerOwner)return;
    const auto* View=Cast<AMaskyrPracticeView>(PlayerOwner->GetViewTarget());
    if(!View||View->IsOverview())return;
    const float W=Canvas->ClipX,H=Canvas->ClipY;
    if(W<320||H<200)return;
    const float S=FMath::Clamp(W/1000.f,.65f,1.3f);
    const FLinearColor Ink(.03f,.025f,.02f,.85f),Gold(.78f,.59f,.31f,1);
    if((View->IsNativeGame()&&!View->HasMainMenu())||View->IsVerticalStudy())
    {
        const auto L=FMaskyrPresentation::Layout(W,H);const float U=L.Scale,M=L.Margin,P=L.PanelWidth;
        const FLinearColor Ivory(.93f,.89f,.81f),Muted(.65f,.68f,.65f);
        auto Text=[&](const FString& T,float X,float Y,float Scale,FLinearColor C)
        {DrawText(T,C,X,Y,nullptr,Scale*U,false);};
        auto Center=[&](const FString& T,float Y,float Scale,FLinearColor C)
        {float TW=0,TH=0;GetTextSize(T,TW,TH,nullptr,Scale*U);Text(T,(W-TW)*.5f,Y,Scale,C);};
        // Ink-and-gold plate: soft shadow, warm vertical gradient, gold top bar, hairline frame and corner studs.
        auto Card=[&](float X,float Y,float Width,float Height)
        {
            DrawRect(FLinearColor(0,0,0,.38f),X+3*U,Y+5*U,Width,Height);
            const int32 Bands=10;
            for(int32 I=0;I<Bands;++I)
            {
                const float T=static_cast<float>(I)/(Bands-1);
                const FLinearColor Tone(FMath::Lerp(.085f,.035f,T),FMath::Lerp(.065f,.028f,T),FMath::Lerp(.048f,.024f,T),.93f);
                DrawRect(Tone,X,Y+Height*I/Bands,Width,Height/Bands+1.f);
            }
            const FLinearColor Line(.78f,.59f,.31f,.55f);
            DrawRect(Line,X,Y+Height-U,Width,FMath::Max(1.f,U));
            DrawRect(Line,X,Y,FMath::Max(1.f,U),Height);
            DrawRect(Line,X+Width-FMath::Max(1.f,U),Y,FMath::Max(1.f,U),Height);
            DrawRect(Gold,X,Y,Width,2.5f*U);
            for(const float CornerX:{X-2*U,X+Width-3*U})for(const float CornerY:{Y-2*U,Y+Height-3*U})
                DrawRect(Gold,CornerX,CornerY,5*U,5*U);
        };
        const auto GameMenu=FMaskyrPresentation::GameMenu(W,H);
        float MouseX=0,MouseY=0;
        const bool bMouse=PlayerOwner->GetMousePosition(MouseX,MouseY);
        const auto HoverAction=bMouse?(View->IsOptionsOpen()?GameMenu.OptionsActionAt(MouseX,MouseY):GameMenu.MainActionAt(MouseX,MouseY)):
            EMaskyrGameMenuAction::None;
        auto Button=[&](const FMaskyrMenuRect& R,EMaskyrGameMenuAction Action,const FString& Label,float Scale=1.f,bool bPrimary=false)
        {
            const bool bHover=HoverAction==Action;
            const auto Base=bPrimary?FLinearColor(.24f,.18f,.095f,.98f):FLinearColor(.045f,.055f,.062f,.96f);
            const auto Hover=bPrimary?FLinearColor(.42f,.31f,.15f,1):FLinearColor(.11f,.125f,.13f,1);
            DrawRect(bHover?Hover:Base,R.X,R.Y,R.Width,R.Height);
            DrawRect(bHover?Ivory:Gold,R.X,R.Y,R.Width,FMath::Max(1.f,U));
            float TW=0,TH=0;GetTextSize(Label,TW,TH,nullptr,Scale*U);
            Text(Label,R.X+(R.Width-TW)*.5f,R.Y+(R.Height-TH)*.5f,Scale,bHover?Ivory:Gold);
        };
        if(View->IsGameMenu()&&View->IsOptionsOpen())
        {
            const auto& O=View->ClientOptions();
            const float X=GameMenu.PanelX,Y=GameMenu.PanelY,Width=GameMenu.OptionsWidth;
            Card(X,Y,Width,GameMenu.OptionsHeight);
            Text(Local(TEXT("OPTIONS"),TEXT("IMPOSTAZIONI")),X+20*U,Y+18*U,1.8f,Gold);
            const TCHAR* EnQuality[]={TEXT("Low"),TEXT("Medium"),TEXT("High")};
            const TCHAR* ItQuality[]={TEXT("Bassa"),TEXT("Media"),TEXT("Alta")};
            const TCHAR* EnMouse[]={TEXT("Low"),TEXT("Normal"),TEXT("High")};
            const TCHAR* ItMouse[]={TEXT("Bassa"),TEXT("Normale"),TEXT("Alta")};
            Button(GameMenu.Quality,EMaskyrGameMenuAction::Quality,
                FString::Printf(TEXT("1 / 2 / 3  %s: %s"),*Local(TEXT("Quality"),TEXT("Qualita")),*Local(EnQuality[O.Quality],ItQuality[O.Quality])),.82f);
            Button(GameMenu.FrameLimit,EMaskyrGameMenuAction::FrameLimit,
                FString::Printf(TEXT("F  |  FPS: %s"),*(O.FrameLimit?FString::FromInt(O.FrameLimit):Local(TEXT("Unlimited"),TEXT("Illimitati")))),.9f);
            Button(GameMenu.VSync,EMaskyrGameMenuAction::VSync,
                FString::Printf(TEXT("V  |  VSync: %s"),O.bVSync?TEXT("ON"):TEXT("OFF")),.9f);
            Button(GameMenu.Sensitivity,EMaskyrGameMenuAction::Sensitivity,
                FString::Printf(TEXT("M  |  %s: %s"),*Local(TEXT("Mouse sensitivity"),TEXT("Sensibilita mouse")),*Local(EnMouse[O.Sensitivity],ItMouse[O.Sensitivity])),.82f);
            Button(GameMenu.Hints,EMaskyrGameMenuAction::Hints,
                FString::Printf(TEXT("H  |  %s: %s"),*Local(TEXT("Control legend"),TEXT("Legenda comandi")),O.bHints?TEXT("ON"):TEXT("OFF")),.82f);
            Button(GameMenu.CloseOptions,EMaskyrGameMenuAction::CloseOptions,
                Local(TEXT("CLICK / ESC  BACK"),TEXT("CLIC / ESC  INDIETRO")),.9f,true);
            Text(Local(TEXT("Changes saved automatically"),TEXT("Modifiche salvate automaticamente")),X+20*U,Y+338*U,.72f,Muted);
            return;
        }
        if(View->IsGameMenu())
        {
            const float X=GameMenu.PanelX,Y=GameMenu.PanelY,Width=GameMenu.PanelWidth;
            Card(X,Y,Width,GameMenu.PanelHeight);
            Text(TEXT("M A S K Y R"),X+20*U,Y+25*U,2.4f,Gold);
            Text(TEXT("HOLLOW DISTRICT"),X+20*U,Y+78*U,.9f,Muted);
            Text(Local(TEXT("TRAINING"),TEXT("ALLENAMENTO")),X+20*U,Y+122*U,1.45f,Ivory);
            Text(View->TrainingModeValue()==1?
                Local(TEXT("One target, one hunter | 8 minutes"),TEXT("Un bersaglio, un inseguitore | 8 minuti")):
                Local(TEXT("1 player | 3 AI | 8 minutes"),TEXT("1 giocatore | 3 IA | 8 minuti")),X+20*U,Y+155*U,.9f,Muted);
            Text(Local(TEXT("CLICK ARROWS OR USE LEFT / RIGHT"),TEXT("FRECCE CLICCABILI O SINISTRA / DESTRA")),X+20*U,Y+188*U,.7f,Muted);
            Button(GameMenu.PreviousCharacter,EMaskyrGameMenuAction::PreviousCharacter,TEXT("<"),1.2f);
            Button(GameMenu.NextCharacter,EMaskyrGameMenuAction::NextCharacter,TEXT(">"),1.2f);
            float NameWidth=0,NameHeight=0;const FString Name=LookName(View->TrainingChoiceValue());
            GetTextSize(Name,NameWidth,NameHeight,nullptr,1.35f*U);
            Text(Name,X+(Width-NameWidth)*.5f,Y+212*U,1.35f,Ivory);
            Button(GameMenu.Palette,EMaskyrGameMenuAction::Palette,
                FString::Printf(TEXT("P  |  %s %d"),*Local(TEXT("Looks"),TEXT("Aspetti")),View->TrainingPaletteValue()),.88f);
            const TCHAR* EnDifficulty[]={TEXT("Beginner"),TEXT("Standard"),TEXT("Expert")};
            const TCHAR* ItDifficulty[]={TEXT("Principiante"),TEXT("Normale"),TEXT("Esperto")};
            const int32 Difficulty=View->TrainingDifficultyValue();
            Button(GameMenu.Difficulty,EMaskyrGameMenuAction::Difficulty,
                FString::Printf(TEXT("D  |  %s: %s"),*Local(TEXT("Difficulty"),TEXT("Difficolta")),*Local(EnDifficulty[Difficulty],ItDifficulty[Difficulty])),.88f);
            Button(GameMenu.Mode,EMaskyrGameMenuAction::Mode,
                FString::Printf(TEXT("M  |  %s: %s"),*Local(TEXT("Mode"),TEXT("Modalita")),
                    View->TrainingModeValue()==1?*Local(TEXT("Contract"),TEXT("Contratto")):TEXT("Deathmatch")),.88f);
            Button(GameMenu.Start,EMaskyrGameMenuAction::StartTraining,
                View->IsTrainingBusy()?Local(TEXT("CONNECTING..."),TEXT("CONNESSIONE...")):
                    Local(TEXT("CLICK / ENTER  START TRAINING"),TEXT("CLIC / INVIO  INIZIA ALLENAMENTO")),1.f,true);
            Button(GameMenu.Options,EMaskyrGameMenuAction::Options,Local(TEXT("OPTIONS  O"),TEXT("IMPOSTAZIONI  O")),.78f);
            Button(GameMenu.Exit,EMaskyrGameMenuAction::Exit,Local(TEXT("EXIT  ESC"),TEXT("ESCI  ESC")),.78f);
            Center(View->DisplayStatus(),H-M-18*U,.9f,Ivory);
            return;
        }
        const auto* F=View->VerticalFrame();
        const FString ReturnHint=View->CanRestartTraining()?
            Local(TEXT("ENTER  Return to menu  |  BACKSPACE  Restart"),TEXT("INVIO  Torna al menu  |  BACKSPACE  Ricomincia")):
            Local(TEXT("ENTER  Return to menu"),TEXT("INVIO  Torna al menu"));
        if(!F||(View->IsNativeGame()&&View->TrainingEnded()&&F->State!=TEXT("finished")))
        {
            Center(View->DisplayStatus(),H*.42f,1.15f,Ivory);
            if(View->IsNativeGame()&&View->TrainingEnded())
                Center(ReturnHint,H*.52f,1.f,Muted);
            return;
        }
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
            const TCHAR* ItBand[]={TEXT("Lontano"),TEXT("Nei paraggi"),TEXT("Vicino"),TEXT("E' qui!")};
            Center(Local(EnBand[F->RadarBand],ItBand[F->RadarBand]),CY+Radius+8*U,.8f,
                F->RadarBand==0?Muted:Glow);
        }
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
                Center(Local(TEXT("TRAINING COMPLETE"),TEXT("ALLENAMENTO CONCLUSO")),Y+17*U,1.45f,Gold);
                if(const auto* Result=View->TrainingResult())
                {
                    Text(Local(TEXT("RANK / PARTICIPANT"),TEXT("POS. / PARTECIPANTE")),X+18*U,Y+59*U,.84f,Muted);
                    Text(Local(TEXT("SCORE"),TEXT("PUNTI")),X+Width-100*U,Y+59*U,.84f,Muted);
                    for(int32 I=0;I<Result->Rows.Num();++I)
                    {
                        const auto& R=Result->Rows[I];const float RowY=Y+(87+41*I)*U;
                        DrawRect(R.Slot==1?FLinearColor(.20f,.17f,.09f,.95f):FLinearColor(.07f,.08f,.09f,.95f),
                            X+12*U,RowY,Width-24*U,36*U);
                        const FLinearColor C=R.Rank==1?Gold:Ivory;
                        Text(FString::FromInt(R.Rank),X+22*U,RowY+8*U,1.f,C);
                        const FString Participant=R.Slot==1?Local(TEXT("You"),TEXT("Tu")):FString::Printf(TEXT("%s %d"),*Local(TEXT("AI"),TEXT("IA")),R.Slot-1);
                        Text(Participant+TEXT("  |  ")+LookName(R.Appearance),X+58*U,RowY+8*U,.95f,C);
                        const FString Points=FString::FromInt(R.Score);float TW=0,TH=0;
                        GetTextSize(Points,TW,TH,nullptr,1.05f*U);
                        Text(Points,X+Width-23*U-TW,RowY+8*U,1.05f,C);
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
        FString Hint;FLinearColor HintColor=Gold;using HintKind=EMaskyrContextHint;
        switch(FMaskyrPresentation::Hint(*F,View->HasSocialCandidate(),View->NearbyTraversal()>0,View->HasStrikeHint()))
        {
            case HintKind::Respawn:Hint=Local(TEXT("Returning to the city..."),TEXT("Rientro in citta..."));break;
            case HintKind::Stunned:Hint=Local(TEXT("STUNNED"),TEXT("STORDITO"));break;
            case HintKind::Parry:Hint=Local(TEXT("F   PARRY NOW"),TEXT("F   PARA ORA"));HintColor=FLinearColor(1,.46f,.28f);break;
            case HintKind::Leave:Hint=Local(TEXT("G   Leave conversation"),TEXT("G   Lascia conversazione"));break;
            case HintKind::Traverse:Hint=View->HasNearbyClimb()?
                Local(TEXT("SPACE   JUMP / GRAB  |  R   TRAVERSE"),TEXT("SPAZIO   SALTA / AFFERRA  |  R   ATTRAVERSA")):View->HasNearbyDrop()?
                    Local(TEXT("C   Drop"),TEXT("C   Scendi")):Local(TEXT("R   Traverse"),TEXT("R   Attraversa"));break;
            case HintKind::Strike:Hint=Local(TEXT("E   Strike"),TEXT("E   Colpisci"));break;
            case HintKind::Social:Hint=Local(TEXT("G   Walk & talk"),TEXT("G   Cammina e parla"));break;
            default:break;
        }
        if(F->bAlive&&F->StunnedUntil<=F->Tick&&F->IncomingUntil<=F->Tick)
        {
            if(F->HouseholdHint==1)Hint=Local(TEXT("X   Ask the steward for an invitation"),TEXT("X   Chiedi un invito al maggiordomo"));
            else if(F->HouseholdHint==2)Hint=Local(TEXT("Invitation granted"),TEXT("Invito concesso"));
            else if(F->HouseholdHint==3&&Hint.IsEmpty())Hint=Local(TEXT("Private rooms   |   Ask the steward"),TEXT("Stanze private   |   Chiedi al maggiordomo"));
        }
        if(F->bAlive&&F->StunnedUntil<=F->Tick&&F->IncomingUntil<=F->Tick)
        {
            if(View->HasDropStrikeHint())Hint=Local(TEXT("E   Strike from above"),TEXT("E   Colpisci dall'alto"));
            else if(View->EdgeHint()==1)Hint=Local(TEXT("SPACE  Climb up / leap back  |  C  Let go"),TEXT("SPAZIO  Sali / salta via  |  C  Lascia"));
            else if(View->EdgeHint()==2&&Hint.IsEmpty())Hint=Local(TEXT("C   Hang from the edge"),TEXT("C   Appenditi al bordo"));
            if(View->WindowHint()==1)Hint=Local(TEXT("X / Click   Open window"),TEXT("X / Clic   Apri finestra"));
            else if(View->WindowHint()==2)Hint=Local(TEXT("X / Click   Close window"),TEXT("X / Clic   Chiudi finestra"));
            else if(View->AtWindowHang())Hint=Local(TEXT("SPACE   Climb up  |  C   Release"),TEXT("SPAZIO   Sali  |  C   Lascia"));
        }
        if(F->bAlive&&F->StunnedUntil<=F->Tick&&F->IncomingUntil<=F->Tick&&View->LooseHint()!=2)
        {
            if(View->PulleyHint()==1)Hint=Local(TEXT("X   Kick the pulley"),TEXT("X   Calcia la carrucola"));
            else if(View->PulleyHint()==2)Hint=Local(TEXT("The counterweight is coming back..."),TEXT("Il contrappeso sta tornando su..."));
        }
        const int32 StairHint=View->StairCueHint();
        if(StairHint==1)Hint=Local(TEXT("Excuse me! Hold Left Ctrl to make room"),TEXT("Permesso! Tieni Ctrl sinistro per spostarti"));
        if(StairHint==2)Hint=Local(TEXT("Hey, watch where you're going!"),TEXT("Ehi, fai attenzione!"));
        if(Hint.IsEmpty()&&View->LooseHint()==1)Hint=Local(TEXT("X   Pick up"),TEXT("X   Raccogli"));
        else if(Hint.IsEmpty()&&View->LooseHint()==2)Hint=Local(TEXT("X   Drop   |   E   Throw"),TEXT("X   Posa   |   E   Lancia"));
        if(!Hint.IsEmpty())
        {
            const float Width=FMath::Min(W-2*M,340*U),Y=H*.77f;
            Card((W-Width)*.5f,Y,Width,42*U);Center(Hint,Y+9*U,1.12f,HintColor);
            if(F->IncomingUntil>F->Tick&&F->bAlive&&F->StunnedUntil<=F->Tick)
                DrawRect(HintColor,(W-Width)*.5f,Y+39*U,Width*View->IncomingFraction(),3*U);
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
        DrawRect(Ivory,W*.5f-3*U,H*.5f-1*U,6*U,2*U);
        DrawRect(Ivory,W*.5f-1*U,H*.5f-3*U,2*U,6*U);
        if(View->ClientOptions().bHints&&PlayerOwner->IsInputKeyDown(EKeys::F1))
        {
        for(int32 I=0;I<6;++I)
            DrawRect(FLinearColor(.02f,.016f,.012f,.12f+.1f*I),M,H-M-45*U+I*7.5f*U,W-2*M,7.5f*U+1.f);
        Center(Local(TEXT("WASD  Walk  |  Shift  Run  |  Q  Lock  |  E  Strike  |  F  Parry  |  X  Take / Pulley"),TEXT("WASD  Cammina  |  Shift  Corri  |  Q  Aggancia  |  E  Colpisci  |  F  Para  |  X  Prendi / Carrucola")),H-M-39*U,.82f,Ivory);
        Center(Local(TEXT("Mouse  Camera  |  Right Mouse  Look back  |  Space  Jump / Grab  |  C  Hang / Let go / Drop  |  G  Social  |  ESC  Menu"),TEXT("Mouse  Camera  |  Tasto destro  Guarda dietro  |  Spazio  Salta / Afferra  |  C  Appenditi / Lascia / Scendi  |  G  Sociale  |  ESC  Menu")),H-M-20*U,.78f,Muted);
        }
        if(View->IsLocalMenuOpen())
        {
            Card(W*.2f,H*.3f,W*.6f,88*U);
            Center(Local(TEXT("MATCH CONTINUES"),TEXT("LA PARTITA CONTINUA")),H*.3f+14*U,1.2f,Gold);
            Center(View->CanRestartTraining()?
                Local(TEXT("TAB  Resume  |  BACKSPACE  Restart  |  ESC  Menu"),TEXT("TAB  Riprendi  |  BACKSPACE  Ricomincia  |  ESC  Menu")):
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
        if(M.bBusy)Line(Local(TEXT("Please complete the current action / browser login"),TEXT("Completa l'azione o l'accesso nel browser")));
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
