#include "MaskyrPracticeView.h"
#include "MaskyrStudyStage.h"
#include "Camera/CameraComponent.h"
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
#include "Engine/PointLight.h"
#include "Components/PointLightComponent.h"
#include "MaskyrLanguage.h"
#include "MaskyrSignInScreen.h"
#include "Engine/GameViewportClient.h"
#include "Framework/Application/SlateApplication.h"
#include "Misc/ConfigCacheIni.h"

namespace
{
    const TCHAR* Choices[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
    const TCHAR* Difficulties[]={TEXT("beginner"),TEXT("standard"),TEXT("expert")};
    FString L(const TCHAR* En,const TCHAR* It)
    {return MaskyrLanguage::Pick(En,It);}
}
void AMaskyrPracticeView::CancelTraining()
{
    if(TrainingRequest.IsValid()){TrainingRequest->OnProcessRequestComplete().Unbind();TrainingRequest->CancelRequest();TrainingRequest.Reset();}
}
// Release the local allocation even if the WebSocket has not finished closing.
void AMaskyrPracticeView::LeaveTraining()
{
    FGuid Id;
    // A seat with friends is given up by closing the connection; there is no allocation to free.
    if(!bSoloTraining||bRoomMatch||TrainingLeaveRequest.IsValid()||!FMaskyrPracticeWire::Ticket(ResultKey)||
       !FGuid::ParseExact(ActiveMatch,EGuidFormats::DigitsWithHyphens,Id)||!Id.IsValid())return;
    PreviousTrainingMatch=ActiveMatch;PreviousTrainingTicket=ResultKey;
    TrainingLeaveRequest=FHttpModule::Get().CreateRequest();
    TrainingLeaveRequest->SetURL(ServerUrl(8099,TEXT("/training/session/")+Id.ToString(EGuidFormats::DigitsWithHyphens)+TEXT("/leave")));
    TrainingLeaveRequest->SetVerb(TEXT("POST"));
    TrainingLeaveRequest->SetHeader(TEXT("Authorization"),TEXT("Bearer ")+ResultKey);
    TrainingLeaveRequest->SetHeader(TEXT("X-Maskyr-Local"),TEXT("1"));
    TrainingLeaveRequest->SetContentAsString(TEXT(""));
    TrainingLeaveRequest->SetTimeout(5);
    TrainingLeaveRequest->OnProcessRequestComplete().BindUObject(this,&AMaskyrPracticeView::OnTrainingLeave);
    if(!TrainingLeaveRequest->ProcessRequest())
    {
        TrainingLeaveRequest->OnProcessRequestComplete().Unbind();TrainingLeaveRequest.Reset();
        UE_LOG(LogTemp,Warning,TEXT("Maskyr could not release the local training session"));
    }
}
void AMaskyrPracticeView::OnTrainingLeave(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess)
{
    if(Request!=TrainingLeaveRequest)return;
    TrainingLeaveRequest.Reset();
    if(!bSuccess||!Response.IsValid()||Response->GetResponseCode()!=204)
        UE_LOG(LogTemp,Warning,TEXT("Maskyr local training release did not complete"));
    if(bSuccess&&Response.IsValid()&&Response->GetResponseCode()==204)
    {PreviousTrainingMatch.Empty();PreviousTrainingTicket.Empty();}
    const bool bStart=bStartAfterLeave;bStartAfterLeave=false;
    if(bStart&&(bGameMenu||(bMenuMode&&bInMenu)))RequestTraining();
}
void AMaskyrPracticeView::EnterGameMenu()
{
    LeaveTraining();CancelTraining();ResetTrainingResult();CloseSocket();ResetMatchState();
    Controls.Distance=650;Controls.Pitch=30;
    bOptionsOpen=false;bGameMenu=true;
    VerticalCharacter=Choices[TrainingChoice];
    ConfigureGameMenuPresentation(true);
    SetActorLocationAndRotation(FVector(100,-725,240),FVector(1,.18,-.42).Rotation());
    UpdateTrainingPreview(FPlatformTime::Seconds());
    Status=L(TEXT("MASKYR | Main menu"),TEXT("MASKYR | Menu principale"));
}
void AMaskyrPracticeView::ConfigureGameMenuPresentation(bool bEnabled)
{
    if(auto* PC=GetWorld()->GetFirstPlayerController())
    {
        PC->SetShowMouseCursor(bEnabled);
        if(bEnabled)
        {
            FInputModeGameAndUI Input;
            Input.SetLockMouseToViewportBehavior(EMouseLockMode::DoNotLock).SetHideCursorDuringCapture(false);
            PC->SetInputMode(Input);
        }
        else PC->SetInputMode(FInputModeGameOnly());
    }
    if(!bEnabled)
    {
        if(IsValid(PreviewFill))PreviewFill->Destroy();
        PreviewFill=nullptr;
        Camera->SetFieldOfView(75.f);
        return;
    }
    Camera->SetFieldOfView(60.f);
    if(!IsValid(PreviewFill))
    {
        PreviewFill=GetWorld()->SpawnActor<APointLight>(FVector(265,-765,315),FRotator::ZeroRotator);
        if(IsValid(PreviewFill))
            if(auto* Light=Cast<UPointLightComponent>(PreviewFill->GetLightComponent()))
            {
                Light->SetMobility(EComponentMobility::Movable);
                Light->SetIntensity(4200.f);
                Light->SetAttenuationRadius(650.f);
                Light->SetLightColor(FLinearColor(.72f,.84f,1.f));
                Light->SetCastShadows(false);
            }
    }
}
bool AMaskyrPracticeView::HandleGameMenuAction(EMaskyrGameMenuAction Action)
{
    bool bSelectionChanged=false,bChanged=false;
    switch(Action)
    {
        case EMaskyrGameMenuAction::PreviousCharacter:
            TrainingChoice=(TrainingChoice+7)%8;VerticalCharacter=Choices[TrainingChoice];bSelectionChanged=true;break;
        case EMaskyrGameMenuAction::NextCharacter:
            TrainingChoice=(TrainingChoice+1)%8;VerticalCharacter=Choices[TrainingChoice];bSelectionChanged=true;break;
        case EMaskyrGameMenuAction::Palette:
            TrainingPalette=TrainingPalette==8?4:TrainingPalette+2;bSelectionChanged=true;break;
        case EMaskyrGameMenuAction::Difficulty:
            TrainingDifficulty=(TrainingDifficulty+1)%3;bSelectionChanged=true;break;
        case EMaskyrGameMenuAction::Mode:
            TrainingMode=(TrainingMode+1)%MaskyrTrainingModeCount;bSelectionChanged=true;break;
        case EMaskyrGameMenuAction::StartTraining:
            // In a room the same button starts the match for everyone, and only its host may.
            if(!InRoom())RequestTraining();
            else if(Room.IsSet()&&Room->bHost&&!Room->bPlaying)bStartRoom=true;
            return true;
        case EMaskyrGameMenuAction::Options:bOptionsOpen=true;CurrentTab=EMaskyrHomeTab::Settings;return true;
        case EMaskyrGameMenuAction::Exit:
            if(auto* PC=GetWorld()->GetFirstPlayerController())PC->ConsoleCommand(TEXT("quit"));
            return true;
        case EMaskyrGameMenuAction::Quality:
            Options.Quality=(Options.Quality+1)%4;bChanged=true;break;
        case EMaskyrGameMenuAction::FrameLimit:
            Options.CycleFrameLimit();bChanged=true;break;
        case EMaskyrGameMenuAction::VSync:
            Options.bVSync=!Options.bVSync;bChanged=true;break;
        case EMaskyrGameMenuAction::Sensitivity:
            Options.Sensitivity=(Options.Sensitivity+1)%3;bChanged=true;break;
        case EMaskyrGameMenuAction::Hints:
            Options.bHints=!Options.bHints;bChanged=true;break;
        case EMaskyrGameMenuAction::CloseOptions:bOptionsOpen=false;CurrentTab=EMaskyrHomeTab::Play;return true;
        case EMaskyrGameMenuAction::Language:ToggleLanguage();return true;
        case EMaskyrGameMenuAction::None:return false;
    }
    if(bSelectionChanged)SaveTrainingPreferences();
    if(bChanged)ApplyClientOptions(true);
    return bSelectionChanged||bChanged;
}
void AMaskyrPracticeView::GameMenuTick()
{
    auto* PC=GetWorld()->GetFirstPlayerController();
    const double Now=FPlatformTime::Seconds();
    UpdateTrainingPreview(Now);
    if(ReviewCaptureTick(Now))return;
    if(!PC||!FApp::HasFocus()||TrainingRequest.IsValid())return;
    if(PC->WasInputKeyJustPressed(EKeys::LeftMouseButton))
    {
        float MouseX=0,MouseY=0;int32 Width=0,Height=0;
        if(PC->GetMousePosition(MouseX,MouseY))
        {
            PC->GetViewportSize(Width,Height);
            const auto MenuLayout=FMaskyrPresentation::GameMenu(static_cast<float>(Width),static_cast<float>(Height));
            const auto Action=bOptionsOpen?MenuLayout.OptionsActionAt(MouseX,MouseY):MenuLayout.MainActionAt(MouseX,MouseY);
            if(HandleGameMenuAction(Action))return;
        }
    }
    GameMenuKeys(PC);
}
void AMaskyrPracticeView::GameMenuKeys(APlayerController* PC)
{
    if(bOptionsOpen)
    {
        if(PC->WasInputKeyJustPressed(EKeys::Escape)||PC->WasInputKeyJustPressed(EKeys::O))
        {HandleGameMenuAction(EMaskyrGameMenuAction::CloseOptions);return;}
        if(PC->WasInputKeyJustPressed(EKeys::One)){Options.Quality=0;ApplyClientOptions(true);}
        else if(PC->WasInputKeyJustPressed(EKeys::Two)){Options.Quality=1;ApplyClientOptions(true);}
        else if(PC->WasInputKeyJustPressed(EKeys::Three)){Options.Quality=2;ApplyClientOptions(true);}
        else if(PC->WasInputKeyJustPressed(EKeys::Four)){Options.Quality=3;ApplyClientOptions(true);}
        else if(PC->WasInputKeyJustPressed(EKeys::F))HandleGameMenuAction(EMaskyrGameMenuAction::FrameLimit);
        else if(PC->WasInputKeyJustPressed(EKeys::V))HandleGameMenuAction(EMaskyrGameMenuAction::VSync);
        else if(PC->WasInputKeyJustPressed(EKeys::M))HandleGameMenuAction(EMaskyrGameMenuAction::Sensitivity);
        else if(PC->WasInputKeyJustPressed(EKeys::H))HandleGameMenuAction(EMaskyrGameMenuAction::Hints);
        else if(PC->WasInputKeyJustPressed(EKeys::L))HandleGameMenuAction(EMaskyrGameMenuAction::Language);
        return;
    }
    if(PC->WasInputKeyJustPressed(EKeys::O)){HandleGameMenuAction(EMaskyrGameMenuAction::Options);return;}
    if(PC->WasInputKeyJustPressed(EKeys::Left))HandleGameMenuAction(EMaskyrGameMenuAction::PreviousCharacter);
    else if(PC->WasInputKeyJustPressed(EKeys::Right))HandleGameMenuAction(EMaskyrGameMenuAction::NextCharacter);
    else if(PC->WasInputKeyJustPressed(EKeys::P))HandleGameMenuAction(EMaskyrGameMenuAction::Palette);
    else if(PC->WasInputKeyJustPressed(EKeys::D))HandleGameMenuAction(EMaskyrGameMenuAction::Difficulty);
    else if(PC->WasInputKeyJustPressed(EKeys::M))HandleGameMenuAction(EMaskyrGameMenuAction::Mode);
    else if(PC->WasInputKeyJustPressed(EKeys::Enter))HandleGameMenuAction(EMaskyrGameMenuAction::StartTraining);
    // In the home screen Escape never closes the game; the button does.
    else if(!bMenuMode&&PC->WasInputKeyJustPressed(EKeys::Escape))HandleGameMenuAction(EMaskyrGameMenuAction::Exit);
}
void AMaskyrPracticeView::RequestTraining()
{
    const bool bFromProfile=bMenuMode&&bInMenu;
    if((!bGameMenu&&!bFromProfile)||TrainingRequest.IsValid())return;
    if(TrainingLeaveRequest.IsValid())
    {
        bStartAfterLeave=true;
        Status=L(TEXT("Closing previous test..."),TEXT("Chiusura del test precedente..."));return;
    }
    if(VerticalCharacter.IsEmpty())VerticalCharacter=Choices[TrainingChoice];
    auto Json=MakeShared<FJsonObject>();Json->SetStringField(TEXT("character"),VerticalCharacter);Json->SetNumberField(TEXT("palette"),TrainingPalette);Json->SetStringField(TEXT("difficulty"),Difficulties[TrainingDifficulty]);
    Json->SetStringField(TEXT("mode"),MaskyrTrainingModeId(TrainingMode));
    // Names the signed-in account, so the training server can save the result to it.
    if(!Menu.Grant.IsEmpty())Json->SetStringField(TEXT("profileGrant"),Menu.Grant);
    FString Body;if(!FJsonSerializer::Serialize(Json,TJsonWriterFactory<>::Create(&Body)))return;
    TrainingRequest=FHttpModule::Get().CreateRequest();
    TrainingRequest->SetURL(ServerUrl(8099,TEXT("/training/session")));
    TrainingRequest->SetVerb(TEXT("POST"));TrainingRequest->SetHeader(TEXT("Content-Type"),TEXT("application/json"));
    TrainingRequest->SetHeader(TEXT("X-Maskyr-Local"),TEXT("1"));TrainingRequest->SetContentAsString(Body);TrainingRequest->SetTimeout(5);
    if(!PreviousTrainingMatch.IsEmpty()&&FMaskyrPracticeWire::Ticket(PreviousTrainingTicket))
    {
        TrainingRequest->SetHeader(TEXT("X-Maskyr-Previous-Session"),PreviousTrainingMatch);
        TrainingRequest->SetHeader(TEXT("Authorization"),TEXT("Bearer ")+PreviousTrainingTicket);
    }
    TrainingRequest->OnProcessRequestComplete().BindUObject(this,&AMaskyrPracticeView::OnTrainingResponse);
    Status=L(TEXT("Preparing training..."),TEXT("Preparazione allenamento..."));
    if(!TrainingRequest->ProcessRequest()){CancelTraining();Status=L(TEXT("Start Docker services and retry"),TEXT("Avvia i servizi Docker e riprova"));}
}
void AMaskyrPracticeView::OnTrainingResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess)
{
    if(Request!=TrainingRequest)return;
    TrainingRequest.Reset();
    const bool bFromProfile=bMenuMode&&bInMenu;
    if(!bGameMenu&&!bFromProfile)return;
    FString Match,Key,ReceivedMode,ReceivedDifficulty;TSharedPtr<FJsonObject> Root;
    if(!bSuccess||!Response.IsValid()||Response->GetResponseCode()!=200||Response->GetContentAsString().Len()>2048||
       !FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Response->GetContentAsString()),Root)||!Root.IsValid()||
       !Root->TryGetStringField(TEXT("matchId"),Match)||!Root->TryGetStringField(TEXT("ticket"),Key)||
       !Root->TryGetStringField(TEXT("mode"),ReceivedMode)||ReceivedMode!=MaskyrTrainingModeId(TrainingMode)||
       !Root->TryGetStringField(TEXT("difficulty"),ReceivedDifficulty)||ReceivedDifficulty!=Difficulties[TrainingDifficulty])
    {
        const int32 Code=Response.IsValid()?Response->GetResponseCode():0;
        UE_LOG(LogTemp,Warning,TEXT("Maskyr training allocation failed (HTTP %d)"),Code);
        Status=Code==409?L(TEXT("Previous test is still closing. Retry local test."),TEXT("Il test precedente si sta chiudendo. Riprova il test locale.")):
            L(TEXT("Training unavailable. Check the server and retry."),TEXT("Allenamento non disponibile. Controlla il server e riprova."));
        return;
    }
    PreviousTrainingMatch.Empty();PreviousTrainingTicket.Empty();
    EnterMatch(Match,Key,ReceivedMode,false);
}

