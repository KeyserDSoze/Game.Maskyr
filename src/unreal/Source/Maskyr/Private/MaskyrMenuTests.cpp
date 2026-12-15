#include "MaskyrMenuState.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrMenuTest,"Maskyr.Native.MenuState",
    EAutomationTestFlags::ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrMenuTest::RunTest(const FString& Parameters)
{
    FMaskyrMenuState Menu;
    const FString Ready=TEXT("{\"state\":\"ready\",\"busy\":false,\"error\":false,\"level\":1,\"xp\":0,\"characters\":[\"noble\"],\"skills\":[\"disguise\",\"smoke\"],\"character\":\"noble\",\"equipped\":[\"disguise\",\"smoke\"],\"rankedEnabled\":true,\"resumeEnabled\":true}");
    TestTrue(TEXT("Own profile"),Menu.Read(Ready));
    TestEqual(TEXT("Character"),Menu.Character,FString(TEXT("noble")));
    TestEqual(TEXT("Two selected"),Menu.Equipped.Num(),2);
    TestTrue(TEXT("Remove one"),Menu.Toggle(1));
    TestFalse(TEXT("Cannot remove last"),Menu.Toggle(2));
    TestFalse(TEXT("Locked ability"),Menu.Toggle(8));
    TestTrue(TEXT("Add unlocked"),Menu.Toggle(1));
    TestFalse(TEXT("Unknown character"),Menu.Read(Ready.Replace(TEXT("\"character\":\"noble\""),TEXT("\"character\":\"phantom\""))));
    TestFalse(TEXT("Duplicate skill"),Menu.Read(Ready.Replace(TEXT("\"disguise\",\"smoke\""),TEXT("\"disguise\",\"disguise\""))));
    TestTrue(TEXT("Previous valid state retained"),Menu.Character==TEXT("noble"));
    const FString Lobby=Ready.Replace(TEXT("\"state\":\"ready\""),TEXT("\"state\":\"lobby\""));
    const FString Member=Lobby.LeftChop(1)+TEXT(",\"lobby\":{\"lobbyId\":\"e49d01b8-8ee8-48d0-bda9-61be3226300a\",\"mode\":\"wanted\",\"memberCount\":4,\"isOwner\":false}}");
    TestTrue(TEXT("Private member view"),Menu.Read(Member));
    TestEqual(TEXT("Member count"),Menu.Lobby->Members,4);
    TestFalse(TEXT("Invalid invite"),FMaskyrMenuState::InviteCode(TEXT("invalid")));
    TestFalse(TEXT("Member cannot receive owner capability"),Menu.Read(Member.LeftChop(2)+TEXT(",\"invite\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\"}}")));
    const FString Receipt=Ready.LeftChop(1)+TEXT(",\"resultPending\":false,\"receipt\":{\"matchId\":\"e49d01b8-8ee8-48d0-bda9-61be3226300a\",\"mode\":\"deathmatch\",\"kind\":\"ranked\",\"state\":\"completed\",\"closedAt\":\"2026-12-15T10:00:00Z\",\"score\":300,\"outcome\":\"Victory\",\"xp\":100,\"totalXpAfter\":1000},\"rating\":{\"before\":1000,\"after\":1016,\"delta\":16}}");
    TestTrue(TEXT("Confirmed own receipt and rating"),Menu.Read(Receipt));
    TestEqual(TEXT("XP from receipt"),Menu.Receipt->Xp,100);
    TestEqual(TEXT("Rating delta"),Menu.RatingDelta,16);
    TestFalse(TEXT("Wrong rating delta"),Menu.Read(Receipt.Replace(TEXT("\"delta\":16"),TEXT("\"delta\":17"))));
    TestFalse(TEXT("No practice XP"),Menu.Read(Receipt.Replace(TEXT("\"kind\":\"ranked\""),TEXT("\"kind\":\"practice\""))));
    TestFalse(TEXT("No provisional result treated as receipt"),Menu.Read(Receipt.Replace(TEXT("\"resultPending\":false"),TEXT("\"resultPending\":true"))));
    return true;
}
#endif
