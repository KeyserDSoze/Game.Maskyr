#include "MaskyrMenuState.h"
#include "MaskyrRoomState.h"
#if WITH_DEV_AUTOMATION_TESTS
#include "Misc/AutomationTest.h"

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrMenuTest,"Maskyr.Native.MenuState",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrMenuTest::RunTest(const FString& Parameters)
{
    FMaskyrMenuState Menu;
    const FString Ready=TEXT("{\"state\":\"ready\",\"busy\":false,\"error\":false,\"errorCode\":\"\",\"user\":\"user1\",\"levelXp\":0,\"nextXp\":250,\"unlockLevels\":{\"noble\":1,\"alchemist\":3},\"level\":1,\"xp\":0,\"characters\":[\"noble\"],\"skills\":[\"disguise\",\"smoke\"],\"character\":\"noble\",\"equipped\":[\"disguise\",\"smoke\"],\"rankedEnabled\":true,\"resumeEnabled\":true}");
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

    const FString SignedOut=TEXT("{\"state\":\"signed-out\",\"busy\":false,\"error\":true,\"errorCode\":\"name-taken\",\"user\":\"\",\"level\":0,\"xp\":0,\"characters\":[],\"skills\":[],\"character\":\"\",\"equipped\":[],\"rankedEnabled\":false,\"resumeEnabled\":false}");
    TestTrue(TEXT("Start screen with a named refusal"),Menu.Read(SignedOut));
    TestEqual(TEXT("Refusal"),Menu.ErrorCode,FString(TEXT("name-taken")));
    TestFalse(TEXT("Unknown refusal"),Menu.Read(SignedOut.Replace(TEXT("name-taken"),TEXT("<x>"))));
    TestFalse(TEXT("No grant when signed out"),Menu.Read(SignedOut.LeftChop(1)+TEXT(",\"grant\":\"")+FString::ChrN(64,TEXT('c'))+TEXT("\"}")));

    const FString Account=Ready.LeftChop(1)+TEXT(",\"grant\":\"")+FString::ChrN(64,TEXT('c'))+
        TEXT("\",\"statistics\":[{\"mode\":\"contract\",\"kind\":\"training\",\"completed\":2,\"victories\":1,\"defeats\":1,\"draws\":0,\"totalScore\":-100,\"bestScore\":null,\"targets\":3,\"mistakes\":2,\"falls\":4}]")
        TEXT(",\"history\":[{\"matchId\":\"e49d01b8-8ee8-48d0-bda9-61be3226300a\",\"mode\":\"contract\",\"kind\":\"training\",\"state\":\"completed\",\"closedAt\":\"2026-12-24T10:00:00+00:00\",\"score\":300,\"outcome\":\"Victory\",\"xp\":0,\"totalXpAfter\":null,\"difficulty\":\"expert\",\"character\":\"pilgrim\",\"placement\":1,\"targets\":3,\"mistakes\":1,\"falls\":2}]}");
    TestTrue(TEXT("Account with statistics and history"),Menu.Read(Account));
    TestEqual(TEXT("User"),Menu.User,FString(TEXT("user1")));
    TestEqual(TEXT("Next level"),Menu.NextXp.Get(0),static_cast<int64>(250));
    TestEqual(TEXT("Unlock level"),Menu.UnlockLevels.FindRef(TEXT("alchemist")),3);
    TestEqual(TEXT("Statistics row"),Menu.Statistics[0].TotalScore,static_cast<int64>(-100));
    TestFalse(TEXT("No best score"),Menu.Statistics[0].Best.IsSet());
    TestEqual(TEXT("Training look"),Menu.History[0].Look,7);
    TestFalse(TEXT("Training never gives XP"),Menu.Read(Account.Replace(TEXT("\"xp\":0,\"totalXpAfter\":null"),TEXT("\"xp\":5,\"totalXpAfter\":null"))));
    TestFalse(TEXT("Malformed grant"),Menu.Read(Account.Replace(TEXT("cccc"),TEXT("zzzz"))));
    for(const TCHAR* Kept:{TEXT("wanted"),TEXT("assassinate"),TEXT("manhunt")})
        TestTrue(TEXT("Every mode against the computer is counted"),Menu.Read(Account.Replace(TEXT("contract"),Kept)));
    return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMaskyrRoomTest,"Maskyr.Native.RoomState",
    EAutomationTestFlags_ApplicationContextMask|EAutomationTestFlags::EngineFilter)
bool FMaskyrRoomTest::RunTest(const FString& Parameters)
{
    FString Code,Ticket;
    const FString Secret=FString::ChrN(64,TEXT('a'));
    TestTrue(TEXT("Room ticket"),FMaskyrRoomState::ReadTicket(TEXT("{\"code\":\"FWRSYU\",\"ticket\":\"")+Secret+TEXT("\"}"),Code,Ticket));
    TestEqual(TEXT("Code"),Code,FString(TEXT("FWRSYU")));
    TestFalse(TEXT("Short ticket"),FMaskyrRoomState::ReadTicket(TEXT("{\"code\":\"FWRSYU\",\"ticket\":\"aa\"}"),Code,Ticket));

    const FString Waiting=TEXT("{\"code\":\"FWRSYU\",\"mode\":\"wanted\",\"difficulty\":\"beginner\",\"palette\":8,\"playing\":false,\"matchId\":null,\"host\":false,\"members\":[{\"name\":\"marco\",\"character\":\"noble\",\"host\":true,\"you\":false},{\"name\":\"\",\"character\":\"scholar\",\"host\":false,\"you\":true}]}");
    FMaskyrRoomState Room;
    if(!TestTrue(TEXT("Waiting room"),FMaskyrRoomState::Read(Waiting,Room)))return false;
    TestEqual(TEXT("Two members"),Room.Members.Num(),2);
    TestEqual(TEXT("Own look"),Room.Own()->Character,FString(TEXT("scholar")));
    const FString Playing=Waiting.Replace(TEXT("\"playing\":false,\"matchId\":null"),TEXT("\"playing\":true,\"matchId\":\"e49d01b8-8ee8-48d0-bda9-61be3226300a\""));
    TestTrue(TEXT("Match under way"),FMaskyrRoomState::Read(Playing,Room));
    TestTrue(TEXT("Its match is named"),Room.bPlaying&&!Room.MatchId.IsEmpty());
    FMaskyrRoomState Refused;
    TestFalse(TEXT("No match while playing"),FMaskyrRoomState::Read(Waiting.Replace(TEXT("\"playing\":false"),TEXT("\"playing\":true")),Refused));
    TestFalse(TEXT("Unknown look"),FMaskyrRoomState::Read(Waiting.Replace(TEXT("scholar"),TEXT("stranger")),Refused));
    TestFalse(TEXT("Unknown mode"),FMaskyrRoomState::Read(Waiting.Replace(TEXT("wanted"),TEXT("tag")),Refused));
    TestFalse(TEXT("Exactly one member is you"),FMaskyrRoomState::Read(Waiting.Replace(TEXT("\"you\":true"),TEXT("\"you\":false")),Refused));
    TestEqual(TEXT("A refused view leaves the output alone"),Refused.Members.Num(),0);
    return true;
}
#endif