// Leaves the menu for a match on the game server: alone against the computer, or with friends.
void AMaskyrPracticeView::EnterMatch(const FString& Match,const FString& Key,const FString& ReceivedMode,bool bFriends)
{
    const bool bFromProfile=bMenuMode&&bInMenu;
    // Every allocation starts with a fresh world, input and observation stream.
    CloseSocket();ResetMatchState();
    Mode=ReceivedMode;bGameMenu=false;ResultKey=Key;ActiveMatch=Match;bRoomMatch=bFriends;
    ConfigureGameMenuPresentation(false);
    if(bFromProfile)
    {
        bInMenu=false;bVertical=bSocialCatalog=bSoloTraining=true;MatchPort=8099;VerticalLinks.Empty();
        if(!IsValid(Stage)||!Stage->EnableSkinned(true))
        {ReturnToMenu();Status=L(TEXT("Local character pack unavailable. Rebuild graphics and retry."),TEXT("Personaggi locali non disponibili. Rigenera la grafica e riprova."));return;}
        if(!LoadVerticalLayout())
        {ReturnToMenu();Status=L(TEXT("Local map unavailable. Rebuild graphics and retry."),TEXT("Mappa locale non disponibile. Rigenera la grafica e riprova."));return;}
    }
    if(!BuildMap(TEXT("hollow-district-v2-study"))||!ConnectMatch(Match,Key))
    {
        if(bMenuMode){ReturnToMenu();Status=L(TEXT("Unable to start local test"),TEXT("Impossibile avviare il test locale"));}
        else{EnterGameMenu();Status=L(TEXT("Unable to start training"),TEXT("Impossibile avviare allenamento"));}
    }
}

