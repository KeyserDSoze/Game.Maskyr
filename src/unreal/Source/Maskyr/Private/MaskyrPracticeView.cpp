#include "MaskyrPracticeView.h"
#include "Camera/CameraComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Components/LightComponent.h"
#include "Engine/DirectionalLight.h"
#include "Engine/Engine.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "DrawDebugHelpers.h"
#include "Materials/MaterialInstanceDynamic.h"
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

namespace
{
    FString Local(const TCHAR* English,const TCHAR* Italian)
    {
        return FInternationalization::Get().GetCurrentCulture()->GetTwoLetterISOLanguageName()==TEXT("it")?Italian:English;
    }
    const FColor Palette[]={FColor(180,65,58),FColor(55,145,120),FColor(190,155,60),FColor(76,99,180)};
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
    void ApplyAppearance(AActor* Actor,int32 Id)
    {
        if(auto* C=Cast<UStaticMeshComponent>(Actor->GetRootComponent()))
        {
            if(auto* M=C->CreateAndSetMaterialInstanceDynamic(0))
                M->SetVectorParameterValue(TEXT("Color"),FLinearColor(Palette[Id]));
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
    Ticket=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_TICKET"));
    FPlatformMisc::SetEnvironmentVar(TEXT("MASKYR_CLIENT_TICKET"),TEXT(""));
    const FString Match=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_MATCH"));
    Mode=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_MODE"));
    const FString PortText=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_CLIENT_PORT"));
    const int32 Port=PortText.IsEmpty()?8090:FCString::Atoi(*PortText);
    FGuid MatchId;
    if(!FGuid::ParseExact(Match,EGuidFormats::DigitsWithHyphens,MatchId)||!MatchId.IsValid()||
       !FMaskyrPracticeWire::Ticket(Ticket)||!FMaskyrPracticeWire::Mode(Mode)||
       Port<1||Port>65535||(!PortText.IsEmpty()&&PortText!=FString::FromInt(Port)))
    {Fail();return;}
    Mesh=LoadObject<UStaticMesh>(nullptr,TEXT("/Engine/BasicShapes/Cube.Cube"));
    if(!Mesh){Fail();return;}
    if(auto* PC=GetWorld()->GetFirstPlayerController())
    {PC->bAutoManageActiveCameraTarget=false;PC->SetViewTarget(this);PC->SetInputMode(FInputModeGameOnly());}
    Socket=FWebSocketsModule::Get().CreateWebSocket(
        FString::Printf(TEXT("ws://127.0.0.1:%d/match/%s"),Port,*MatchId.ToString(EGuidFormats::DigitsWithHyphens)));
    Socket->OnConnected().AddUObject(this,&AMaskyrPracticeView::OnConnected);
    Socket->OnMessage().AddUObject(this,&AMaskyrPracticeView::OnMessage);
    Socket->OnConnectionError().AddUObject(this,&AMaskyrPracticeView::OnError);
    Socket->OnClosed().AddUObject(this,&AMaskyrPracticeView::OnClosed);
    ConnectedAt=LastReceive=FPlatformTime::Seconds();
    Socket->Connect();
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
    bFailed=true;Ticket.Empty();PendingAbility=0;bPendingStrike=false;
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

AActor* AMaskyrPracticeView::Box(const FVector& Position,const FVector& Size)
{
    auto* A=GetWorld()->SpawnActor<AActor>();
    if(!A)return nullptr;
    auto* C=NewObject<UStaticMeshComponent>(A);
    A->AddInstanceComponent(C);A->SetRootComponent(C);
    C->SetMobility(EComponentMobility::Movable);C->SetStaticMesh(Mesh);
    C->SetCollisionEnabled(ECollisionEnabled::NoCollision);C->SetGenerateOverlapEvents(false);
    C->RegisterComponent();A->SetActorLocation(Position);A->SetActorScale3D(Size/100.0);
    return A;
}
void AMaskyrPracticeView::BuildMap(const FString& Map)
{
    if(BuiltMap==Map)return;
    for(auto& A:Environment)if(A.IsValid())A->Destroy();
    Environment.Empty();BuiltMap=Map;
    Environment.Add(Box(FVector(0,0,-20),FVector(2440,2040,40)));
    // Versioned visual blockout only; never used to resolve collision.
    if(Map==TEXT("hollow-courtyard-v1"))
    {
        const double Boxes[][5]={{0,0,2.8,2.8,1.2},{-9.8,-4,2.6,3,5},{9.8,-4,2.6,3,5},
          {-9.8,4,2.6,3,5},{9.8,4,2.6,3,5},{-4.5,-7,2.4,1.4,1.1},{4.5,7,2.4,1.4,1.1},
          {-12,0,.4,20.4,2},{12,0,.4,20.4,2},{0,-10,24.4,.4,2},{0,10,24.4,.4,2}};
        for(const auto& B:Boxes)
            Environment.Add(Box(FVector(B[0]*100,B[1]*100,B[4]*50),FVector(B[2]*100,B[3]*100,B[4]*100)));
    }
    auto* Sun=GetWorld()->SpawnActor<ADirectionalLight>(FVector(0,0,800),FRotator(-55,-35,0));
    if(Sun){Sun->GetLightComponent()->SetMobility(EComponentMobility::Movable);Sun->GetLightComponent()->SetIntensity(4);Environment.Add(Sun);}
}
bool AMaskyrPracticeView::Apply(const FMaskyrPracticeObservation& F)
{
    if(F.Bodies.IsEmpty())
    {
        if(F.State==TEXT("aborted"))Freeze();
        return true;
    }
    BuildMap(F.Map);
    const int32 Gap=Latest.IsSet()&&Latest->OwnId!=0?F.Tick-Latest->Tick:0;
    TSet<int32> Seen;
    for(const auto& B:F.Bodies)
    {
        Seen.Add(B.Id);
        auto& V=Visuals.FindOrAdd(B.Id);
        const FVector P=BodyPosition(B);const FQuat R=BodyRotation(B);
        const bool bNew=!V.Actor.IsValid();
        if(bNew)
        {
            // Same mesh, dimensions and presentation path for every public body.
            V.Actor=Box(P,FVector(60,40,180));
            if(!V.Actor.IsValid())return false;
        }
        auto* A=V.Actor.Get();
        if(V.Appearance!=B.Appearance){ApplyAppearance(A,B.Appearance);V.Appearance=B.Appearance;}
        const bool Snap=bNew||B.bVisible!=V.bVisible||Gap>6||
            FVector::DistSquared(V.Target,P)>22500||F.State!=TEXT("running");
        if(Snap)
        {
            A->SetActorLocationAndRotation(P,R);V.Start=V.Target=P;V.StartRotation=V.TargetRotation=R;
            V.Elapsed=V.Duration=0;
        }
        else if(Gap>0)
        {
            V.Start=A->GetActorLocation();V.StartRotation=A->GetActorQuat();
            V.Target=P;V.TargetRotation=R;V.Elapsed=0;V.Duration=Gap/30.f;
        }
        V.bVisible=B.bVisible;A->SetActorHiddenInGame(!B.bVisible);
    }
    for(auto It=Visuals.CreateIterator();It;++It)
        if(!Seen.Contains(It.Key())){if(It.Value().Actor.IsValid())It.Value().Actor->Destroy();It.RemoveCurrent();}
    return true;
}
void AMaskyrPracticeView::Freeze()
{
    for(auto& Pair:Visuals)
    {
        auto& V=Pair.Value;
        if(V.Actor.IsValid())
        {V.Start=V.Target=V.Actor->GetActorLocation();V.StartRotation=V.TargetRotation=V.Actor->GetActorQuat();}
        V.Elapsed=V.Duration=0;
    }
}
void AMaskyrPracticeView::Tick(float DeltaSeconds)
{
    Super::Tick(DeltaSeconds);
    const double Now=FPlatformTime::Seconds();
    if(!bTerminal&&!bFailed&&(!bConnected?Now-ConnectedAt>10:
        Latest.IsSet()&&Latest->State==TEXT("running")?Now-LastReceive>10:Now-ConnectedAt>130))Fail();
    if(bFailed&&Socket.IsValid())
    {
        Socket->OnConnected().RemoveAll(this);Socket->OnMessage().RemoveAll(this);
        Socket->OnConnectionError().RemoveAll(this);Socket->OnClosed().RemoveAll(this);
        Socket->Close();Socket.Reset();
    }
    for(auto& Pair:Visuals)
    {
        auto& V=Pair.Value;
        if(!V.Actor.IsValid())continue;
        V.Elapsed=FMath::Min(V.Duration,V.Elapsed+FMath::Max(0.f,DeltaSeconds));
        const float T=V.Duration>0?V.Elapsed/V.Duration:1;
        V.Actor->SetActorLocationAndRotation(FMath::Lerp(V.Start,V.Target,T),FQuat::Slerp(V.StartRotation,V.TargetRotation,T));
    }
    if(Latest.IsSet())
    {
        if(const auto* Own=Visuals.Find(Latest->OwnId);Own&&Own->Actor.IsValid())
        {
            const FVector P=Own->Actor->GetActorLocation();
            const FVector C=P+FVector(-650,-650,850);
            SetActorLocationAndRotation(C,(P-C).Rotation());
        }
    }
    // Public, ownerless smoke boundary study, not final particles or occlusion.
    if(Latest.IsSet()&&!bFailed&&Latest->State==TEXT("running"))
        for(const auto& Smoke:Latest->Smoke)
            if(Smoke.EndsAtMs>Latest->Tick*1000/30)
                DrawDebugCircle(GetWorld(),FVector(Smoke.Position.X*100,Smoke.Position.Y*100,12),
                    300,32,FColor::Silver,false,-1,0,3,FVector::ForwardVector,FVector::RightVector,false);
    if(GEngine)GEngine->AddOnScreenDebugMessage(41201,.1f,FColor::White,Status);
    auto* PC=GetWorld()->GetFirstPlayerController();
    if(bFailed||bTerminal||!bConnected||!Socket.IsValid()||!Latest.IsSet()||
       Latest->State!=TEXT("running")||!Latest->bAlive||!PC)
    {bPendingStrike=false;PendingAbility=0;return;}
    const bool bFocused=FApp::HasFocus();
    if(bFocused)
    {
        bPendingStrike|=PC->WasInputKeyJustPressed(EKeys::E);
        const FKey Keys[]={EKeys::One,EKeys::Two,EKeys::Three,EKeys::Four,EKeys::Five,EKeys::Six,EKeys::Seven,EKeys::Eight};
        if(!PendingAbility)for(int32 I=0;I<8;++I)if(PC->WasInputKeyJustPressed(Keys[I])){PendingAbility=I+1;break;}
    }
    else {bPendingStrike=false;PendingAbility=0;}
    if(Now<NextInput)return;
    NextInput=Now+1.0/30.0;
    const float X=bFocused?(int32(PC->IsInputKeyDown(EKeys::D))-int32(PC->IsInputKeyDown(EKeys::A))):0;
    const float Z=bFocused?(int32(PC->IsInputKeyDown(EKeys::W))-int32(PC->IsInputKeyDown(EKeys::S))):0;
    FString Input;
    if(!FMaskyrPracticeWire::Input(HighestSent,Latest->Ack,X,Z,bPendingStrike,PendingAbility,Input)){Fail();return;}
    bPendingStrike=false;PendingAbility=0;Socket->Send(Input);
}
void AMaskyrPracticeView::Clear()
{
    for(auto& Pair:Visuals)if(Pair.Value.Actor.IsValid())Pair.Value.Actor->Destroy();
    for(auto& A:Environment)if(A.IsValid())A->Destroy();
    Visuals.Empty();Environment.Empty();
}
void AMaskyrPracticeView::EndPlay(const EEndPlayReason::Type Reason)
{
    if(Socket.IsValid())
    {
        Socket->OnConnected().RemoveAll(this);Socket->OnMessage().RemoveAll(this);
        Socket->OnConnectionError().RemoveAll(this);Socket->OnClosed().RemoveAll(this);
        Socket->Close();Socket.Reset();
    }
    Ticket.Empty();Clear();Super::EndPlay(Reason);
}
AMaskyrPracticeGameMode::AMaskyrPracticeGameMode()
{DefaultPawnClass=nullptr;}
void AMaskyrPracticeGameMode::StartPlay()
{
    Super::StartPlay();
    if(GetNetMode()==NM_Standalone&&!IsRunningDedicatedServer())
        GetWorld()->SpawnActor<AMaskyrPracticeView>();
}
