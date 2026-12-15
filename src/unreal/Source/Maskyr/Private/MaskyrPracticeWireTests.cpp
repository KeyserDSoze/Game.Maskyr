#include "MaskyrPracticeWire.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"

namespace
{
    FString Frame(int32 Tick=3,int32 Ack=0,const FString& State=TEXT("running"))
    {
        return FString::Printf(TEXT("{\"version\":1,\"state\":\"%s\",\"tick\":%d,\"remainingMs\":%d,\"map\":\"flat\",\"mode\":\"deathmatch\",\"outcome\":null,\"smoke\":[],\"entities\":[{\"entityId\":7,\"appearance\":0,\"x\":0,\"z\":5,\"facingX\":0,\"facingZ\":1,\"speed\":0,\"visible\":true}],\"self\":{\"entityId\":7,\"x\":0,\"z\":5,\"alive\":true,\"acknowledgedSequence\":%d,\"equippedMask\":255,\"score\":0,\"targetAppearance\":2,\"contractRemainingMs\":0,\"team\":0,\"round\":0,\"hunter\":false,\"teamScore\":0,\"roundRemainingMs\":0,\"disguiseCooldownMs\":0,\"smokeCooldownMs\":0,\"skills\":{\"decoyCooldownMs\":0,\"morphCooldownMs\":0,\"revealCooldownMs\":0,\"poisonCooldownMs\":0,\"silenceCooldownMs\":0,\"blinkCooldownMs\":0,\"revealedEntityId\":0,\"silenced\":false,\"poisoned\":false}}}"),*State,Tick,480000-Tick*1000/30,Ack);
    }
}
IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrPracticeWireTest,"Maskyr.Native.PracticeWire",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrPracticeWireTest::RunTest(const FString& Parameters)
{
    FMaskyrPracticeObservation First,Next;
    TestTrue(TEXT("Valid practice frame"),FMaskyrPracticeWire::Decode(Frame(),TEXT("deathmatch"),nullptr,0,First));
    TestEqual(TEXT("Own ID"),First.OwnId,7);
    TestEqual(TEXT("Private target appearance"),First.TargetAppearance,2);
    TestEqual(TEXT("Eight private cooldowns"),First.Cooldowns.Num(),8);
    TestFalse(TEXT("Negative cooldown"),FMaskyrPracticeWire::Decode(Frame().Replace(TEXT("\"blinkCooldownMs\":0"),TEXT("\"blinkCooldownMs\":-1")),TEXT("deathmatch"),nullptr,0,Next));
    TestFalse(TEXT("Out of range cooldown"),FMaskyrPracticeWire::Decode(Frame().Replace(TEXT("\"smokeCooldownMs\":0"),TEXT("\"smokeCooldownMs\":999999")),TEXT("deathmatch"),nullptr,0,Next));
    TestFalse(TEXT("Unknown reveal target"),FMaskyrPracticeWire::Decode(Frame().Replace(TEXT("\"revealedEntityId\":0"),TEXT("\"revealedEntityId\":999")),TEXT("deathmatch"),nullptr,0,Next));
    TestFalse(TEXT("Wrong status type"),FMaskyrPracticeWire::Decode(Frame().Replace(TEXT("\"poisoned\":false"),TEXT("\"poisoned\":1")),TEXT("deathmatch"),nullptr,0,Next));
    const FString Manhunt=Frame().Replace(TEXT("deathmatch"),TEXT("manhunt"))
        .Replace(TEXT("\"targetAppearance\":2"),TEXT("\"targetAppearance\":-1"))
        .Replace(TEXT("\"team\":0"),TEXT("\"team\":1"))
        .Replace(TEXT("\"round\":0"),TEXT("\"round\":1"))
        .Replace(TEXT("\"hunter\":false"),TEXT("\"hunter\":true"))
        .Replace(TEXT("\"roundRemainingMs\":0"),TEXT("\"roundRemainingMs\":239900"));
    TestTrue(TEXT("Own Manhunt hints"),FMaskyrPracticeWire::Decode(Manhunt,TEXT("manhunt"),nullptr,0,Next));
    TestTrue(TEXT("Private hunter"),Next.bHunter);
    TestFalse(TEXT("Impossible role"),FMaskyrPracticeWire::Decode(Manhunt.Replace(TEXT("\"hunter\":true"),TEXT("\"hunter\":false")),TEXT("manhunt"),nullptr,0,Next));
    TestFalse(TEXT("Team metadata outside Manhunt"),FMaskyrPracticeWire::Decode(Frame().Replace(TEXT("\"team\":0"),TEXT("\"team\":1")),TEXT("deathmatch"),nullptr,0,Next));
    const FString Smoke=Frame().Replace(TEXT("\"smoke\":[]"),TEXT("\"smoke\":[{\"effectId\":1,\"x\":0,\"z\":1,\"radius\":3,\"endsAtMs\":5000}]"));
    TestTrue(TEXT("Ownerless smoke"),FMaskyrPracticeWire::Decode(Smoke,TEXT("deathmatch"),nullptr,0,Next));
    TestEqual(TEXT("Smoke count"),Next.Smoke.Num(),1);
    TestFalse(TEXT("Owner metadata"),FMaskyrPracticeWire::Decode(Smoke.Replace(TEXT("\"effectId\":1"),TEXT("\"effectId\":1,\"owner\":7")),TEXT("deathmatch"),nullptr,0,Next));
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
    const FString Ranked=Frame().Replace(TEXT("\"equippedMask\":255"),TEXT("\"equippedMask\":3"));
    FMaskyrPracticeObservation RankedFirst,RankedNext;
    TestTrue(TEXT("Ranked mask"),FMaskyrPracticeWire::Decode(Ranked,TEXT("deathmatch"),nullptr,0,RankedFirst,true));
    TestEqual(TEXT("Restricted mask"),RankedFirst.EquippedMask,3);
    TestFalse(TEXT("Practice mask forbidden in ranked"),FMaskyrPracticeWire::Decode(Frame(),TEXT("deathmatch"),nullptr,0,RankedNext,true));
    TestFalse(TEXT("Restricted mask forbidden in practice"),FMaskyrPracticeWire::Decode(Ranked,TEXT("deathmatch"),nullptr,0,RankedNext));
    TestFalse(TEXT("Changed mask"),FMaskyrPracticeWire::Decode(Ranked.Replace(TEXT("\"equippedMask\":3"),TEXT("\"equippedMask\":2")),TEXT("deathmatch"),&RankedFirst,0,RankedNext,true));
    const FString Settling=Frame(14400,0,TEXT("settling")).Replace(TEXT("\"equippedMask\":255"),TEXT("\"equippedMask\":3"));
    TestTrue(TEXT("Settling"),FMaskyrPracticeWire::Decode(Settling,TEXT("deathmatch"),&RankedFirst,0,RankedNext,true));
    TestFalse(TEXT("Cannot return to running"),FMaskyrPracticeWire::Decode(Ranked,TEXT("deathmatch"),&RankedNext,0,RankedFirst,true));
    TestTrue(TEXT("Unconfirmed terminal"),FMaskyrPracticeWire::Decode(Settling.Replace(TEXT("settling"),TEXT("unconfirmed")),TEXT("deathmatch"),&RankedNext,0,RankedFirst,true));
    const FString Abort=Waiting.Replace(TEXT("waiting"),TEXT("aborted"));
    TestFalse(TEXT("Settling cannot become abort"),FMaskyrPracticeWire::Decode(Abort,TEXT("deathmatch"),&RankedNext,0,RankedFirst,true));
    TestFalse(TEXT("No practice settling"),FMaskyrPracticeWire::Decode(Settling,TEXT("deathmatch"),nullptr,0,RankedFirst));
    TestTrue(TEXT("No ability outside pinned mask"),FMaskyrPracticeWire::AbilityAllowed(3,2));
    TestFalse(TEXT("Locked ability"),FMaskyrPracticeWire::AbilityAllowed(3,3));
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
