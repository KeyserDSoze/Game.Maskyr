#include "MaskyrPracticeView.h"
#include "Camera/CameraComponent.h"
#include "MaskyrStudyStage.h"
#include "MaskyrDaylight.h"
#include "MaskyrPracticeHUD.h"
#include "MaskyrNavigationAudit.h"
#include "Components/LightComponent.h"
#include "Components/DirectionalLightComponent.h"
#include "Engine/DirectionalLight.h"
#include "Engine/Engine.h"
#include "UnrealClient.h"
#include "Engine/SkyLight.h"
#include "Engine/ExponentialHeightFog.h"
#include "Components/ExponentialHeightFogComponent.h"
#include "Engine/PostProcessVolume.h"
#include "Components/SkyLightComponent.h"
#include "Components/SkyAtmosphereComponent.h"
#include "Engine/World.h"
#include "DrawDebugHelpers.h"
#include "HAL/IConsoleManager.h"

#include "GameFramework/PlayerController.h"
#include "HAL/PlatformMisc.h"
#include "HAL/PlatformApplicationMisc.h"
#include "HAL/PlatformTime.h"
#include "Misc/App.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "CollisionQueryParams.h"
#include "InputCoreTypes.h"
#include "MaskyrLanguage.h"
#include "IWebSocket.h"
#include "WebSocketsModule.h"
#include "HttpModule.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonWriter.h"
#include "Serialization/JsonSerializer.h"

namespace
{
    FString Local(const TCHAR* English,const TCHAR* Italian)
    {
        return MaskyrLanguage::Pick(English,Italian);
    }
    FString Archetype(int32 Id)
    {
        switch(Id)
        {
            case 0:return Local(TEXT("Noble / red"),TEXT("Nobile / rosso"));
            case 1:return Local(TEXT("Alchemist / green"),TEXT("Alchimista / verde"));
            case 2:return Local(TEXT("Mercenary / gold"),TEXT("Mercenario / oro"));
            case 3:return Local(TEXT("Phantom / blue"),TEXT("Fantasma / blu"));
            default:return TEXT("");
        }
    }
    FVector BodyPosition(const FMaskyrPublicBody& Body)
    {return FVector(Body.Position.X*100,Body.Position.Y*100,100);}
    FQuat BodyRotation(const FMaskyrPublicBody& Body)
    {return FVector(Body.Facing.X,Body.Facing.Y,0).Rotation().Quaternion();}
}

AMaskyrPracticeView::AMaskyrPracticeView()
{
    PrimaryActorTick.bCanEverTick=true;
    Camera=CreateDefaultSubobject<UCameraComponent>(TEXT("PracticeCamera"));
    SetRootComponent(Camera);
}

void AMaskyrPracticeView::BeginPlay()
{
    Super::BeginPlay();
    bNativeGame=FParse::Param(FCommandLine::Get(),TEXT("MaskyrGame"));
#if !WITH_EDITOR
    if(!FParse::Param(FCommandLine::Get(),TEXT("MaskyrLocalPractice")))bNativeGame=true;
#endif
    if(GetNetMode()!=NM_Standalone||IsRunningDedicatedServer()||
       (!bNativeGame&&!FParse::Param(FCommandLine::Get(),TEXT("MaskyrLocalPractice")))){Destroy();return;}
#if UE_BUILD_SHIPPING
    Destroy();return;
#endif
    Status=Local(TEXT("Connecting"),TEXT("Connessione"));
    if(bNativeGame)
        if(auto* PC=GetWorld()->GetFirstPlayerController()){PC->bAutoManageActiveCameraTarget=false;PC->SetViewTarget(this);}
    // The launcher gives each local process its own one-use ticket.
    // Never use URL query parameters, command line, or log output for the ticket.
    FString InitialTicket=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_TICKET"));
    FPlatformMisc::SetEnvironmentVar(TEXT("MASKYR_CLIENT_TICKET"),TEXT(""));
    const FString Match=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_MATCH"));
    Mode=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_MODE"));
    const FString PortText=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_PORT"));
    const FString BrokerText=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_BROKER_PORT"));
    ReadyKey=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_READY_KEY"));
    FPlatformMisc::SetEnvironmentVar(TEXT("MASKYR_CLIENT_READY_KEY"),TEXT(""));
    MatchPort=PortText.IsEmpty()?8090:FCString::Atoi(*PortText);
    bMenuMode=FParse::Param(FCommandLine::Get(),TEXT("MaskyrMenu"));
    // Opened by itself, the game has its own sign-in and home. The development companion
    // (-MaskyrMenu) and the review captures of the older training screen keep their own way.
    bDirect=bNativeGame&&!bMenuMode&&!FParse::Param(FCommandLine::Get(),TEXT("MaskyrCaptureMenu"))&&
        !FParse::Param(FCommandLine::Get(),TEXT("MaskyrCaptureTraining"));
    if(bDirect)bMenuMode=true;
    bVertical=(bNativeGame&&!bMenuMode)||FParse::Param(FCommandLine::Get(),TEXT("MaskyrVertical"));
    bSocialCatalog=(bNativeGame&&!bMenuMode)||FParse::Param(FCommandLine::Get(),TEXT("MaskyrSocialCatalog"));
    bSoloTraining=(bNativeGame&&!bMenuMode)||FParse::Param(FCommandLine::Get(),TEXT("MaskyrSoloTraining"));
    if(bNativeGame&&(bDirect||!bMenuMode)){Mode=TEXT("deathmatch");MatchPort=8099;}
    if(bSoloTraining&&(!bVertical||!bSocialCatalog||bMenuMode)){Fail();return;}
    FParse::Value(FCommandLine::Get(),TEXT("MaskyrCharacter="),VerticalCharacter);
    const TArray<FString> SocialCharacters={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),
        TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
    if((bSocialCatalog&&!bVertical)||(!VerticalCharacter.IsEmpty()&&(!bSocialCatalog||!SocialCharacters.Contains(VerticalCharacter))))
    {Fail();return;}
    if(bNativeGame)
    {
        const int32 Choice=SocialCharacters.IndexOfByKey(VerticalCharacter);
        FString Requested;
        const bool CaptureMenu=FParse::Param(FCommandLine::Get(),TEXT("MaskyrCaptureMenu"));
        const bool CaptureTraining=FParse::Param(FCommandLine::Get(),TEXT("MaskyrCaptureTraining"));
        const bool CaptureHome=FParse::Param(FCommandLine::Get(),TEXT("MaskyrCaptureHome"));
        if(CaptureMenu||CaptureTraining||CaptureHome)
        {
            if(static_cast<int32>(CaptureMenu)+static_cast<int32>(CaptureTraining)+static_cast<int32>(CaptureHome)!=1||
               (CaptureHome&&!bMenuMode)||
               !FParse::Value(FCommandLine::Get(),TEXT("MaskyrCaptureFile="),Requested)||
               FPaths::IsRelative(Requested)||!Requested.EndsWith(TEXT(".png"))||FPaths::FileExists(Requested)||
               (CaptureTraining&&FPaths::FileExists(Requested+TEXT(".json"))))
            {Fail();FPlatformMisc::RequestExit(false);return;}
            ReviewCaptureFile=Requested;
            bReviewHome=CaptureHome;
            // Review-only combat tableau for the menu capture: strike phase in percent (0-100).
            if(CaptureMenu)FParse::Value(FCommandLine::Get(),TEXT("MaskyrReviewCombat="),ReviewCombat);
            if(CaptureHome)FParse::Value(FCommandLine::Get(),TEXT("MaskyrOverview="),OverviewPose);
            if(CaptureTraining)
            {
                bReviewTraining=true;
                int32 Palette=6;
                if(FParse::Value(FCommandLine::Get(),TEXT("MaskyrReviewPalette="),Palette)&&(Palette==4||Palette==6||Palette==8))TrainingPalette=Palette;
            }
        }
        LoadTrainingPreferences();
        if(Choice!=INDEX_NONE)TrainingChoice=Choice;
    }
    const bool bVerticalLayoutValid=!bVertical||LoadVerticalLayout();
    if(bVertical&&(bMenuMode||!GetWorld()->GetMapName().EndsWith(TEXT("HollowDistrictStudy"))||!bVerticalLayoutValid))
    {
        UE_LOG(LogTemp,Warning,TEXT("Maskyr vertical setup failed: menu=%d map=%s layout=%d"),
            bMenuMode,*GetWorld()->GetMapName(),bVerticalLayoutValid);
        Fail();return;
    }
    if((!bMenuMode&&!FMaskyrPracticeWire::Mode(Mode))||MatchPort<1||MatchPort>65535||
       (!PortText.IsEmpty()&&PortText!=FString::FromInt(MatchPort)))
    {Fail();return;}
    if(bNativeGame){Camera->SetFieldOfView(75.f);LoadClientOptions();}
    Stage=GetWorld()->SpawnActor<AMaskyrStudyStage>();
    if(!IsValid(Stage)){Fail();return;}
    const bool bWantSkinned=(bNativeGame&&!FParse::Param(FCommandLine::Get(),TEXT("MaskyrRigid")))||FParse::Param(FCommandLine::Get(),TEXT("MaskyrSkinned"));
    if(bWantSkinned&&((!bVertical&&!(bNativeGame&&bMenuMode))||!Stage->EnableSkinned(bSocialCatalog||bNativeGame))){Fail();return;}
    if(auto* PC=GetWorld()->GetFirstPlayerController())
    {PC->bAutoManageActiveCameraTarget=false;PC->SetViewTarget(this);PC->SetInputMode(FInputModeGameOnly());}
    if(bNativeGame&&!bMenuMode)
    {
        if(!BuildMap(TEXT("hollow-district-v2-study"))){Fail();return;}
        EnterGameMenu();return;
    }
    if(bDirect)
    {
        if(!BuildMap(TEXT("hollow-district-v2-study"))){Fail();return;}
        LoadServer();
    }
    else if(bMenuMode)
    {
        const FString Port=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_MENU_PORT"));
        MenuKey=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_MENU_KEY"));
        FPlatformMisc::SetEnvironmentVar(TEXT("MASKYR_MENU_KEY"),TEXT(""));
        MenuPort=FCString::Atoi(*Port);
        if(MenuPort<1||MenuPort>65535||Port!=FString::FromInt(MenuPort)||!FMaskyrPracticeWire::Ticket(MenuKey)||
           !InitialTicket.IsEmpty()||!Match.IsEmpty()||!BrokerText.IsEmpty()||!ReadyKey.IsEmpty()||
           !BuildMap(bNativeGame?TEXT("hollow-district-v2-study"):TEXT("hollow-courtyard-v1")))
        {Fail();return;}
    }
    if(bMenuMode)
    {
        ProfileMatchPort=MatchPort;
        bInMenu=true;Status=Local(TEXT("MASKYR — Local menu"),TEXT("MASKYR — Menu locale"));
        SetActorLocationAndRotation(FVector(100,-725,240),FVector(1,.18,-.42).Rotation());
        ConfigureGameMenuPresentation(true);
        return;
    }
    if(!BrokerText.IsEmpty()||!ReadyKey.IsEmpty())
    {
        BrokerPort=FCString::Atoi(*BrokerText);
        if(!InitialTicket.IsEmpty()||!Match.IsEmpty()||BrokerPort<1||BrokerPort>65535||
           BrokerText!=FString::FromInt(BrokerPort)||!FMaskyrPracticeWire::Ticket(ReadyKey))
        {Fail();return;}
        // Prebuild the study mesh/material resources before signaling readiness.
        if(!BuildMap(bVertical?TEXT("hollow-district-v2-study"):TEXT("hollow-courtyard-v1"))){Fail();return;}
        const FVector Preview(-1800,-1600,1300);
        SetActorLocationAndRotation(Preview,(-Preview).Rotation());
        Status=Local(TEXT("Preparing four local clients"),TEXT("Preparazione dei quattro client locali"));
        ReadyStarted=FPlatformTime::Seconds();NextReady=ReadyStarted+2;
        bAwaitingTicket=true;
        UE_LOG(LogTemp,Display,TEXT("Maskyr local readiness broker configured on port %d"),BrokerPort);
        return;
    }
    if(bVertical&&!BuildMap(TEXT("hollow-district-v2-study"))){Fail();return;}
    if(!ConnectMatch(Match,InitialTicket))Fail();
}

