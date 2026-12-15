#include "MaskyrPracticeView.h"
#include "Camera/CameraComponent.h"
#include "MaskyrStudyStage.h"
#include "MaskyrPracticeHUD.h"
#include "Components/LightComponent.h"
#include "Engine/DirectionalLight.h"
#include "Engine/Engine.h"
#include "Engine/SkyLight.h"
#include "Components/SkyLightComponent.h"
#include "Components/SkyAtmosphereComponent.h"
#include "Engine/World.h"
#include "DrawDebugHelpers.h"

#include "GameFramework/PlayerController.h"
#include "HAL/PlatformMisc.h"
#include "HAL/PlatformTime.h"
#include "Misc/App.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "InputCoreTypes.h"
#include "Internationalization/Internationalization.h"
#include "Internationalization/Culture.h"
#include "IWebSocket.h"
#include "WebSocketsModule.h"
#include "HttpModule.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

namespace
{
    FString Local(const TCHAR* English,const TCHAR* Italian)
    {
        return FInternationalization::Get().GetCurrentCulture()->GetTwoLetterISOLanguageName()==TEXT("it")?Italian:English;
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
    if(GetNetMode()!=NM_Standalone||IsRunningDedicatedServer()||
       !FParse::Param(FCommandLine::Get(),TEXT("MaskyrLocalPractice"))){Destroy();return;}
#if UE_BUILD_SHIPPING
    Destroy();return;
#endif
    Status=Local(TEXT("Connecting"),TEXT("Connessione"));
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
    if(!FMaskyrPracticeWire::Mode(Mode)||MatchPort<1||MatchPort>65535||
       (!PortText.IsEmpty()&&PortText!=FString::FromInt(MatchPort)))
    {Fail();return;}
    Stage=GetWorld()->SpawnActor<AMaskyrStudyStage>();
    if(!IsValid(Stage)){Fail();return;}
    if(auto* PC=GetWorld()->GetFirstPlayerController())
    {PC->bAutoManageActiveCameraTarget=false;PC->SetViewTarget(this);PC->SetInputMode(FInputModeGameOnly());}
    if(!BrokerText.IsEmpty()||!ReadyKey.IsEmpty())
    {
        BrokerPort=FCString::Atoi(*BrokerText);
        if(!InitialTicket.IsEmpty()||!Match.IsEmpty()||BrokerPort<1||BrokerPort>65535||
           BrokerText!=FString::FromInt(BrokerPort)||!FMaskyrPracticeWire::Ticket(ReadyKey))
        {Fail();return;}
        // Prebuild the study mesh/material resources before signaling readiness.
        if(!BuildMap(TEXT("hollow-courtyard-v1"))){Fail();return;}
        const FVector Preview(-1800,-1600,1300);
        SetActorLocationAndRotation(Preview,(-Preview).Rotation());
        Status=Local(TEXT("Preparing four local clients"),TEXT("Preparazione dei quattro client locali"));
        ReadyStarted=FPlatformTime::Seconds();NextReady=ReadyStarted+2;
        bAwaitingTicket=true;
        return;
    }
    if(!ConnectMatch(Match,InitialTicket))Fail();
}

bool AMaskyrPracticeView::ConnectMatch(const FString& Match,const FString& InTicket)
{
    FGuid MatchId;
    if(!FGuid::ParseExact(Match,EGuidFormats::DigitsWithHyphens,MatchId)||!MatchId.IsValid()||
       !FMaskyrPracticeWire::Ticket(InTicket)||Socket.IsValid())return false;
    Ticket=InTicket;Status=Local(TEXT("Connecting"),TEXT("Connessione"));
    Socket=FWebSocketsModule::Get().CreateWebSocket(
        FString::Printf(TEXT("ws://127.0.0.1:%d/match/%s"),MatchPort,*MatchId.ToString(EGuidFormats::DigitsWithHyphens)));
    Socket->OnConnected().AddUObject(this,&AMaskyrPracticeView::OnConnected);
    Socket->OnMessage().AddUObject(this,&AMaskyrPracticeView::OnMessage);
    Socket->OnConnectionError().AddUObject(this,&AMaskyrPracticeView::OnError);
    Socket->OnClosed().AddUObject(this,&AMaskyrPracticeView::OnClosed);
    ConnectedAt=LastReceive=FPlatformTime::Seconds();
    Socket->Connect();return true;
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
    if(!bSuccess||!Response.IsValid()){Fail();return;}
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
    bConnected=true;LastReceive=FPlatformTime::Seconds();
    Socket->Send(FString::Printf(TEXT("{\"version\":1,\"ticket\":\"%s\"}"),*Ticket));
    Ticket.Empty();
}
void AMaskyrPracticeView::OnError(const FString& Error)
{check(IsInGameThread());if(!bTerminal)Fail();}
void AMaskyrPracticeView::OnClosed(int32 Code,const FString& Reason,bool bClean)
{check(IsInGameThread());bConnected=false;if(!bTerminal)Fail();}
void AMaskyrPracticeView::Fail()
{
    CancelReady();bFailed=true;Ticket.Empty();PendingAbility=0;bPendingStrike=false;
    Status=Local(TEXT("Connection or protocol failed"),TEXT("Errore di connessione o protocollo"));
    Freeze();
}
void AMaskyrPracticeView::OnMessage(const FString& Message)
{
    check(IsInGameThread());
    if(bFailed||bTerminal)return;
    FMaskyrPracticeObservation Frame;
    if(!FMaskyrPracticeWire::Decode(Message,Mode,Latest.IsSet()?&Latest.GetValue():nullptr,HighestSent,Frame))
    {Fail();return;}
    if(!Apply(Frame)){Fail();return;}
    LastReceive=FPlatformTime::Seconds();
    Latest=MoveTemp(Frame);
    const auto& F=Latest.GetValue();
    if(F.State==TEXT("waiting"))Status=Local(TEXT("Waiting for four players"),TEXT("In attesa di quattro giocatori"));
    else if(F.State==TEXT("running"))Status=FString::Printf(TEXT("%s  %d:%02d  %s %d"),
        *Local(TEXT("Practice"),TEXT("Allenamento")),F.RemainingMs/60000,(F.RemainingMs/1000)%60,
        *Local(TEXT("Score"),TEXT("Punti")),F.Score);
    else
    {
        bTerminal=true;PendingAbility=0;bPendingStrike=false;
        if(F.State==TEXT("aborted"))Status=Local(TEXT("Match aborted"),TEXT("Partita interrotta"));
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
    if(BuiltMap!=Map)
    {
        if(!IsValid(Stage)||!Stage->BuildMap(Map==TEXT("hollow-courtyard-v1")))return false;
        BuiltMap=Map;
    }
    if(Socket.IsValid()&&!IsValid(Audio))
    {
        Audio=GetWorld()->SpawnActor<AMaskyrAudioScene>();
        if(IsValid(Audio))Audio->Configure(Map==TEXT("hollow-courtyard-v1"));
    }
    if(Lights.IsEmpty())
    {
        auto* Sun=GetWorld()->SpawnActor<ADirectionalLight>(FVector(0,0,800),FRotator(-55,-35,0));
        if(Sun)
        {
            auto* Light=Sun->GetLightComponent();
            Light->SetMobility(EComponentMobility::Movable);Light->SetIntensity(4);
            Light->SetLightColor(FLinearColor(1,.83f,.64f));
            Lights.Add(Sun);
        }
        auto* Sky=GetWorld()->SpawnActor<ASkyLight>();
        if(Sky)
        {
            auto* Light=Sky->GetLightComponent();
            Light->SetMobility(EComponentMobility::Movable);Light->SetIntensity(.7f);
            Lights.Add(Sky);
        }
        if(auto* Atmosphere=GetWorld()->SpawnActor<ASkyAtmosphere>())Lights.Add(Atmosphere);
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
        const bool Snap=bNew||B.bVisible!=V.bVisible||Gap>6||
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
    for(auto& Pair:Visuals)
    {
        auto& V=Pair.Value;
        V.Start=V.Target=V.Position;V.StartRotation=V.TargetRotation=V.Rotation;
        V.Elapsed=V.Duration=0;V.Speed=0;V.Gait.Reset(Pair.Key);V.Cadence.Reset();
    }
}
bool AMaskyrPracticeView::RenderBodies(float Dt,double Now)
{
    if(!IsValid(Stage))return Visuals.IsEmpty();
    const bool bAnimate=!bFailed&&!bTerminal&&Latest.IsSet()&&Latest->State==TEXT("running");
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
            const FVector P=Own->Position,C=Controls.Camera(P);
            DetailOrigin=P;
            SetActorLocationAndRotation(C,(P-C).Rotation());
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
void AMaskyrPracticeView::Tick(float DeltaSeconds)
{
    Super::Tick(DeltaSeconds);
    const double Now=FPlatformTime::Seconds();
    if(bAwaitingTicket)
    {
        if(Now-ReadyStarted>600)Fail();
        else if(Now>=NextReady)PollReady();
        return;
    }
    if(!bTerminal&&!bFailed&&(!bConnected?Now-ConnectedAt>10:
        Latest.IsSet()&&Latest->State==TEXT("running")?Now-LastReceive>10:Now-ConnectedAt>130))Fail();
    if(bFailed&&Socket.IsValid())
    {
        Socket->OnConnected().RemoveAll(this);Socket->OnMessage().RemoveAll(this);
        Socket->OnConnectionError().RemoveAll(this);Socket->OnClosed().RemoveAll(this);
        Socket->Close();Socket.Reset();
    }
    auto* PC=GetWorld()->GetFirstPlayerController();
    const bool bFocused=FApp::HasFocus();
    if(PC&&bFocused)
    {
        if(PC->WasInputKeyJustPressed(EKeys::Tab))
        {Controls.bMenu=!Controls.bMenu;bPendingStrike=false;PendingAbility=0;}
        if(PC->WasInputKeyJustPressed(EKeys::F3))Controls.bDiagnostics=!Controls.bDiagnostics;
        const double Orbit=int32(PC->IsInputKeyDown(EKeys::Right))-int32(PC->IsInputKeyDown(EKeys::Left));
        const double Zoom=int32(PC->IsInputKeyDown(EKeys::X))-int32(PC->IsInputKeyDown(EKeys::Z));
        Controls.Adjust(Orbit,Zoom,FMath::Clamp(static_cast<double>(DeltaSeconds),0.0,.25));
    }
    const double Start=FPlatformTime::Seconds();
    if(!RenderBodies(DeltaSeconds,Now)&&!bFailed)Fail();
    PresentationMs=FMath::Lerp(PresentationMs,(FPlatformTime::Seconds()-Start)*1000.0,.1);
    FrameMs=FMath::Lerp(FrameMs,static_cast<double>(DeltaSeconds)*1000.0,.1);
    // Public, ownerless smoke boundary study, not final particles or occlusion.
    if(Latest.IsSet()&&!bFailed&&Latest->State==TEXT("running"))
        for(const auto& Smoke:Latest->Smoke)
            if(Smoke.EndsAtMs>Latest->Tick*1000/30)
                DrawDebugCircle(GetWorld(),FVector(Smoke.Position.X*100,Smoke.Position.Y*100,12),
                    300,32,FColor::Silver,false,-1,0,3,FVector::ForwardVector,FVector::RightVector,false);
    // Only the owning client ever receives this temporary reveal ID.
    if(!bFailed&&!bTerminal&&Latest.IsSet()&&Latest->State==TEXT("running")&&Latest->RevealedId>0)
        if(const auto* V=Visuals.Find(Latest->RevealedId);V&&V->bVisible)
            DrawDebugSphere(GetWorld(),V->Position+FVector(0,0,110),20,12,FColor::Yellow,false,-1,0,2);
    if(bFailed||bTerminal||!bConnected||!Socket.IsValid()||!Latest.IsSet()||
       Latest->State!=TEXT("running")||!Latest->bAlive||!PC)
    {bPendingStrike=false;PendingAbility=0;return;}
    if(bFocused&&!Controls.bMenu)
    {
        bPendingStrike|=PC->WasInputKeyJustPressed(EKeys::E);
        const FKey Keys[]={EKeys::One,EKeys::Two,EKeys::Three,EKeys::Four,EKeys::Five,EKeys::Six,EKeys::Seven,EKeys::Eight};
        if(!PendingAbility)for(int32 I=0;I<8;++I)if(PC->WasInputKeyJustPressed(Keys[I])){PendingAbility=I+1;break;}
    }
    else {bPendingStrike=false;PendingAbility=0;}
    if(Now<NextInput)return;
    NextInput=Now+1.0/30.0;
    const double Forward=int32(PC->IsInputKeyDown(EKeys::W))-int32(PC->IsInputKeyDown(EKeys::S));
    const double Right=int32(PC->IsInputKeyDown(EKeys::D))-int32(PC->IsInputKeyDown(EKeys::A));
    const FVector2D Axes=Controls.Axes(Forward,Right,bFocused);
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
}
void AMaskyrPracticeView::EndPlay(const EEndPlayReason::Type Reason)
{
    if(Socket.IsValid())
    {
        Socket->OnConnected().RemoveAll(this);Socket->OnMessage().RemoveAll(this);
        Socket->OnConnectionError().RemoveAll(this);Socket->OnClosed().RemoveAll(this);
        Socket->Close();Socket.Reset();
    }
    CancelReady();Ticket.Empty();Clear();Super::EndPlay(Reason);
}
AMaskyrPracticeGameMode::AMaskyrPracticeGameMode()
{DefaultPawnClass=nullptr;HUDClass=AMaskyrPracticeHUD::StaticClass();}
void AMaskyrPracticeGameMode::StartPlay()
{
    Super::StartPlay();
    if(GetNetMode()==NM_Standalone&&!IsRunningDedicatedServer())
        GetWorld()->SpawnActor<AMaskyrPracticeView>();
}
