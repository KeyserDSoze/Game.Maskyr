#include "MaskyrPracticeWire.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

namespace
{
    using FObject=TSharedPtr<FJsonObject>;
    bool Type(const FObject& O,const TCHAR* Key,EJson Expected)
    {
        if(!O.IsValid())return false;
        const auto* V=O->Values.Find(Key);
        return V&&V->IsValid()&&(*V)->Type==Expected;
    }
    bool Integer(const FObject& O,const TCHAR* Key,int32 Min,int32 Max,int32& Out)
    {
        double V=0;
        if(!Type(O,Key,EJson::Number)||!O->TryGetNumberField(Key,V)||!FMath::IsFinite(V)||V<Min||V>Max)return false;
        int32 I=static_cast<int32>(V);
        if(V!=I)return false;
        Out=I;return true;
    }
    bool Number(const FObject& O,const TCHAR* Key,double Min,double Max,double& Out)
    {return Type(O,Key,EJson::Number)&&O->TryGetNumberField(Key,Out)&&FMath::IsFinite(Out)&&Out>=Min&&Out<=Max;}
    bool Position(const FObject& O,FVector2D& Out)
    {
        double X=0,Z=0;
        if(!Number(O,TEXT("x"),-12.01,12.01,X)||!Number(O,TEXT("z"),-10.01,10.01,Z))return false;
        Out=FVector2D(X,Z);return true;
    }
    bool Empty(const FObject& O,const TCHAR* Key)
    {
        const auto* V=O->Values.Find(Key);
        return !V||!V->IsValid()||(*V)->IsNull();
    }
    bool Body(const FObject& O,FMaskyrPublicBody& B)
    {
        // Public schema allowlist: no player/account/slot/role metadata.
        if(!O.IsValid()||O->Values.Num()!=8)return false;
        double X=0,Z=0,Speed=0;
        if(!Integer(O,TEXT("entityId"),1,MAX_int32,B.Id)||!Integer(O,TEXT("appearance"),0,3,B.Appearance)||
           !Position(O,B.Position)||!Number(O,TEXT("facingX"),-1.001,1.001,X)||
           !Number(O,TEXT("facingZ"),-1.001,1.001,Z)||!Number(O,TEXT("speed"),0,10,Speed)||
           !Type(O,TEXT("visible"),EJson::Boolean)||!O->TryGetBoolField(TEXT("visible"),B.bVisible))return false;
        B.Facing=FVector2D(X,Z);B.Speed=static_cast<float>(Speed);return true;
    }
    bool Smoke(const FObject& O,bool bEmpty,TArray<FMaskyrPublicSmoke>& Out)
    {
        if(Empty(O,TEXT("smoke")))return true;
        const TArray<TSharedPtr<FJsonValue>>* Items=nullptr;
        if(!O->TryGetArrayField(TEXT("smoke"),Items)||!Items||Items->Num()>4||(bEmpty&&Items->Num()!=0))return false;
        TSet<int32> Ids;
        for(const auto& V:*Items)
        {
            if(!V.IsValid()||V->Type!=EJson::Object)return false;
            const auto S=V->AsObject();int32 Id=0,End=0;double Radius=0;FVector2D P;
            if(!S.IsValid()||S->Values.Num()!=5||!Integer(S,TEXT("effectId"),1,MAX_int32,Id)||Ids.Contains(Id)||!Position(S,P)||
               !Number(S,TEXT("radius"),3,3,Radius)||!Integer(S,TEXT("endsAtMs"),0,MAX_int32,End))return false;
            Ids.Add(Id);Out.Add(FMaskyrPublicSmoke{Id,End,P});
        }
        return true;
    }
}