bool AMaskyrPracticeView::ConnectMatch(const FString& Match,const FString& InTicket)
{
    FGuid MatchId;
    if(!FGuid::ParseExact(Match,EGuidFormats::DigitsWithHyphens,MatchId)||!MatchId.IsValid()||
       !FMaskyrPracticeWire::Ticket(InTicket)||Socket.IsValid())return false;
    ActiveMatch=Match;Ticket=InTicket;Status=bResuming?Local(TEXT("Reconnecting"),TEXT("Riconnessione")):Local(TEXT("Connecting"),TEXT("Connessione"));
    TMap<FString,FString> UpgradeHeaders;
    UpgradeHeaders.Add(TEXT("X-Maskyr-Native"),TEXT("1"));
    // Matches against the computer and with friends are played on the chosen server.
    Socket=FWebSocketsModule::Get().CreateWebSocket(
        FString::Printf(TEXT("ws://%s:%d%s%s"),bSoloTraining?*ServerHost:TEXT("127.0.0.1"),MatchPort,bVertical?TEXT("/vertical/match/"):bRanked?TEXT("/ranked/match/"):TEXT("/match/"),*MatchId.ToString(EGuidFormats::DigitsWithHyphens)),
        FString(),UpgradeHeaders);
    Socket->OnConnected().AddUObject(this,&AMaskyrPracticeView::OnConnected);
    Socket->OnMessage().AddUObject(this,&AMaskyrPracticeView::OnMessage);
    Socket->OnConnectionError().AddUObject(this,&AMaskyrPracticeView::OnError);
    Socket->OnClosed().AddUObject(this,&AMaskyrPracticeView::OnClosed);
    ConnectedAt=LastReceive=FPlatformTime::Seconds();
    Socket->Connect();return true;
}

