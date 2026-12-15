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
#include "HAL/PlatformTime.h"
#include "HAL/PlatformMisc.h"
#include "Misc/Paths.h"
#include "Misc/FileHelper.h"
#include "UnrealClient.h"
#include "InputCoreTypes.h"
#include "Internationalization/Internationalization.h"
#include "Internationalization/Culture.h"

namespace
{
    const TCHAR* Choices[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
    const TCHAR* Difficulties[]={TEXT("beginner"),TEXT("standard"),TEXT("expert")};
    FString L(const TCHAR* En,const TCHAR* It)
    {return FInternationalization::Get().GetCurrentCulture()->GetTwoLetterISOLanguageName()==TEXT("it")?It:En;}
}
void AMaskyrPracticeView::CancelTraining()
{
    if(TrainingRequest.IsValid()){TrainingRequest->OnProcessRequestComplete().Unbind();TrainingRequest->CancelRequest();TrainingRequest.Reset();}
}
void AMaskyrPracticeView::EnterGameMenu()
{
    CancelTraining();ResetTrainingResult();CloseSocket();VerticalLatest.Reset();Visuals.Empty();HighestSent=LockedId=NearbyLink=SocialCandidate=0;
    VerticalAction=TEXT("none");VerticalActionTarget=VerticalActionLink=0;NextInput=0;Controls.bMenu=false;CameraMotion.Reset();ScorePulse.Reset();IncomingCue.Reset();Dust.Reset();bOptionsOpen=false;bCameraOriginReady=false;
    Controls.Distance=650;Controls.Pitch=30;
    bTerminal=bFailed=false;bGameMenu=true;
    if(IsValid(Stage))Stage->ResetMatchBodies();
    PreviewChoice=-1;
    if(IsValid(Audio)){Audio->Destroy();Audio=nullptr;}
    VerticalCharacter=Choices[TrainingChoice];
    // Character on the right, left of frame reserved for menu; clear street in front of the buildings.
    SetActorLocationAndRotation(FVector(-1700,-2000,235),FVector(1,.04,-.24).Rotation());
    UpdateTrainingPreview(FPlatformTime::Seconds());
    Status=L(TEXT("MASKYR | Main menu"),TEXT("MASKYR | Menu principale"));
}
void AMaskyrPracticeView::GameMenuTick()
{
    auto* PC=GetWorld()->GetFirstPlayerController();
    const double Now=FPlatformTime::Seconds();
    UpdateTrainingPreview(Now);
    if(ReviewCaptureTick(Now))return;
    if(!PC||!FApp::HasFocus()||TrainingRequest.IsValid())return;
    if(bOptionsOpen)
    {
        if(PC->WasInputKeyJustPressed(EKeys::Escape)||PC->WasInputKeyJustPressed(EKeys::O)){bOptionsOpen=false;return;}
        bool Changed=true;
        if(PC->WasInputKeyJustPressed(EKeys::One))Options.Quality=0;
        else if(PC->WasInputKeyJustPressed(EKeys::Two))Options.Quality=1;
        else if(PC->WasInputKeyJustPressed(EKeys::Three))Options.Quality=2;
        else if(PC->WasInputKeyJustPressed(EKeys::F))Options.CycleFrameLimit();
        else if(PC->WasInputKeyJustPressed(EKeys::V))Options.bVSync=!Options.bVSync;
        else if(PC->WasInputKeyJustPressed(EKeys::M))Options.Sensitivity=(Options.Sensitivity+1)%3;
        else if(PC->WasInputKeyJustPressed(EKeys::H))Options.bHints=!Options.bHints;
        else Changed=false;
        if(Changed)ApplyClientOptions(true);
        return;
    }
    if(PC->WasInputKeyJustPressed(EKeys::O)){bOptionsOpen=true;return;}
    bool bSelectionChanged=false;
    if(PC->WasInputKeyJustPressed(EKeys::Left)||PC->WasInputKeyJustPressed(EKeys::Right))
    {
        TrainingChoice=(TrainingChoice+(PC->WasInputKeyJustPressed(EKeys::Right)?1:7))%8;
        VerticalCharacter=Choices[TrainingChoice];bSelectionChanged=true;
    }
    if(PC->WasInputKeyJustPressed(EKeys::P)){TrainingPalette=TrainingPalette==8?4:TrainingPalette+2;bSelectionChanged=true;}
    if(PC->WasInputKeyJustPressed(EKeys::D)){TrainingDifficulty=(TrainingDifficulty+1)%3;bSelectionChanged=true;}
    if(bSelectionChanged)SaveTrainingPreferences();
    if(PC->WasInputKeyJustPressed(EKeys::Enter))RequestTraining();
    if(PC->WasInputKeyJustPressed(EKeys::Escape))PC->ConsoleCommand(TEXT("quit"));
}
void AMaskyrPracticeView::RequestTraining()
{
    if(!bGameMenu||TrainingRequest.IsValid())return;
    auto Json=MakeShared<FJsonObject>();Json->SetStringField(TEXT("character"),VerticalCharacter);Json->SetNumberField(TEXT("palette"),TrainingPalette);Json->SetStringField(TEXT("difficulty"),Difficulties[TrainingDifficulty]);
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
    FString Match,Key,ReceivedMode,ReceivedDifficulty;TSharedPtr<FJsonObject> Root;
    if(!bSuccess||!Response.IsValid()||Response->GetResponseCode()!=200||Response->GetContentAsString().Len()>2048||
       !FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Response->GetContentAsString()),Root)||!Root.IsValid()||
       !Root->TryGetStringField(TEXT("matchId"),Match)||!Root->TryGetStringField(TEXT("ticket"),Key)||
       !Root->TryGetStringField(TEXT("mode"),ReceivedMode)||ReceivedMode!=TEXT("deathmatch")||
       !Root->TryGetStringField(TEXT("difficulty"),ReceivedDifficulty)||ReceivedDifficulty!=Difficulties[TrainingDifficulty])
    {Status=L(TEXT("Training unavailable. Check Docker or retry."),TEXT("Allenamento non disponibile. Controlla Docker o riprova."));return;}
    Mode=ReceivedMode;bGameMenu=false;ResultKey=Key;
    if(IsValid(Stage))Stage->ResetMatchBodies();PreviewChoice=-1;
    if(!BuildMap(TEXT("hollow-district-v2-study"))||!ConnectMatch(Match,Key))
    {EnterGameMenu();Status=L(TEXT("Unable to start training"),TEXT("Impossibile avviare allenamento"));}
}