void AMaskyrPracticeView::UpdateTrainingPreview(double Now)
{
    if(!IsValid(Stage))return;
    if(PreviewChoice!=TrainingChoice){Stage->ResetMatchBodies();PreviewChoice=TrainingChoice;}
    const FTransform World(FRotator(0,175+8*FMath::Sin(Now*.45),0),FVector(400,-600,100));
    Stage->BeginBodies();
    if(ReviewCombat>=0&&Stage->HasSkinned())
    {
        // Strike tableau: attacker mid-swing with its arc, a fallen body with an impact burst, a runner leaning into a turn.
        const float Phase=FMath::Clamp(ReviewCombat%1000,0,100)/100.f;
        const bool bClose=ReviewCombat>=1000;
        const FVector CameraAt=bClose?FVector(330,-900,200):FVector(690,-380,210),Target=bClose?FVector(560,-560,130):FVector(420,-590,125);
        SetActorLocationAndRotation(CameraAt,(Target-CameraAt).Rotation());
        const FQuat Facing=FQuat(FRotator(0,150,0));
        const FVector Ahead=Facing.RotateVector(FVector(0,1,0));
        const FVector Attacker=FVector(430,-560,100)+Ahead*FMaskyrStrikeFx::Lunge(Phase);
        bool bOk=Stage->AddSkinnedBody(1000,TrainingChoice,TEXT("grounded"),0,true,false,true,FTransform(Facing,Attacker),false,Phase);
        TArray<FTransform> Fx;
        if(FMaskyrStrikeFx::Slash(Phase,Attacker-FVector(0,0,100),FVector2D(Ahead.X,Ahead.Y),Fx))Stage->AddEffect(Fx,true);
        bOk=bOk&&Stage->AddSkinnedBody(1001,(TrainingChoice+3)%8,TEXT("grounded"),0,false,false,true,FTransform(FQuat(FRotator(0,40,0)),FVector(300,-540,100)),false,-1.f,true);
        Fx.Reset();
        if(FMaskyrStrikeFx::Impact(.12f,FVector(300,-540,0),Fx))Stage->AddEffect(Fx,false);
        bOk=bOk&&Stage->AddSkinnedBody(1002,(TrainingChoice+5)%8,TEXT("grounded"),4.6f,false,false,true,
            FTransform(FQuat(FRotator(0,200,0))*FMaskyrLean::Local(4.6f,260.f),FVector(560,-700,100)),false,-1.f,false,75.f);
        // A body in the air shows the take-off pose; a looking-back runner shows the head turn above.
        bOk=bOk&&Stage->AddSkinnedBody(1003,(TrainingChoice+1)%8,TEXT("airborne"),3.f,false,false,true,FTransform(FQuat(FRotator(0,110,0)),FVector(260,-760,160)));
        if(!bOk){Stage->ResetMatchBodies();return;}
        Stage->EndBodies();
        return;
    }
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
    const bool bReady=bReviewHome?bInMenu:IsValid(Stage)&&PreviewChoice==TrainingChoice;
    if(!bReviewCaptureRequested&&Now-ReviewCaptureStarted>=3.0&&bReady)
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
    TrainingResultRequest->SetURL(ServerUrl(8099,TEXT("/training/result/")+MatchId.ToString(EGuidFormats::DigitsWithHyphens)));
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
       FMaskyrVerticalWire::DecodeTrainingResult(Response->GetContentAsString(),VerticalLatest->Score,TrainingChoice,Result,
           VerticalLatest->Mode==TEXT("manhunt")))
    {SoloResult=MoveTemp(Result);ResultKey.Empty();}
    else if(ResultAttempts>=3)ResultKey.Empty();
}

