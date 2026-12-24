#include "MaskyrPracticeView.h"
#include "MaskyrFriendsScreen.h"
#include "MaskyrLanguage.h"
#include "HttpModule.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonWriter.h"
#include "Serialization/JsonSerializer.h"
#include "Engine/GameViewportClient.h"
#include "Engine/World.h"
#include "HAL/PlatformTime.h"

// What this player wears, and what the match would be if they host.
FString AMaskyrPracticeView::RoomChoice() const
{
    const TCHAR* Levels[]={TEXT("beginner"),TEXT("standard"),TEXT("expert")};
    auto Json=MakeShared<FJsonObject>();
    Json->SetStringField(TEXT("character"),MaskyrLookId(TrainingChoice));
    Json->SetNumberField(TEXT("palette"),TrainingPalette);
    Json->SetStringField(TEXT("difficulty"),Levels[FMath::Clamp(TrainingDifficulty,0,2)]);
    Json->SetStringField(TEXT("mode"),MaskyrTrainingModeId(TrainingMode));
    // Names the signed-in account, so the game server can save the result to it.
    if(!Menu.Grant.IsEmpty())Json->SetStringField(TEXT("profileGrant"),Menu.Grant);
    if(Menu.State==TEXT("ready"))Json->SetStringField(TEXT("name"),Menu.User);
    FString Body;
    FJsonSerializer::Serialize(Json,TJsonWriterFactory<>::Create(&Body));
    return Body;
}
bool AMaskyrPracticeView::CallRoom(EMaskyrRoomCall Asked,const TCHAR* Verb,const FString& Path,const FString& Body)
{
    if(RoomRequest.IsValid())return false;
    RoomRequest=FHttpModule::Get().CreateRequest();
    RoomRequest->SetURL(ServerUrl(8099,Path));
    RoomRequest->SetVerb(Verb);
    if(!RoomTicket.IsEmpty())RoomRequest->SetHeader(TEXT("Authorization"),TEXT("Bearer ")+RoomTicket);
    if(Asked!=EMaskyrRoomCall::View)
    {
        RoomRequest->SetHeader(TEXT("X-Maskyr-Local"),TEXT("1"));
        RoomRequest->SetHeader(TEXT("Content-Type"),TEXT("application/json"));
        RoomRequest->SetContentAsString(Body);
    }
    RoomRequest->SetTimeout(5);
    RoomRequest->OnProcessRequestComplete().BindUObject(this,&AMaskyrPracticeView::OnRoomResponse);
    RoomAsked=Asked;
    if(!RoomRequest->ProcessRequest())
    {RoomRequest->OnProcessRequestComplete().Unbind();RoomRequest.Reset();return false;}
    return true;
}
// An empty code opens a new room; otherwise it joins the friend's one.
void AMaskyrPracticeView::OpenRoom(const FString& Code)
{
    if(InRoom()||RoomRequest.IsValid())return;
    RoomNotice.Empty();
    const FString Choice=RoomChoice();
    const bool bCreate=Code.IsEmpty();
    if(CallRoom(bCreate?EMaskyrRoomCall::Create:EMaskyrRoomCall::Join,TEXT("POST"),
        bCreate?FString(TEXT("/training/room")):TEXT("/training/room/")+Code.ToUpper()+TEXT("/join"),Choice))
        SentRoomChoice=Choice;
}
void AMaskyrPracticeView::OnRoomResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess)
{
    check(IsInGameThread());
    if(Request!=RoomRequest)return;
    RoomRequest.Reset();
    const EMaskyrRoomCall Asked=RoomAsked;RoomAsked=EMaskyrRoomCall::None;
    const int32 Reply=bSuccess&&Response.IsValid()?Response->GetResponseCode():0;
    const FString Unreachable=MaskyrLanguage::Pick(TEXT("The game server does not answer."),TEXT("Il server di gioco non risponde."));
    if(Asked==EMaskyrRoomCall::Create||Asked==EMaskyrRoomCall::Join)
    {
        FString Code,Secret;
        if(Reply==200&&FMaskyrRoomState::ReadTicket(Response->GetContentAsString(),Code,Secret))
        {RoomTicket=Secret;NextRoom=0;return;}
        RoomNotice=Reply==0?Unreachable:Asked==EMaskyrRoomCall::Join&&Reply==404?
            MaskyrLanguage::Pick(TEXT("No room with that code, or it is full or already playing."),
                TEXT("Nessuna stanza con questo codice, oppure \u00E8 piena o gi\u00E0 in partita.")):
            MaskyrLanguage::Pick(TEXT("The room could not be opened. Try again shortly."),
                TEXT("Impossibile aprire la stanza. Riprova tra poco."));
        SentRoomChoice.Empty();
        return;
    }
    if(Reply==404)
    {
        ForgetRoom();
        RoomNotice=MaskyrLanguage::Pick(TEXT("The room was closed."),TEXT("La stanza \u00E8 stata chiusa."));
        return;
    }
    if(Reply==0){RoomNotice=Unreachable;return;}
    if(Asked==EMaskyrRoomCall::View)
    {
        FMaskyrRoomState Next;
        if(Reply==200&&FMaskyrRoomState::Read(Response->GetContentAsString(),Next))
        {
            Room=MoveTemp(Next);
            if(RoomNotice==Unreachable)RoomNotice.Empty();
        }
    }
    else if(Asked==EMaskyrRoomCall::Start)
    {
        if(Reply!=204)RoomNotice=MaskyrLanguage::Pick(TEXT("The match could not start."),TEXT("La partita non \u00E8 partita."));
        NextRoom=0;
    }
}
void AMaskyrPracticeView::ForgetRoom()
{
    if(RoomRequest.IsValid())
    {
        RoomRequest->OnProcessRequestComplete().Unbind();
        RoomRequest->CancelRequest();RoomRequest.Reset();
    }
    RoomAsked=EMaskyrRoomCall::None;Room.Reset();RoomTicket.Empty();SentRoomChoice.Empty();PlayedRoomMatch.Empty();
    bStartRoom=false;RoomNotice.Empty();
}
void AMaskyrPracticeView::LeaveRoom()
{
    if(InRoom())
    {
        // Without waiting: the server also forgets a member who stays silent.
        const auto Request=FHttpModule::Get().CreateRequest();
        Request->SetURL(ServerUrl(8099,TEXT("/training/room/leave")));
        Request->SetVerb(TEXT("POST"));
        Request->SetHeader(TEXT("Authorization"),TEXT("Bearer ")+RoomTicket);
        Request->SetHeader(TEXT("X-Maskyr-Local"),TEXT("1"));
        Request->SetContentAsString(TEXT(""));
        Request->SetTimeout(3);
        Request->ProcessRequest();
    }
    ForgetRoom();
}
void AMaskyrPracticeView::RemoveFriendsScreen()
{
    if(!FriendsScreen.IsValid())return;
    if(auto* Viewport=GetWorld()?GetWorld()->GetGameViewport():nullptr)
        Viewport->RemoveViewportWidgetContent(FriendsScreen.ToSharedRef());
    FriendsScreen.Reset();
}
// Keeps the friends panel on the play screen and the room up to date, and follows the host
// into the match. True when this frame left the menu for a match.
bool AMaskyrPracticeView::UpdateFriends(double Now)
{
    const bool bShow=IsHome()&&CurrentTab==EMaskyrHomeTab::Play;
    if(!bShow)RemoveFriendsScreen();
    else if(!FriendsScreen.IsValid())
    {
        if(auto* Viewport=GetWorld()->GetGameViewport())
        {
            const TWeakObjectPtr<AMaskyrPracticeView> Weak(this);
            FMaskyrFriendsActions Actions;
            Actions.Open=[Weak](const FString& Code){if(Weak.IsValid())Weak->OpenRoom(Code);};
            Actions.Leave=[Weak]{if(Weak.IsValid())Weak->LeaveRoom();};
            Actions.Room=[Weak]()->const FMaskyrRoomState*{return Weak.IsValid()?Weak->FriendsRoom():nullptr;};
            Actions.Held=[Weak]{return Weak.IsValid()&&(Weak->InRoom()||Weak->RoomAsked!=EMaskyrRoomCall::None);};
            Actions.Notice=[Weak]{return Weak.IsValid()?Weak->RoomNotice:FString();};
            Actions.ThisPc=[Weak]{return Weak.IsValid()&&Weak->ServerHost==TEXT("127.0.0.1");};
            SAssignNew(FriendsScreen,SMaskyrFriends).Actions(Actions);
            Viewport->AddViewportWidgetContent(FriendsScreen.ToSharedRef(),5);
        }
    }
    if(!InRoom()||RoomRequest.IsValid())return false;
    // The host started: from the menu, or from the last match's results.
    if(Room.IsSet()&&Room->bPlaying&&Room->MatchId!=PlayedRoomMatch&&(IsHome()||(bRoomMatch&&bTerminal&&!bInMenu)))
    {
        const FMaskyrRoomMember* Own=Room->Own();
        if(!bInMenu)ReturnToMenu();
        PlayedRoomMatch=Room->MatchId;bStartRoom=false;
        // The match is played with the look the room knows, not one changed a moment ago.
        for(int32 I=0;Own&&I<8;++I)
            if(Own->Character==MaskyrLookId(I))TrainingChoice=I;
        VerticalCharacter=MaskyrLookId(TrainingChoice);
        RemoveFriendsScreen();CancelTraining();
        EnterMatch(Room->MatchId,RoomTicket,Room->Mode,true);
        return true;
    }
    const FString Choice=RoomChoice();
    if(!bInMenu)
    {
        // A member who is playing or reading the results stays in the room.
        if(Now>=NextRoom){NextRoom=Now+2;CallRoom(EMaskyrRoomCall::View,TEXT("GET"),TEXT("/training/room"),FString());}
    }
    else if(Choice!=SentRoomChoice)
    {
        if(CallRoom(EMaskyrRoomCall::Settings,TEXT("POST"),TEXT("/training/room/settings"),Choice))SentRoomChoice=Choice;
    }
    else if(bStartRoom)
    {
        bStartRoom=false;
        CallRoom(EMaskyrRoomCall::Start,TEXT("POST"),TEXT("/training/room/start"),FString());
    }
    else if(Now>=NextRoom){NextRoom=Now+1;CallRoom(EMaskyrRoomCall::View,TEXT("GET"),TEXT("/training/room"),FString());}
    return false;
}
