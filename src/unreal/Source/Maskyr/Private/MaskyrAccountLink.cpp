#include "MaskyrPracticeView.h"
#include "MaskyrAccountForm.h"
#include "HttpModule.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonWriter.h"
#include "Serialization/JsonSerializer.h"
#include "Misc/CommandLine.h"
#include "Misc/ConfigCacheIni.h"
#include "Misc/Parse.h"

// The account of the packaged game: it answers the same commands as the development
// companion, by asking the server directly. The session token is never logged.

// The server is this PC unless the player writes another address on the start screen.
void AMaskyrPracticeView::LoadServer()
{
    FString Saved;
    if(GConfig&&GConfig->GetString(TEXT("Maskyr.Client"),TEXT("Server"),Saved,GGameUserSettingsIni)&&
       MaskyrAccountForm::ServerAddress(*Saved,Saved.Len()))ServerHost=Saved;
    int32 Port=0;
    if(FParse::Value(FCommandLine::Get(),TEXT("MaskyrApiPort="),Port)&&Port>0&&Port<65536)ApiPort=Port;
}
void AMaskyrPracticeView::SetServer(const FString& Address)
{
    if(Address==ServerHost||!MaskyrAccountForm::ServerAddress(*Address,Address.Len()))return;
    LeaveRoom();
    ServerHost=Address;
    if(GConfig)
    {
        GConfig->SetString(TEXT("Maskyr.Client"),TEXT("Server"),*ServerHost,GGameUserSettingsIni);
        GConfig->Flush(false,GGameUserSettingsIni);
    }
}
FString AMaskyrPracticeView::ServerUrl(int32 Port,const FString& Path) const
{
    return FString::Printf(TEXT("http://%s:%d%s"),*ServerHost,Port,*Path);
}

bool AMaskyrPracticeView::SendAccount(const FString& Command)
{
    if(MenuRequest.IsValid())return false;
    TSharedPtr<FJsonObject> Root;FString Action;
    if(!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Command),Root)||!Root.IsValid()||
       !Root->TryGetStringField(TEXT("action"),Action))return false;
    if(Action==TEXT("login")||Action==TEXT("register"))
    {
        FString Name,Password,Body;
        if(!Root->TryGetStringField(TEXT("userName"),Name)||!Root->TryGetStringField(TEXT("password"),Password))return false;
        auto Json=MakeShared<FJsonObject>();
        Json->SetStringField(TEXT("userName"),Name);Json->SetStringField(TEXT("password"),Password);
        if(!FJsonSerializer::Serialize(Json,TJsonWriterFactory<>::Create(&Body)))return false;
        EndSession();
        return CallAccount(TEXT("POST"),Action==TEXT("register")?TEXT("/api/accounts"):TEXT("/api/sessions"),Body);
    }
    if(Action==TEXT("logout"))
    {
        EndSession();
        Menu=FMaskyrMenuState();
        return true;
    }
    if(Action==TEXT("refresh"))
        return !SessionToken.IsEmpty()&&CallAccount(TEXT("GET"),TEXT("/api/game/home"),FString());
    return false;
}
bool AMaskyrPracticeView::CallAccount(const TCHAR* Verb,const TCHAR* Path,const FString& Body)
{
    MenuRequest=FHttpModule::Get().CreateRequest();
    MenuRequest->SetURL(ServerUrl(ApiPort,Path));
    MenuRequest->SetVerb(Verb);
    if(!SessionToken.IsEmpty())MenuRequest->SetHeader(TEXT("Authorization"),TEXT("Bearer ")+SessionToken);
    if(!Body.IsEmpty())
    {
        MenuRequest->SetHeader(TEXT("Content-Type"),TEXT("application/json"));
        MenuRequest->SetContentAsString(Body);
    }
    MenuRequest->SetTimeout(8);
    MenuRequest->OnProcessRequestComplete().BindUObject(this,&AMaskyrPracticeView::OnAccountResponse);
    if(!MenuRequest->ProcessRequest()){CancelMenu();RefuseAccount(TEXT("offline"));return false;}
    Menu.bBusy=true;Menu.bError=false;
    return true;
}
void AMaskyrPracticeView::OnAccountResponse(FHttpRequestPtr Request,FHttpResponsePtr Response,bool bSuccess)
{
    check(IsInGameThread());
    if(MenuRequest!=Request)return;
    MenuRequest.Reset();Menu.bBusy=false;
    if(!bSuccess||!Response.IsValid()){RefuseAccount(TEXT("offline"));return;}
    const int32 Reply=Response->GetResponseCode();
    if(Request->GetURL().EndsWith(TEXT("/api/game/home")))
    {
        if(Reply==200&&Response->GetContent().Num()<=16384&&Menu.Read(Response->GetContentAsString()))return;
        RefuseAccount(Reply==401?TEXT("expired"):TEXT("failed"));
        return;
    }
    TSharedPtr<FJsonObject> Root;FString Value;
    const bool bJson=Response->GetContent().Num()<=4096&&
        FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Response->GetContentAsString()),Root)&&Root.IsValid();
    if(Reply==200&&bJson&&Root->TryGetStringField(TEXT("accessToken"),Value)&&Value.Len()==68&&Value.StartsWith(TEXT("mk1_")))
    {
        SessionToken=Value;
        CallAccount(TEXT("GET"),TEXT("/api/game/home"),FString());
        return;
    }
    RefuseAccount(bJson&&Root->TryGetStringField(TEXT("code"),Value)?Value:FString(TEXT("failed")));
}
// A sign-in that stops half way keeps nothing of the account; a lapsed session goes back
// to the start screen. Only the codes the screen can explain are kept.
void AMaskyrPracticeView::RefuseAccount(const FString& Code)
{
    if(Menu.State!=TEXT("ready")||Code==TEXT("expired"))
    {
        EndSession();
        Menu=FMaskyrMenuState();
    }
    bool bKnown=false;
    for(const TCHAR* Known:{TEXT("offline"),TEXT("expired"),TEXT("invalid-credentials"),TEXT("name-taken"),
        TEXT("weak-password"),TEXT("invalid-user-name"),TEXT("locked")})
        bKnown|=Code==Known;
    Menu.bBusy=false;Menu.bError=true;Menu.ErrorCode=bKnown?Code:FString(TEXT("failed"));
}
// Revokes the session without waiting for the answer; also when the game closes.
void AMaskyrPracticeView::EndSession()
{
    if(SessionToken.IsEmpty())return;
    const auto Request=FHttpModule::Get().CreateRequest();
    Request->SetURL(ServerUrl(ApiPort,TEXT("/api/sessions/current")));
    Request->SetVerb(TEXT("DELETE"));
    Request->SetHeader(TEXT("Authorization"),TEXT("Bearer ")+SessionToken);
    Request->SetTimeout(3);
    Request->ProcessRequest();
    SessionToken.Empty();
}