void AMaskyrPracticeView::ReviewTrainingTick(double Now)
{
    if(ReviewCaptureStarted==0)ReviewCaptureStarted=Now;
    if(Now-ReviewCaptureStarted>75.||bFailed){FPlatformMisc::RequestExit(false);return;}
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
        O->SetNumberField(TEXT("speed"),Own->Speed);O->SetNumberField(TEXT("facingX"),Own->Facing.X);O->SetNumberField(TEXT("facingZ"),Own->Facing.Y);
        O->SetNumberField(TEXT("clip"),FMaskyrSkeletalPose::ClipIndex(FMaskyrSkeletalPose::Select(
            Own->Motion,Own->Speed,Own->bWindup,Own->bStaggered)));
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

void AMaskyrPracticeView::RemoveStartScreen()
{
    if(!SignInScreen.IsValid())return;
    if(auto* Viewport=GetWorld()?GetWorld()->GetGameViewport():nullptr)
        Viewport->RemoveViewportWidgetContent(SignInScreen.ToSharedRef());
    SignInScreen.Reset();
}
// Keeps the sign-in form on screen exactly while nobody is signed in or playing as a guest.
void AMaskyrPracticeView::UpdateStartScreen()
{
    const bool bShow=IsStartScreen();
    if(bShow==SignInScreen.IsValid())return;
    if(!bShow)
    {
        RemoveStartScreen();
        if(bInMenu)ConfigureGameMenuPresentation(true);
        // The form had the keyboard; the game takes it back without waiting for a click.
        FSlateApplication::Get().SetAllUserFocusToGameViewport();
        return;
    }
    auto* Viewport=GetWorld()?GetWorld()->GetGameViewport():nullptr;
    if(!Viewport)return;
    CurrentTab=EMaskyrHomeTab::Play;bOptionsOpen=false;
    const TWeakObjectPtr<AMaskyrPracticeView> Weak(this);
    FMaskyrSignInActions Actions;
    Actions.Submit=[Weak](bool bRegister,const FString& Name,const FString& Password)
    {if(Weak.IsValid())Weak->SubmitAccount(bRegister,Name,Password);};
    Actions.PlayAsGuest=[Weak]{if(Weak.IsValid()){Weak->bGuest=true;Weak->Menu.bError=false;}};
    if(bDirect)
    {
        Actions.Server=ServerHost;
        Actions.SetServer=[Weak](const FString& Address){if(Weak.IsValid())Weak->SetServer(Address);};
    }
    Actions.ToggleLanguage=[Weak]{if(Weak.IsValid())Weak->ToggleLanguage();};
    Actions.Quit=[Weak]{if(Weak.IsValid())Weak->HandleGameMenuAction(EMaskyrGameMenuAction::Exit);};
    Actions.Status=[Weak]{return Weak.IsValid()?Weak->AccountMessage():FString();};
    Actions.Busy=[Weak]{return Weak.IsValid()&&(Weak->Menu.bBusy||!Weak->PendingMenuCommand.IsEmpty());};
    SAssignNew(SignInScreen,SMaskyrSignIn).Actions(Actions);
    Viewport->AddViewportWidgetContent(SignInScreen.ToSharedRef(),10);
    if(auto* PC=GetWorld()->GetFirstPlayerController())
    {
        PC->SetShowMouseCursor(true);
        FInputModeUIOnly Input;
        Input.SetWidgetToFocus(SignInScreen->FirstField()).SetLockMouseToViewportBehavior(EMouseLockMode::DoNotLock);
        PC->SetInputMode(Input);
    }
}
void AMaskyrPracticeView::SubmitAccount(bool bRegister,const FString& Name,const FString& Password)
{
    if(!IsStartScreen()||Menu.bBusy||!PendingMenuCommand.IsEmpty())return;
    auto Json=MakeShared<FJsonObject>();
    Json->SetStringField(TEXT("action"),bRegister?TEXT("register"):TEXT("login"));
    Json->SetStringField(TEXT("userName"),Name);Json->SetStringField(TEXT("password"),Password);
    FString Body;
    if(FJsonSerializer::Serialize(Json,TJsonWriterFactory<>::Create(&Body)))PendingMenuCommand=MoveTemp(Body);
}
FString AMaskyrPracticeView::AccountMessage() const
{
    if(Menu.bBusy||!PendingMenuCommand.IsEmpty())return L(TEXT("Please wait..."),TEXT("Attendere..."));
    if(!Menu.bError)return FString();
    const FString& Code=Menu.ErrorCode;
    if(Code==TEXT("invalid-credentials"))return L(TEXT("Wrong user name or password."),TEXT("Nome utente o password errati."));
    if(Code==TEXT("name-taken"))return L(TEXT("That name is already taken."),TEXT("Questo nome \u00E8 gi\u00E0 usato."));
    if(Code==TEXT("weak-password"))return L(TEXT("Password: 8 to 64 characters."),TEXT("Password: da 8 a 64 caratteri."));
    if(Code==TEXT("invalid-user-name"))return L(TEXT("Name: 3 to 20 letters, digits, dot, dash or underscore."),
        TEXT("Nome: da 3 a 20 lettere, cifre, punto, trattino o trattino basso."));
    if(Code==TEXT("locked"))return L(TEXT("Too many attempts. Wait a minute."),TEXT("Troppi tentativi. Aspetta un minuto."));
    if(Code==TEXT("expired"))return L(TEXT("Your session ended. Sign in again."),TEXT("La sessione \u00E8 scaduta. Accedi di nuovo."));
    if(bDirect&&Code==TEXT("offline"))
        return FString::Printf(TEXT("%s %s. %s"),*L(TEXT("No server answers at"),TEXT("Nessun server risponde a")),*ServerHost,
            *L(TEXT("Check the address and that it has been started."),TEXT("Controlla l'indirizzo e che sia avviato.")));
    return L(TEXT("Service unavailable. Check that Docker is running."),TEXT("Servizio non raggiungibile. Controlla che Docker sia avviato."));
}
void AMaskyrPracticeView::ToggleLanguage()
{
    MaskyrLanguage::Choice=MaskyrLanguage::Italian()?0:1;
    if(GConfig)
    {
        GConfig->SetString(TEXT("Maskyr.Client"),TEXT("Language"),MaskyrLanguage::Italian()?TEXT("it"):TEXT("en"),GGameUserSettingsIni);
        GConfig->Flush(false,GGameUserSettingsIni);
    }
    Status=L(TEXT("MASKYR | Main menu"),TEXT("MASKYR | Menu principale"));
}
void AMaskyrPracticeView::OpenHomeTab(EMaskyrHomeTab Next)
{
    if(Next==EMaskyrHomeTab::Account)
    {
        LeaveRoom();
        // A guest goes back to the start screen; an account signs out.
        if(bGuest)bGuest=false;
        else PendingMenuCommand=TEXT("{\"action\":\"logout\"}");
        return;
    }
    CurrentTab=Next;bOptionsOpen=Next==EMaskyrHomeTab::Settings;
}
void AMaskyrPracticeView::HomeInput(APlayerController* PC)
{
    if(TrainingRequest.IsValid())return;
    int32 Width=0,Height=0;PC->GetViewportSize(Width,Height);
    const float W=static_cast<float>(Width),H=static_cast<float>(Height);
    const auto Tabs=FMaskyrPresentation::HomeTabs(W,H,bGuest);
    if(PC->WasInputKeyJustPressed(EKeys::LeftMouseButton))
    {
        float MouseX=0,MouseY=0;
        if(PC->GetMousePosition(MouseX,MouseY))
        {
            const int32 Index=Tabs.IndexAt(MouseX,MouseY);
            if(Index!=INDEX_NONE){OpenHomeTab(Tabs.Tab[Index]);return;}
            const auto Panel=FMaskyrPresentation::GameMenu(W,H);
            if(CurrentTab==EMaskyrHomeTab::Play&&HandleGameMenuAction(Panel.MainActionAt(MouseX,MouseY)))return;
            if(CurrentTab==EMaskyrHomeTab::Settings&&HandleGameMenuAction(Panel.OptionsActionAt(MouseX,MouseY)))return;
        }
    }
    if(PC->WasInputKeyJustPressed(EKeys::Tab))
    {
        // Every section in turn; signing out stays a click.
        for(int32 I=0;I<Tabs.Count;++I)
            if(Tabs.Tab[I]==CurrentTab){OpenHomeTab(Tabs.Tab[(I+1)%(Tabs.Count-1)]);return;}
    }
    if(CurrentTab==EMaskyrHomeTab::Play||CurrentTab==EMaskyrHomeTab::Settings)GameMenuKeys(PC);
    else if(PC->WasInputKeyJustPressed(EKeys::Escape))OpenHomeTab(EMaskyrHomeTab::Play);
}