void AMaskyrPracticeView::UpdateTrainingPreview(double Now)
{
    if(!IsValid(Stage))return;
    if(PreviewChoice!=TrainingChoice){Stage->ResetMatchBodies();PreviewChoice=TrainingChoice;}
    const FTransform World(FRotator(0,175+8*FMath::Sin(Now*.45),0),FVector(-1300,-1875,100));
    Stage->BeginBodies();
    if(Stage->HasSkinned())
    {
        if(!Stage->AddSkinnedBody(1000,TrainingChoice,TEXT("grounded"),0,false,false,true,World)){Stage->ResetMatchBodies();return;}
    }
    else
    {
        FMaskyrGait Gait;Gait.Reset(1000);
        Stage->AddBody(TrainingChoice,Gait.Sample(1000,0,Now),true,World);
    }
    Stage->EndBodies();
}

bool AMaskyrPracticeView::ReviewCaptureTick(double Now)
{
    if(ReviewCaptureFile.IsEmpty())return false;
    if(ReviewCaptureStarted==0)ReviewCaptureStarted=Now;
    if(!bReviewCaptureRequested&&Now-ReviewCaptureStarted>=3.0&&IsValid(Stage)&&PreviewChoice==TrainingChoice)
    {
        FScreenshotRequest::RequestScreenshot(ReviewCaptureFile,true,false);
        bReviewCaptureRequested=true;
    }
    if((bReviewCaptureRequested&&FPaths::FileExists(ReviewCaptureFile))||Now-ReviewCaptureStarted>15.)
        FPlatformMisc::RequestExit(false);
    return true;
}