bool FMaskyrPracticeWire::Mode(const FString& V)
{return V==TEXT("deathmatch")||V==TEXT("wanted")||V==TEXT("assassinate")||V==TEXT("manhunt")||V==TEXT("contract");}
bool FMaskyrPracticeWire::Ticket(const FString& V)
{
    if(V.Len()!=64)return false;
    for(TCHAR C:V)if(!((C>=TEXT('0')&&C<=TEXT('9'))||(C>=TEXT('a')&&C<=TEXT('f'))||(C>=TEXT('A')&&C<=TEXT('F'))))return false;
    return true;
}
bool FMaskyrPracticeWire::Decode(const FString& Json,const FString& Expected,const FMaskyrPracticeObservation* Prev,
    int32 HighestSent,FMaskyrPracticeObservation& Out,bool bRanked)
{
    if(Json.IsEmpty()||Json.Len()>65536||!Mode(Expected)||(bRanked&&Expected!=TEXT("deathmatch"))||HighestSent<0)return false;
    FObject O;
    if(!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json),O)||!O.IsValid())return false;
    FMaskyrPracticeObservation F;int32 Version=0;
    if(!Integer(O,TEXT("version"),1,1,Version)||!O->TryGetStringField(TEXT("state"),F.State)||
       !O->TryGetStringField(TEXT("map"),F.Map)||(F.Map!=TEXT("flat")&&F.Map!=TEXT("hollow-courtyard-v1"))||
       !O->TryGetStringField(TEXT("mode"),F.Mode)||F.Mode!=Expected||
       !Integer(O,TEXT("tick"),0,14400,F.Tick)||!Integer(O,TEXT("remainingMs"),0,480000,F.RemainingMs)||
       F.RemainingMs!=480000-F.Tick*1000/30)return false;
    const bool Waiting=F.State==TEXT("waiting"),Running=F.State==TEXT("running"),
        Finished=F.State==TEXT("finished"),Aborted=F.State==TEXT("aborted"),
        Settling=bRanked&&F.State==TEXT("settling"),Unconfirmed=bRanked&&F.State==TEXT("unconfirmed");
    if(!(Waiting||Running||Finished||Aborted||Settling||Unconfirmed)||(Running&&F.Tick>=14400)||
       ((Finished||Settling||Unconfirmed)&&F.Tick!=14400))return false;
    if(Finished)
    {
        if(!O->TryGetStringField(TEXT("outcome"),F.Outcome)||
           !(F.Outcome==TEXT("win")||F.Outcome==TEXT("loss")||F.Outcome==TEXT("draw")))return false;
    }
    else if(!Empty(O,TEXT("outcome")))return false;
    const TArray<TSharedPtr<FJsonValue>>* Items=nullptr;
    if(!O->TryGetArrayField(TEXT("entities"),Items)||!Items||Items->Num()>308)return false;
    if(!Smoke(O,Items->Num()==0,F.Smoke))return false;
    if(Prev&&(Prev->State==TEXT("finished")||Prev->State==TEXT("aborted")||Prev->State==TEXT("unconfirmed")))return false;
    if(Waiting||(Aborted&&Items->Num()==0))
    {
        if(Items->Num()!=0||!Empty(O,TEXT("self"))||F.Tick!=0||(Waiting&&Prev&&Prev->OwnId!=0)||
           (Prev&&Prev->State==TEXT("settling")))return false;
        Out=MoveTemp(F);return true;
    }
    if(Items->Num()==0)return false;
    const FObject* Self=nullptr;FVector2D OwnPosition;
    if(!O->TryGetObjectField(TEXT("self"),Self)||!Self||
       !Integer(*Self,TEXT("entityId"),1,MAX_int32,F.OwnId)||
       !Integer(*Self,TEXT("acknowledgedSequence"),0,HighestSent,F.Ack)||
       !Integer(*Self,TEXT("equippedMask"),1,255,F.EquippedMask)||
       !Integer(*Self,TEXT("score"),-48000,72000,F.Score)||!Position(*Self,OwnPosition)||
       !Type(*Self,TEXT("alive"),EJson::Boolean)||!(*Self)->TryGetBoolField(TEXT("alive"),F.bAlive))return false;
    int32 Bits=0;
    for(int32 I=0;I<8;++I)Bits+=(F.EquippedMask>>I)&1;
    if(bRanked?(Bits>2):F.EquippedMask!=255)return false;
    const FObject* Skills=nullptr;
    F.Cooldowns.SetNumZeroed(8);
    if(!Integer(*Self,TEXT("disguiseCooldownMs"),0,15000,F.Cooldowns[0])||
       !Integer(*Self,TEXT("smokeCooldownMs"),0,10000,F.Cooldowns[1])||
       !(*Self)->TryGetObjectField(TEXT("skills"),Skills)||!Skills||!Skills->IsValid())return false;
    const TCHAR* Keys[]={TEXT("decoyCooldownMs"),TEXT("morphCooldownMs"),TEXT("revealCooldownMs"),
        TEXT("poisonCooldownMs"),TEXT("silenceCooldownMs"),TEXT("blinkCooldownMs")};
    const int32 Limits[]={20000,16000,20000,18000,18000,18000};
    for(int32 I=0;I<6;++I)
        if(!Integer(*Skills,Keys[I],0,Limits[I],F.Cooldowns[I+2]))return false;
    if(!Integer(*Skills,TEXT("revealedEntityId"),0,MAX_int32,F.RevealedId)||
       !Type(*Skills,TEXT("silenced"),EJson::Boolean)||!(*Skills)->TryGetBoolField(TEXT("silenced"),F.bSilenced)||
       !Type(*Skills,TEXT("poisoned"),EJson::Boolean)||!(*Skills)->TryGetBoolField(TEXT("poisoned"),F.bPoisoned))return false;
    const bool bManhunt=F.Mode==TEXT("manhunt");
    const bool bNoTarget=bManhunt||F.Mode==TEXT("assassinate");
    if(!Integer(*Self,TEXT("targetAppearance"),bNoTarget?-1:0,bNoTarget?-1:3,F.TargetAppearance)||
       !Integer(*Self,TEXT("contractRemainingMs"),0,F.Mode==TEXT("wanted")?30000:0,F.ContractRemainingMs)||
       !Integer(*Self,TEXT("team"),bManhunt?1:0,bManhunt?2:0,F.Team)||
       !Integer(*Self,TEXT("round"),bManhunt?1:0,bManhunt?2:0,F.Round)||
       !Integer(*Self,TEXT("teamScore"),bManhunt?-96000:0,bManhunt?144000:0,F.TeamScore)||
       !Integer(*Self,TEXT("roundRemainingMs"),0,bManhunt?240000:0,F.RoundRemainingMs)||
       !Type(*Self,TEXT("hunter"),EJson::Boolean)||!(*Self)->TryGetBoolField(TEXT("hunter"),F.bHunter)||
       F.bHunter!=(bManhunt&&F.Team==F.Round))return false;
    TSet<int32> Ids;bool bOwn=false;
    for(const auto& V:*Items)
    {
        FMaskyrPublicBody B;
        if(!V.IsValid()||V->Type!=EJson::Object||!Body(V->AsObject(),B)||Ids.Contains(B.Id))return false;
        Ids.Add(B.Id);
        if(B.Id==F.OwnId)
        {
            if(B.Position!=OwnPosition||B.bVisible!=F.bAlive)return false;
            bOwn=true;
        }
        F.Bodies.Add(B);
    }
    if(!bOwn)return false;
    if(F.RevealedId!=0&&(F.RevealedId==F.OwnId||!F.bAlive||!F.Bodies.ContainsByPredicate([&F](const FMaskyrPublicBody& B){return B.Id==F.RevealedId&&B.bVisible;})))return false;
    if(Prev&&Prev->OwnId!=0&&(F.Tick<Prev->Tick||F.OwnId!=Prev->OwnId||F.Ack<Prev->Ack||
       F.Map!=Prev->Map||F.EquippedMask!=Prev->EquippedMask||
       (Prev->State==TEXT("settling")&&(!(Settling||Finished||Unconfirmed)||F.Score!=Prev->Score))))return false;
    Out=MoveTemp(F);return true;
}
bool FMaskyrPracticeWire::AbilityAllowed(int32 Mask,int32 Code)
{return Code==0||(Code>=1&&Code<=8&&(Mask&(1<<(Code-1)))!=0);}
bool FMaskyrPracticeWire::Input(int32& Sent,int32 Ack,float X,float Z,bool bStrike,int32 Ability,FString& Out)
{
    const int64 Gap=static_cast<int64>(Sent)-Ack;
    if(Ack<0||Gap<0||Gap>1024||!FMath::IsFinite(X)||!FMath::IsFinite(Z)||FMath::Abs(X)>1||FMath::Abs(Z)>1||Ability<0||Ability>8)return false;
    if(Gap==1024){X=Z=0;bStrike=false;Ability=0;}
    else {if(Sent==MAX_int32)return false;++Sent;}
    Out=FString::Printf(TEXT("{\"version\":1,\"sequence\":%d,\"x\":%.6f,\"z\":%.6f,\"strike\":%s,\"ability\":%d}"),
        Sent,X,Z,bStrike?TEXT("true"):TEXT("false"),Ability);
    return true;
}