bool AMaskyrPracticeView::SendMenu(const FString& Command)
{
    if(bDirect)return SendAccount(Command);
    if(MenuRequest.IsValid()||Command.IsEmpty()||MenuKey.IsEmpty())return false;
    MenuRequest=FHttpModule::Get().CreateRequest();
    MenuRequest->SetURL(FString::Printf(TEXT("http://127.0.0.1:%d/menu"),MenuPort));
    MenuRequest->SetVerb(TEXT("POST"));
    MenuRequest->SetHeader(TEXT("Authorization"),TEXT("Bearer ")+MenuKey);
    MenuRequest->SetHeader(TEXT("Content-Type"),TEXT("application/json"));
    MenuRequest->SetContentAsString(Command);
    MenuRequest->SetTimeout(5);
    MenuRequest->OnProcessRequestComplete().BindUObject(this,&AMaskyrPracticeView::OnMenuResponse);
    if(!MenuRequest->ProcessRequest()){CancelMenu();return false;}
    return true;
}
void AMaskyrPracticeView::OnMenuResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess)
{
    check(IsInGameThread());
    if(MenuRequest!=Request)return;
    MenuRequest.Reset();
    const bool bReply=bSuccess&&Response.IsValid()&&Response->GetResponseCode()==200;
    if(!bReply||Response->GetContent().Num()>16384||!Menu.Read(Response->GetContentAsString()))
    {
        if(bResuming)Fail();
        else {Menu.bError=true;Menu.bBusy=false;Menu.ErrorCode=bReply?TEXT("failed"):TEXT("offline");NextMenu=FPlatformTime::Seconds()+2;}
        return;
    }
    NextMenu=FPlatformTime::Seconds()+.75;
    if(Menu.Handoff.IsSet())
    {
        FMaskyrMenuHandoff H=MoveTemp(Menu.Handoff.GetValue());Menu.Handoff.Reset();
        if(bResuming&&(H.Match!=ActiveMatch||H.Mode!=Mode||H.bRanked!=bRanked)){Fail();return;}
        if(!bInMenu&&!bResuming){Fail();return;}
        if(!bResuming){Latest.Reset();HighestSent=0;bResumeAttempted=false;}
        Mode=H.Mode;bRanked=H.bRanked;bInMenu=false;bFailed=false;bTerminal=false;
        if(!ConnectMatch(H.Match,H.Ticket))Fail();
    }
    else if(bResuming&&Menu.bError&&!Menu.bBusy)Fail();
}
void AMaskyrPracticeView::CancelMenu()
{
    if(MenuRequest.IsValid())
    {
        MenuRequest->OnProcessRequestComplete().Unbind();
        MenuRequest->CancelRequest();MenuRequest.Reset();
        // No companion will report the end of a cancelled request.
        if(bDirect)Menu.bBusy=false;
    }
}
void AMaskyrPracticeView::MenuTick(double Now)
{
    if(!IsValid(Stage))return;
    if(bNativeGame&&OverviewPose>=0&&OverviewPose<14)
    {
        // Review captures only: fixed aerial and street-level poses over the real packaged district.
        static const FVector Eyes[]={FVector(-6000,-5000,3200),FVector(6000,4800,3200),FVector(0,500,220),FVector(1800,0,220),
            FVector(-828,-1450,170),FVector(0,2450,165),FVector(-2200,2300,620),FVector(-828,-2020,150),
            FVector(1452,-2000,160),FVector(1452,-2500,520),FVector(-2000,-2700,170),FVector(-2000,-1200,1600),
            FVector(-2240,-3440,530),FVector(-3800,-2200,530)};
        static const FVector Targets[]={FVector(0,0,300),FVector(0,0,300),FVector(0,2300,420),FVector(5500,0,420),
            FVector(-828,-2400,120),FVector(0,3500,150),FVector(-2000,4000,1200),FVector(-828,-2700,130),
            FVector(1452,-2400,300),FVector(800,-4000,480),FVector(-2000,-3440,560),FVector(-3145,-3440,1250),
            FVector(-1750,-3440,500),FVector(-2600,-4000,480)};
        SetActorLocationAndRotation(Eyes[OverviewPose],(Targets[OverviewPose]-Eyes[OverviewPose]).Rotation());
    }
    if(ReviewCaptureTick(Now))return;
    if(bInMenu&&bNativeGame)
    {
        // The character chosen on the play screen, behind the start and home screens.
        UpdateTrainingPreview(Now);
        SetActorLocationAndRotation(FVector(100,-725,240),FVector(1,.18,-.42).Rotation());
    }
    else if(bInMenu)
    {
        // Preview only: no server identity or gameplay role attached to this model.
        // The stage keeps one mesh per id, so a different look needs a fresh body.
        if(PreviewChoice!=Menu.Appearance()){Stage->ResetMatchBodies();PreviewChoice=Menu.Appearance();}
        Stage->BeginBodies();
        bool bShown=true;
        const FTransform Preview(FRotator(0,bNativeGame?175.:-135.,0),bNativeGame?FVector(400,-600,100):FVector(-400,-400,100));
        if(Stage->HasSkinned())bShown=Stage->AddSkinnedBody(1,Menu.Appearance(),TEXT("grounded"),0,false,false,true,Preview);
        else
        {
            FMaskyrGait Gait;
            Stage->AddBody(Menu.Appearance(),Gait.Sample(1,0,Now),true,Preview);
        }
        // A preview that cannot be drawn is dropped; the menu must keep reading input.
        if(!bShown||!Stage->EndBodies()){Stage->ResetMatchBodies();PreviewChoice=-1;}
        if(bNativeGame)SetActorLocationAndRotation(FVector(100,-725,240),FVector(1,.18,-.42).Rotation());
        else
        {
            const FVector P(-500,-290,130),C(-800,-800,260);
            SetActorLocationAndRotation(C,(P-C).Rotation());
        }
    }
    auto* PC=GetWorld()->GetFirstPlayerController();
    FString Command;
    // Back from a match, the profile, statistics and history are read again.
    if(bInMenu&&bRefreshProfile&&Menu.State==TEXT("ready")&&PendingMenuCommand.IsEmpty())
    {bRefreshProfile=false;PendingMenuCommand=TEXT("{\"action\":\"refresh\"}");}
    if(bInMenu&&PC&&FApp::HasFocus()&&IsHome())HomeInput(PC);
    // The start screen takes its own input.
    else if(bInMenu&&PC&&FApp::HasFocus()&&!IsStartScreen()&&!Menu.bBusy&&!MenuRequest.IsValid())
    {
        if(!TrainingRequest.IsValid()&&PC->WasInputKeyJustPressed(EKeys::LeftMouseButton))
        {
            float MouseX=0,MouseY=0;int32 Width=0,Height=0;
            if(PC->GetMousePosition(MouseX,MouseY))
            {
                PC->GetViewportSize(Width,Height);
                const auto Action=FMaskyrPresentation::HomeMenu(static_cast<float>(Width),static_cast<float>(Height)).ActionAt(MouseX,MouseY);
                if(Action==EMaskyrHomeMenuAction::SignIn&&Menu.State==TEXT("signed-out"))bGuest=false;
                else if(Action==EMaskyrHomeMenuAction::LocalTest&&(Menu.State==TEXT("signed-out")||Menu.State==TEXT("ready")))
                {RequestTraining();return;}
            }
        }
        if(!TrainingRequest.IsValid()&&PC->WasInputKeyJustPressed(EKeys::T)&&(Menu.State==TEXT("signed-out")||Menu.State==TEXT("ready")))
        {RequestTraining();return;}
        if(Menu.State==TEXT("signed-out")&&PC->WasInputKeyJustPressed(EKeys::Enter))bGuest=false;
        else if(Menu.State==TEXT("ready"))
        {
            if(PC->WasInputKeyJustPressed(EKeys::C))Menu.Cycle();
            const FKey Keys[]={EKeys::One,EKeys::Two,EKeys::Three,EKeys::Four,EKeys::Five,EKeys::Six,EKeys::Seven,EKeys::Eight};
            for(int32 I=0;I<8;++I)if(PC->WasInputKeyJustPressed(Keys[I]))Menu.Toggle(I+1);
            if(PC->WasInputKeyJustPressed(EKeys::F1))MenuMode=TEXT("deathmatch");
            if(PC->WasInputKeyJustPressed(EKeys::F2))MenuMode=TEXT("wanted");
            if(PC->WasInputKeyJustPressed(EKeys::F3))MenuMode=TEXT("assassinate");
            if(PC->WasInputKeyJustPressed(EKeys::F4))MenuMode=TEXT("manhunt");
            if(PC->WasInputKeyJustPressed(EKeys::H))Command=TEXT("{\"action\":\"history\"}");
            else if(PC->WasInputKeyJustPressed(EKeys::U))Command=TEXT("{\"action\":\"result\"}");
            else if(!Menu.bDirty&&PC->WasInputKeyJustPressed(EKeys::L))
                Command=FString::Printf(TEXT("{\"action\":\"create-lobby\",\"mode\":\"%s\"}"),*MenuMode);
            else if(!Menu.bDirty&&PC->WasInputKeyJustPressed(EKeys::J))
            {
                FString Invite;FPlatformApplicationMisc::ClipboardPaste(Invite);Invite.TrimStartAndEndInline();
                if(FMaskyrMenuState::InviteCode(Invite))
                    Command=FString::Printf(TEXT("{\"action\":\"join-lobby\",\"invite\":\"%s\"}"),*Invite);
                else Menu.bError=true;
            }
            else if(PC->WasInputKeyJustPressed(EKeys::S)&&Menu.bDirty)Command=Menu.SaveCommand();
            else if(!Menu.bDirty&&PC->WasInputKeyJustPressed(EKeys::P))
                Command=FString::Printf(TEXT("{\"action\":\"join\",\"mode\":\"%s\"}"),*MenuMode);
            else if(!Menu.bDirty&&Menu.bRankedEnabled&&PC->WasInputKeyJustPressed(EKeys::R))Command=TEXT("{\"action\":\"ranked\"}");
        }
        else if(Menu.State==TEXT("lobby")&&Menu.Lobby.IsSet())
        {
            if(PC->WasInputKeyJustPressed(EKeys::Escape))Command=TEXT("{\"action\":\"leave\"}");
            else if(Menu.Lobby->bOwner&&Menu.Lobby->Members==4&&PC->WasInputKeyJustPressed(EKeys::Enter))Command=TEXT("{\"action\":\"start-lobby\"}");
            else if(Menu.Lobby->bOwner&&!Menu.Lobby->Invite.IsEmpty()&&PC->WasInputKeyJustPressed(EKeys::C))
                FPlatformApplicationMisc::ClipboardCopy(*Menu.Lobby->Invite);
        }
        else if(Menu.State==TEXT("queued")&&PC->WasInputKeyJustPressed(EKeys::Escape))Command=TEXT("{\"action\":\"leave\"}");
        else if(Menu.State==TEXT("match")&&PC->WasInputKeyJustPressed(EKeys::Enter))Command=TEXT("{\"action\":\"return\"}");
    }
    if(Command.IsEmpty()&&!PendingMenuCommand.IsEmpty()&&!Menu.bBusy&&!MenuRequest.IsValid())
    {Command=MoveTemp(PendingMenuCommand);PendingMenuCommand.Empty();}
    if(!Command.IsEmpty())
    {if(!SendMenu(Command))Menu.bError=true;}
    else if(!bDirect&&Now>=NextMenu&&!MenuRequest.IsValid())
    {if(!SendMenu(TEXT("{\"action\":\"poll\"}"))){if(bResuming)Fail();else Menu.bError=true;}}
}
void AMaskyrPracticeView::CloseSocket()
{
    if(Socket.IsValid())
    {
        Socket->OnConnected().RemoveAll(this);Socket->OnMessage().RemoveAll(this);
        Socket->OnConnectionError().RemoveAll(this);Socket->OnClosed().RemoveAll(this);
        Socket->Close();Socket.Reset();
    }
    bConnected=false;Ticket.Empty();
}
void AMaskyrPracticeView::TransportLost()
{
    if(bTerminal||bFailed||bResumePending)return;
    if(bMenuMode&&Menu.bResumeEnabled&&!bResumeAttempted&&!bResuming&&Latest.IsSet()&&Latest->State==TEXT("running"))
    {
        bResumeAttempted=true;bResumePending=true;bResuming=true;bConnected=false;
        ResumeDeadline=FPlatformTime::Seconds()+10;PendingAbility=0;bPendingStrike=false;
        Freeze();Feedback.Reset();
        if(IsValid(Audio))Audio->Stop();
        Status=Local(TEXT("Reconnecting to retained match"),TEXT("Riconnessione alla partita"));
        return;
    }
    Fail();
}
// Everything one test leaves behind, so the next one starts from an empty world.
void AMaskyrPracticeView::ResetMatchState()
{
    VerticalLatest.Reset();VerticalArriving.Reset();VerticalPacer.Clear();Latest.Reset();Visuals.Empty();LooseVisuals.Reset();LastStairSpeech.Empty();Feedback.Reset();
    HighestSent=PendingAbility=LockedId=NearbyLink=NearbyClimbLink=NearbyDropLink=SocialCandidate=NearbyWindow=0;
    VerticalAction=TEXT("none");VerticalActionTarget=VerticalActionLink=0;NextInput=0;
    bPendingStrike=bStrikeHint=bLooseNearby=bCarryingLoose=bNearbyWindowOpen=bNearbyWindowLocked=bWindowHang=false;
    bTerminal=bFailed=bResumePending=bResuming=bResumeAttempted=false;
    Controls.bMenu=false;CameraMotion.Reset();CameraShake.Reset();ScorePulse.Reset();TargetNotice.Reset();NearbyPulley=0;bLockInSight=false;LockSeenAt=0;IncomingCue.Reset();Dust.Reset();bCameraOriginReady=false;
    if(IsValid(Stage))Stage->ResetMatchBodies();
    PreviewChoice=-1;
    for(auto& Pulley:Pulleys){Pulley.RiderHeight=-1;Pulley.RiddenAt=-100;}
    if(IsValid(Audio)){Audio->Destroy();Audio=nullptr;}
}
void AMaskyrPracticeView::ReturnToMenu()
{
    LeaveTraining();ResetTrainingResult();CloseSocket();CancelTraining();CancelReady();CancelMenu();
    MatchPort=ProfileMatchPort;
    bRanked=bVertical=bSocialCatalog=bSoloTraining=bRoomMatch=false;VerticalLinks.Empty();ActiveMatch.Empty();
    ResetMatchState();
    bRefreshProfile=Menu.State==TEXT("ready");
    if(!BuildMap(bNativeGame?TEXT("hollow-district-v2-study"):TEXT("hollow-courtyard-v1"))){Fail();return;}
    bInMenu=true;Status=Local(TEXT("MASKYR — Local menu"),TEXT("MASKYR — Menu locale"));
    ConfigureGameMenuPresentation(true);
    SetActorLocationAndRotation(FVector(100,-725,240),FVector(1,.18,-.42).Rotation());
    if(Menu.State==TEXT("match")&&!SendMenu(TEXT("{\"action\":\"return\"}")))Menu.bError=true;
}
// Leaves the current test and asks for a new one with the same character and difficulty.
void AMaskyrPracticeView::RestartTraining()
{
    if(!CanRestartTraining()||TrainingRequest.IsValid())return;
    if(bMenuMode)ReturnToMenu();else EnterGameMenu();
    RequestTraining();
}

