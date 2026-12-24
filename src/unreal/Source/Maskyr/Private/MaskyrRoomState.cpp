#include "MaskyrRoomState.h"
#include "MaskyrAccountForm.h"
#include "MaskyrPracticeWire.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

namespace
{
    bool RoomField(const TSharedPtr<FJsonObject>& O,const TCHAR* Key,EJson Type)
    {
        const auto* V=O->Values.Find(Key);
        return V&&V->IsValid()&&(*V)->Type==Type;
    }
    bool RoomText(const TSharedPtr<FJsonObject>& O,const TCHAR* Key,FString& Out)
    {return RoomField(O,Key,EJson::String)&&O->TryGetStringField(Key,Out);}
    bool RoomFlag(const TSharedPtr<FJsonObject>& O,const TCHAR* Key,bool& Out)
    {return RoomField(O,Key,EJson::Boolean)&&O->TryGetBoolField(Key,Out);}
    bool RoomLook(const FString& Id)
    {
        for(const TCHAR* Known:{TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")})
            if(Id==Known)return true;
        return false;
    }
}

bool FMaskyrRoomState::ReadTicket(const FString& Json,FString& OutCode,FString& OutTicket)
{
    TSharedPtr<FJsonObject> O;
    FString Shared,Secret;
    if(Json.Len()>256||!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json),O)||!O.IsValid()||
       !RoomText(O,TEXT("code"),Shared)||!MaskyrAccountForm::RoomCode(*Shared,Shared.Len())||
       !RoomText(O,TEXT("ticket"),Secret)||!FMaskyrPracticeWire::Ticket(Secret))return false;
    OutCode=MoveTemp(Shared);OutTicket=MoveTemp(Secret);return true;
}

bool FMaskyrRoomState::Read(const FString& Json,FMaskyrRoomState& Out)
{
    TSharedPtr<FJsonObject> O;
    FMaskyrRoomState N;double Looks=0;
    const TArray<TSharedPtr<FJsonValue>>* Items=nullptr;
    if(Json.Len()>2048||!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json),O)||!O.IsValid()||
       !RoomText(O,TEXT("code"),N.Code)||!MaskyrAccountForm::RoomCode(*N.Code,N.Code.Len())||
       !RoomText(O,TEXT("mode"),N.Mode)||!FMaskyrPracticeWire::Mode(N.Mode)||
       !RoomText(O,TEXT("difficulty"),N.Difficulty)||
       !(N.Difficulty==TEXT("beginner")||N.Difficulty==TEXT("standard")||N.Difficulty==TEXT("expert"))||
       !RoomField(O,TEXT("palette"),EJson::Number)||!O->TryGetNumberField(TEXT("palette"),Looks)||
       !(Looks==4||Looks==6||Looks==8)||
       !RoomFlag(O,TEXT("playing"),N.bPlaying)||!RoomFlag(O,TEXT("host"),N.bHost)||
       !O->TryGetArrayField(TEXT("members"),Items)||!Items||Items->Num()<1||Items->Num()>4)return false;
    N.Palette=static_cast<int32>(Looks);
    // A match is named exactly while one is under way.
    if(N.bPlaying)
    {
        FGuid Id;
        if(!RoomText(O,TEXT("matchId"),N.MatchId)||!FGuid::ParseExact(N.MatchId,EGuidFormats::DigitsWithHyphens,Id)||!Id.IsValid())return false;
    }
    else if(!RoomField(O,TEXT("matchId"),EJson::Null))return false;
    int32 Mine=0;
    for(const auto& Item:*Items)
    {
        FMaskyrRoomMember Member;
        const TSharedPtr<FJsonObject> Entry=Item.IsValid()&&Item->Type==EJson::Object?Item->AsObject():TSharedPtr<FJsonObject>();
        if(!Entry.IsValid()||!RoomText(Entry,TEXT("name"),Member.Name)||Member.Name.Len()>20||
           !RoomText(Entry,TEXT("character"),Member.Character)||!RoomLook(Member.Character)||
           !RoomFlag(Entry,TEXT("host"),Member.bHost)||!RoomFlag(Entry,TEXT("you"),Member.bYou)||
           Member.bHost!=(N.Members.Num()==0))return false;
        Mine+=Member.bYou?1:0;
        N.Members.Add(MoveTemp(Member));
    }
    if(Mine!=1||N.Own()->bHost!=N.bHost)return false;
    Out=MoveTemp(N);return true;
}
