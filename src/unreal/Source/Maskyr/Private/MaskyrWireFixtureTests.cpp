#include "MaskyrPracticeWire.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"
#include "Misc/FileHelper.h"
#include "HAL/PlatformMisc.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrWireFixtureTest,"Maskyr.Native.GatewayFixtures",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrWireFixtureTest::RunTest(const FString& Parameters)
{
    const FString Path=FPlatformMisc::GetEnvironmentVariable(TEXT("MASKYR_UNREAL_WIRE_FIXTURES"));
    FString Content;
    if(!TestTrue(TEXT("Generated .NET fixture file required"),!Path.IsEmpty()&&FFileHelper::LoadFileToString(Content,*Path)))return false;
    TArray<TSharedPtr<FJsonValue>> Cases;
    if(!TestTrue(TEXT("Fixture JSON"),Content.Len()<8*1024*1024&&FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Content),Cases)))return false;
    if(!TestEqual(TEXT("All mode, slot, abort and dense cases"),Cases.Num(),41))return false;
    for(const auto& Entry:Cases)
    {
        if(!Entry.IsValid()||Entry->Type!=EJson::Object)return false;
        const auto Case=Entry->AsObject();
        FString Mode;bool bRanked=false;
        const TArray<TSharedPtr<FJsonValue>>* Frames=nullptr;
        if(!Case->TryGetBoolField(TEXT("ranked"),bRanked)||!Case->TryGetStringField(TEXT("mode"),Mode)||!Case->TryGetArrayField(TEXT("frames"),Frames)||!Frames||Frames->Num()<2)return false;
        FMaskyrPracticeObservation Previous;
        bool bFirst=true;
        for(const auto& Value:*Frames)
        {
            if(!Value.IsValid()||Value->Type!=EJson::Object)return false;
            const auto Sample=Value->AsObject();
            FString Wire;double Sent=0;
            if(!Sample->TryGetStringField(TEXT("json"),Wire)||!Sample->TryGetNumberField(TEXT("highestSent"),Sent)||Sent<0||Sent>MAX_int32)return false;
            FMaskyrPracticeObservation Next;
            if(!TestTrue(FString::Printf(TEXT("Actual gateway frame %s / sample %d"),*Mode,Previous.Tick),
                FMaskyrPracticeWire::Decode(Wire,Mode,bFirst?nullptr:&Previous,static_cast<int32>(Sent),Next,bRanked)))return false;
            Previous=MoveTemp(Next);bFirst=false;
        }
    }
    return true;
}
#endif