void AMaskyrPracticeView::PollReady()
{
    if(ReadyRequest.IsValid()||!bAwaitingTicket)return;
    ReadyRequest=FHttpModule::Get().CreateRequest();
    ReadyRequest->SetURL(FString::Printf(TEXT("http://127.0.0.1:%d/ready"),BrokerPort));
    ReadyRequest->SetVerb(TEXT("POST"));
    ReadyRequest->SetHeader(TEXT("Authorization"),TEXT("Bearer ")+ReadyKey);
    ReadyRequest->SetContentAsString(TEXT(""));
    ReadyRequest->SetTimeout(5);
    ReadyRequest->OnProcessRequestComplete().BindUObject(this,&AMaskyrPracticeView::OnReadyResponse);
    if(!ReadyRequest->ProcessRequest()){CancelReady();Fail();}
}
void AMaskyrPracticeView::OnReadyResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess)
{
    check(IsInGameThread());
    if(!bAwaitingTicket||ReadyRequest!=Request)return;
    ReadyRequest.Reset();
    if(!bSuccess||!Response.IsValid()){UE_LOG(LogTemp,Warning,TEXT("Maskyr local readiness request failed"));Fail();return;}
    UE_LOG(LogTemp,Display,TEXT("Maskyr local readiness response %d"),Response->GetResponseCode());
    if(Response->GetResponseCode()==202)
    {
        NextReady=FPlatformTime::Seconds()+1;return;
    }
    if(Response->GetResponseCode()!=200||Response->GetContent().Num()>2048){Fail();return;}
    TSharedPtr<FJsonObject> Object;
    FString Match,Token;
    if(!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Response->GetContentAsString()),Object)||
       !Object.IsValid()||Object->Values.Num()!=2||
       !Object->TryGetStringField(TEXT("matchId"),Match)||!Object->TryGetStringField(TEXT("token"),Token))
    {Fail();return;}
    CancelReady();
    if(!ConnectMatch(Match,Token))Fail();
}
void AMaskyrPracticeView::CancelReady()
{
    bAwaitingTicket=false;ReadyKey.Empty();
    if(ReadyRequest.IsValid())
    {
        ReadyRequest->OnProcessRequestComplete().Unbind();
        ReadyRequest->CancelRequest();ReadyRequest.Reset();
    }
}

