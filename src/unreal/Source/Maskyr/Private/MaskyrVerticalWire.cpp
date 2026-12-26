#include "MaskyrVerticalWire.h"
#include "MaskyrPracticeWire.h"
#include "MaskyrLooks.h"
#include "MaskyrSpatialBounds.h"
#include "MaskyrCityLines.h"
#include "MaskyrFocus.h"
#include "Algo/AnyOf.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonWriter.h"
#include "Serialization/JsonSerializer.h"

namespace
{
    using FObject=TSharedPtr<FJsonObject>;
    bool Type(const FObject& O,const TCHAR* Key,EJson E)
    {const auto* V=O.IsValid()?O->Values.Find(Key):nullptr;return V&&V->IsValid()&&(*V)->Type==E;}
    bool Num(const FObject& O,const TCHAR* Key,double Min,double Max,double& V)
    {return Type(O,Key,EJson::Number)&&O->TryGetNumberField(Key,V)&&FMath::IsFinite(V)&&V>=Min&&V<=Max;}
    bool Int(const FObject& O,const TCHAR* Key,int32 Min,int32 Max,int32& V)
    {double N=0;if(!Num(O,Key,Min,Max,N)||N!=static_cast<int32>(N))return false;V=static_cast<int32>(N);return true;}
    bool Bool(const FObject& O,const TCHAR* Key,bool& V){return Type(O,Key,EJson::Boolean)&&O->TryGetBoolField(Key,V);}
    bool Str(const FObject& O,const TCHAR* Key,FString& V){return Type(O,Key,EJson::String)&&O->TryGetStringField(Key,V);}
    bool Pos(const FObject& O,FVector& V)
    {
        double X=0,Y=0,Z=0;
        using namespace MaskyrSpatialBounds;
        if(!Num(O,TEXT("x"),-MaxX,MaxX,X)||!Num(O,TEXT("z"),-MaxZ,MaxZ,Y)||!Num(O,TEXT("height"),-2,MaxHeight,Z))return false;
        V=FVector(X,Y,Z);return true;
    }
    const TCHAR* const MotionNames[]={TEXT("grounded"),TEXT("traversing"),TEXT("interrupted"),TEXT("airborne"),TEXT("hanging")};
    const TCHAR* const MoveNames[]={TEXT("reach"),TEXT("leap"),TEXT("shimmy"),TEXT("pull"),TEXT("lower"),TEXT("catch"),TEXT("return"),
        TEXT("out"),TEXT("in")};
    // What a body may look like at all, whether it came whole or as a move.
    bool Consistent(const FMaskyrVerticalBody& B)
    {
        return FMath::Abs(B.Facing.SizeSquared()-1)<.01&&!(B.bWindup&&B.bStaggered)&&(!B.bWindup||B.bVisible)&&
            (!B.bStaggered||B.bVisible)&&(B.bVisible||B.Speed==0);
    }
    bool Body(const FObject& O,FMaskyrVerticalBody& B,int32 CatalogSize)
    {
        double X=0,Y=0,S=0;
        if(!O.IsValid()||O->Values.Num()!=12||!Int(O,TEXT("entityId"),1,MAX_int32,B.Id)||!Int(O,TEXT("appearance"),0,MaskyrLooks::FirstRole+MaskyrLooks::Roles-1,B.Appearance)||
           !MaskyrLooks::Allowed(B.Appearance,CatalogSize)||
           !Pos(O,B.Position)||!Num(O,TEXT("facingX"),-1.001,1.001,X)||!Num(O,TEXT("facingZ"),-1.001,1.001,Y)||
           !Num(O,TEXT("speed"),0,32,S)||!Bool(O,TEXT("visible"),B.bVisible)||!Str(O,TEXT("motion"),B.Motion)||
           !Bool(O,TEXT("windup"),B.bWindup)||!Bool(O,TEXT("staggered"),B.bStaggered))return false;
        B.Facing=FVector2D(X,Y);B.Speed=static_cast<float>(S);
        bool bKnownMotion=false;
        for(const TCHAR* Name:MotionNames)bKnownMotion|=B.Motion==Name;
        return bKnownMotion&&Consistent(B);
    }
    // Between whole frames a body that changed is eight numbers: id, x, z, height, facing x and z,
    // speed and flags (visible 1, windup 2, staggered 4, motion from 8). The others stay as they were.
    bool Moved(const TArray<TSharedPtr<FJsonValue>>& Items,TArray<FMaskyrVerticalBody>& Bodies)
    {
        using namespace MaskyrSpatialBounds;
        const double Low[]={1,-MaxX,-MaxZ,-2,-1.001,-1.001,0,0},High[]={MAX_int32,MaxX,MaxZ,MaxHeight,1.001,1.001,32,39};
        int32 At=0;
        for(const auto& Item:Items)
        {
            if(!Item.IsValid()||Item->Type!=EJson::Array||Item->AsArray().Num()!=8)return false;
            double N[8];
            for(int32 I=0;I<8;++I)
            {
                const TSharedPtr<FJsonValue>& Value=Item->AsArray()[I];
                if(!Value.IsValid()||Value->Type!=EJson::Number)return false;
                N[I]=Value->AsNumber();
                if(!FMath::IsFinite(N[I])||N[I]<Low[I]||N[I]>High[I])return false;
            }
            const int32 Id=static_cast<int32>(N[0]),Flags=static_cast<int32>(N[7]);
            // Moves come in the order of the bodies, so one pass finds them all.
            while(At<Bodies.Num()&&Bodies[At].Id<Id)++At;
            if(N[0]!=Id||N[7]!=Flags||At==Bodies.Num()||Bodies[At].Id!=Id)return false;
            FMaskyrVerticalBody& B=Bodies[At++];
            B.Position=FVector(N[1],N[2],N[3]);B.Facing=FVector2D(N[4],N[5]);B.Speed=static_cast<float>(N[6]);
            B.bVisible=(Flags&1)!=0;B.bWindup=(Flags&2)!=0;B.bStaggered=(Flags&4)!=0;B.Motion=MotionNames[Flags>>3];
            if(!Consistent(B))return false;
        }
        return true;
    }
}
bool FMaskyrVerticalWire::Decode(const FString& Json,const FString& ExpectedMode,const FMaskyrVerticalObservation* Prev,
    int32 HighestSent,FMaskyrVerticalObservation& Out,int32 CatalogSize)
{
    if((CatalogSize!=4&&CatalogSize!=8)||Json.IsEmpty()||Json.Len()>131072||HighestSent<0||!FMaskyrPracticeWire::Mode(ExpectedMode))return false;
    FObject O;FMaskyrVerticalObservation F;FString Map;int32 Version=0;
    if(!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json),O)||!O.IsValid()||O->Values.Num()!=8+int32(O->HasField(TEXT("movables")))+int32(O->HasField(TEXT("stairCues")))+int32(O->HasField(TEXT("openWindows")))+int32(O->HasField(TEXT("openDoors")))+int32(O->HasField(TEXT("city")))+int32(O->HasField(TEXT("moves")))||
       (O->HasField(TEXT("movables"))&&!Type(O,TEXT("movables"),EJson::Array))||
       (O->HasField(TEXT("stairCues"))&&!Type(O,TEXT("stairCues"),EJson::Array))||!Int(O,TEXT("version"),2,2,Version)||!Str(O,TEXT("map"),Map)||
       (Map!=TEXT("hollow-district-v2-study")&&Map!=TEXT("hollow-district-v3")&&Map!=TEXT("piazza-del-pavone-v1"))||
       !Str(O,TEXT("mode"),F.Mode)||F.Mode!=ExpectedMode||!Str(O,TEXT("state"),F.State)||
       !Int(O,TEXT("tick"),0,14400,F.Tick)||!Int(O,TEXT("remainingMs"),0,480000,F.RemainingMs)||
       F.RemainingMs!=480000-F.Tick*1000/30)return false;
    if(Prev&&(Prev->State==TEXT("finished")||Prev->State==TEXT("aborted")||Prev->Mode!=F.Mode))return false;
    if(F.State==TEXT("waiting")||F.State==TEXT("aborted"))
    {
        const TArray<TSharedPtr<FJsonValue>>* Items=nullptr;
        if(F.Tick!=0||!Type(O,TEXT("self"),EJson::Null)||!O->TryGetArrayField(TEXT("entities"),Items)||!Items||!Items->IsEmpty()||
           (F.State==TEXT("waiting")&&Prev&&Prev->OwnId!=0))return false;
        Out=MoveTemp(F);return true;
    }
    if(F.State!=(F.Tick==14400?TEXT("finished"):TEXT("running"))||(Prev&&F.Tick<Prev->Tick))return false;
    const FObject* Self=nullptr;FVector OwnPos;
    if(!O->TryGetObjectField(TEXT("self"),Self)||!Self||!Self->IsValid()||(*Self)->Values.Num()!=13+int32((*Self)->HasField(TEXT("household")))+int32((*Self)->HasField(TEXT("protectedUntilTick")))+int32((*Self)->HasField(TEXT("radar")))||
       !Int(*Self,TEXT("entityId"),1,MAX_int32,F.OwnId)||!Int(*Self,TEXT("ack"),0,HighestSent,F.Ack)||
       !Int(*Self,TEXT("score"),-48000,72000,F.Score)||!Pos(*Self,OwnPos)||!Bool(*Self,TEXT("alive"),F.bAlive)||
       !Int(*Self,TEXT("incomingUntilTick"),0,F.Tick+9,F.IncomingUntil)||
       !Int(*Self,TEXT("stunnedUntilTick"),0,F.Tick+150,F.StunnedUntil)||
       !Int(*Self,TEXT("targetAppearance"),-1,CatalogSize-1,F.TargetAppearance)||!Int(*Self,TEXT("round"),0,2,F.Round)||
       !Bool(*Self,TEXT("hunter"),F.bHunter)||!Bool(*Self,TEXT("social"),F.bSocial))return false;
    if((*Self)->HasField(TEXT("protectedUntilTick"))&&
       (!Int(*Self,TEXT("protectedUntilTick"),F.Tick+1,F.Tick+60,F.ProtectedUntil)||!F.bAlive))return false;
    if((*Self)->HasField(TEXT("radar")))
    {
        const FObject* Radar=nullptr;
        if(!(*Self)->TryGetObjectField(TEXT("radar"),Radar)||!Radar||!Radar->IsValid()||(*Radar)->Values.Num()!=2||!F.bAlive||
           !Int(*Radar,TEXT("sector"),-1,11,F.RadarSector)||!Int(*Radar,TEXT("band"),0,3,F.RadarBand)||
           (F.RadarSector<0)!=(F.RadarBand==3))return false;
    }
    if((*Self)->HasField(TEXT("household")))
    {
        FString Hint;
        if(!Str(*Self,TEXT("household"),Hint))return false;
        if(Hint==TEXT("request"))F.HouseholdHint=1;
        else if(Hint==TEXT("invited"))F.HouseholdHint=2;
        else if(Hint==TEXT("restricted"))F.HouseholdHint=3;
        else return false;
    }
    if((F.IncomingUntil!=0&&F.IncomingUntil<=F.Tick)||(F.StunnedUntil!=0&&F.StunnedUntil<=F.Tick)||
       (!F.bAlive&&(F.IncomingUntil||F.StunnedUntil))||
       (F.Mode==TEXT("manhunt")?(F.Round!=(F.Tick<7200?1:2)||F.TargetAppearance!=-1):(F.Round!=0||F.bHunter)))return false;
    if(Prev&&Prev->OwnId!=0&&(F.OwnId!=Prev->OwnId||F.Ack<Prev->Ack))return false;
    // After the first frame of a connection a server may send only what changed.
    const bool bChanges=O->HasField(TEXT("moved"));
    const TArray<TSharedPtr<FJsonValue>>* Items=nullptr;
    if(bChanges)
    {
        if(!Prev||Prev->OwnId==0||!O->TryGetArrayField(TEXT("moved"),Items)||!Items)return false;
        F.Bodies=Prev->Bodies;
        if(!Moved(*Items,F.Bodies))return false;
    }
    else
    {
        if(!O->TryGetArrayField(TEXT("entities"),Items)||!Items||Items->Num()<4||Items->Num()>304)return false;
        int32 LastId=0;
        for(const auto& Item:*Items)
        {
            FMaskyrVerticalBody B;
            if(!Item.IsValid()||Item->Type!=EJson::Object||!Body(Item->AsObject(),B,CatalogSize)||B.Id<=LastId)return false;
            LastId=B.Id;
            F.Bodies.Add(MoveTemp(B));
        }
    }
    TSet<int32> Ids;bool bOwn=false;
    for(const FMaskyrVerticalBody& B:F.Bodies)
    {
        Ids.Add(B.Id);
        if(B.Id==F.OwnId)
        {
            if(!B.Position.Equals(OwnPos,.00001)||B.bVisible!=F.bAlive||B.bStaggered!=(F.StunnedUntil>0))return false;
            bOwn=true;
        }
    }
    if(!bOwn)return false;
    if(O->HasField(TEXT("moves")))
    {
        const TArray<TSharedPtr<FJsonValue>>* Moving=nullptr;
        if(!O->TryGetArrayField(TEXT("moves"),Moving)||!Moving||Moving->Num()>F.Bodies.Num())return false;
        int32 Mover=0;
        for(const auto& Item:*Moving)
        {
            FMaskyrEdgeMove M;
            const FObject E=Item.IsValid()&&Item->Type==EJson::Object?Item->AsObject():FObject();
            const FObject* From=nullptr;const FObject* To=nullptr;
            if(!E.IsValid()||E->Values.Num()!=6||!Int(E,TEXT("entityId"),Mover+1,MAX_int32,M.Id)||!Ids.Contains(M.Id)||
               !Str(E,TEXT("kind"),M.Kind)||!Algo::AnyOf(MoveNames,[&M](const TCHAR* Name){return M.Kind==Name;})||
               !Int(E,TEXT("ticks"),1,120,M.Ticks)||!Int(E,TEXT("tick"),0,M.Ticks-1,M.Tick)||
               !E->TryGetObjectField(TEXT("from"),From)||!From||!From->IsValid()||(*From)->Values.Num()!=3||!Pos(*From,M.From)||
               !E->TryGetObjectField(TEXT("to"),To)||!To||!To->IsValid()||(*To)->Values.Num()!=3||!Pos(*To,M.To))return false;
            Mover=M.Id;F.Moves.Add(MoveTemp(M));
        }
    }
    if(O->HasField(TEXT("city")))
    {
        const FObject* City=nullptr;double X=0,Z=0;
        if(!O->TryGetObjectField(TEXT("city"),City)||!City||!City->IsValid()||(*City)->Values.Num()!=5||!Str(*City,TEXT("kind"),F.City))return false;
        const auto* Scene=MaskyrCity::Find(TCHAR_TO_UTF8(*F.City));
        if(!Scene||!Int(*City,TEXT("since"),0,F.Tick,F.CitySince)||!Int(*City,TEXT("line"),-1,MaskyrCity::LineCount(*Scene)-1,F.CityLine)||
           !Num(*City,TEXT("x"),-MaskyrSpatialBounds::MaxX,MaskyrSpatialBounds::MaxX,X)||
           !Num(*City,TEXT("z"),-MaskyrSpatialBounds::MaxZ,MaskyrSpatialBounds::MaxZ,Z))return false;
        F.CityAt=FVector2D(X,Z);
    }
    if(O->HasField(TEXT("openWindows")))
    {
        const TArray<TSharedPtr<FJsonValue>>* WindowItems=nullptr;
        if(!O->TryGetArrayField(TEXT("openWindows"),WindowItems)||!WindowItems||WindowItems->Num()>256)return false;
        int32 Last=0;
        for(const auto& Item:*WindowItems)
        {
            if(!Item.IsValid()||Item->Type!=EJson::Number)return false;
            const double Number=Item->AsNumber();
            if(Number<=Last||Number>256||!FMath::IsFinite(Number)||Number!=static_cast<int32>(Number))return false;
            Last=static_cast<int32>(Number);F.OpenWindows.Add(Last);
        }
    }
    if(O->HasField(TEXT("openDoors")))
    {
        const TArray<TSharedPtr<FJsonValue>>* DoorItems=nullptr;
        if(!O->TryGetArrayField(TEXT("openDoors"),DoorItems)||!DoorItems||DoorItems->Num()>64)return false;
        int32 Last=0;
        for(const auto& Item:*DoorItems)
        {
            if(!Item.IsValid()||Item->Type!=EJson::Number)return false;
            const double Number=Item->AsNumber();
            if(Number<=Last||Number>64||!FMath::IsFinite(Number)||Number!=static_cast<int32>(Number))return false;
            Last=static_cast<int32>(Number);F.OpenDoors.Add(Last);
        }
    }
    // Among the changes, only the loose objects that changed are listed.
    if(bChanges)F.Movables=Prev->Movables;
    if(O->HasField(TEXT("movables")))
    {
        const TArray<TSharedPtr<FJsonValue>>* Loose=nullptr;
        if(!O->TryGetArrayField(TEXT("movables"),Loose)||!Loose||Loose->Num()>64)return false;
        TSet<int32> LooseIds;
        for(const auto& Item:*Loose)
        {
            FMaskyrVerticalMovable M;
            const FObject L=Item.IsValid()&&Item->Type==EJson::Object?Item->AsObject():FObject();
            if(!L.IsValid()||L->Values.Num()!=7||!Int(L,TEXT("id"),1,100000,M.Id)||LooseIds.Contains(M.Id)||!Str(L,TEXT("kind"),M.Kind)||
               !(M.Kind==TEXT("crate")||M.Kind==TEXT("barrel")||M.Kind==TEXT("jug")||M.Kind==TEXT("basket"))||
               !Str(L,TEXT("state"),M.State)||!(M.State==TEXT("resting")||M.State==TEXT("carried")||M.State==TEXT("flying")||M.State==TEXT("broken"))||
               !Pos(L,M.Position)||!Int(L,TEXT("holder"),0,MAX_int32,M.Holder)||(M.State==TEXT("carried")?!Ids.Contains(M.Holder):M.Holder!=0))return false;
            LooseIds.Add(M.Id);
            if(!bChanges){F.Movables.Add(MoveTemp(M));continue;}
            FMaskyrVerticalMovable* Known=F.Movables.FindByPredicate([&M](const FMaskyrVerticalMovable& Other){return Other.Id==M.Id;});
            if(!Known)return false;
            *Known=MoveTemp(M);
        }
    }
    if(O->HasField(TEXT("stairCues")))
    {
        const TArray<TSharedPtr<FJsonValue>>* Cues=nullptr;
        if(!O->TryGetArrayField(TEXT("stairCues"),Cues)||!Cues||Cues->Num()>1216)return false;
        TSet<FString> Seen;
        for(const auto& Item:*Cues)
        {
            FMaskyrStairCue C;
            const FObject Obj=Item.IsValid()&&Item->Type==EJson::Object?Item->AsObject():FObject();
            if(!Obj.IsValid()||Obj->Values.Num()!=4||!Int(Obj,TEXT("entityId"),1,MAX_int32,C.Id)||!Ids.Contains(C.Id)||
               !Str(Obj,TEXT("kind"),C.Kind)||!(C.Kind==TEXT("request")||C.Kind==TEXT("brush")||C.Kind==TEXT("complaint")||C.Kind==TEXT("lean"))||
               !Int(Obj,TEXT("side"),-1,1,C.Side)||C.Side==0||!Int(Obj,TEXT("until"),F.Tick+1,F.Tick+55,C.Until))return false;
            const FString Key=FString::Printf(TEXT("%d:%s"),C.Id,*C.Kind);
            if(Seen.Contains(Key))return false;
            Seen.Add(Key);F.StairCues.Add(MoveTemp(C));
        }
    }
    if(Prev&&Prev->OwnId!=0)
    {
        if(Prev->Bodies.Num()!=F.Bodies.Num())return false;
        for(int32 I=0;I<F.Bodies.Num();++I)
            if(Prev->Bodies[I].Id!=F.Bodies[I].Id||Prev->Bodies[I].Appearance!=F.Bodies[I].Appearance)return false;
    }
    Out=MoveTemp(F);return true;
}

