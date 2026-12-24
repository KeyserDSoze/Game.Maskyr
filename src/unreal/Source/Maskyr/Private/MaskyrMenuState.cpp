#include "MaskyrMenuState.h"
#include "MaskyrPracticeWire.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

namespace
{
    const TCHAR* CharacterIds[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom")};
    const TCHAR* SkillIds[]={TEXT("disguise"),TEXT("smoke"),TEXT("decoy"),TEXT("morph"),TEXT("reveal"),TEXT("poison"),TEXT("silence"),TEXT("blink")};
    // Every look a match against the computer can be played with, in the order of the selection screen.
    const TCHAR* MenuLookIds[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
    const TCHAR* MenuDifficulties[]={TEXT("beginner"),TEXT("standard"),TEXT("expert")};
    const TCHAR* MenuRefusals[]={TEXT(""),TEXT("failed"),TEXT("offline"),TEXT("expired"),TEXT("invalid-credentials"),TEXT("name-taken"),TEXT("weak-password"),TEXT("invalid-user-name"),TEXT("locked")};
    constexpr double MenuLargest=9007199254740991.0;
    bool Bool(const TSharedPtr<FJsonObject>& O,const TCHAR* Key,bool& Out)
    {
        const auto* V=O->Values.Find(Key);
        return V&&V->IsValid()&&(*V)->Type==EJson::Boolean&&O->TryGetBoolField(Key,Out);
    }
    bool Integer(const TSharedPtr<FJsonObject>& O,const TCHAR* Key,double Max,int64& Out)
    {
        const auto* V=O->Values.Find(Key);double N=0;
        if(!V||!V->IsValid()||(*V)->Type!=EJson::Number||!O->TryGetNumberField(Key,N)||!FMath::IsFinite(N)||N<0||N>Max)return false;
        Out=static_cast<int64>(N);return N==static_cast<double>(Out);
    }
    int32 MenuIndex(const TCHAR* const* Ids,int32 Count,const FString& Value)
    {
        for(int32 I=0;I<Count;++I)if(Value==Ids[I])return I;
        return INDEX_NONE;
    }
    bool Signed(const TSharedPtr<FJsonObject>& O,const TCHAR* Key,int32 Min,int32 Max,int32& Out)
    {
        const auto* V=O->Values.Find(Key);double N=0;
        if(!V||!V->IsValid()||(*V)->Type!=EJson::Number||!O->TryGetNumberField(Key,N)||!FMath::IsFinite(N)||N<Min||N>Max)return false;
        Out=static_cast<int32>(N);return N==Out;
    }
    bool ReadReceipt(const TSharedPtr<FJsonObject>& O,FMaskyrMenuReceipt& R)
    {
        FGuid Id;
        if(!O.IsValid()||!O->TryGetStringField(TEXT("matchId"),R.Id)||!FGuid::ParseExact(R.Id,EGuidFormats::DigitsWithHyphens,Id)||!Id.IsValid()||
           !O->TryGetStringField(TEXT("mode"),R.Mode)||!FMaskyrPracticeWire::Mode(R.Mode)||
           !O->TryGetStringField(TEXT("kind"),R.Kind)||(R.Kind!=TEXT("practice")&&R.Kind!=TEXT("ranked")&&R.Kind!=TEXT("training"))||
           (R.Kind==TEXT("ranked")&&R.Mode!=TEXT("deathmatch"))||
           !O->TryGetStringField(TEXT("state"),R.State)||(R.State!=TEXT("completed")&&R.State!=TEXT("aborted"))||
           !O->TryGetStringField(TEXT("closedAt"),R.Closed)||R.Closed.Len()>40||
           !Signed(O,TEXT("xp"),0,MAX_int32,R.Xp))return false;
        FDateTime Date;if(!FDateTime::ParseIso8601(*R.Closed,Date))return false;
        const auto* Score=O->Values.Find(TEXT("score"));
        const auto* Outcome=O->Values.Find(TEXT("outcome"));
        const auto* Total=O->Values.Find(TEXT("totalXpAfter"));
        if(!Score||!Score->IsValid()||!Outcome||!Outcome->IsValid()||!Total||!Total->IsValid())return false;
        R.bHasScore=(*Score)->Type!=EJson::Null;
        if(R.bHasScore)
        {
            if(R.State!=TEXT("completed")||!Signed(O,TEXT("score"),-48000,72000,R.Score)||
               !O->TryGetStringField(TEXT("outcome"),R.Outcome)||
               (R.Outcome!=TEXT("Victory")&&R.Outcome!=TEXT("Defeat")&&R.Outcome!=TEXT("Draw")))return false;
            if(R.Kind==TEXT("training"))
            {
                FString Character;
                if(!O->TryGetStringField(TEXT("difficulty"),R.Difficulty)||MenuIndex(MenuDifficulties,3,R.Difficulty)==INDEX_NONE||
                   !O->TryGetStringField(TEXT("character"),Character)||
                   !Signed(O,TEXT("placement"),1,4,R.Placement)||!Signed(O,TEXT("targets"),0,MAX_int32,R.Targets)||
                   !Signed(O,TEXT("mistakes"),0,MAX_int32,R.Mistakes)||!Signed(O,TEXT("falls"),0,MAX_int32,R.Falls))return false;
                R.Look=MenuIndex(MenuLookIds,8,Character);
                return R.Look!=INDEX_NONE&&R.Xp==0&&(*Total)->Type==EJson::Null;
            }
            if(R.Kind==TEXT("practice")||R.Outcome==TEXT("Draw"))return R.Xp==0&&(*Total)->Type==EJson::Null;
            int64 TotalXp=0;return R.Xp>0&&Integer(O,TEXT("totalXpAfter"),9007199254740991.0,TotalXp)&&TotalXp>=R.Xp;
        }
        return (R.State==TEXT("aborted")||R.Kind==TEXT("practice"))&&R.Xp==0&&
            (*Outcome)->Type==EJson::Null&&(*Total)->Type==EJson::Null;
    }
    bool MenuWhole(const TSharedPtr<FJsonObject>& O,const TCHAR* Key,int64& Out)
    {
        const auto* V=O->Values.Find(Key);double N=0;
        if(!V||!V->IsValid()||(*V)->Type!=EJson::Number||!O->TryGetNumberField(Key,N)||!FMath::IsFinite(N)||N<-MenuLargest||N>MenuLargest)return false;
        Out=static_cast<int64>(N);return N==static_cast<double>(Out);
    }
    bool ReadMenuStatistic(const TSharedPtr<FJsonObject>& O,FMaskyrMenuStatistic& S)
    {
        if(!O.IsValid()||!O->TryGetStringField(TEXT("mode"),S.Mode)||!O->TryGetStringField(TEXT("kind"),S.Kind))return false;
        const bool bTraining=S.Kind==TEXT("training");
        if(!bTraining&&S.Kind!=TEXT("practice")&&S.Kind!=TEXT("ranked"))return false;
        if(bTraining?S.Mode!=TEXT("deathmatch")&&S.Mode!=TEXT("contract"):!FMaskyrPracticeWire::Mode(S.Mode))return false;
        if(!Integer(O,TEXT("completed"),MenuLargest,S.Completed)||!Integer(O,TEXT("victories"),MenuLargest,S.Victories)||
           !Integer(O,TEXT("defeats"),MenuLargest,S.Defeats)||!Integer(O,TEXT("draws"),MenuLargest,S.Draws)||
           !MenuWhole(O,TEXT("totalScore"),S.TotalScore)||!Integer(O,TEXT("targets"),MenuLargest,S.Targets)||
           !Integer(O,TEXT("mistakes"),MenuLargest,S.Mistakes)||!Integer(O,TEXT("falls"),MenuLargest,S.Falls))return false;
        const auto* Best=O->Values.Find(TEXT("bestScore"));
        if(!Best||!Best->IsValid())return false;
        if((*Best)->Type==EJson::Null)return true;
        int32 Score=0;
        if(!Signed(O,TEXT("bestScore"),-48000,72000,Score))return false;
        S.Best=Score;return true;
    }
    // Signed out means nothing of an account is left; signed in carries the whole profile.
    bool ReadMenuAccount(const TSharedPtr<FJsonObject>& O,FMaskyrMenuState& N)
    {
        if(!O->TryGetStringField(TEXT("user"),N.User)||N.User.Len()>20||!O->TryGetStringField(TEXT("errorCode"),N.ErrorCode)||
           MenuIndex(MenuRefusals,UE_ARRAY_COUNT(MenuRefusals),N.ErrorCode)==INDEX_NONE)return false;
        if(N.State==TEXT("signed-out"))
            return N.User.IsEmpty()&&!O->HasField(TEXT("levelXp"))&&!O->HasField(TEXT("unlockLevels"))&&
                !O->HasField(TEXT("grant"))&&!O->HasField(TEXT("statistics"))&&!O->HasField(TEXT("history"));
        const auto* Next=O->Values.Find(TEXT("nextXp"));
        const TSharedPtr<FJsonObject>* Levels=nullptr;
        if(N.User.IsEmpty()||!Integer(O,TEXT("levelXp"),MenuLargest,N.LevelXp)||!Next||!Next->IsValid()||
           !O->TryGetObjectField(TEXT("unlockLevels"),Levels)||!Levels||!Levels->IsValid())return false;
        if((*Next)->Type!=EJson::Null)
        {
            int64 Value=0;
            if(!Integer(O,TEXT("nextXp"),MenuLargest,Value))return false;
            N.NextXp=Value;
        }
        for(const TCHAR* Id:CharacterIds)
        {
            if(!(*Levels)->HasField(Id))continue;
            int32 Level=0;
            if(!Signed(*Levels,Id,1,10000,Level))return false;
            N.UnlockLevels.Add(Id,Level);
        }
        if(O->HasField(TEXT("grant"))&&(!O->TryGetStringField(TEXT("grant"),N.Grant)||!FMaskyrPracticeWire::Ticket(N.Grant)))return false;
        if(O->HasField(TEXT("statistics")))
        {
            const TArray<TSharedPtr<FJsonValue>>* Rows=nullptr;TSet<FString> Keys;
            if(!O->TryGetArrayField(TEXT("statistics"),Rows)||!Rows||Rows->Num()>8)return false;
            for(const auto& Row:*Rows)
            {
                FMaskyrMenuStatistic Value;
                if(!Row.IsValid()||Row->Type!=EJson::Object||!ReadMenuStatistic(Row->AsObject(),Value))return false;
                const FString Key=Value.Kind+TEXT("/")+Value.Mode;
                if(Keys.Contains(Key))return false;
                Keys.Add(Key);N.Statistics.Add(MoveTemp(Value));
            }
        }
        return true;
    }
    bool List(const TSharedPtr<FJsonObject>& O,const TCHAR* Key,const TArray<FString>& Allowed,int32 Max,TArray<FString>& Out)
    {
        const TArray<TSharedPtr<FJsonValue>>* Items=nullptr;
        if(!O->TryGetArrayField(Key,Items)||!Items||Items->Num()>Max)return false;
        for(const auto& V:*Items)
        {
            if(!V.IsValid()||V->Type!=EJson::String)return false;
            const FString Id=V->AsString();
            if(!Allowed.Contains(Id)||Out.Contains(Id))return false;
            Out.Add(Id);
        }
        return true;
    }
}

bool FMaskyrMenuState::Read(const FString& Json)
{
    TSharedPtr<FJsonObject> O;
    if(Json.Len()>16384||!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json),O)||!O.IsValid())return false;
    FMaskyrMenuState N;int64 L=0;
    TArray<FString> ValidCharacters,ValidSkills;
    for(const TCHAR* C:CharacterIds)ValidCharacters.Add(C);
    for(const TCHAR* S:SkillIds)ValidSkills.Add(S);
    if(!O->TryGetStringField(TEXT("state"),N.State)||
       !(N.State==TEXT("signed-out")||N.State==TEXT("ready")||N.State==TEXT("queued")||N.State==TEXT("lobby")||N.State==TEXT("match"))||
       !Bool(O,TEXT("busy"),N.bBusy)||!Bool(O,TEXT("error"),N.bError)||
       !Bool(O,TEXT("rankedEnabled"),N.bRankedEnabled)||!Bool(O,TEXT("resumeEnabled"),N.bResumeEnabled)||
       !Integer(O,TEXT("level"),10000,L)||!Integer(O,TEXT("xp"),9007199254740991.0,N.Xp)||
       !List(O,TEXT("characters"),ValidCharacters,4,N.Characters)||!List(O,TEXT("skills"),ValidSkills,8,N.Skills)||
       !O->TryGetStringField(TEXT("character"),N.Character)||!List(O,TEXT("equipped"),N.Skills,2,N.Equipped))return false;
    N.Level=static_cast<int32>(L);
    if(!ReadMenuAccount(O,N))return false;
    if(N.State==TEXT("signed-out"))
    {
        if(N.Level||N.Xp||!N.Character.IsEmpty()||!N.Characters.IsEmpty()||!N.Skills.IsEmpty()||!N.Equipped.IsEmpty())return false;
    }
    else if(N.Level<1||!N.Characters.Contains(N.Character)||N.Equipped.IsEmpty())return false;
    N.SavedCharacter=N.Character;N.SavedSkills=N.Equipped;
    if(bDirty&&N.State==TEXT("ready")&&N.SavedCharacter==SavedCharacter&&N.SavedSkills==SavedSkills&&
       N.Characters.Contains(Character)&&!Equipped.IsEmpty()&&Equipped.Num()<=2&&
       !Equipped.ContainsByPredicate([&N](const FString& S){return !N.Skills.Contains(S);}))
    {N.Character=Character;N.Equipped=Equipped;N.bDirty=true;}
    if(O->HasField(TEXT("lobby")))
    {
        const TSharedPtr<FJsonObject>* LObj=nullptr;FMaskyrMenuLobby V;FGuid Id;
        if(N.State!=TEXT("lobby")||!O->TryGetObjectField(TEXT("lobby"),LObj)||!LObj||!LObj->IsValid()||
           !(*LObj)->TryGetStringField(TEXT("lobbyId"),V.Id)||!FGuid::ParseExact(V.Id,EGuidFormats::DigitsWithHyphens,Id)||!Id.IsValid()||
           !(*LObj)->TryGetStringField(TEXT("mode"),V.Mode)||!FMaskyrPracticeWire::Mode(V.Mode)||
           !Signed(*LObj,TEXT("memberCount"),1,4,V.Members)||!Bool(*LObj,TEXT("isOwner"),V.bOwner))return false;
        if((*LObj)->HasField(TEXT("invite"))&&(!V.bOwner||!(*LObj)->TryGetStringField(TEXT("invite"),V.Invite)||!InviteCode(V.Invite)))return false;
        N.Lobby=MoveTemp(V);
    }
    else if(N.State==TEXT("lobby"))return false;
    if(O->HasField(TEXT("resultPending"))&&!Bool(O,TEXT("resultPending"),N.bResultPending))return false;
    if(O->HasField(TEXT("receipt")))
    {
        const TSharedPtr<FJsonObject>* R=nullptr;FMaskyrMenuReceipt Value;
        if(N.bResultPending||!O->TryGetObjectField(TEXT("receipt"),R)||!R||!ReadReceipt(*R,Value))return false;
        N.Receipt=MoveTemp(Value);
    }
    if(O->HasField(TEXT("rating")))
    {
        const TSharedPtr<FJsonObject>* R=nullptr;int32 Before=0;
        if(!N.Receipt.IsSet()||N.Receipt->Kind!=TEXT("ranked")||N.Receipt->State!=TEXT("completed")||
           !O->TryGetObjectField(TEXT("rating"),R)||!R||!R->IsValid()||
           !Signed(*R,TEXT("before"),100,3000,Before)||!Signed(*R,TEXT("after"),100,3000,N.RatingAfter)||
           !Signed(*R,TEXT("delta"),-32,32,N.RatingDelta)||N.RatingAfter-Before!=N.RatingDelta)return false;
        N.bHasRating=true;
    }
    if(O->HasField(TEXT("history")))
    {
        const TArray<TSharedPtr<FJsonValue>>* Items=nullptr;TSet<FString> Ids;
        if(!O->TryGetArrayField(TEXT("history"),Items)||!Items||Items->Num()>8)return false;
        for(const auto& Item:*Items)
        {
            FMaskyrMenuReceipt Value;
            if(!Item.IsValid()||Item->Type!=EJson::Object||!ReadReceipt(Item->AsObject(),Value)||Ids.Contains(Value.Id))return false;
            Ids.Add(Value.Id);N.History.Add(MoveTemp(Value));
        }
    }
    if(O->HasField(TEXT("handoff")))
    {
        const TSharedPtr<FJsonObject>* H=nullptr;FMaskyrMenuHandoff Value;FGuid Match;
        if(N.State!=TEXT("match")||!O->TryGetObjectField(TEXT("handoff"),H)||!H||!H->IsValid()||(*H)->Values.Num()!=4||
           !(*H)->TryGetStringField(TEXT("matchId"),Value.Match)||!FGuid::ParseExact(Value.Match,EGuidFormats::DigitsWithHyphens,Match)||!Match.IsValid()||
           !(*H)->TryGetStringField(TEXT("token"),Value.Ticket)||!FMaskyrPracticeWire::Ticket(Value.Ticket)||
           !(*H)->TryGetStringField(TEXT("mode"),Value.Mode)||!FMaskyrPracticeWire::Mode(Value.Mode)||
           !Bool(*H,TEXT("ranked"),Value.bRanked)||(Value.bRanked&&(!N.bRankedEnabled||Value.Mode!=TEXT("deathmatch"))))return false;
        N.Handoff=MoveTemp(Value);
    }
    *this=MoveTemp(N);return true;
}
bool FMaskyrMenuState::InviteCode(const FString& Value)
{
    if(Value.Len()!=32)return false;
    for(TCHAR C:Value)if(!((C>='0'&&C<='9')||(C>='a'&&C<='f')||(C>='A'&&C<='F')))return false;
    return true;
}
bool FMaskyrMenuState::Toggle(int32 Code)
{
    if(State!=TEXT("ready")||bBusy||Code<1||Code>8)return false;
    const FString Id=SkillIds[Code-1];
    if(!Skills.Contains(Id))return false;
    if(Equipped.Contains(Id))
    {if(Equipped.Num()==1)return false;Equipped.Remove(Id);}
    else {if(Equipped.Num()>=2)return false;Equipped.Add(Id);}
    bDirty=Character!=SavedCharacter||Equipped!=SavedSkills;return true;
}
bool FMaskyrMenuState::Cycle()
{
    if(State!=TEXT("ready")||bBusy||Characters.IsEmpty())return false;
    Character=Characters[(Characters.Find(Character)+1)%Characters.Num()];
    bDirty=Character!=SavedCharacter||Equipped!=SavedSkills;return true;
}
int32 FMaskyrMenuState::Appearance() const
{
    for(int32 I=0;I<4;++I)if(Character==CharacterIds[I])return I;
    return 0;
}
FString FMaskyrMenuState::SaveCommand() const
{
    if(State!=TEXT("ready")||!Characters.Contains(Character)||Equipped.IsEmpty()||Equipped.Num()>2)return TEXT("");
    TArray<FString> Values;
    for(const auto& S:Equipped)if(Skills.Contains(S))Values.Add(TEXT("\"")+S+TEXT("\""));else return TEXT("");
    return FString::Printf(TEXT("{\"action\":\"save\",\"character\":\"%s\",\"skills\":[%s]}"),
        *Character,*FString::Join(Values,TEXT(",")));
}