void AMaskyrPracticeView::ResetTrainingResult()
{
    if(TrainingResultRequest.IsValid())
    {
        TrainingResultRequest->OnProcessRequestComplete().Unbind();
        TrainingResultRequest->CancelRequest();TrainingResultRequest.Reset();
    }
    ResultKey.Empty();ResultAttempts=0;SoloResult.Reset();
}
void AMaskyrPracticeView::RequestTrainingResult()
{
    if(!bNativeGame||!bTerminal||bFailed||bGameMenu||!VerticalLatest.IsSet()||
       VerticalLatest->State!=TEXT("finished")||!CanRetryTrainingResult()||
       !FMaskyrPracticeWire::Ticket(ResultKey))return;
    FGuid MatchId;
    if(!FGuid::ParseExact(ActiveMatch,EGuidFormats::DigitsWithHyphens,MatchId)||!MatchId.IsValid())return;
    ++ResultAttempts;
    TrainingResultRequest=FHttpModule::Get().CreateRequest();
    TrainingResultRequest->SetURL(TEXT("http://127.0.0.1:8099/training/result/")+MatchId.ToString(EGuidFormats::DigitsWithHyphens));
    TrainingResultRequest->SetVerb(TEXT("GET"));
    TrainingResultRequest->SetHeader(TEXT("Authorization"),TEXT("Bearer ")+ResultKey);
    TrainingResultRequest->SetTimeout(5);
    TrainingResultRequest->OnProcessRequestComplete().BindUObject(this,&AMaskyrPracticeView::OnTrainingResult);
    if(!TrainingResultRequest->ProcessRequest())
    {
        TrainingResultRequest->OnProcessRequestComplete().Unbind();TrainingResultRequest.Reset();
        if(ResultAttempts>=3)ResultKey.Empty();
    }
}
void AMaskyrPracticeView::OnTrainingResult(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess)
{
    if(Request!=TrainingResultRequest)return;
    TrainingResultRequest.Reset();
    if(!bNativeGame||!bTerminal||bGameMenu||bFailed||!VerticalLatest.IsSet()||VerticalLatest->State!=TEXT("finished"))
    {ResultKey.Empty();return;}
    FMaskyrTrainingResult Result;
    if(bSuccess&&Response.IsValid()&&Response->GetResponseCode()==200&&Response->GetContent().Num()<=4096&&
       FMaskyrVerticalWire::DecodeTrainingResult(Response->GetContentAsString(),VerticalLatest->Score,TrainingChoice,Result))
    {SoloResult=MoveTemp(Result);ResultKey.Empty();}
    else if(ResultAttempts>=3)ResultKey.Empty();
}

void AMaskyrPracticeView::ReviewTrainingTick(double Now)
{
    if(ReviewCaptureStarted==0)ReviewCaptureStarted=Now;
    if(Now-ReviewCaptureStarted>35.||bFailed){FPlatformMisc::RequestExit(false);return;}
    if(bGameMenu&&!bReviewTrainingStarted)
    {bReviewTrainingStarted=true;RequestTraining();return;}
    if(!VerticalLatest.IsSet()||!IsValid(Stage))return;
    const auto& F=VerticalLatest.GetValue();
    const auto* Own=F.Bodies.FindByPredicate([&F](const FMaskyrVerticalBody& B){return B.Id==F.OwnId;});
    if(!Own)return;
    if(!bReviewOriginReady&&F.State==TEXT("running")&&F.Tick<30&&F.bAlive)
    {ReviewOrigin=Own->Position;bReviewOriginReady=true;}
    if(!bReviewCaptureRequested&&bReviewOriginReady&&FMaskyrPresentation::TrainingCaptureReady(F,TrainingChoice,TrainingPalette,Stage->HasSkinned(),ReviewOrigin))
    {
        auto O=MakeShared<FJsonObject>();O->SetNumberField(TEXT("tick"),F.Tick);O->SetNumberField(TEXT("ack"),F.Ack);
        O->SetNumberField(TEXT("bodies"),F.Bodies.Num());O->SetNumberField(TEXT("palette"),TrainingPalette);
        O->SetStringField(TEXT("character"),VerticalCharacter);O->SetNumberField(TEXT("appearance"),Own->Appearance);
        O->SetNumberField(TEXT("distanceMetres"),FVector::Dist(ReviewOrigin,Own->Position));O->SetBoolField(TEXT("skinned"),true);
        if(!FJsonSerializer::Serialize(O,TJsonWriterFactory<>::Create(&ReviewEvidence))){FPlatformMisc::RequestExit(false);return;}
        FScreenshotRequest::RequestScreenshot(ReviewCaptureFile,true,false);bReviewCaptureRequested=true;
    }
    else if(bReviewCaptureRequested&&FPaths::FileExists(ReviewCaptureFile))
    {
        // Evidence is generated only after a real rendered screenshot and acknowledged movement.
        if(!FPaths::FileExists(ReviewCaptureFile+TEXT(".json")))
            FFileHelper::SaveStringToFile(ReviewEvidence,*(ReviewCaptureFile+TEXT(".json")));
        FPlatformMisc::RequestExit(false);
    }
}
