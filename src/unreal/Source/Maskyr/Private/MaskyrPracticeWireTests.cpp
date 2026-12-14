#include "MaskyrPracticeWire.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"

namespace
{
    FString Frame(int32 Tick=3,int32 Ack=0,const FString& State=TEXT("running"))
    {
        return FString::Printf(TEXT("{\"version\":1,\"state\":\"%s\",\"tick\":%d,\"remainingMs\":%d,\"map\":\"flat\",\"mode\":\"deathmatch\",\"outcome\":null,\"smoke\":[],\"entities\":[{\"entityId\":7,\"appearance\":0,\"x\":0,\"z\":5,\"facingX\":0,\"facingZ\":1,\"speed\":0,\"visible\":true}],\"self\":{\"entityId\":7,\"x\":0,\"z\":5,\"alive\":true,\"acknowledgedSequence\":%d,\"equippedMask\":255,\"score\":0}}"),*State,Tick,480000-Tick*1000/30,Ack);
    }
}
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrPracticeWireTest,"Maskyr.Native.PracticeWire",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrPracticeWireTest::RunTest(const FString& Parameters)
{
    FMaskyrPracticeObservation First,Next;
    TestTrue(TEXT("Valid practice frame"),FMaskyrPracticeWire::Decode(Frame(),TEXT("deathmatch"),nullptr,0,First));
    TestEqual(TEXT("Own ID"),First.OwnId,7);
    TestTrue(TEXT("Skipped ticks legal"),FMaskyrPracticeWire::Decode(Frame(9,1),TEXT("deathmatch"),&First,1,Next));
    TestTrue(TEXT("Repeated tick legal"),FMaskyrPracticeWire::Decode(Frame(9,1),TEXT("deathmatch"),&Next,1,First));
    TestFalse(TEXT("Clock regression"),FMaskyrPracticeWire::Decode(Frame(6,1),TEXT("deathmatch"),&Next,1,First));
    TestFalse(TEXT("Unsent acknowledgement"),FMaskyrPracticeWire::Decode(Frame(12,2),TEXT("deathmatch"),&Next,1,First));
    TestFalse(TEXT("Regressed acknowledgement"),FMaskyrPracticeWire::Decode(Frame(12,0),TEXT("deathmatch"),&Next,1,First));
    TestFalse(TEXT("Wrong mode"),FMaskyrPracticeWire::Decode(Frame(),TEXT("wanted"),nullptr,0,First));
    TestFalse(TEXT("Wrong self position"),FMaskyrPracticeWire::Decode(Frame().Replace(TEXT("\"entityId\":7,\"x\":0"),TEXT("\"entityId\":7,\"x\":1")),TEXT("deathmatch"),nullptr,0,First));
    TestFalse(TEXT("Role leak rejected"),FMaskyrPracticeWire::Decode(Frame().Replace(TEXT("\"appearance\":0"),TEXT("\"appearance\":0,\"slot\":1")),TEXT("deathmatch"),nullptr,0,First));
    TestFalse(TEXT("Unknown map"),FMaskyrPracticeWire::Decode(Frame().Replace(TEXT("\"flat\""),TEXT("\"other\"")),TEXT("deathmatch"),nullptr,0,First));
    TestFalse(TEXT("Invalid number"),FMaskyrPracticeWire::Decode(Frame().Replace(TEXT("\"speed\":0"),TEXT("\"speed\":11")),TEXT("deathmatch"),nullptr,0,First));
    TestFalse(TEXT("Malformed JSON"),FMaskyrPracticeWire::Decode(TEXT("{"),TEXT("deathmatch"),nullptr,0,First));
    const FString Waiting=TEXT("{\"version\":1,\"state\":\"waiting\",\"tick\":0,\"remainingMs\":480000,\"mode\":\"deathmatch\",\"map\":\"flat\",\"entities\":[],\"self\":null,\"smoke\":null,\"outcome\":null}");
    TestTrue(TEXT("Waiting"),FMaskyrPracticeWire::Decode(Waiting,TEXT("deathmatch"),nullptr,0,First));
    TestFalse(TEXT("No waiting after private frame"),FMaskyrPracticeWire::Decode(Waiting,TEXT("deathmatch"),&Next,1,First));
    FString Input;int32 Sent=1023;
    TestTrue(TEXT("Last legal increment"),FMaskyrPracticeWire::Input(Sent,0,1,0,true,2,Input));
    TestEqual(TEXT("Sequence"),Sent,1024);
    TestTrue(TEXT("Saturation neutral retry"),FMaskyrPracticeWire::Input(Sent,0,1,0,true,2,Input));
    TestEqual(TEXT("Neutral duplicate"),Sent,1024);
    TestTrue(TEXT("No action"),Input.Contains(TEXT("\"strike\":false"))&&Input.Contains(TEXT("\"ability\":0")));
    TestTrue(TEXT("Real acknowledgement reopens window"),FMaskyrPracticeWire::Input(Sent,1,1,0,true,2,Input));
    TestEqual(TEXT("Next sequence"),Sent,1025);
    return true;
}
#endif
