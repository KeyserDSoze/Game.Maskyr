#include "MaskyrVerticalWire.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
#include "Misc/FileHelper.h"
#include "HAL/PlatformMisc.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrVerticalWireTest,"Maskyr.Native.VerticalWire",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrVerticalWireTest::RunTest(const FString& Parameters)
{
    const FString Path=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_VERTICAL_WIRE_FIXTURES"));
    FString Content;
    if(!TestTrue(TEXT("Generated v2 fixtures required"),!Path.IsEmpty()&&FFileHelper::LoadFileToString(Content,*Path)))return false;
    TArray<TSharedPtr<FJsonValue>> Cases;
    if(!TestTrue(TEXT("Fixture array"),Content.Len()<4*1024*1024&&FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Content),Cases)&&Cases.Num()==8))return false;
    bool bSawParry=false,bSawStun=false,bSawAirborne=false,bSawRadar=false;
    for(const auto& Entry:Cases)
    {
        if(!Entry.IsValid()||Entry->Type!=EJson::Object)return false;
        const auto C=Entry->AsObject();FString Mode;
        const TArray<TSharedPtr<FJsonValue>>* Frames=nullptr;
        if(!C->TryGetStringField(TEXT("mode"),Mode)||!C->TryGetArrayField(TEXT("frames"),Frames)||!Frames||Frames->Num()<4)return false;
        FMaskyrVerticalObservation Previous;bool First=true;
        for(const auto& Item:*Frames)
        {
            if(!Item.IsValid()||Item->Type!=EJson::Object)return false;
            const auto Sample=Item->AsObject();FString Wire;double Sent=0;
            if(!Sample->TryGetStringField(TEXT("json"),Wire)||!Sample->TryGetNumberField(TEXT("highestSent"),Sent)||Sent<0||Sent>MAX_int32||Sent!=static_cast<int32>(Sent))return false;
            FMaskyrVerticalObservation Next;
            if(!TestTrue(TEXT("Real C# study frame"),FMaskyrVerticalWire::Decode(Wire,Mode,First?nullptr:&Previous,static_cast<int32>(Sent),Next)))return false;
            if(Next.RadarBand>=0)
            {
                bSawRadar=true;
                FMaskyrVerticalObservation Vague;
                TestFalse(TEXT("Radar band out of range"),FMaskyrVerticalWire::Decode(Wire.Replace(TEXT("\"band\":"),TEXT("\"band\":1")),Mode,nullptr,static_cast<int32>(Sent),Vague));
            }
            if(Next.IncomingUntil>Next.Tick)bSawParry=true;
            if(Next.StunnedUntil>Next.Tick+100)bSawStun=true;
            for(const auto& B:Next.Bodies)if(B.Motion==TEXT("airborne")&&B.Position.Z>0)bSawAirborne=true;
            FMaskyrVerticalObservation Invalid;
            TestFalse(TEXT("Unknown public metadata"),FMaskyrVerticalWire::Decode(Wire.Replace(TEXT("\"windup\":"),TEXT("\"slot\":1,\"windup\":")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
            TestFalse(TEXT("Wrong version"),FMaskyrVerticalWire::Decode(Wire.Replace(TEXT("\"version\":2"),TEXT("\"version\":1")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
            if(Next.State==TEXT("running")&&Wire.Contains(TEXT("\"appearance\":0")))
            {
                const FString Expanded=Wire.Replace(TEXT("\"appearance\":0"),TEXT("\"appearance\":7"));
                TestFalse(TEXT("Legacy rejects expanded look"),FMaskyrVerticalWire::Decode(Expanded,Mode,nullptr,static_cast<int32>(Sent),Invalid));
                TestTrue(TEXT("Opt-in accepts expanded look"),FMaskyrVerticalWire::Decode(Expanded,Mode,nullptr,static_cast<int32>(Sent),Invalid,8));
                TestTrue(TEXT("Townsfolk look in any catalog"),FMaskyrVerticalWire::Decode(Wire.Replace(TEXT("\"appearance\":0"),TEXT("\"appearance\":12")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
                TestFalse(TEXT("Unknown look"),FMaskyrVerticalWire::Decode(Expanded.Replace(TEXT("\"appearance\":7"),TEXT("\"appearance\":13")),Mode,nullptr,static_cast<int32>(Sent),Invalid,8));
            }
            if(Next.State==TEXT("running")&&Next.Bodies.Num()>0)
            {
                const FString Request=Wire.Replace(TEXT("\"social\":"),TEXT("\"household\":\"request\",\"social\":"));
                TestTrue(TEXT("Private household request"),FMaskyrVerticalWire::Decode(Request,Mode,nullptr,static_cast<int32>(Sent),Invalid));
                TestEqual(TEXT("Request hint"),Invalid.HouseholdHint,1);
                TestFalse(TEXT("Unknown household hint"),FMaskyrVerticalWire::Decode(Request.Replace(TEXT("\"request\""),TEXT("\"unknown\"")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
                const FString Protected=Wire.Replace(TEXT("\"social\":"),*FString::Printf(TEXT("\"protectedUntilTick\":%d,\"social\":"),Next.Tick+60));
                if(Next.bAlive&&Next.ProtectedUntil==0)
                {
                    TestTrue(TEXT("Private protection window"),FMaskyrVerticalWire::Decode(Protected,Mode,nullptr,static_cast<int32>(Sent),Invalid));
                    TestFalse(TEXT("Reject excessive protection"),FMaskyrVerticalWire::Decode(
                        Wire.Replace(TEXT("\"social\":"),*FString::Printf(TEXT("\"protectedUntilTick\":%d,\"social\":"),Next.Tick+61)),
                        Mode,nullptr,static_cast<int32>(Sent),Invalid));
                }
                const FString Clean=Wire.TrimEnd();
                const FString WindowFrame=Clean.LeftChop(1)+TEXT(",\"openWindows\":[1,3]}");
                if(TestTrue(TEXT("Open windows"),FMaskyrVerticalWire::Decode(WindowFrame,Mode,nullptr,static_cast<int32>(Sent),Invalid)))
                {
                    TestEqual(TEXT("Open window count"),Invalid.OpenWindows.Num(),2);
                    if(Invalid.OpenWindows.Num()==2)TestEqual(TEXT("Second open window"),Invalid.OpenWindows[1],3);
                }
                TestFalse(TEXT("Duplicate window"),FMaskyrVerticalWire::Decode(WindowFrame.Replace(TEXT("[1,3]"),TEXT("[1,1]")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
                TestFalse(TEXT("Out of range window"),FMaskyrVerticalWire::Decode(WindowFrame.Replace(TEXT("[1,3]"),TEXT("[65]")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
                const FString DoorFrame=Clean.LeftChop(1)+TEXT(",\"openDoors\":[2,30]}");
                if(TestTrue(TEXT("Open doors"),FMaskyrVerticalWire::Decode(DoorFrame,Mode,nullptr,static_cast<int32>(Sent),Invalid)))
                    TestEqual(TEXT("Open door count"),Invalid.OpenDoors.Num(),2);
                TestFalse(TEXT("Unordered doors"),FMaskyrVerticalWire::Decode(DoorFrame.Replace(TEXT("[2,30]"),TEXT("[30,2]")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
                const FString Move=FString::Printf(TEXT("{\"entityId\":%d,\"kind\":\"leap\",\"from\":{\"x\":1,\"z\":2,\"height\":3},")
                    TEXT("\"to\":{\"x\":2,\"z\":2,\"height\":4},\"tick\":2,\"ticks\":10}"),Next.Bodies[0].Id);
                const FString MoveFrame=Clean.LeftChop(1)+TEXT(",\"moves\":[")+Move+TEXT("]}");
                if(TestTrue(TEXT("Movement on a wall"),FMaskyrVerticalWire::Decode(MoveFrame,Mode,nullptr,static_cast<int32>(Sent),Invalid))&&
                   Invalid.Moves.Num()==1)
                    TestEqual(TEXT("Where it goes"),Invalid.Moves[0].To,FVector(2,2,4));
                TestFalse(TEXT("Unknown movement"),FMaskyrVerticalWire::Decode(MoveFrame.Replace(TEXT("leap"),TEXT("teleport")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
                TestFalse(TEXT("Movement past its end"),FMaskyrVerticalWire::Decode(MoveFrame.Replace(TEXT("\"tick\":2,"),TEXT("\"tick\":10,")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
                const FString CityFrame=Clean.LeftChop(1)+TEXT(",\"city\":{\"kind\":\"crier\",\"since\":0,\"line\":2,\"x\":1.5,\"z\":-3}}");
                if(TestTrue(TEXT("City event"),FMaskyrVerticalWire::Decode(CityFrame,Mode,nullptr,static_cast<int32>(Sent),Invalid)))
                {
                    TestEqual(TEXT("City event kind"),Invalid.City,FString(TEXT("crier")));
                    TestEqual(TEXT("City event line"),Invalid.CityLine,2);
                }
                TestFalse(TEXT("Unknown city event"),FMaskyrVerticalWire::Decode(CityFrame.Replace(TEXT("crier"),TEXT("riot")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
                TestFalse(TEXT("Unknown line"),FMaskyrVerticalWire::Decode(CityFrame.Replace(TEXT("\"line\":2"),TEXT("\"line\":6")),Mode,nullptr,static_cast<int32>(Sent),Invalid));
                const FString Cue=FString::Printf(TEXT("{\"entityId\":%d,\"kind\":\"request\",\"side\":1,\"until\":%d}"),Next.Bodies[0].Id,Next.Tick+30);
                const FString WithCue=Clean.LeftChop(1)+TEXT(",\"stairCues\":[")+Cue+TEXT("]}");
                TestTrue(TEXT("Public stair cue"),FMaskyrVerticalWire::Decode(WithCue,Mode,nullptr,static_cast<int32>(Sent),Invalid));
                TestFalse(TEXT("Duplicate stair cue"),FMaskyrVerticalWire::Decode(Clean.LeftChop(1)+TEXT(",\"stairCues\":[")+Cue+TEXT(",")+Cue+TEXT("]}"),Mode,nullptr,static_cast<int32>(Sent),Invalid));
            }
            Previous=MoveTemp(Next);First=false;
        }
    }
    TestTrue(TEXT("Incoming attack telegraph"),bSawParry);
    TestTrue(TEXT("Escape stun"),bSawStun);
    TestTrue(TEXT("Airborne public height"),bSawAirborne);
    TestTrue(TEXT("Radar fix in fixtures"),bSawRadar);
    const FString Waiting=TEXT("{\"version\":2,\"map\":\"hollow-district-v2-study\",\"mode\":\"deathmatch\",\"tick\":0,\"remainingMs\":480000,\"state\":\"waiting\",\"entities\":[],\"self\":null}");
    FMaskyrVerticalObservation Wait,Abort,Live;
    TestTrue(TEXT("Redacted waiting"),FMaskyrVerticalWire::Decode(Waiting,TEXT("deathmatch"),nullptr,0,Wait));
    TestFalse(TEXT("Waiting cannot expose own state"),FMaskyrVerticalWire::Decode(Waiting.Replace(TEXT("null"),TEXT("{}")),TEXT("deathmatch"),nullptr,0,Abort));
    Live=Wait;Live.State=TEXT("running");Live.OwnId=1;
    TestFalse(TEXT("No regression to waiting"),FMaskyrVerticalWire::Decode(Waiting,TEXT("deathmatch"),&Live,0,Abort));
    TestTrue(TEXT("Redacted abort"),FMaskyrVerticalWire::Decode(Waiting.Replace(TEXT("waiting"),TEXT("aborted")),TEXT("deathmatch"),&Live,0,Abort));
    int32 Seq=0;FString Intent;
    TestTrue(TEXT("Strike intent"),FMaskyrVerticalWire::Input(Seq,0,0,1,false,TEXT("strike"),42,0,Intent));
    TestEqual(TEXT("Sequence increments"),Seq,1);
    TestFalse(TEXT("Invalid target for jump"),FMaskyrVerticalWire::Input(Seq,0,0,1,false,TEXT("jump"),42,0,Intent));
    TestEqual(TEXT("Invalid intent does not increment"),Seq,1);
    TestTrue(TEXT("Social join intent"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("social"),42,0,Intent));
    TestTrue(TEXT("Social disengage intent"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("social"),0,0,Intent));
    TestTrue(TEXT("Hold stair yield"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("yield"),0,0,Intent));
    TestFalse(TEXT("Yield cannot target"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("yield"),42,0,Intent));
    TestTrue(TEXT("Interact intent"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("interact"),0,0,Intent));
    TestFalse(TEXT("Interact cannot target"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("interact"),42,0,Intent));
    TestFalse(TEXT("Social cannot claim traversal link"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("social"),42,1,Intent));
    TestTrue(TEXT("Use a thing looked at"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("use"),42,3,Intent));
    TestFalse(TEXT("Use must name a thing"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("use"),0,3,Intent));
    TestFalse(TEXT("Use must say what to do"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("use"),42,0,Intent));
    TestFalse(TEXT("Use knows its actions"),FMaskyrVerticalWire::Input(Seq,0,0,0,false,TEXT("use"),42,10,Intent));
    return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrTrainingResultTest,"Maskyr.Native.TrainingResult",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrTrainingResultTest::RunTest(const FString& Parameters)
{
    const FString Wire=TEXT("{\"scores\":[{\"slot\":1,\"character\":\"merchant\",\"score\":100,\"bot\":false},{\"slot\":2,\"character\":\"noble\",\"score\":100,\"bot\":true},{\"slot\":3,\"character\":\"merchant\",\"score\":-100,\"bot\":true},{\"slot\":4,\"character\":\"pilgrim\",\"score\":0,\"bot\":true}],\"winners\":[1,2],\"you\":1}");
    FMaskyrTrainingResult R,Invalid;
    if(!TestTrue(TEXT("Valid tied result"),FMaskyrVerticalWire::DecodeTrainingResult(Wire,100,4,R)))return false;
    TestEqual(TEXT("Four entries"),R.Rows.Num(),4);
    TestEqual(TEXT("Own first stable tie"),R.Rows[0].Slot,1);
    TestEqual(TEXT("Tied rank"),R.Rows[1].Rank,1);
    TestEqual(TEXT("Third rank"),R.Rows[2].Rank,3);
    TestEqual(TEXT("Lowest slot"),R.Rows[3].Slot,3);
    TestFalse(TEXT("Wrong own score"),FMaskyrVerticalWire::DecodeTrainingResult(Wire,0,4,Invalid));
    TestFalse(TEXT("Wrong own look"),FMaskyrVerticalWire::DecodeTrainingResult(Wire,100,0,Invalid));
    TestFalse(TEXT("Duplicate slot"),FMaskyrVerticalWire::DecodeTrainingResult(Wire.Replace(TEXT("\"slot\":4"),TEXT("\"slot\":3")),100,4,Invalid));
    TestFalse(TEXT("Missing tied winner"),FMaskyrVerticalWire::DecodeTrainingResult(Wire.Replace(TEXT("[1,2]"),TEXT("[1]")),100,4,Invalid));
    TestFalse(TEXT("Duplicate winner"),FMaskyrVerticalWire::DecodeTrainingResult(Wire.Replace(TEXT("[1,2]"),TEXT("[1,1]")),100,4,Invalid));
    TestFalse(TEXT("Fractions invalid"),FMaskyrVerticalWire::DecodeTrainingResult(Wire.Replace(TEXT("\"score\":-100"),TEXT("\"score\":-100.5")),100,4,Invalid));
    TestFalse(TEXT("Unsupported character"),FMaskyrVerticalWire::DecodeTrainingResult(Wire.Replace(TEXT("pilgrim"),TEXT("unknown")),100,4,Invalid));
    TestFalse(TEXT("No bot in human slot"),FMaskyrVerticalWire::DecodeTrainingResult(Wire.Replace(TEXT("false"),TEXT("true")),100,4,Invalid));
    TestFalse(TEXT("No extra entity mapping"),FMaskyrVerticalWire::DecodeTrainingResult(Wire.Replace(TEXT("\"slot\":4"),TEXT("\"entityId\":99,\"slot\":4")),100,4,Invalid));
    TestEqual(TEXT("Failed decode leaves output untouched"),Invalid.Rows.Num(),0);
    const FString Friends=TEXT("{\"scores\":[{\"slot\":1,\"character\":\"noble\",\"score\":50,\"bot\":false,\"name\":\"marco\"},{\"slot\":2,\"character\":\"scholar\",\"score\":0,\"bot\":false},{\"slot\":3,\"character\":\"artisan\",\"score\":200,\"bot\":true},{\"slot\":4,\"character\":\"pilgrim\",\"score\":0,\"bot\":true}],\"winners\":[1,2],\"you\":2}");
    FMaskyrTrainingResult Team;
    if(!TestTrue(TEXT("A friend reads a team win"),FMaskyrVerticalWire::DecodeTrainingResult(Friends,0,5,Team,true)))return false;
    TestEqual(TEXT("Own seat"),Team.You,2);
    TestTrue(TEXT("Team winners need not be the best score"),!Team.Rows[0].bWinner&&Team.Rows[0].Slot==3);
    TestFalse(TEXT("Alone the best score wins"),FMaskyrVerticalWire::DecodeTrainingResult(Friends,0,5,Invalid));
    TestFalse(TEXT("Half a team cannot win"),FMaskyrVerticalWire::DecodeTrainingResult(Friends.Replace(TEXT("[1,2]"),TEXT("[1,3]")),0,5,Invalid,true));
    TestFalse(TEXT("The computer has no name"),FMaskyrVerticalWire::DecodeTrainingResult(Friends.Replace(TEXT("\"bot\":true}"),TEXT("\"bot\":true,\"name\":\"x\"}")),0,5,Invalid,true));
    return true;
}
#endif