void AMaskyrPracticeView::OnConnected()
{
    check(IsInGameThread());
    if(bFailed||bTerminal||!Socket.IsValid())return;
    if(!FMaskyrPracticeWire::Ticket(Ticket)){UE_LOG(LogTemp,Warning,TEXT("Maskyr connection ticket invalid"));Fail();return;}
    bConnected=true;LastReceive=FPlatformTime::Seconds();
    if(bVertical&&bSocialCatalog)
    {
        auto Hello=MakeShared<FJsonObject>();Hello->SetNumberField(TEXT("version"),2);
        Hello->SetStringField(TEXT("ticket"),Ticket);Hello->SetStringField(TEXT("catalog"),TEXT("social-v2"));
        if(!VerticalCharacter.IsEmpty())Hello->SetStringField(TEXT("character"),VerticalCharacter);
        // A training or room server can send only what changed; the practice gateway sends whole frames.
        if(bSoloTraining)Hello->SetBoolField(TEXT("delta"),true);
        FString Encoded;
        if(!FJsonSerializer::Serialize(Hello,TJsonWriterFactory<>::Create(&Encoded))){Fail();return;}
        Socket->Send(Encoded);
    }
    else Socket->Send(FString::Printf(TEXT("{\"version\":%d,\"ticket\":\"%s\"}"),bVertical?2:1,*Ticket));
    Ticket.Empty();
}
void AMaskyrPracticeView::OnError(const FString& Error)
{
    check(IsInGameThread());
    UE_LOG(LogTemp,Warning,TEXT("Maskyr WebSocket connection failed"));
    // The last frames may still be waiting their turn: one of them can be the end of the match.
    ShowDueFrames(TNumericLimits<double>::Max());
    if(!bTerminal){TransportLost();if(bFailed)Status=Local(TEXT("Local connection failed. Check the training service."),TEXT("Connessione locale fallita. Controlla il servizio di allenamento."));}
}
void AMaskyrPracticeView::OnClosed(int32 Code,const FString& Reason,bool bClean)
{check(IsInGameThread());bConnected=false;UE_LOG(LogTemp,Display,TEXT("Maskyr WebSocket closed (%d)"),Code);
    ShowDueFrames(TNumericLimits<double>::Max());if(!bTerminal)
    {
        TransportLost();
        if(bFailed)Status=Code==1008&&bRoomMatch?
            Local(TEXT("The match started without you. Press Enter to go back to the room."),
                TEXT("La partita \u00E8 cominciata senza di te. Premi Invio per tornare alla stanza.")):
            Code==1008?Local(TEXT("Training admission rejected. Return to the menu and retry."),TEXT("Accesso al test rifiutato. Torna al menu e riprova.")):
            Local(TEXT("Training connection closed. Return to the menu and retry."),TEXT("Connessione al test chiusa. Torna al menu e riprova."));
    }
}
void AMaskyrPracticeView::Fail()
{
    LeaveTraining();ResetTrainingResult();CancelReady();CancelMenu();Feedback.Reset();bResumePending=bResuming=false;bFailed=true;Ticket.Empty();PendingAbility=0;bPendingStrike=false;
    Status=Local(TEXT("Connection or protocol failed"),TEXT("Errore di connessione o protocollo"));
    Freeze();NearbyLink=NearbyClimbLink=NearbyDropLink=0;VerticalAction=TEXT("none");
}
void AMaskyrPracticeView::OnMessage(const FString& Message)
{
    check(IsInGameThread());
    if(bFailed||bTerminal||bResumePending)return;
    if(bVertical){OnVerticalMessage(Message);return;}
    FMaskyrPracticeObservation Frame;
    if(!FMaskyrPracticeWire::Decode(Message,Mode,Latest.IsSet()?&Latest.GetValue():nullptr,HighestSent,Frame,bRanked))
    {Fail();return;}
    if(!Apply(Frame)){Fail();return;}
    if(!bResuming&&Latest.IsSet())
    {
        auto New=FMaskyrPrivateFeedback::Between(Latest.GetValue(),Frame);
        if(!New.IsEmpty()){Feedback=MoveTemp(New);FeedbackUntil=FPlatformTime::Seconds()+1.8;}
    }
    if(Frame.State!=TEXT("running")||bResuming)Feedback.Reset();
    bResuming=false;
    LastReceive=FPlatformTime::Seconds();
    Latest=MoveTemp(Frame);
    const auto& F=Latest.GetValue();
    if(F.State==TEXT("waiting"))Status=Local(TEXT("Waiting for four players"),TEXT("In attesa di quattro giocatori"));
    else if(F.State==TEXT("running"))Status=FString::Printf(TEXT("%s  %d:%02d  %s %d"),
        *(bRanked?Local(TEXT("Ranked"),TEXT("Competitiva")):Local(TEXT("Practice"),TEXT("Allenamento"))),F.RemainingMs/60000,(F.RemainingMs/1000)%60,
        *Local(TEXT("Score"),TEXT("Punti")),F.Score);
    else
    {
        bTerminal=F.State!=TEXT("settling");PendingAbility=0;bPendingStrike=false;
        if(F.State==TEXT("settling"))Status=Local(TEXT("Confirming ranked result"),TEXT("Conferma risultato competitivo"));
        else if(F.State==TEXT("unconfirmed"))Status=Local(TEXT("Ranked result unconfirmed"),TEXT("Risultato competitivo non confermato"));
        else if(F.State==TEXT("aborted"))Status=Local(TEXT("Match aborted"),TEXT("Partita interrotta"));
        else if(F.Outcome==TEXT("win"))Status=Local(TEXT("Victory"),TEXT("Vittoria"));
        else if(F.Outcome==TEXT("loss"))Status=Local(TEXT("Defeat"),TEXT("Sconfitta"));
        else Status=Local(TEXT("Draw"),TEXT("Pareggio"));
    }
    if(F.State==TEXT("running"))
    {
        if(F.TargetAppearance>=0)Status+=TEXT(" | ")+Local(TEXT("Target: "),TEXT("Bersaglio: "))+Archetype(F.TargetAppearance);
        if(F.Mode==TEXT("wanted"))Status+=FString::Printf(TEXT(" (%ds)"),(F.ContractRemainingMs+999)/1000);
        if(F.Mode==TEXT("manhunt"))
            Status+=FString::Printf(TEXT(" | %s %d | %s %d | %s %d:%02d"),
                *Local(TEXT("Team"),TEXT("Squadra")),F.Team,
                *(F.bHunter?Local(TEXT("Hunter"),TEXT("Cacciatore")):Local(TEXT("Runner"),TEXT("Fuggitivo"))),F.TeamScore,
                *Local(TEXT("Round"),TEXT("Turno")),F.RoundRemainingMs/60000,(F.RoundRemainingMs/1000)%60);
    }
}

