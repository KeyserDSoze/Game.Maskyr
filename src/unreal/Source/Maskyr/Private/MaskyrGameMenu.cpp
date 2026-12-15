#include "MaskyrPracticeView.h"
#include "MaskyrStudyStage.h"
#include "Engine/World.h"
#include "GameFramework/PlayerController.h"
#include "HttpModule.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonWriter.h"
#include "Serialization/JsonSerializer.h"
#include "Misc/App.h"
#include "InputCoreTypes.h"
#include "Internationalization/Internationalization.h"
#include "Internationalization/Culture.h"

namespace
{
    const TCHAR* Choices[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
    FString L(const TCHAR* En,const TCHAR* It)
    {return FInternationalization::Get().GetCurrentCulture()->GetTwoLetterISOLanguageName()==TEXT("it")?It:En;}
}
void AMaskyrPracticeView::CancelTraining()
{
    if(TrainingRequest.IsValid()){TrainingRequest->OnProcessRequestComplete().Unbind();TrainingRequest->CancelRequest();TrainingRequest.Reset();}
}
void AMaskyrPracticeView::EnterGameMenu()
{
    CancelTraining();CloseSocket();VerticalLatest.Reset();Visuals.Empty();HighestSent=LockedId=NearbyLink=SocialCandidate=0;
    VerticalAction=TEXT("none");VerticalActionTarget=VerticalActionLink=0;NextInput=0;Controls.bMenu=false;CameraMotion.Reset();ScorePulse.Reset();bCameraOriginReady=false;
    Controls.Distance=650;Controls.Pitch=30;
    bTerminal=bFailed=false;bGameMenu=true;
    if(IsValid(Stage))Stage->ResetMatchBodies();
    if(IsValid(Audio)){Audio->Destroy();Audio=nullptr;}
    VerticalCharacter=Choices[TrainingChoice];
    SetActorLocationAndRotation(FVector(-1800,-1600,1300),FVector(1800,1600,-1300).Rotation());
    Status=L(TEXT("MASKYR | Main menu"),TEXT("MASKYR | Menu principale"));
}
void AMaskyrPracticeView::GameMenuTick()
{
    auto* PC=GetWorld()->GetFirstPlayerController();
    if(!PC||!FApp::HasFocus()||TrainingRequest.IsValid())return;
    if(PC->WasInputKeyJustPressed(EKeys::Left)||PC->WasInputKeyJustPressed(EKeys::Right))
    {
        TrainingChoice=(TrainingChoice+(PC->WasInputKeyJustPressed(EKeys::Right)?1:7))%8;
        VerticalCharacter=Choices[TrainingChoice];
    }
    if(PC->WasInputKeyJustPressed(EKeys::P))TrainingPalette=TrainingPalette==8?4:TrainingPalette+2;
    if(PC->WasInputKeyJustPressed(EKeys::Enter))RequestTraining();
    if(PC->WasInputKeyJustPressed(EKeys::Escape))PC->ConsoleCommand(TEXT("quit"));
}
void AMaskyrPracticeView::RequestTraining()
{
    if(!bGameMenu||TrainingRequest.IsValid())return;
    auto Json=MakeShared<FJsonObject>();Json->SetStringField(TEXT("character"),VerticalCharacter);Json->SetNumberField(TEXT("palette"),TrainingPalette);
    FString Body;if(!FJsonSerializer::Serialize(Json,TJsonWriterFactory<>::Create(&Body)))return;
    TrainingRequest=FHttpModule::Get().CreateRequest();
    TrainingRequest->SetURL(TEXT("http://127.0.0.1:8099/training/session"));
    TrainingRequest->SetVerb(TEXT("POST"));TrainingRequest->SetHeader(TEXT("Content-Type"),TEXT("application/json"));
    TrainingRequest->SetHeader(TEXT("X-Maskyr-Local"),TEXT("1"));TrainingRequest->SetContentAsString(Body);TrainingRequest->SetTimeout(5);
    TrainingRequest->OnProcessRequestComplete().BindUObject(this,&AMaskyrPracticeView::OnTrainingResponse);
    Status=L(TEXT("Preparing training..."),TEXT("Preparazione allenamento..."));
    if(!TrainingRequest->ProcessRequest()){CancelTraining();Status=L(TEXT("Start Docker services and retry"),TEXT("Avvia i servizi Docker e riprova"));}
}
void AMaskyrPracticeView::OnTrainingResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess)
{
    if(Request!=TrainingRequest)return;
    TrainingRequest.Reset();
    if(!bGameMenu)return;
    FString Match,Key,ReceivedMode;TSharedPtr<FJsonObject> Root;
    if(!bSuccess||!Response.IsValid()||Response->GetResponseCode()!=200||Response->GetContentAsString().Len()>2048||
       !FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Response->GetContentAsString()),Root)||!Root.IsValid()||
       !Root->TryGetStringField(TEXT("matchId"),Match)||!Root->TryGetStringField(TEXT("ticket"),Key)||
       !Root->TryGetStringField(TEXT("mode"),ReceivedMode)||ReceivedMode!=TEXT("deathmatch"))
    {Status=L(TEXT("Training unavailable. Check Docker or retry."),TEXT("Allenamento non disponibile. Controlla Docker o riprova."));return;}
    Mode=ReceivedMode;bGameMenu=false;
    if(!BuildMap(TEXT("hollow-district-v2-study"))||!ConnectMatch(Match,Key))
    {EnterGameMenu();Status=L(TEXT("Unable to start training"),TEXT("Impossibile avviare allenamento"));}
}