bool FMaskyrVerticalWire::DecodeTrainingResult(const FString& Json,int32 OwnScore,int32 OwnAppearance,FMaskyrTrainingResult& Out,
    bool bTeams)
{
    if(Json.IsEmpty()||Json.Len()>4096||OwnAppearance<0||OwnAppearance>7)return false;
    FObject O;FMaskyrTrainingResult Result;
    const TArray<TSharedPtr<FJsonValue>> *Scores=nullptr,*Winners=nullptr;
    if(!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json),O)||!O.IsValid()||O->Values.Num()!=3||
       !Int(O,TEXT("you"),1,4,Result.You)||
       !O->TryGetArrayField(TEXT("scores"),Scores)||!Scores||Scores->Num()!=4||
       !O->TryGetArrayField(TEXT("winners"),Winners)||!Winners||Winners->Num()<1||Winners->Num()>4)return false;
    const TCHAR* Looks[]={TEXT("noble"),TEXT("alchemist"),TEXT("mercenary"),TEXT("phantom"),TEXT("merchant"),TEXT("scholar"),TEXT("artisan"),TEXT("pilgrim")};
    TSet<int32> Slots,WinnerSlots;
    int32 Best=MIN_int32;
    for(const auto& Item:*Scores)
    {
        if(!Item.IsValid()||Item->Type!=EJson::Object)return false;
        const auto Entry=Item->AsObject();FMaskyrTrainingScore Row;FString Character;
        const bool bNamed=Entry.IsValid()&&Entry->HasField(TEXT("name"));
        if(!Entry.IsValid()||Entry->Values.Num()!=4+int32(bNamed)||!Int(Entry,TEXT("slot"),1,4,Row.Slot)||Slots.Contains(Row.Slot)||
           !Int(Entry,TEXT("score"),-48000,72000,Row.Score)||!Bool(Entry,TEXT("bot"),Row.bBot)||
           !Str(Entry,TEXT("character"),Character))return false;
        if(bNamed&&(Row.bBot||!Str(Entry,TEXT("name"),Row.Name)||Row.Name.IsEmpty()||Row.Name.Len()>20))return false;
        for(int32 I=0;I<8;++I)if(Character==Looks[I]){Row.Appearance=I;break;}
        if(Row.Appearance<0||(Row.Slot==Result.You&&(Row.bBot||Row.Score!=OwnScore||Row.Appearance!=OwnAppearance)))return false;
        Slots.Add(Row.Slot);Best=FMath::Max(Best,Row.Score);Result.Rows.Add(Row);
    }
    for(const auto& Item:*Winners)
    {
        if(!Item.IsValid()||Item->Type!=EJson::Number)return false;
        const double N=Item->AsNumber();
        if(!FMath::IsFinite(N)||N<1||N>4||N!=static_cast<int32>(N)||WinnerSlots.Contains(static_cast<int32>(N)))return false;
        WinnerSlots.Add(static_cast<int32>(N));
    }
    for(auto& Row:Result.Rows)
    {
        Row.bWinner=WinnerSlots.Contains(Row.Slot);
        // Alone, the best score wins; in teams the pair does, or both draw.
        if(bTeams?Row.bWinner!=WinnerSlots.Contains(Row.Slot<=2?3-Row.Slot:7-Row.Slot):Row.bWinner!=(Row.Score==Best))return false;
    }
    Result.Rows.Sort([](const FMaskyrTrainingScore& A,const FMaskyrTrainingScore& B)
    {return A.Score!=B.Score?A.Score>B.Score:A.Slot<B.Slot;});
    for(int32 I=0;I<Result.Rows.Num();++I)
        Result.Rows[I].Rank=I>0&&Result.Rows[I].Score==Result.Rows[I-1].Score?Result.Rows[I-1].Rank:I+1;
    Out=MoveTemp(Result);return true;
}
bool FMaskyrVerticalWire::Input(int32& HighestSent,int32 Ack,float X,float Z,bool bRun,const FString& Action,int32 Target,int32 Link,FString& Out)
{
    if(Ack<0||HighestSent<Ack||static_cast<int64>(HighestSent)-Ack>=1024||HighestSent==MAX_int32||
       !FMath::IsFinite(X)||!FMath::IsFinite(Z)||FMath::Abs(X)>1||FMath::Abs(Z)>1||
       !(Action==TEXT("none")||Action==TEXT("jump")||Action==TEXT("traverse")||Action==TEXT("strike")||Action==TEXT("parry")||Action==TEXT("social")||Action==TEXT("interact")||Action==TEXT("yield")||Action==TEXT("release")||Action==TEXT("pass")||Action==TEXT("use"))||
       // "use" names a thing and, in "link", what is done with it.
       (Action==TEXT("use")?Target<=0||Link<1||Link>static_cast<int32>(MaskyrFocus::Use::Hold):
       ((Action==TEXT("strike")||Action==TEXT("social"))?Target<0:Target!=0)||(Action==TEXT("traverse")?Link<=0:Link!=0)))return false;
    auto O=MakeShared<FJsonObject>();O->SetNumberField(TEXT("version"),2);O->SetNumberField(TEXT("sequence"),HighestSent+1);
    O->SetNumberField(TEXT("x"),X);O->SetNumberField(TEXT("z"),Z);O->SetBoolField(TEXT("run"),bRun);
    O->SetStringField(TEXT("action"),Action);O->SetNumberField(TEXT("target"),Target);O->SetNumberField(TEXT("link"),Link);
    FString Encoded;
    if(!FJsonSerializer::Serialize(O,TJsonWriterFactory<>::Create(&Encoded)))return false;
    Out=MoveTemp(Encoded);++HighestSent;return true;
}