bool AMaskyrPracticeView::BuildMap(const FString& Map)
{
    // The packaged Home shows the real district, so it shares the district lighting and builds no courtyard stage.
    const bool bScene=bVertical||(bNativeGame&&bMenuMode);
    if(BuiltMap!=Map)
    {
        if(!IsValid(Stage)||(!bScene&&!Stage->BuildMap(Map==TEXT("hollow-courtyard-v1"))))return false;
        BuiltMap=Map;
    }
    if((bVertical||Socket.IsValid())&&!IsValid(Audio))
    {
        Audio=GetWorld()->SpawnActor<AMaskyrAudioScene>();
        if(IsValid(Audio))Audio->Configure(Map==TEXT("hollow-courtyard-v1"),bVertical);
    }
    if(Lights.IsEmpty())
    {
        auto* Sun=GetWorld()->SpawnActor<ADirectionalLight>(FVector(0,0,800),bScene?FRotator(MaskyrDaylight::SunPitch,-48,0):FRotator(-55,-35,0));
        if(Sun)
        {
            auto* Light=Sun->GetLightComponent();
            Light->SetMobility(EComponentMobility::Movable);Light->SetIntensity(bScene?MaskyrDaylight::SunIntensity:4.f);
            // Late-afternoon sun: warm key light, long shadows between the facades.
            Light->SetLightColor(bScene?FLinearColor(MaskyrDaylight::SunRed,MaskyrDaylight::SunGreen,MaskyrDaylight::SunBlue):FLinearColor(1,.91f,.8f));
            // One atmospheric sun for the public scene; softer penumbra.
            if(auto* Directional=Cast<UDirectionalLightComponent>(Light))
            {
                Directional->SetAtmosphereSunLight(true);
                Directional->SetAtmosphereSunLightIndex(0);
                Directional->SetLightSourceAngle(2.5f);
            }
            Lights.Add(Sun);
            if(bScene){SunLight=Sun;DuskShown=0.f;}
        }
        auto* Sky=GetWorld()->SpawnActor<ASkyLight>();
        if(Sky)
        {
            auto* Light=Sky->GetLightComponent();
            Light->SetMobility(EComponentMobility::Movable);Light->SetIntensity(bScene?MaskyrDaylight::SkyIntensity:1.0f);
            // Keep the sky capture from washing shadows and interiors in blue.
            if(bScene)Light->SetLightColor(FLinearColor(MaskyrDaylight::SkyRed,MaskyrDaylight::SkyGreen,MaskyrDaylight::SkyBlue));
            Lights.Add(Sky);
            if(bScene)SkyFill=Sky;
        }
        if(auto* Atmosphere=GetWorld()->SpawnActor<ASkyAtmosphere>())Lights.Add(Atmosphere);
        if(bScene)
        {
            if(auto* Fog=GetWorld()->SpawnActor<AExponentialHeightFog>(FVector(0,0,-80),FRotator::ZeroRotator))
            {
                auto* C=Fog->GetComponent();
                C->SetFogDensity(.0025f);C->SetFogHeightFalloff(.18f);
                C->SetFogInscatteringColor(FLinearColor(.72f,.58f,.46f));
                C->SetStartDistance(900.f);C->SetVolumetricFog(false);C->SetVolumetricFogScatteringDistribution(.35f);
                Lights.Add(Fog);
            }
            if(auto* Grade=GetWorld()->SpawnActor<APostProcessVolume>())
            {
                Grade->bUnbound=true;
                auto& S=Grade->Settings;
                S.bOverride_ColorSaturation=true;S.ColorSaturation=FVector4(1.02,1.02,1.02,1);
                S.bOverride_ColorContrast=true;S.ColorContrast=FVector4(1.02,1.02,1.02,1);
                // Preserve warm plaster and neutral shadow detail.
                S.bOverride_ColorGainHighlights=true;S.ColorGainHighlights=FVector4(1.02,1.0,.96,1);
                S.bOverride_ColorGainShadows=true;S.ColorGainShadows=FVector4(MaskyrDaylight::ShadowRed,MaskyrDaylight::ShadowGreen,MaskyrDaylight::ShadowBlue,1);
                S.bOverride_WhiteTemp=true;S.WhiteTemp=MaskyrDaylight::WhiteTemperature;
                S.bOverride_VignetteIntensity=true;S.VignetteIntensity=.12f;
                S.bOverride_BloomIntensity=true;S.BloomIntensity=MaskyrDaylight::Bloom;
                S.bOverride_BloomThreshold=true;S.BloomThreshold=MaskyrDaylight::BloomThreshold;
                S.bOverride_AmbientOcclusionIntensity=true;S.AmbientOcclusionIntensity=.35f;
                S.bOverride_AmbientOcclusionRadius=true;S.AmbientOcclusionRadius=65.f;
                S.bOverride_AutoExposureBias=true;S.AutoExposureBias=MaskyrDaylight::ExposureBias;
                S.bOverride_AutoExposureMinBrightness=true;S.AutoExposureMinBrightness=MaskyrDaylight::ExposureMin;
                S.bOverride_AutoExposureMaxBrightness=true;S.AutoExposureMaxBrightness=MaskyrDaylight::ExposureMax;
                S.bOverride_FilmGrainIntensity=true;S.FilmGrainIntensity=.03f;
                S.bOverride_MotionBlurAmount=true;S.MotionBlurAmount=0;
                Lights.Add(Grade);GradeVolume=Grade;
            }
        }
        if(Sky)Sky->GetLightComponent()->RecaptureSky();
    }
    return true;
}
bool AMaskyrPracticeView::Apply(const FMaskyrPracticeObservation& F)
{
    if(F.Bodies.IsEmpty())
    {
        if(F.State==TEXT("aborted"))Freeze();
        return true;
    }
    if(!BuildMap(F.Map))return false;
    const int32 Gap=Latest.IsSet()&&Latest->OwnId!=0?F.Tick-Latest->Tick:0;
    TSet<int32> Seen;
    for(const auto& B:F.Bodies)
    {
        Seen.Add(B.Id);
        const bool bNew=!Visuals.Contains(B.Id);
        auto& V=Visuals.FindOrAdd(B.Id);
        const FVector P=BodyPosition(B);const FQuat R=BodyRotation(B);
        V.Appearance=B.Appearance;V.Speed=B.Speed;
        const bool Snap=bResuming||bNew||B.bVisible!=V.bVisible||Gap>6||
            FVector::DistSquared(V.Target,P)>22500||F.State!=TEXT("running");
        if(Snap)
        {
            V.Position=V.Start=V.Target=P;V.Rotation=V.StartRotation=V.TargetRotation=R;
            V.Elapsed=V.Duration=0;V.Gait.Reset(B.Id);V.Cadence.Reset();
        }
        else if(Gap>0)
        {
            V.Start=V.Position;V.StartRotation=V.Rotation;
            V.Target=P;V.TargetRotation=R;V.Elapsed=0;V.Duration=Gap/30.f;
        }
        V.bVisible=B.bVisible;
    }
    for(auto It=Visuals.CreateIterator();It;++It)
        if(!Seen.Contains(It.Key()))It.RemoveCurrent();
    return true;
}
void AMaskyrPracticeView::Freeze()
{
    LockedId=0;bStrikeHint=false;
    for(auto& Pair:Visuals)
    {
        auto& V=Pair.Value;
        V.Start=V.Target=V.Position;V.StartRotation=V.TargetRotation=V.Rotation;
        V.Elapsed=V.Duration=0;V.Speed=V.RenderedSpeed=0;V.Gait.Reset(Pair.Key);V.Cadence.Reset();
    }
}
bool AMaskyrPracticeView::PublicLine(const FMaskyrPublicBody& Own,const FMaskyrPublicBody& Candidate) const
{
    if(!Latest.IsSet()||!Own.bVisible||!Candidate.bVisible||Own.Id==Candidate.Id)return false;
    const FVector A(Own.Position.X*100,Own.Position.Y*100,0),B(Candidate.Position.X*100,Candidate.Position.Y*100,0);
    // Conservative visual eligibility, not the server's actual occlusion/strike decision.
    if(Latest->Map==TEXT("hollow-courtyard-v1")&&!FMaskyrNavigationAudit::ClearSegment(A,B))return false;
    const FVector2D Delta=Candidate.Position-Own.Position;
    const double Square=Delta.SizeSquared();
    if(Square<.000001)return false;
    for(const auto& Smoke:Latest->Smoke)
    {
        if(Smoke.EndsAtMs<=Latest->Tick*1000/30)continue;
        const double T=FMath::Clamp(FVector2D::DotProduct(Smoke.Position-Own.Position,Delta)/Square,0.0,1.0);
        if((Own.Position+Delta*T-Smoke.Position).SizeSquared()<=9.0)return false;
    }
    return true;
}
void AMaskyrPracticeView::UpdateTargetLock(bool bToggle)
{
    bStrikeHint=false;
    if(bFailed||bTerminal||bResuming||Controls.bMenu||!Latest.IsSet()||
       Latest->State!=TEXT("running")||!Latest->bAlive)
    {LockedId=0;return;}
    const auto* Own=Latest->Bodies.FindByPredicate([this](const FMaskyrPublicBody& B){return B.Id==Latest->OwnId;});
    if(!Own||!Own->bVisible){LockedId=0;return;}
    if(bToggle&&LockedId){LockedId=0;bToggle=false;}
    bool bRetained=false;
    TArray<FMaskyrLockCandidate> Candidates;
    if(bToggle)Candidates.Reserve(Latest->Bodies.Num());
    for(const auto& B:Latest->Bodies)
    {
        if(B.Id==Own->Id||!B.bVisible)continue;
        const FVector2D Delta=B.Position-Own->Position;
        const double Distance=Delta.Size();
        if(Distance<.001||Distance>16)continue;
        const bool bRelevant=bToggle||B.Id==LockedId||Distance<=2;
        if(!bRelevant||!PublicLine(*Own,B))continue;
        const FMaskyrLockCandidate Candidate{B.Id,B.Position,true};
        if(B.Id==LockedId)bRetained=FMaskyrViewControls::RetainLock(Own->Id,Own->Position,Candidate);
        if(bToggle)Candidates.Add(Candidate);
        if(Distance<=2&&FVector2D::DotProduct(Delta/Distance,Own->Facing)>=.5&&
           (Latest->Mode!=TEXT("manhunt")||Latest->bHunter))bStrikeHint=true;
    }
    if(LockedId&&!bRetained)LockedId=0;
    if(bToggle)LockedId=FMaskyrViewControls::ChooseLock(Own->Id,Own->Position,Controls.Yaw,Candidates);
}
bool AMaskyrPracticeView::RenderBodies(float Dt,double Now)
{
    if(!IsValid(Stage))return Visuals.IsEmpty();
    const bool bAnimate=!bFailed&&!bTerminal&&!bResuming&&Latest.IsSet()&&Latest->State==TEXT("running");
    TArray<FMaskyrStepRequest> Steps;
    for(auto& Pair:Visuals)
    {
        auto& V=Pair.Value;
        V.Elapsed=FMath::Min(V.Duration,V.Elapsed+FMath::Max(0.f,Dt));
        const float T=V.Duration>0?V.Elapsed/V.Duration:1;
        const FVector Before=V.Position;
        V.Position=FMath::Lerp(V.Start,V.Target,T);
        const double Distance=FVector::Dist(Before,V.Position);
        V.Speed=Dt>0?static_cast<float>(FMath::Clamp(Distance/(100.0*Dt),0.0,3.2)):0;
        if(bAnimate&&V.bVisible&&V.Cadence.Advance(Distance))
            Steps.Add({Pair.Key,V.Position-FVector(0,0,95)});
        V.Rotation=FQuat::Slerp(V.StartRotation,V.TargetRotation,T);
    }
    FVector DetailOrigin=GetActorLocation();
    if(Latest.IsSet())
        if(const auto* Own=Visuals.Find(Latest->OwnId))
        {
            const FVector P=Own->Position;
            FVector Focus=P;
            if(bAnimate&&LockedId)
                if(const auto* Locked=Visuals.Find(LockedId);Locked&&Locked->bVisible)
                {
                    Controls.AssistYaw(P,Locked->Position,Dt);
                    Focus=Controls.LockFocus(P,Locked->Position);
                    DrawDebugCircle(GetWorld(),Locked->Position-FVector(0,0,96),48,24,FColor::Yellow,false,-1,0,2,FVector::ForwardVector,FVector::RightVector,false);
                }
            const FVector C=Controls.Camera(P);
            DetailOrigin=P;
            SetActorLocationAndRotation(C,Controls.View(Focus-C));
        }
    if(IsValid(Audio))
    {
        if(bAnimate)Audio->PlaySteps(DetailOrigin,Steps);
        else if(bFailed||bTerminal)Audio->Stop();
    }
    Stage->BeginBodies();
    for(auto& Pair:Visuals)
    {
        auto& V=Pair.Value;
        if(!V.bVisible)continue;
        V.bDetailed=FMaskyrArtStudy::Detailed(FVector::Dist(DetailOrigin,V.Position),V.bDetailed);
        if(bAnimate)V.Gait.Advance(V.Speed,Dt);
        else V.Gait.Reset(Pair.Key);
        const auto Pose=V.Gait.Sample(Pair.Key,bAnimate?V.Gait.Speed:0,bAnimate?Now-ConnectedAt:0);
        Stage->AddBody(V.Appearance,Pose,V.bDetailed,FTransform(V.Rotation,V.Position));
    }
    if(bAnimate)
        for(const auto& Smoke:Latest->Smoke)
            if(Smoke.EndsAtMs>Latest->Tick*1000/30)
                Stage->AddSmoke(Smoke.Id,FVector(Smoke.Position.X*100,Smoke.Position.Y*100,0),Latest->Tick/30.0);
    return Stage->EndBodies();
}
namespace
{
    // Tunable without a repackage: -ExecCmds="maskyr.IndoorBias -1.4" in a capture, or the console in the editor.
    TAutoConsoleVariable<float> CVarIndoorBias(TEXT("maskyr.IndoorBias"),.75f,TEXT("Auto exposure bias under cover."));
    TAutoConsoleVariable<float> CVarIndoorMin(TEXT("maskyr.IndoorMinBrightness"),1.2f,TEXT("Auto exposure minimum brightness under cover."));
    TAutoConsoleVariable<float> CVarIndoorMax(TEXT("maskyr.IndoorMaxBrightness"),2.5f,TEXT("Auto exposure maximum brightness under cover."));
    TAutoConsoleVariable<float> CVarIndoorGreen(TEXT("maskyr.IndoorGainGreen"),.98f,TEXT("Colour gain of green under cover."));
    TAutoConsoleVariable<float> CVarIndoorBlue(TEXT("maskyr.IndoorGainBlue"),.82f,TEXT("Colour gain of blue under cover."));
}
// Adapt gently under cover while preserving detail and neutral daylight colors.
void AMaskyrPracticeView::UpdateIndoorGrade(float DeltaSeconds)
{
    if(!GradeVolume.IsValid()||!GetWorld())return;
    const FVector Eye=GetActorLocation();
    FHitResult Hit;
    FCollisionQueryParams Params(SCENE_QUERY_STAT(MaskyrIndoor),false,this);
    const bool bHit=GetWorld()->LineTraceSingleByChannel(Hit,Eye,Eye+FVector(0,0,1200),ECC_Visibility,Params);
    IndoorCover=FMaskyrIndoorGrade::Step(IndoorCover,FMaskyrIndoorGrade::Covered(bHit,bHit?Hit.Distance:0.f),DeltaSeconds);
    auto& S=GradeVolume->Settings;
    S.bOverride_AutoExposureBias=true;S.AutoExposureBias=FMath::Lerp(MaskyrDaylight::ExposureBias,CVarIndoorBias.GetValueOnGameThread(),IndoorCover);
    S.bOverride_AutoExposureMinBrightness=true;S.AutoExposureMinBrightness=FMath::Lerp(MaskyrDaylight::ExposureMin,CVarIndoorMin.GetValueOnGameThread(),IndoorCover);
    S.bOverride_AutoExposureMaxBrightness=true;S.AutoExposureMaxBrightness=FMath::Lerp(MaskyrDaylight::ExposureMax,CVarIndoorMax.GetValueOnGameThread(),IndoorCover);
    S.bOverride_ColorGain=true;
    S.ColorGain=FVector4(1.0,FMath::Lerp(1.0,static_cast<double>(CVarIndoorGreen.GetValueOnGameThread()),IndoorCover),
        FMath::Lerp(1.0,static_cast<double>(CVarIndoorBlue.GetValueOnGameThread()),IndoorCover),1.0);
}
// The server says when evening falls; a new match starts again in the afternoon.
void AMaskyrPracticeView::UpdateDusk()
{
    if(!SunLight.IsValid()||!SkyFill.IsValid())return;
    const float Target=bVertical&&!bInMenu&&VerticalLatest.IsSet()?
        MaskyrDaylight::Evening(VerticalLatest->Tick,EveningTick,VerticalLatest->City==TEXT("dusk"),VerticalLatest->CitySince):0.f;
    // Moving the sun redraws every shadow, so it moves in small steps rather than every frame.
    const bool bArrived=(Target==0.f||Target==1.f)&&Target!=DuskShown;
    if(!bArrived&&FMath::Abs(Target-DuskShown)<.01f)return;
    DuskShown=Target;
    using namespace MaskyrDaylight;
    auto* Sun=SunLight->GetLightComponent();
    Sun->SetIntensity(Between(SunIntensity,DuskSunIntensity,Target));
    Sun->SetLightColor(FLinearColor(Between(SunRed,DuskSunRed,Target),Between(SunGreen,DuskSunGreen,Target),
        Between(SunBlue,DuskSunBlue,Target)));
    SunLight->SetActorRotation(FRotator(Between(SunPitch,DuskSunPitch,Target),-48,0));
    SkyFill->GetLightComponent()->SetIntensity(Between(SkyIntensity,DuskSkyIntensity,Target));
}
void AMaskyrPracticeView::Tick(float DeltaSeconds)
{
    Super::Tick(DeltaSeconds);
    UpdateIndoorGrade(DeltaSeconds);
    UpdateDusk();
    const double Now=FPlatformTime::Seconds();
    if(Now>=FeedbackUntil)Feedback.Reset();
    if(bMenuMode){UpdateStartScreen();if(UpdateFriends(Now))return;}
    if(bNativeGame)
        if(auto* PlayerController=GetWorld()->GetFirstPlayerController();PlayerController&&FApp::HasFocus()&&PlayerController->WasInputKeyJustPressed(EKeys::F9))
            FScreenshotRequest::RequestScreenshot(false);
    if(bNativeGame)
    {
        if(bGameMenu){if(bReviewTraining)ReviewTrainingTick(Now);else GameMenuTick();return;}
        auto* PlayerController=GetWorld()->GetFirstPlayerController();
        if(PlayerController&&FApp::HasFocus()&&CanRestartTraining()&&PlayerController->WasInputKeyJustPressed(EKeys::BackSpace))
        {RestartTraining();return;}
        // The Home menu reads its own keys: Escape there leaves a lobby or a queue.
        if(PlayerController&&FApp::HasFocus()&&!bInMenu&&((bTerminal||bFailed)&&PlayerController->WasInputKeyJustPressed(EKeys::Enter)||PlayerController->WasInputKeyJustPressed(EKeys::Escape)))
        {if(bMenuMode)ReturnToMenu();else EnterGameMenu();return;}
        if(PlayerController&&FApp::HasFocus()&&bTerminal&&PlayerController->WasInputKeyJustPressed(EKeys::R))RequestTrainingResult();
    }
    if(bInMenu){MenuTick(Now);return;}
    if(bMenuMode&&(bFailed||bTerminal))
    {
        auto* PlayerController=GetWorld()->GetFirstPlayerController();
        if(PlayerController&&FApp::HasFocus()&&PlayerController->WasInputKeyJustPressed(EKeys::Enter)){ReturnToMenu();return;}
    }
    if(bResuming)
    {
        if(Now>=ResumeDeadline){Fail();}
        else if(bResumePending)
        {
            CloseSocket();bResumePending=false;
            if(!RenderBodies(0,Now)){Fail();return;}
            if(!SendMenu(TEXT("{\"action\":\"resume\"}")))Fail();
            return;
        }
        else if(!Socket.IsValid()){MenuTick(Now);return;}
    }
    if(bAwaitingTicket)
    {
        if(Now-ReadyStarted>600)Fail();
        else if(Now>=NextReady)PollReady();
        return;
    }
    if(!bTerminal&&!bFailed&&(!bConnected?Now-ConnectedAt>10:
        (bVertical?(VerticalLatest.IsSet()&&VerticalLatest->State==TEXT("running")):(Latest.IsSet()&&(Latest->State==TEXT("running")||Latest->State==TEXT("settling"))))?Now-LastReceive>10:Now-ConnectedAt>130))TransportLost();
    if(bFailed&&Socket.IsValid())CloseSocket();
    if(bVertical){VerticalTick(DeltaSeconds,Now);if(bReviewTraining)ReviewTrainingTick(Now);return;}
    if(bResumePending)return;
    auto* PC=GetWorld()->GetFirstPlayerController();
    const bool bFocused=FApp::HasFocus();
    bool bToggleLock=false;
    if(PC&&bFocused)
    {
        bToggleLock=PC->WasInputKeyJustPressed(EKeys::Q)||PC->WasInputKeyJustPressed(EKeys::Gamepad_RightThumbstick);
        if(PC->WasInputKeyJustPressed(EKeys::Tab))
        {Controls.bMenu=!Controls.bMenu;bPendingStrike=false;PendingAbility=0;}
        if(PC->WasInputKeyJustPressed(EKeys::F3))Controls.bDiagnostics=!Controls.bDiagnostics;
        const double Orbit=int32(PC->IsInputKeyDown(EKeys::Right))-int32(PC->IsInputKeyDown(EKeys::Left));
        const double Zoom=int32(PC->IsInputKeyDown(EKeys::X))-int32(PC->IsInputKeyDown(EKeys::Z));
        Controls.Adjust(Orbit,Zoom,FMath::Clamp(static_cast<double>(DeltaSeconds),0.0,.25));
    }
    UpdateTargetLock(bToggleLock);
    const double Start=FPlatformTime::Seconds();
    if(!RenderBodies(DeltaSeconds,Now)&&!bFailed)Fail();
    PresentationMs=FMath::Lerp(PresentationMs,(FPlatformTime::Seconds()-Start)*1000.0,.1);
    FrameMs=FMath::Lerp(FrameMs,static_cast<double>(DeltaSeconds)*1000.0,.1);
    // Public, ownerless smoke boundary study, not final particles or occlusion.
    if(Latest.IsSet()&&!bFailed&&!bResuming&&Latest->State==TEXT("running"))
        for(const auto& Smoke:Latest->Smoke)
            if(Smoke.EndsAtMs>Latest->Tick*1000/30)
                DrawDebugCircle(GetWorld(),FVector(Smoke.Position.X*100,Smoke.Position.Y*100,12),
                    300,32,FColor::Silver,false,-1,0,3,FVector::ForwardVector,FVector::RightVector,false);
    // Only the owning client ever receives this temporary reveal ID.
    if(!bFailed&&!bTerminal&&!bResuming&&Latest.IsSet()&&Latest->State==TEXT("running")&&Latest->RevealedId>0)
        if(const auto* V=Visuals.Find(Latest->RevealedId);V&&V->bVisible)
            DrawDebugSphere(GetWorld(),V->Position+FVector(0,0,110),20,12,FColor::Yellow,false,-1,0,2);
    if(bFailed||bTerminal||bResuming||!bConnected||!Socket.IsValid()||!Latest.IsSet()||
       Latest->State!=TEXT("running")||!Latest->bAlive||!PC)
    {bPendingStrike=false;PendingAbility=0;return;}
    if(bFocused&&!Controls.bMenu)
    {
        bPendingStrike|=PC->WasInputKeyJustPressed(EKeys::E)||PC->WasInputKeyJustPressed(EKeys::Gamepad_FaceButton_Bottom);
        const FKey Keys[]={EKeys::One,EKeys::Two,EKeys::Three,EKeys::Four,EKeys::Five,EKeys::Six,EKeys::Seven,EKeys::Eight};
        if(!PendingAbility)for(int32 I=0;I<8;++I)if(PC->WasInputKeyJustPressed(Keys[I])){PendingAbility=I+1;break;}
    }
    else {bPendingStrike=false;PendingAbility=0;}
    if(Now<NextInput)return;
    NextInput=Now+1.0/30.0;
    const double Forward=int32(PC->IsInputKeyDown(EKeys::W))-int32(PC->IsInputKeyDown(EKeys::S));
    const double Right=int32(PC->IsInputKeyDown(EKeys::D))-int32(PC->IsInputKeyDown(EKeys::A));
    const bool bRun=PC->IsInputKeyDown(EKeys::LeftShift)||PC->IsInputKeyDown(EKeys::RightShift);
    const FVector2D Axes=Controls.Axes(Forward,Right,bFocused,bRun);
    if(!FMaskyrPracticeWire::AbilityAllowed(Latest->EquippedMask,PendingAbility))PendingAbility=0;
    FString Input;
    if(!FMaskyrPracticeWire::Input(HighestSent,Latest->Ack,static_cast<float>(Axes.X),static_cast<float>(Axes.Y),bPendingStrike,PendingAbility,Input)){Fail();return;}
    bPendingStrike=false;PendingAbility=0;Socket->Send(Input);
}
FString AMaskyrPracticeView::Diagnostics() const
{
    const int32 Count=IsValid(Stage)?Stage->InstanceCount():0;
    const int32 Batches=IsValid(Stage)?Stage->ActiveBatches():0;
    return FString::Printf(TEXT("CPU %.1f ms | %.1f ms frame | %d bodies | %d instances | %d batches"),
        PresentationMs,FrameMs,Visuals.Num(),Count,Batches);
}
void AMaskyrPracticeView::Clear()
{
    if(IsValid(Stage))Stage->Destroy();
    Stage=nullptr;
    if(IsValid(Audio))Audio->Destroy();
    Audio=nullptr;
    for(auto& A:Lights)if(A.IsValid())A->Destroy();
    Visuals.Empty();Lights.Empty();
    PiazzaLife.Reset();
    CameraMotion.Reset();CameraFollow.Reset();CameraShoulder.Reset();bCameraOriginReady=false;
}
void AMaskyrPracticeView::EndPlay(const EEndPlayReason::Type Reason)
{
    if(Socket.IsValid())
    {
        Socket->OnConnected().RemoveAll(this);Socket->OnMessage().RemoveAll(this);
        Socket->OnConnectionError().RemoveAll(this);Socket->OnClosed().RemoveAll(this);
        Socket->Close();Socket.Reset();
    }
    LeaveTraining();
    if(TrainingLeaveRequest.IsValid()){TrainingLeaveRequest->OnProcessRequestComplete().Unbind();TrainingLeaveRequest.Reset();}
    CancelTraining();ResetTrainingResult();CancelReady();CancelMenu();RemoveStartScreen();PendingMenuCommand.Empty();
    // Closing the game leaves the room and ends the session.
    LeaveRoom();RemoveFriendsScreen();EndSession();
    MenuKey.Empty();Ticket.Empty();Clear();Super::EndPlay(Reason);
}
AMaskyrPracticeGameMode::AMaskyrPracticeGameMode()
{DefaultPawnClass=nullptr;HUDClass=AMaskyrPracticeHUD::StaticClass();}
void AMaskyrPracticeGameMode::StartPlay()
{
    Super::StartPlay();
    if(GetNetMode()==NM_Standalone&&!IsRunningDedicatedServer())
        GetWorld()->SpawnActor<AMaskyrPracticeView>();
}
